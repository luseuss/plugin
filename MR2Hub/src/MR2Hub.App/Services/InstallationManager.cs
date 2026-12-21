using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class InstallationManager
{
    private readonly string _dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MR2Hub");
    private readonly PackageInspector _inspector = new();
    private readonly AeDiscoveryService _aeDiscovery = new();
    public InstallationManager() { }

    internal InstallationManager(string dataRoot, AeDiscoveryService discovery)
    {
        _dataRoot = dataRoot;
        _aeDiscovery = discovery;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private string RecordsPath => Path.Combine(_dataRoot, "installed.json");
    private string BackupRoot => Path.Combine(_dataRoot, "backups");

    public async Task<IReadOnlyList<InstalledPackageRecord>> LoadRecordsAsync()
    {
        Directory.CreateDirectory(_dataRoot);
        if (!File.Exists(RecordsPath)) return [];
        await using var stream = File.OpenRead(RecordsPath);
        return await JsonSerializer.DeserializeAsync<List<InstalledPackageRecord>>(stream, JsonOptions) ?? [];
    }

    public string GetTargetPath(PluginPackage package, string? selectedExe = null)
    {
        if (string.IsNullOrWhiteSpace(package.Id) || Path.GetFileName(package.Id) != package.Id)
            throw new InvalidDataException("플러그인 ID를 설치 폴더명으로 사용할 수 없습니다.");

        if (string.Equals(package.InstallTarget, "cep-extension", StringComparison.OrdinalIgnoreCase))
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.GetFullPath(Path.Combine(appData, "Adobe", "CEP", "extensions", package.Id));
        }

        if (string.Equals(package.InstallTarget, "ae-native-effect", StringComparison.OrdinalIgnoreCase))
        {
            var installation = _aeDiscovery.FindCompatibleNativeEffectInstallations(package)
                .FirstOrDefault(a => selectedExe != null && PathEquals(a.ExecutablePath, selectedExe))
                ?? throw new InvalidOperationException("선택한 AE 버전과 Plug-ins 폴더를 확인하세요. 이 효과는 패키지의 지원 범위에서만 설치할 수 있습니다.");
            return Path.GetFullPath(Path.Combine(installation.PluginInstallPath!, "MR2", SafeSegment(package.Id)));
        }

        throw new NotSupportedException($"지원하지 않는 설치 대상입니다: {package.InstallTarget}");
    }

    public static string? CheckNativeTarget(PluginPackage package, string destination, InstalledPackageRecord? previous)
    {
        if (!package.InstallTarget.Equals("ae-native-effect", StringComparison.OrdinalIgnoreCase)) return null;
        if (previous != null && !PathEquals(previous.TargetPath, destination))
            throw new InvalidOperationException($"다른 AE에 설치되어 있습니다. 기존 경로를 선택하거나 먼저 제거하세요.\n{previous.TargetPath}");
        if (package.Id.Equals("mr2.shimmer.native", StringComparison.OrdinalIgnoreCase))
        {
            var existing = Path.Combine(Path.GetDirectoryName(destination)!, "MR2Shimmer.aex");
            if (File.Exists(existing))
            {
                if (Directory.Exists(destination) || previous != null ||
                    File.GetAttributes(existing).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException($"기존 설치와 경로가 충돌합니다. 중복 파일을 확인하세요.\n{existing}");
                using var source = File.OpenRead(existing);
                if (Convert.ToHexString(SHA256.HashData(source)) != "4D19289EDE7FB8ED07D1372932CC0E67ABDD55FD2B6A547FB8889EB382C327C6")
                    throw new InvalidOperationException($"다른 버전의 Shimmer가 있습니다. 파일을 보존하고 설치를 중단했습니다.\n{existing}");
                return existing;
            }
        }
        return null;
    }

    public async Task<InstalledPackageRecord> InstallAsync(PluginPackage package, string? selectedExe = null, string? confirmedLegacy = null)
    {
        using var archiveLock = File.OpenRead(package.ArchivePath);
        var current = _inspector.Inspect(package.ArchivePath);
        if (current.Id != package.Id || current.Version != package.Version || current.InstallTarget != package.InstallTarget)
            throw new InvalidDataException("가져온 뒤 ZIP 내용이 달라졌습니다. 다시 가져와 검사하세요.");

        using var installLock = AcquireLock(package.Id);
        var compatibilityIssue = _aeDiscovery.GetCompatibilityIssue(current);
        if (compatibilityIssue is not null) throw new InvalidOperationException(compatibilityIssue);
        EnsureAfterEffectsClosed();

        var existingRecords = (await LoadRecordsAsync()).ToList();
        var previousRecord = existingRecords.FirstOrDefault(record => record.Id.Equals(current.Id, StringComparison.OrdinalIgnoreCase));
        var destination = GetTargetPath(current, selectedExe);
        var legacy = CheckNativeTarget(current, destination, previousRecord);
        if (legacy != confirmedLegacy) throw new InvalidOperationException("기존 설치가 바뀌었습니다. 설치 대상을 다시 확인하세요.");

        var parent = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parent);
        var operationId = Guid.NewGuid().ToString("N");
        var stage = Path.Combine(parent, $".MR2-stage-{operationId}");
        var oldTarget = Path.Combine(parent, $".MR2-old-{operationId}");
        var backup = Path.Combine(BackupRoot, SafeSegment(package.Id), DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'"));
        Directory.CreateDirectory(stage);
        var movedOld = false;
        var movedNew = false;
        try
        {
            var files = ExtractPayload(package, stage);
            if (files.Count == 0) throw new InvalidDataException("설치할 파일이 없습니다.");
            EnsureAfterEffectsClosed();

            if (legacy != null)
            {
                Directory.CreateDirectory(backup);
                var copy = Path.Combine(backup, "MR2Shimmer.aex");
                File.Copy(legacy, copy);
                if (!File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(Path.Combine(stage, "MR2Shimmer.aex"))))
                    throw new InvalidOperationException("기존 효과와 패키지 파일이 달라 이전을 중단했습니다.");
            }
            else if (Directory.Exists(destination))
                CopyDirectoryWithoutReparsePoints(destination, backup);
            else
            {
                Directory.CreateDirectory(backup);
                await File.WriteAllTextAsync(Path.Combine(backup, "NO_PREVIOUS_INSTALL.txt"), "No previous target directory existed.");
            }

            EnsureAfterEffectsClosed();
            if (Directory.Exists(destination))
            {
                Directory.Move(destination, oldTarget);
                movedOld = true;
            }

            var parked = Path.Combine(parent, $".MR2-{operationId}.bak");
            var parkedLegacy = false;
            try
            {
                if (legacy != null)
                {
                    File.Move(legacy, parked);
                    parkedLegacy = true;
                    if (!File.ReadAllBytes(parked).SequenceEqual(File.ReadAllBytes(Path.Combine(backup, "MR2Shimmer.aex"))))
                        throw new IOException("기존 파일이 변경되어 이전을 취소했습니다.");
                }
                Directory.Move(stage, destination);
                movedNew = true;
                var record = new InstalledPackageRecord
                {
                    Id = current.Id,
                    Version = current.Version,
                    InstallTarget = current.InstallTarget,
                    TargetPath = destination,
                    BackupPath = backup,
                    Files = files,
                    InstalledAtUtc = DateTime.UtcNow
                };
                await SaveRecordsAsync(existingRecords.Where(p => p.Id != package.Id).Append(record).ToList());
                if (Directory.Exists(oldTarget)) TryDeleteDirectory(oldTarget);
                if (parkedLegacy)
                {
                    try { File.Delete(parked); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return record;
            }
            catch
            {
                if (movedNew && Directory.Exists(destination))
                {
                    var failedTarget = Path.Combine(parent, $".MR2-failed-{operationId}");
                    Directory.Move(destination, failedTarget);
                }
                if (parkedLegacy) File.Move(parked, legacy!);
                if (movedOld && Directory.Exists(oldTarget) && !Directory.Exists(destination)) Directory.Move(oldTarget, destination);
                throw;
            }
        }
        finally
        {
            if (Directory.Exists(stage)) TryDeleteDirectory(stage);
        }
    }

    public async Task<string> UninstallAsync(string packageId)
    {
        using var installLock = AcquireLock(packageId);
        EnsureAfterEffectsClosed();
        var records = (await LoadRecordsAsync()).ToList();
        var record = records.FirstOrDefault(p => p.Id == packageId)
            ?? throw new InvalidOperationException("MR2 Hub 설치 기록이 없습니다.");
        string destination;
        if (string.Equals(record.InstallTarget, "cep-extension", StringComparison.OrdinalIgnoreCase))
        {
            destination = GetTargetPath(new PluginPackage
            {
                Id = record.Id,
                Name = record.Id,
                Version = record.Version,
                HostRange = string.Empty,
                InstallTarget = record.InstallTarget,
                Status = "installed",
                ArchivePath = string.Empty
            });
            if (!PathEquals(destination, record.TargetPath))
                throw new InvalidOperationException("설치 기록의 대상 경로가 허용 경로와 달라 제거를 중단했습니다.");
        }
        else if (string.Equals(record.InstallTarget, "ae-native-effect", StringComparison.OrdinalIgnoreCase))
        {
            destination = Path.GetFullPath(record.TargetPath);
            if (!IsOwnedNativeTargetPath(record.Id, destination))
                throw new InvalidOperationException("네이티브 효과의 설치 경로를 AE Plug-ins 경로와 대조할 수 없어 제거를 중단했습니다.");
        }
        else
        {
            throw new NotSupportedException($"설치 기록의 제거 대상은 지원하지 않습니다: {record.InstallTarget}");
        }
        if (!Directory.Exists(destination))
            throw new DirectoryNotFoundException("설치 대상 폴더가 없습니다. 설치 기록은 유지했습니다.");

        var backup = Path.Combine(BackupRoot, SafeSegment(packageId), "uninstall-" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'"));
        CopyDirectoryWithoutReparsePoints(destination, backup);
        var moved = Path.Combine(Path.GetDirectoryName(destination)!, $".MR2-remove-{Guid.NewGuid():N}");
        EnsureAfterEffectsClosed();
        Directory.Move(destination, moved);
        try
        {
            await SaveRecordsAsync(records.Where(p => p.Id != packageId).ToList());
        }
        catch
        {
            if (Directory.Exists(moved) && !Directory.Exists(destination)) Directory.Move(moved, destination);
            throw;
        }
        TryDeleteDirectory(moved);
        return backup;
    }

    private bool IsOwnedNativeTargetPath(string packageId, string targetPath)
    {
        var normalized = Path.GetFullPath(targetPath);
        if (!string.Equals(Path.GetFileName(normalized), SafeSegment(packageId), StringComparison.OrdinalIgnoreCase))
            return false;

        var mr2Folder = Path.GetDirectoryName(normalized);
        if (mr2Folder is null || !string.Equals(Path.GetFileName(mr2Folder), "MR2", StringComparison.OrdinalIgnoreCase))
            return false;
        var pluginRoot = Path.GetDirectoryName(mr2Folder);
        if (pluginRoot is null) return false;

        return _aeDiscovery.FindInstallations().Any(installation =>
            !string.IsNullOrWhiteSpace(installation.PluginInstallPath) &&
            PathEquals(installation.PluginInstallPath!, pluginRoot));
    }

    private static List<InstalledFileRecord> ExtractPayload(PluginPackage package, string stage)
    {
        using var archive = ZipFile.OpenRead(package.ArchivePath);
        var manifestEntry = archive.GetEntry(PackageInspector.ManifestName)
            ?? throw new InvalidDataException("MR2 package manifest가 없습니다.");
        using var manifestStream = manifestEntry.Open();
        var manifest = System.Text.Json.JsonSerializer.Deserialize<PackageManifest>(manifestStream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("MR2 package manifest를 읽을 수 없습니다.");

        var byPath = archive.Entries.ToDictionary(e => e.FullName.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase);
        var result = new List<InstalledFileRecord>();
        foreach (var file in manifest.Files ?? [])
        {
            var source = file.Source!.Replace('\\', '/');
            var relative = file.Target!.Replace('\\', '/');
            if (!byPath.TryGetValue(source, out var entry)) throw new InvalidDataException($"패키지 파일이 사라졌습니다: {source}");
            var segments = relative.Split('/');
            if (relative.StartsWith('/') || relative.Contains(':') || segments.Any(p => p is "" or "." or ".."))
                throw new InvalidDataException($"허용되지 않은 설치 대상 경로입니다: {relative}");
            var target = Path.GetFullPath(Path.Combine(stage, relative.Replace('/', Path.DirectorySeparatorChar)));
            var prefix = Path.GetFullPath(stage) + Path.DirectorySeparatorChar;
            if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("stage 경로를 벗어나는 파일을 차단했습니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using (var input = entry.Open())
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(true);
            }
            using var verify = File.OpenRead(target);
            var hash = Convert.ToHexString(SHA256.HashData(verify)).ToLowerInvariant();
            if (!string.Equals(hash, file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"설치 직전 SHA-256 검증에 실패했습니다: {relative}");
            result.Add(new InstalledFileRecord { RelativePath = relative, Sha256 = hash });
        }
        return result;
    }

    private async Task SaveRecordsAsync(List<InstalledPackageRecord> records)
    {
        Directory.CreateDirectory(_dataRoot);
        var temp = RecordsPath + ".tmp-" + Guid.NewGuid().ToString("N");
        await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await JsonSerializer.SerializeAsync(stream, records, JsonOptions);
        File.Move(temp, RecordsPath, overwrite: true);
    }

    private static void EnsureAfterEffectsClosed()
    {
        var processes = Process.GetProcessesByName("AfterFX");
        try
        {
            if (processes.Length > 0) throw new InvalidOperationException("After Effects가 실행 중입니다. AE를 종료한 뒤 다시 시도하세요.");
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static SemaphoreLease AcquireLock(string id) => new("Local\\MR2Hub.Install." + SafeSegment(id));

    private static void CopyDirectoryWithoutReparsePoints(string source, string destination)
    {
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException($"대상 폴더가 재분석 지점이라 백업을 중단했습니다: {source}");
        Directory.CreateDirectory(destination);
        foreach (var item in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException($"재분석 지점이 포함되어 백업을 중단했습니다: {item.FullName}");
            var target = Path.Combine(destination, item.Name);
            if (item is DirectoryInfo directory) CopyDirectoryWithoutReparsePoints(directory.FullName, target);
            else if (item is FileInfo file) file.CopyTo(target, overwrite: false);
        }
    }

    private static bool PathEquals(string left, string right) => string.Equals(Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    private static string SafeSegment(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));

    private static void TryDeleteDirectory(string path)
    {
        try { Directory.Delete(path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed class SemaphoreLease : IDisposable
    {
        private readonly Semaphore _semaphore;
        public SemaphoreLease(string name)
        {
            _semaphore = new Semaphore(1, 1, name);
            if (!_semaphore.WaitOne(0))
            {
                _semaphore.Dispose();
                throw new InvalidOperationException("이 패키지 설치 작업이 이미 실행 중입니다.");
            }
        }
        public void Dispose()
        {
            _semaphore.Release();
            _semaphore.Dispose();
        }
    }
}
