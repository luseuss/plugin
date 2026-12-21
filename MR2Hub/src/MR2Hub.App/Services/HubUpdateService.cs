using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class HubUpdateService
{
    private const string Repository = "luseuss/plugin";
    private const string ReleaseApiUrl = "https://api.github.com/repos/luseuss/plugin/releases?per_page=30";
    private const string ReleaseDownloadPrefix = "https://github.com/luseuss/plugin/releases/download/";
    private static readonly HttpClient Http = CreateClient();

    public string CurrentVersion => typeof(HubUpdateService).Assembly.GetName().Version is { } version
        ? $"{version.Major}.{version.Minor}.{version.Build}"
        : "0.0.0";

    public async Task<HubUpdateManifest?> CheckForUpdateAsync()
    {
        using var response = await Http.GetAsync(ReleaseApiUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        var releases = await JsonSerializer.DeserializeAsync<List<GitHubRelease>>(stream)
            ?? throw new InvalidDataException("GitHub 업데이트 목록을 읽을 수 없습니다.");

        var release = releases
            .Where(item => item.Prerelease && item.TagName.StartsWith("mr2hub-preview-", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.PublishedAt)
            .FirstOrDefault();
        if (release is null) throw new InvalidDataException("공개된 프리뷰를 찾지 못했습니다.");

        var manifestAsset = release.Assets.FirstOrDefault(asset => asset.Name.Equals("latest.json", StringComparison.OrdinalIgnoreCase));
        if (manifestAsset is null || !Uri.TryCreate(manifestAsset.BrowserDownloadUrl, UriKind.Absolute, out var manifestUri) || manifestUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("허브 업데이트 정보 파일이 릴리스에 없습니다.");

        using var manifestResponse = await Http.GetAsync(manifestUri, HttpCompletionOption.ResponseHeadersRead);
        manifestResponse.EnsureSuccessStatusCode();
        await using var manifestStream = await manifestResponse.Content.ReadAsStreamAsync();
        var manifest = await JsonSerializer.DeserializeAsync<HubUpdateManifest>(manifestStream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("허브 업데이트 정보를 읽을 수 없습니다.");

        if (manifest.TagName != release.TagName || !IsValidVersion(manifest.Version) || !IsSha256(manifest.Sha256))
            throw new InvalidDataException("허브 업데이트 정보의 버전 또는 해시가 올바르지 않습니다.");
        if (!manifest.DownloadUrl.StartsWith(ReleaseDownloadPrefix, StringComparison.OrdinalIgnoreCase) ||
            !manifest.DownloadUrl.Contains($"/{Uri.EscapeDataString(release.TagName)}/", StringComparison.Ordinal))
            throw new InvalidDataException("허브 실행 파일 주소가 허용된 GitHub 릴리스와 일치하지 않습니다.");

        return Version.Parse(manifest.Version) > Version.Parse(CurrentVersion) ? manifest : null;
    }

    public static bool OtherInstanceRunning()
    {
        using var current = Process.GetCurrentProcess();
        var peers = Process.GetProcessesByName(current.ProcessName);
        try
        {
            return peers.Any(p => p.Id != current.Id && !p.HasExited && p.SessionId == current.SessionId);
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }

    public async Task DownloadAndVerifyAsync(HubUpdateManifest manifest, string destination,
        Action<long, long?> report, Action verifying)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        var token = timeout.Token;
        using var response = await Http.GetAsync(manifest.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;
        await using (var input = await response.Content.ReadAsStreamAsync(token))
        await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            await CopyWithProgressAsync(input, output, total, report, token);

        verifying();
        await using var verifyStream = File.OpenRead(destination);
        var hash = await SHA256.HashDataAsync(verifyStream, token);
        if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(manifest.Sha256)))
            throw new InvalidDataException("다운로드한 파일의 SHA-256이 다릅니다. 다시 다운로드하세요.");
    }

    internal static async Task CopyWithProgressAsync(Stream input, Stream output, long? total,
        Action<long, long?> report, CancellationToken token)
    {
        const int limit = 250_000_000;
        if (total is > limit) throw new InvalidDataException("업데이트 파일이 250 MB를 초과합니다.");
        var buffer = new byte[131072];
        long received = 0;
        var timer = Stopwatch.StartNew();
        report(0, total);
        while (true)
        {
            var n = await input.ReadAsync(buffer.AsMemory(), token);
            if (n == 0) break;
            received += n;
            if (received > limit || received > total)
                throw new InvalidDataException("다운로드 크기가 허용 범위를 벗어났습니다.");
            await output.WriteAsync(buffer.AsMemory(0, n), token);
            if (timer.ElapsedMilliseconds >= 100)
            {
                report(received, total);
                timer.Restart();
            }
        }
        if (received == 0 || (total.HasValue && received != total))
            throw new EndOfStreamException("다운로드가 중단됐습니다. 다시 시도하세요.");
        report(received, total);
    }

    public static string CreateUpdaterScript(string targetPath)
    {
        var targetDirectory = Path.GetDirectoryName(targetPath)
            ?? throw new InvalidOperationException("허브 설치 폴더를 확인할 수 없습니다.");
        var scriptPath = Path.Combine(targetDirectory, $".mr2hub-update-{Guid.NewGuid():N}.cmd");
        var script = "@echo off\r\n" +
            "setlocal\r\n" +
            "set MR2_NEXT=%MR2_TARGET%.new\r\n" +
            "set MR2_BACKUP=%MR2_TARGET%.previous.exe\r\n" +
            "for /l %%i in (1,1,120) do (\r\n" +
            "  tasklist /FI \"PID eq %MR2_PID%\" /FO CSV /NH | findstr /c:\"%MR2_PID%\" >nul\r\n" +
            "  if errorlevel 1 goto APPLY\r\n" +
            "  timeout /t 1 /nobreak >nul\r\n" +
            ")\r\n" +
            "exit /b 1\r\n" +
            ":APPLY\r\n" +
            "copy /y \"%MR2_TARGET%\" \"%MR2_BACKUP%\" >nul\r\n" +
            "if errorlevel 1 goto FAILED\r\n" +
            "copy /y \"%MR2_SOURCE%\" \"%MR2_NEXT%\" >nul\r\n" +
            "if errorlevel 1 goto FAILED\r\n" +
            "move /y \"%MR2_NEXT%\" \"%MR2_TARGET%\" >nul\r\n" +
            "if errorlevel 1 goto FAILED\r\n" +
            "start \"\" \"%MR2_TARGET%\"\r\n" +
            "del /q \"%MR2_SOURCE%\" >nul 2>&1\r\n" +
            "goto DONE\r\n" +
            ":FAILED\r\n" +
            "start \"\" \"%MR2_TARGET%\"\r\n" +
            ":DONE\r\n" +
            "del /q \"%~f0\" >nul 2>&1\r\n";
        File.WriteAllText(scriptPath, script, System.Text.Encoding.ASCII);
        return scriptPath;
    }

    public static void StartUpdater(string scriptPath, string sourcePath, string targetPath, int processId, string expectedVersion)
    {
        var start = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/d /c \"\"{scriptPath}\"\"",
            WorkingDirectory = Path.GetDirectoryName(targetPath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        start.Environment["MR2_PID"] = processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["MR2_EXPECTED_VERSION"] = expectedVersion;
        start.Environment["MR2_SOURCE"] = sourcePath;
        start.Environment["MR2_TARGET"] = targetPath;
        if (Process.Start(start) is null)
            throw new InvalidOperationException("허브 업데이트 도우미를 시작하지 못했습니다.");
    }

    private static bool IsValidVersion(string value) => Version.TryParse(value, out _);

    private static bool IsSha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MR2Hub/0.2");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")] public string TagName { get; set; } = string.Empty;
        [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
        [JsonPropertyName("published_at")] public DateTimeOffset PublishedAt { get; set; }
        [JsonPropertyName("assets")] public List<GitHubAsset> Assets { get; set; } = [];
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("browser_download_url")] public string BrowserDownloadUrl { get; set; } = string.Empty;
    }
}
