using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class RemotePluginCatalogService
{
    public const string CatalogUrl = "https://raw.githubusercontent.com/luseuss/plugin/codex/mr2-hub-v0.1/MR2Hub/catalog.json";

    private static readonly HttpClient Http = CreateClient();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<RemotePluginCatalog> GetCatalogAsync(CancellationToken cancellationToken = default)
    {
        var url = $"{CatalogUrl}?refresh={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var catalog = await response.Content.ReadFromJsonAsync<RemotePluginCatalog>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("서버의 플러그인 목록을 읽을 수 없습니다.");
        if (catalog.SchemaVersion != 1) throw new InvalidDataException("지원하지 않는 플러그인 카탈로그 형식입니다.");
        if (catalog.Plugins.Select(p => p.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != catalog.Plugins.Count)
            throw new InvalidDataException("서버 카탈로그에 중복 플러그인 ID가 있습니다.");

        foreach (var plugin in catalog.Plugins)
        {
            if (string.IsNullOrWhiteSpace(plugin.Id) || string.IsNullOrWhiteSpace(plugin.Name) || string.IsNullOrWhiteSpace(plugin.Version))
                throw new InvalidDataException("서버 카탈로그에 필수 플러그인 정보가 없습니다.");
            if (!Uri.TryCreate(plugin.PackageUrl, UriKind.Absolute, out var packageUri) || packageUri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException($"{plugin.Name}의 다운로드 주소가 안전한 HTTPS 주소가 아닙니다.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(plugin.Sha256, "^[A-Fa-f0-9]{64}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                throw new InvalidDataException($"{plugin.Name}의 SHA-256 정보가 올바르지 않습니다.");
        }
        return catalog;
    }

    public async Task<byte[]> DownloadPackageAsync(string packageUrl, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(packageUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("패키지 다운로드 주소가 올바르지 않습니다.");
        using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > 200_000_000)
            throw new InvalidDataException("패키지 크기가 허용 한도를 초과했습니다.");
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length > 200_000_000) throw new InvalidDataException("패키지 크기가 허용 한도를 초과했습니다.");
        return bytes;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MR2PluginHub", "0.2.0"));
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        return client;
    }
}
