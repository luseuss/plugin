# MR2 Plugin Hub 0.2 preview

Windows WPF application for discovering, downloading, installing, updating, and removing MR2 After Effects plug-ins.

## Store and update flow

- The Hub checks its own preview releases at startup and checks `catalog.json` when it starts or **업데이트 확인** is pressed.
- When a newer Hub build is available, its banner downloads the executable, verifies SHA-256, keeps the prior EXE as `MR2Hub.exe.previous.exe`, and applies the update after the Hub exits.
- Each server entry includes the current version, host range, package URL, change note, and SHA-256.
- The Hub downloads the package over HTTPS, checks its SHA-256, then validates the MR2 package manifest and every declared payload hash before adding it to the local library.
- When a newer package is downloaded, the catalog and package cache keep only the latest version of that plug-in. Installation backups are kept separately.
- If the server is unavailable, cached packages remain visible and can still be installed or removed.

See `docs/remote-catalog-v1.md` for the feed format and publishing steps.

The current feeds use GitHub as a no-cost host. Plug-in updates use the public repository branch. Hub previews are published as GitHub pre-releases by the Windows build workflow; the Hub reads their `latest.json` and executable assets through the GitHub Releases API. The self-updater only replaces the running MR2 Hub executable in its current folder and does not require administrator access. Keep the Hub in a writable folder such as Downloads or a user-owned applications folder. Update paths are passed through Unicode-aware process environment values so Korean Windows account and folder names remain supported.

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

- Implemented: refreshed WPF store UI, server catalog sync, version comparison, HTTPS package download, SHA-256 checks, local cache pruning, AE install detection, backup, install and removal, Hub preview update check and self-update.
- Windows CI build is the compile check. Real After Effects interaction remains **NOT TESTED** until the updated Hub and plug-ins are opened on a Windows AE installation.
