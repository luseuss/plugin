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
            Console.WriteLine("PASS host aliases, AE range, confirmation, rollback, migration, backup, uninstall");
        }
        finally { root.Delete(true); }
    }
}