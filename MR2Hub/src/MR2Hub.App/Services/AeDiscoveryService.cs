using Microsoft.Win32;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class AeInstallation
{
    public required string VersionLabel { get; init; }
    public required string ExecutablePath { get; init; }
}

public sealed class AeDiscoveryService
{
    private static readonly string[] RegistryRoots =
    [
        @"SOFTWARE\Adobe\After Effects",
        @"SOFTWARE\WOW6432Node\Adobe\After Effects"
    ];

    public IReadOnlyList<AeInstallation> FindInstallations()
    {
        var found = new Dictionary<string, AeInstallation>(StringComparer.OrdinalIgnoreCase);
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        foreach (var rootPath in RegistryRoots)
        {
            try
            {
                using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var root = hive.OpenSubKey(rootPath);
                if (root is null) continue;
                foreach (var subName in root.GetSubKeyNames())
                {
                    using var key = root.OpenSubKey(subName);
                    var candidate = ReadCandidate(key);
                    if (candidate is null) continue;
                    var exe = Path.Combine(candidate, "AfterFX.exe");
                    if (!File.Exists(exe)) continue;
                    found[exe] = new AeInstallation { VersionLabel = $"AE {subName}", ExecutablePath = exe };
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        foreach (var programFiles in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            var adobeFolder = Path.Combine(programFiles, "Adobe");
            if (!Directory.Exists(adobeFolder)) continue;
            foreach (var directory in Directory.EnumerateDirectories(adobeFolder, "Adobe After Effects*"))
            {
                var exe = Path.Combine(directory, "AfterFX.exe");
                if (!File.Exists(exe)) continue;
                var label = Path.GetFileName(directory).Replace("Adobe After Effects", "AE", StringComparison.OrdinalIgnoreCase).Trim();
                found[exe] = new AeInstallation { VersionLabel = label, ExecutablePath = exe };
            }
        }

        return found.Values.OrderByDescending(v => v.VersionLabel, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string? ReadCandidate(RegistryKey? key)
    {
        if (key is null) return null;
        foreach (var name in new[] { "InstallPath", "InstallDir", "ApplicationPath" })
            if (key.GetValue(name) is string path && Directory.Exists(path)) return path;
        return null;
    }
}
