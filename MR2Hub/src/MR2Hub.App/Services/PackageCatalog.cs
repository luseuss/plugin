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
        await using var stream = File.OpenRead(CatalogPath);
        return await JsonSerializer.DeserializeAsync<List<PluginPackage>>(stream) ?? [];
    }

    public async Task<PluginPackage> ImportAsync(string sourcePath, PluginPackage inspected)
    {
        Directory.CreateDirectory(PackagesPath);
        var safeId = string.Concat(inspected.Id.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var safeVersion = string.Concat(inspected.Version.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var destination = Path.Combine(PackagesPath, $"{safeId}-{safeVersion}.zip");
        var temp = destination + ".tmp";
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
        var entries = (await LoadAsync()).Where(p => !(p.Id == package.Id && p.Version == package.Version)).Append(package).ToList();
        var catalogTemp = CatalogPath + ".tmp";
        await using (var stream = File.Create(catalogTemp))
            await JsonSerializer.SerializeAsync(stream, entries, JsonOptions);
        File.Move(catalogTemp, CatalogPath, overwrite: true);
        return package;
    }
}
