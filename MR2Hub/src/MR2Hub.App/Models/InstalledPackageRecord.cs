namespace MR2Hub.Models;

public sealed class InstalledPackageRecord
{
    public required string Id { get; init; }
    public required string Version { get; init; }
    public string InstallTarget { get; init; } = "cep-extension";
    public required string TargetPath { get; init; }
    public required string BackupPath { get; init; }
    public required List<InstalledFileRecord> Files { get; init; }
    public DateTime InstalledAtUtc { get; init; }
}

public sealed class InstalledFileRecord
{
    public required string RelativePath { get; init; }
    public required string Sha256 { get; init; }
}
