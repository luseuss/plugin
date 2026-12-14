namespace MR2Hub.Models;

public sealed class PackageManifest
{
    public int SchemaVersion { get; init; }
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Version { get; init; }
    public HostRequirement? Host { get; init; }
    public string? InstallTarget { get; init; }
    public string? PayloadRoot { get; init; }
    public List<PackageFile>? Files { get; init; }
}

public sealed class HostRequirement
{
    public string? Application { get; init; }
    public string? MinimumVersion { get; init; }
    public string? MaximumVersion { get; init; }
}

public sealed class PackageFile
{
    public string? Source { get; init; }
    public string? Target { get; init; }
    public string? Sha256 { get; init; }
}
