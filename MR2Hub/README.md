# MR2 Plugin Hub 0.2.3 preview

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

Select **Adobe 환경** to choose a native target for the current session. The Hub prefers AE 2026. **플러그인** shows the chosen version and package actions. CEP panels share the current user’s Adobe CEP extensions directory. Native effects use the selected installation’s Plug-ins/MR2/<package-id> directory. Close After Effects before installing or removing a package.

The inspector accepts "After Effects" and "Adobe After Effects". MR2 Shimmer Native 0.1.0 supports AE 26–27. If Plug-ins/MR2/MR2Shimmer.aex already exists, migration requires explicit confirmation, a known SHA-256 and identical payload bytes. The Hub stores a backup before moving the existing file. Unknown or conflicting files block migration.

## Build on Windows

Install the .NET 10 SDK and run:

```powershell
dotnet build .\MR2Hub.sln -c Release
dotnet run --project .\src\MR2Hub.App\MR2Hub.App.csproj
```

## Package format

See `docs/package-format-v1.md`. ZIP root requires `mr2-package.json` plus declared payload files. New package IDs use `mr2.*`.

## Regression checks

From the repository root on Windows, run `dotnet run --project MR2Hub/tests/NativeChecks.csproj -c Release` with After Effects closed. The test uses the published native package and temporary installation folders. It covers both host names, rejection of unsupported hosts, target selection, migration, rollback and uninstall.

## Verification status

- Implemented: refreshed WPF store UI, server catalog sync, version comparison, HTTPS package download, SHA-256 checks, local cache pruning, AE install detection, backup, install and removal, Hub preview update check and self-update.
- Windows CI build is the compile check. Real After Effects interaction remains **NOT TESTED** until the updated Hub and plug-ins are opened on a Windows AE installation.
