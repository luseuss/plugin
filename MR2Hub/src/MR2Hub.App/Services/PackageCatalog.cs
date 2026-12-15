using System.Text.Json;
using MR2Hub.Models;

namespace MR2Hub.Services;

public sealed class PackageCatalog
{
    private readonly string _root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MR2Hub");
    private string PackagesPath => Path.Combine(_root, "Packages");
    private string CatalogPath => Path.Combine(_root, "catalog.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task<IReadOnlyList<PluginPackage>> LoadAsync()
    {
        Directory.CreateDirectory(PackagesPath);
        if (!File.Exists(CatalogPath)) return [];
        List<PluginPackage> entries;
        await using (var stream = File.OpenRead(CatalogPath))
            entries = await JsonSerializer.DeserializeAsync<List<PluginPackage>>(stream) ?? [];
        var latest = entries
            .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(p => p, PackageVersionComparer.Instance).First())
            .ToList();

        if (latest.Count == entries.Count) return entries;

        await SaveCatalogAsync(latest);
        var retainedPaths = latest.Select(p => GetFullArchivePath(p.ArchivePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in entries.Where(p => !latest.Contains(p)))
        {
            var oldPath = GetFullArchivePath(old.ArchivePath);
            if (!retainedPaths.Contains(oldPath)) DeleteManagedArchive(oldPath);
        }
        return latest;
    }

    public async Task<PluginPackage> ImportAsync(string sourcePath, PluginPackage inspected)
    {
        Directory.CreateDirectory(PackagesPath);
        var safeId = string.Concat(inspected.Id.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var safeVersion = string.Concat(inspected.Version.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var destination = Path.Combine(PackagesPath, $"{safeId}-{safeVersion}.zip");
        var temp = destination + ".tmp";
        var previous = (await LoadAsync()).Where(p => p.Id.Equals(inspected.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        await using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        await using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await input.CopyToAsync(output);
        File.Move(temp, destination, overwrite: true);

        var package = new PluginPackage
        {
            Id = inspected.Id,
            Name = inspected.Name,
            Version = inspected.Version,
            HostRange = inspected.HostRange,
            HostMinimumVersion = inspected.HostMinimumVersion,
            HostMaximumVersion = inspected.HostMaximumVersion,
            InstallTarget = inspected.InstallTarget,
            Status = inspected.Status,
            ArchivePath = destination,
            ImportedAtUtc = DateTime.UtcNow
        };
        var entries = (await LoadAsync())
            .Where(p => !p.Id.Equals(package.Id, StringComparison.OrdinalIgnoreCase))
            .Append(package)
            .ToList();
        await SaveCatalogAsync(entries);
        foreach (var old in previous)
        {
            var oldPath = GetFullArchivePath(old.ArchivePath);
            if (!oldPath.Equals(destination, StringComparison.OrdinalIgnoreCase)) DeleteManagedArchive(oldPath);
        }
        return package;
    }

    private async Task SaveCatalogAsync(List<PluginPackage> entries)
    {
        var catalogTemp = CatalogPath + ".tmp";
        await using (var stream = File.Create(catalogTemp))
            await JsonSerializer.SerializeAsync(stream, entries, JsonOptions);
        File.Move(catalogTemp, CatalogPath, overwrite: true);
    }

    private string GetFullArchivePath(string path) => Path.GetFullPath(path);

    private void DeleteManagedArchive(string fullPath)
    {
        var packagesRoot = Path.GetFullPath(PackagesPath) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(packagesRoot, StringComparison.OrdinalIgnoreCase)) return;
        try { if (File.Exists(fullPath)) File.Delete(fullPath); } catch { }
    }

    private sealed class PackageVersionComparer : IComparer<PluginPackage>
    {
        public static PackageVersionComparer Instance { get; } = new();

        public int Compare(PluginPackage? x, PluginPackage? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            var xValid = Version.TryParse(x.Version, out var xVersion);
            var yValid = Version.TryParse(y.Version, out var yVersion);
            if (xValid && yValid)
            {
                var versionComparison = xVersion!.CompareTo(yVersion);
                if (versionComparison != 0) return versionComparison;
            }
            else if (xValid != yValid)
            {
                return xValid ? 1 : -1;
            }
            return x.ImportedAtUtc.CompareTo(y.ImportedAtUtc);
        }
    }
}

