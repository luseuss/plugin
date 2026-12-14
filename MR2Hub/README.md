# MR2 Plugin Hub v0.1

Windows WPF app for managing official MR2 After Effects plugin packs. Official MR2 packs will be discovered, downloaded, installed, updated, rolled back, and removed through the Hub.

## Safety scope

The Hub detects After Effects installations, validates MR2 package manifests and file hashes, and manages only package-owned CEP directories. It checks that After Effects is closed before changing files, creates backups, and attempts rollback if a replacement or record write fails. It does not change CEP PlayerDebugMode, PowerShell execution policy, or files outside the MR2 package directory.

Hub verification covers package discovery, validation, installation, backup, rollback, removal, and compatibility metadata. Panel loading and effect behavior inside After Effects are checked separately when each MR2 plugin is developed, against that plugin's declared AE versions.

## Build and publish on Windows

Requires the .NET 10 SDK. From this directory:

```powershell
dotnet build .\MR2Hub.sln -c Release
dotnet publish .\src\MR2Hub.App\MR2Hub.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The publish command produces a self-contained `MR2Hub.exe` for Windows x64. A Windows CI preview build is available from GitHub Actions; it is not a formal release or installer.

## Package format

See [package-format-v1.md](docs/package-format-v1.md). ZIP root requires `mr2-package.json` plus only the declared payload files. Package IDs use `mr2.*`.

## Current status

- Implemented: WPF shell, AE installation candidate detection, MR2 manifest and payload hash inspection, local package catalog, CEP install/remove with backup and rollback, strict ZIP file listing, AE compatibility metadata checks.
- Windows CI: single-file self-contained x64 preview EXE builds successfully.
- Pending: manual Windows install/rollback verification, operation log UI, update/rollback controls, private package feed, and non-CEP install targets.
- Plugin runtime integration remains unverified until each MR2 pack is developed and tested in its supported AE versions.
