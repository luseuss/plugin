# MR2 Plugin Hub v0.1 foundation

Windows WPF app for managing MR2 After Effects plugin packs. The v0.1 increment detects After Effects installation candidates, validates MR2 ZIP packages, keeps a local package catalog, and installs/removes CEP packages with a backup and rollback path.

Installation is limited to the user's CEP extensions directory and a package-owned folder named from its MR2 package ID. The Hub checks that After Effects is closed, stages the package on the same volume, copies the previous target to a dated backup, then swaps the dedicated directory. If the swap or record write fails, it attempts to restore the prior directory. It does not edit CEP PlayerDebugMode, PowerShell execution policy, Adobe files outside the package-owned folder, or third-party extensions. Other install targets are rejected until their mappings are implemented.

The current execution environment is Linux and has no .NET SDK, so the WPF project has not been built or run here. After Effects behavior remains **NOT TESTED** until a Windows machine runs the Hub and a real MR2 package.

## Build on Windows

Install the .NET 10 SDK and run:

```powershell
dotnet build .\MR2Hub.sln -c Release
dotnet run --project .\src\MR2Hub.App\MR2Hub.App.csproj
```

## Package format

See `docs/package-format-v1.md`. ZIP root requires `mr2-package.json` plus the declared payload files. Package IDs use `mr2.*` for new package identities; legacy plugin IDs must be mapped only after source review.

## Status

- Implemented: WPF shell, AE install candidate scan, MR2 manifest and payload hash inspection, local package shelf/catalog, CEP install/remove with backup and rollback.
- Pending: operation log UI, update/rollback controls, GitHub Releases, Windows build, real AE smoke checks, support for non-CEP targets.
