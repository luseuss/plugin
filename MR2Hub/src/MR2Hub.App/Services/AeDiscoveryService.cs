using Microsoft.Win32;
using MR2Hub.Models;
using System.Text.RegularExpressions;

namespace MR2Hub.Services;

public sealed class AeInstallation
{
    public string DisplayName => HostVersion is { Major: >= 20 and < 100 } v ? $"AE {2000 + v.Major}  ·  {v}" : VersionLabel;
    public required string VersionLabel { get; init; }
    public required string ExecutablePath { get; init; }
    public string? PluginInstallPath { get; init; }
    public Version? HostVersion { get; init; }
}

public sealed class AeDiscoveryService
{
    private readonly IReadOnlyList<AeInstallation>? _testInstallations;

    public AeDiscoveryService() { }
    internal AeDiscoveryService(IReadOnlyList<AeInstallation> installations) => _testInstallations = installations;

    private static readonly string[] RegistryRoots =
    [
        @"SOFTWARE\Adobe\After Effects",
        @"SOFTWARE\WOW6432Node\Adobe\After Effects"
    ];

    public IReadOnlyList<AeInstallation> FindInstallations()
    {
        if (_testInstallations != null) return _testInstallations;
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
                    found[exe] = new AeInstallation
                    {
                        VersionLabel = $"AE {subName}",
                        ExecutablePath = exe,
                        HostVersion = ParseAeVersion(subName),
                        PluginInstallPath = ReadPluginInstallPath(key, candidate)
                    };
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        foreach (var programFiles in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                 }.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            var adobeFolder = Path.Combine(programFiles, "Adobe");
            if (!Directory.Exists(adobeFolder)) continue;
            foreach (var directory in Directory.EnumerateDirectories(adobeFolder, "Adobe After Effects*"))
            {
                var exe = new[]
                {
                    Path.Combine(directory, "AfterFX.exe"),
                    Path.Combine(directory, "Support Files", "AfterFX.exe")
                }.FirstOrDefault(File.Exists);
                if (exe is null) continue;

                var version = ParseAeVersion(directory);
                var label = version is null ? Path.GetFileName(directory) : $"AE {version}";
                string? pluginPath = Path.Combine(Path.GetDirectoryName(exe)!, "Plug-ins");
                if (!Directory.Exists(pluginPath)) pluginPath = null;
                if (found.TryGetValue(exe, out var registered) && !string.IsNullOrWhiteSpace(registered.PluginInstallPath))
                    pluginPath = registered.PluginInstallPath;

                found[exe] = new AeInstallation
                {
                    VersionLabel = label,
                    ExecutablePath = exe,
                    HostVersion = version,
                    PluginInstallPath = pluginPath
                };
            }
        }

        return found.Values.OrderByDescending(v => v.HostVersion).ThenBy(v => v.VersionLabel, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public IReadOnlyList<AeInstallation> FindCompatibleNativeEffectInstallations(
        PluginPackage package,
        IReadOnlyList<AeInstallation>? installations = null)
    {
        if (!Version.TryParse(package.HostMinimumVersion, out var minimum)) return [];
        Version? maximum = null;
        if (!string.IsNullOrWhiteSpace(package.HostMaximumVersion) &&
            !Version.TryParse(package.HostMaximumVersion, out maximum)) return [];

        var detected = installations ?? FindInstallations();
        return detected
            .Where(item => item.HostVersion is not null &&
                item.HostVersion >= minimum &&
                (maximum is null || item.HostVersion <= maximum) &&
                !string.IsNullOrWhiteSpace(item.PluginInstallPath) &&
                Directory.Exists(item.PluginInstallPath))
            .OrderByDescending(item => item.HostVersion)
            .ToArray();
    }

    public string? GetCompatibilityIssue(PluginPackage package, IReadOnlyList<AeInstallation>? installations = null)
    {
        if (!Version.TryParse(package.HostMinimumVersion, out var minimum))
            return "패키지의 AE 최소 호환 버전을 확인할 수 없습니다. ZIP을 다시 가져와 검사하세요.";
        Version? maximum = null;
        if (!string.IsNullOrWhiteSpace(package.HostMaximumVersion) && !Version.TryParse(package.HostMaximumVersion, out maximum))
            return "패키지의 AE 최대 호환 버전을 확인할 수 없습니다. ZIP을 다시 가져와 검사하세요.";

        var detected = installations ?? FindInstallations();
        if (detected.Count == 0)
            return "After Effects 설치 경로를 찾지 못해 호환성을 확인할 수 없습니다. AE 설치를 확인한 뒤 다시 시도하세요.";

        if (string.Equals(package.InstallTarget, "ae-native-effect", StringComparison.OrdinalIgnoreCase))
        {
            if (FindCompatibleNativeEffectInstallations(package, detected).Count == 0)
            {
                var range = maximum is null ? $"AE {minimum} 이상" : $"AE {minimum} ~ {maximum}";
                return $"네이티브 효과를 설치할 수 있는 AE가 없습니다. 호환 범위({range})와 AE의 앱별 Plug-ins 경로 감지를 확인하세요.";
            }
            return null;
        }

        var unknown = detected.Where(item => item.HostVersion is null).ToArray();
        if (unknown.Length > 0)
            return $"버전을 판별할 수 없는 AE 설치가 있어 안전하게 설치를 중단했습니다: {string.Join(", ", unknown.Select(item => item.VersionLabel))}";

        var unsupported = detected.Where(item =>
            item.HostVersion! < minimum || (maximum is not null && item.HostVersion! > maximum)).ToArray();
        if (unsupported.Length > 0)
        {
            var range = maximum is null ? $"AE {minimum} 이상" : $"AE {minimum} ~ {maximum}";
            return $"감지된 AE 설치 중 패키지 호환 범위({range}) 밖의 버전이 있습니다: {string.Join(", ", unsupported.Select(item => item.VersionLabel))}. 공유 CEP 경로를 사용하므로 설치를 중단했습니다.";
        }

        return null;
    }

    private static Version? ParseAeVersion(string value)
    {
        var match = Regex.Match(value, @"(?<!\d)(20\d{2}|2[5-9])(?:\.(\d+))?", RegexOptions.CultureInvariant);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var release)) return null;
        var major = release >= 2000 ? release - 2000 : release;
        var minor = match.Groups[2].Success && int.TryParse(match.Groups[2].Value, out var parsedMinor) ? parsedMinor : 0;
        return new Version(major, minor);
    }

    private static string? ReadCandidate(RegistryKey? key)
    {
        if (key is null) return null;
        foreach (var name in new[] { "InstallPath", "InstallDir", "ApplicationPath" })
            if (key.GetValue(name) is string path && Directory.Exists(path)) return path;
        return null;
    }

    private static string? ReadPluginInstallPath(RegistryKey? key, string applicationPath)
    {
        if (key?.GetValue("PluginInstallPath") is string registeredPath &&
            Path.IsPathRooted(registeredPath) && Directory.Exists(registeredPath))
            return Path.GetFullPath(registeredPath);

        var adjacentPath = Path.Combine(applicationPath, "Plug-ins");
        return Directory.Exists(adjacentPath) ? Path.GetFullPath(adjacentPath) : null;
    }
}
