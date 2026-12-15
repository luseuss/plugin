# MR2 Plugin Hub 0.2 preview

Windows WPF application for discovering, downloading, installing, updating, and removing MR2 After Effects plug-ins.

## Store and update flow

- The Hub checks `catalog.json` from the GitHub repository when it starts and when **업데이트 확인** is pressed.
- Each server entry includes the current version, host range, package URL, change note, and SHA-256.
- The Hub downloads the package over HTTPS, checks its SHA-256, then validates the MR2 package manifest and every declared payload hash before adding it to the local library.
- When a newer package is downloaded, the catalog and package cache keep only the latest version of that plug-in. Installation backups are kept separately.
- If the server is unavailable, cached packages remain visible and can still be installed or removed.

See `docs/remote-catalog-v1.md` for the feed format and publishing steps.

The current feed uses a public GitHub repository branch as a no-cost static host. Publishing a plug-in update means adding the signed ZIP package and updating `MR2Hub/catalog.json` on the feed branch. This is a plug-in catalog updater; automatic replacement of the Hub executable is not included in this preview.

## Safety and installation

Installation is limited to a dedicated per-user CEP folder under `%APPDATA%\Adobe\CEP\extensions`. The Hub checks that After Effects is closed, stages the package on the same volume, backs up the previous MR2-owned folder, then replaces only that folder. It does not edit CEP PlayerDebugMode, PowerShell execution policy, Adobe files outside the MR2-owned folder, or third-party extensions.

## Build on Windows

Install the .NET 10 SDK and run:

```powershell
dotnet build .\MR2Hub.sln -c Release
dotnet run --project .\src\MR2Hub.App\MR2Hub.App.csproj
```

## Package format

See `docs/package-format-v1.md`. ZIP root requires `mr2-package.json` plus declared payload files. New package IDs use `mr2.*`.

## Verification status

- Implemented: refreshed WPF store UI, server catalog sync, version comparison, HTTPS package download, SHA-256 checks, local cache pruning, AE install detection, backup, install and removal.
- Windows CI build is the compile check. Real After Effects interaction remains **NOT TESTED** until the updated Hub and plug-ins are opened on a Windows AE installation.
