using System.Text.Json;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class OperationLogger
{
    private readonly string _logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MR2Hub", "logs", "operations.jsonl");
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task WriteAsync(string operation, PluginPackage package, string result, string message, string? targetPath = null, string? backupPath = null)
    {
        var entry = new OperationLogEntry
        {
            TimestampUtc = DateTime.UtcNow,
            Operation = operation,
            PackageId = package.Id,
            Version = package.Version,
            Result = result,
            Message = message,
            TargetPath = targetPath,
            BackupPath = backupPath
        };
        var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
        Directory.CreateDirectory(Path.GetDirectoryName(_logPath)!);
        await Gate.WaitAsync();
        try
        {
            await File.AppendAllTextAsync(_logPath, line);
        }
        finally
        {
            Gate.Release();
        }
    }
}
