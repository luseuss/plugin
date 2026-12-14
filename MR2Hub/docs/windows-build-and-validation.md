# Windows build and v0.1 validation

## Build

Requirements: Windows 10/11 x64 and the .NET 10 SDK. No paid service or administrator access is needed to build the app.

From PowerShell, in the repository checkout:

```powershell
cd .\MR2Hub
dotnet restore .\MR2Hub.sln
dotnet build .\MR2Hub.sln -c Release
dotnet run --project .\src\MR2Hub.App\MR2Hub.App.csproj
```

Expected executable:

```text
MR2Hub\src\MR2Hub.App\bin\Release\net10.0-windows\MR2Hub.exe
```

The Hub stores its package catalog, installation records, and backups under `%LOCALAPPDATA%\MR2Hub`. CEP plugin files go only under `%APPDATA%\Adobe\CEP\extensions\<MR2 package ID>`.

## Validation checklist

- Build the solution on Windows with the .NET 10 SDK.
- Open the app without elevating privileges; check detected AE paths against installed `AfterFX.exe` locations.
- Import a valid MR2 package and confirm catalog metadata and file hashes.
- Confirm malformed JSON, missing files, hash mismatch, duplicate ZIP paths, unlisted files/folders anywhere in the ZIP, symlinks, empty/traversal paths, and oversized archives are rejected before any destination folder changes.
- Confirm installation is blocked when no AE is detected, an AE version cannot be parsed, or any detected AE version falls outside the package's declared host range.
- With AE open, attempt install and removal; both must stop without changing the target.
- Install into an empty MR2 package directory; compare copied file hashes to the manifest.
- Install an update over an existing MR2-owned directory; verify a complete backup is created first.
- Force a file or record write failure and confirm the previous directory is restored.
- Remove a Hub-managed package; verify the removed files remain in the backup folder and sibling CEP extensions remain untouched.
- Confirm import/install/remove outcomes are appended to `%LOCALAPPDATA%\MR2Hub\logs\operations.jsonl`; a log write error must not misreport a completed install as failed.
- Confirm the Hub does not change CEP debug/trust registry settings or Windows PowerShell execution policy.
- For Hub v0.1, use a fixture CEP package to confirm the Hub copies, backs up, restores, and removes only its package-owned directory; plugin panel loading and effect behavior are checked in the individual plugin's AE compatibility plan when that plugin is developed.

The Windows GitHub Actions workflow has successfully built and published a single-file, self-contained x64 preview executable. The workflow does not launch the WPF app interactively or test plugin behavior inside After Effects. Hub install/backup/rollback checks and plugin-specific AE integration checks are tracked separately.

The workflow does not run automated tests or create a formal release or installer.
