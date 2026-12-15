namespace MR2Hub.Models;

public sealed class RemotePluginCatalog
{
    public int SchemaVersion { get; init; }
    public string CatalogVersion { get; init; } = string.Empty;
    public DateTime GeneratedUtc { get; init; }
    public List<RemotePluginEntry> Plugins { get; init; } = [];
}

public sealed class RemotePluginEntry
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string HostRange { get; init; } = string.Empty;
    public string InstallTarget { get; init; } = string.Empty;
    public string PackageUrl { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public string Changelog { get; init; } = string.Empty;
}
