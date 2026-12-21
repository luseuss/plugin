using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class PackageInspector
{
    public const string ManifestName = "mr2-package.json";
    private const long MaxExpandedBytes = 1_500_000_000;
    private const int MaxEntries = 20_000;
    private static readonly Regex IdPattern = new("^mr2\\.[a-z0-9][a-z0-9.-]{1,80}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> AllowedTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        "cep-extension", "scriptui-panel", "ae-scripts", "ae-native-effect"
    };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public PluginPackage Inspect(string archivePath)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count is 0 or > MaxEntries)
            throw new InvalidDataException($"ZIP 항목 수가 허용 범위를 벗어났습니다. (최대 {MaxEntries:N0})");

        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var directoryEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            var isDirectory = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
            var normalized = NormalizeArchivePath(entry.FullName, isDirectory);
            if (!entries.TryAdd(normalized, entry))
                throw new InvalidDataException($"ZIP 안에 중복 경로가 있습니다: {normalized}");
            if (isDirectory)
            {
                if (entry.Length != 0)
                    throw new InvalidDataException($"폴더 항목에 데이터가 포함되어 있습니다: {normalized}");
                directoryEntries.Add(normalized);
            }
            if (IsSymlink(entry))
                throw new InvalidDataException($"심볼릭 링크는 허용되지 않습니다: {normalized}");
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > MaxExpandedBytes)
                throw new InvalidDataException("압축 해제 예상 용량이 1.5GB를 초과합니다.");
        }

        if (!entries.TryGetValue(ManifestName, out var manifestEntry) || directoryEntries.Contains(ManifestName))
            throw new InvalidDataException($"ZIP 루트에 파일 형태의 {ManifestName}이 필요합니다.");
        if (manifestEntry.Length > 1_000_000)
            throw new InvalidDataException("manifest 파일이 너무 큽니다.");

        using var manifestStream = manifestEntry.Open();
        var manifest = JsonSerializer.Deserialize<PackageManifest>(manifestStream, JsonOptions)
            ?? throw new InvalidDataException("manifest를 읽을 수 없습니다.");

        ValidateManifest(manifest);
        var payloadPrefix = NormalizeArchivePath(manifest.PayloadRoot!) + "/";
        var declaredSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var declaredTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in manifest.Files!)
        {
            var source = NormalizeArchivePath(file.Source!);
            var target = NormalizeArchivePath(file.Target!);
            if (!source.StartsWith(payloadPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"payload 바깥 파일은 참조할 수 없습니다: {source}");
            if (!declaredSources.Add(source) || !declaredTargets.Add(target))
                throw new InvalidDataException($"중복된 source 또는 target 경로입니다: {source}");
            if (!entries.TryGetValue(source, out var entry) || directoryEntries.Contains(source))
                throw new InvalidDataException($"manifest에 선언된 파일이 ZIP에 없습니다: {source}");
            using var stream = entry.Open();
            var actualHash = Convert.ToHexString(SHA256.HashData(stream));
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actualHash), Convert.FromHexString(file.Sha256!)))
                throw new InvalidDataException($"SHA-256이 일치하지 않습니다: {source}");
        }

        var allowedFiles = new HashSet<string>(declaredSources, StringComparer.OrdinalIgnoreCase) { ManifestName };
        var allowedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in allowedFiles)
        {
            var separator = path.LastIndexOf('/');
            while (separator > 0)
            {
                var parent = path[..separator];
                allowedDirectories.Add(parent);
                separator = parent.LastIndexOf('/');
            }
        }

        foreach (var entry in entries)
        {
            if (directoryEntries.Contains(entry.Key))
            {
                if (!allowedDirectories.Contains(entry.Key))
                    throw new InvalidDataException($"manifest에 연결되지 않은 ZIP 폴더가 있습니다: {entry.Key}");
            }
            else if (!allowedFiles.Contains(entry.Key))
            {
                throw new InvalidDataException($"manifest에 선언되지 않은 ZIP 파일이 있습니다: {entry.Key}");
            }
        }

        var maximum = string.IsNullOrWhiteSpace(manifest.Host!.MaximumVersion) ? "이후 버전" : manifest.Host.MaximumVersion;
        return new PluginPackage
        {
            Id = manifest.Id!,
            Name = manifest.Name!,
            Version = manifest.Version!,
            HostRange = $"AE {manifest.Host.MinimumVersion} ~ {maximum}",
            HostMinimumVersion = manifest.Host.MinimumVersion!,
            HostMaximumVersion = manifest.Host.MaximumVersion,
            InstallTarget = manifest.InstallTarget!,
            Status = "검사 통과",
            ArchivePath = Path.GetFullPath(archivePath),
            ImportedAtUtc = DateTime.UtcNow
        };
    }

    private static void ValidateManifest(PackageManifest manifest)
    {
        if (manifest.SchemaVersion != 1) throw new InvalidDataException("지원하지 않는 manifest schemaVersion입니다.");
        if (manifest.Id is null || !IdPattern.IsMatch(manifest.Id)) throw new InvalidDataException("패키지 ID는 mr2.* 형식이어야 합니다.");
        if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length > 120) throw new InvalidDataException("플러그인 이름이 없거나 너무 깁니다.");
        if (string.IsNullOrWhiteSpace(manifest.Version) || !Version.TryParse(manifest.Version, out _)) throw new InvalidDataException("버전은 숫자 형식(예: 0.1.0)이어야 합니다.");
        if (manifest.Host?.Application is not ("Adobe After Effects" or "After Effects")) throw new InvalidDataException("After Effects 전용 패키지가 아닙니다. 카탈로그를 새로고침한 뒤 다시 다운로드하세요.");
        if (manifest.Host.MinimumVersion is null || !Version.TryParse(manifest.Host.MinimumVersion, out _)) throw new InvalidDataException("host.minimumVersion 형식이 올바르지 않습니다.");
        if (manifest.Host.MaximumVersion is not null && !Version.TryParse(manifest.Host.MaximumVersion, out _)) throw new InvalidDataException("host.maximumVersion 형식이 올바르지 않습니다.");
        if (manifest.Host.MaximumVersion is not null && Version.Parse(manifest.Host.MaximumVersion) < Version.Parse(manifest.Host.MinimumVersion)) throw new InvalidDataException("AE 최대 버전이 최소 버전보다 낮습니다.");
        if (manifest.InstallTarget is null || !AllowedTargets.Contains(manifest.InstallTarget)) throw new InvalidDataException("허용되지 않은 installTarget입니다.");
        _ = NormalizeArchivePath(manifest.PayloadRoot ?? throw new InvalidDataException("payloadRoot가 없습니다."));
        if (manifest.Files is null || manifest.Files.Count is 0 or > MaxEntries) throw new InvalidDataException("manifest files 목록이 비었거나 너무 큽니다.");
        foreach (var file in manifest.Files)
        {
            if (string.IsNullOrWhiteSpace(file.Source) || string.IsNullOrWhiteSpace(file.Target)) throw new InvalidDataException("파일 source/target 경로가 비었습니다.");
            if (file.Sha256 is null || !Regex.IsMatch(file.Sha256, "^[A-Fa-f0-9]{64}$", RegexOptions.CultureInvariant)) throw new InvalidDataException("SHA-256은 64자리 16진수여야 합니다.");
        }
        if (string.Equals(manifest.InstallTarget, "ae-native-effect", StringComparison.OrdinalIgnoreCase))
        {
            if (manifest.Files.Count != 1)
                throw new InvalidDataException("네이티브 AE 효과 패키지는 .aex 파일 하나만 포함해야 합니다.");
            var nativeFile = manifest.Files[0];
            if (!string.Equals(Path.GetExtension(nativeFile.Source), ".aex", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetExtension(nativeFile.Target), ".aex", StringComparison.OrdinalIgnoreCase) ||
                nativeFile.Target!.Contains('/') || nativeFile.Target.Contains('\\'))
                throw new InvalidDataException("네이티브 효과 패키지는 루트에 .aex 파일 하나만 설치할 수 있습니다.");
        }
    }

    private static string NormalizeArchivePath(string path, bool isDirectory = false)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0')) throw new InvalidDataException("비어 있거나 잘못된 경로입니다.");
        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains(':')) throw new InvalidDataException($"절대 경로는 허용되지 않습니다: {path}");
        if (isDirectory)
        {
            if (!normalized.EndsWith('/')) throw new InvalidDataException($"폴더 경로 구분자가 올바르지 않습니다: {path}");
            normalized = normalized[..^1];
        }
        else if (normalized.EndsWith('/'))
        {
            throw new InvalidDataException($"파일 경로 끝에 폴더 구분자가 있습니다: {path}");
        }

        var segments = normalized.Split('/');
        if (segments.Any(part => string.IsNullOrEmpty(part) || part is ".." or "."))
            throw new InvalidDataException($"빈 경로 요소 또는 상위/현재 경로 이동은 허용되지 않습니다: {path}");
        return normalized;
    }

    private static bool IsSymlink(ZipArchiveEntry entry)
    {
        var unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
        var windowsAttributes = entry.ExternalAttributes & 0xFFFF;
        return unixMode == 0xA000 || (windowsAttributes & 0x400) != 0;
    }
}
