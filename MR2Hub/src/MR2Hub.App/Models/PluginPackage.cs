namespace MR2Hub.Models;

public sealed class PluginPackage
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string HostRange { get; init; }
    public string? HostMinimumVersion { get; init; }
    public string? HostMaximumVersion { get; init; }
    public required string InstallTarget { get; init; }
    public required string Status { get; init; }
    public required string ArchivePath { get; init; }
    public DateTime ImportedAtUtc { get; init; }
}
