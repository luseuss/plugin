namespace MR2Hub.Models;

public sealed class HubUpdateManifest
{
    public string Version { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string Changelog { get; set; } = string.Empty;
    public string TagName { get; set; } = string.Empty;
}
