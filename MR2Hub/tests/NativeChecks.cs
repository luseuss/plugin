using MR2Hub.Services;
using System.IO.Compression;
using System.Security.Cryptography;

internal static class NativeChecks
{
    static void Require(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
    }

    static async Task Main()
    {
        var dataBytes = new byte[350000];
        foreach (long? length in new long?[] { dataBytes.Length, null })
        {
            using var output = new MemoryStream();
            var reports = new List<long>();
            await HubUpdateService.CopyWithProgressAsync(new MemoryStream(dataBytes), output, length,
                (received, expected) => { Require(expected == length, "Size changed"); reports.Add(received); }, CancellationToken.None);
            Require(reports.First() == 0 && reports.Last() == dataBytes.Length && output.Length == dataBytes.Length, "Progress");
        }
        foreach (long invalid in new long[] { 1, dataBytes.Length + 1, 250_000_001 })
        {
            try
            {
                await HubUpdateService.CopyWithProgressAsync(new MemoryStream(dataBytes), Stream.Null, invalid, (_, _) => {}, CancellationToken.None);
                throw new Exception("Invalid size accepted");
            }
            catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException) { }
        }
        Console.WriteLine("PASS download progress, missing content length, truncated and oversized downloads");
        var zip = Path.GetFullPath("MR2Hub/packages/native/MR2-Shimmer-Native-0.1.0.mr2");
        Require(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip))) ==
            "0AE1A7AF7F64A2FD9D3B5150BFF2C38A85FF6B557B47F419AF5FAE24FA649EB6", "Unexpected fixture");
        var inspector = new PackageInspector();
        var package = inspector.Inspect(zip);
        var root = Directory.CreateTempSubdirectory("MR2-test-");
        try
        {
            foreach (var host in new[] { "Adobe After Effects", "Premiere Pro" })
            {
                var copy = Path.Combine(root.FullName, "variant.zip");
                File.Copy(zip, copy, true);
                using (var archive = ZipFile.Open(copy, ZipArchiveMode.Update))
                {
                    var entry = archive.GetEntry(PackageInspector.ManifestName)!;
                    string manifest;
                    using (var reader = new StreamReader(entry.Open())) manifest = reader.ReadToEnd();
                    entry.Delete();
                    using var writer = new StreamWriter(archive.CreateEntry(PackageInspector.ManifestName).Open());
                    writer.Write(manifest.Replace("After Effects", host));
                }
                try { inspector.Inspect(copy); Require(host == "Adobe After Effects", "Wrong host accepted"); }
                catch (InvalidDataException) when (host == "Premiere Pro") { }
            }
            var targets = new[] {27, 26, 25}.Select(v => new AeInstallation
            {
                HostVersion = new Version(v, 0), VersionLabel = $"AE {v}",
                ExecutablePath = Path.Combine(root.FullName, v.ToString(), "AfterFX.exe"),
                PluginInstallPath = root.CreateSubdirectory($"{v}/Plug-ins").FullName
            }).ToList();
            var ae = new AeDiscoveryService(targets);
            var data = root.CreateSubdirectory("data").FullName;
            var manager = new InstallationManager(data, ae);
            Require(ae.FindCompatibleNativeEffectInstallations(package).Count == 2, "AE range");
            var exe = targets[1].ExecutablePath;
            var dest = manager.GetTargetPath(package, exe);
            Require(dest.StartsWith(targets[1].PluginInstallPath!), "AE 26 target");
            var legacy = Path.Combine(Directory.CreateDirectory(Path.GetDirectoryName(dest)!).FullName, "MR2Shimmer.aex");
            File.WriteAllText(legacy, "unrelated");
            try { InstallationManager.CheckNativeTarget(package, dest, null); throw new Exception("Unknown file accepted"); }
            catch (InvalidOperationException) { }
            using (var z = ZipFile.OpenRead(zip)) z.GetEntry("payload/MR2Shimmer.aex")!.ExtractToFile(legacy, true);
            try { await manager.InstallAsync(package, exe); throw new Exception("Confirmation missing"); }
            catch (InvalidOperationException) { }
            var records = Directory.CreateDirectory(Path.Combine(data, "installed.json"));
            try { await manager.InstallAsync(package, exe, legacy); throw new Exception("Expected record failure"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            Require(File.Exists(legacy) && !Directory.Exists(dest), "Rollback");
            records.Delete();
            var record = await manager.InstallAsync(package, exe, legacy);
            Require(!File.Exists(legacy) && File.Exists(Path.Combine(dest, "MR2Shimmer.aex")), "Migration");
            Require(File.Exists(Path.Combine(record.BackupPath, "MR2Shimmer.aex")), "Backup");
            await manager.UninstallAsync(package.Id);
            Require(!Directory.Exists(dest) && !Directory.EnumerateFileSystemEntries(targets[0].PluginInstallPath!).Any(), "Isolation");
            var effects = new List<MR2Hub.Models.PluginPackage>();
            foreach (var effect in new[] { "Pulse", "Duotone", "Atmosphere", "ImpactShake", "Chromatic", "Vignette", "Bokeh" })
            {
                var fx = inspector.Inspect(Path.GetFullPath($"MR2Hub/packages/native/MR2-{effect}-0.1.0.mr2"));
                Require(fx.Id == $"mr2.{effect.ToLowerInvariant()}.native", "Unexpected package ID");
                Require(ae.FindCompatibleNativeEffectInstallations(fx).Single().ExecutablePath == exe, "AE 26 only");
                var installed = await manager.InstallAsync(fx, exe);
                Require(File.Exists(Path.Combine(installed.TargetPath, $"MR2{effect}.aex")), "Missing installed effect");
                effects.Add(fx);
            }
            Require((await manager.LoadRecordsAsync()).Count == effects.Count, "Independent installation records");
            foreach (var fx in effects)
            {
                Require(Directory.Exists(manager.GetTargetPath(fx, exe)), "Sibling package removed");
                await manager.UninstallAsync(fx.Id);
                Require(!Directory.Exists(manager.GetTargetPath(fx, exe)), "Uninstall failed");
            }
            Console.WriteLine($"PASS {effects.Count} effects: manifest, SHA-256, AE 26 only, independent install and removal");
            Console.WriteLine("PASS host aliases, AE range, confirmation, rollback, migration, backup, uninstall");
        }
        finally { root.Delete(true); }
    }
}
