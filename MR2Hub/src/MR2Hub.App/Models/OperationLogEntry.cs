namespace MR2Hub.Models;

public sealed class OperationLogEntry
{
    public DateTime TimestampUtc { get; init; }
    public required string Operation { get; init; }
    public required string PackageId { get; init; }
    public required string Version { get; init; }
    public required string Result { get; init; }
    public required string Message { get; init; }
    public string? TargetPath { get; init; }
    public string? BackupPath { get; init; }
}
