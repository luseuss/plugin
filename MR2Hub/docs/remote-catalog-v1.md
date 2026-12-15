# MR2 remote catalog v1

`MR2Hub/catalog.json` is the no-cost GitHub-hosted feed read by the Hub at startup and from **업데이트 확인**. Keep the catalog schema at version `1` unless the Hub parser is updated.

Each plug-in entry declares its stable package ID, current version, brief UI copy, After Effects compatibility, HTTPS ZIP URL, and expected SHA-256. The Hub downloads that ZIP, compares the full archive hash, and then runs the normal MR2 package manifest and payload checks before caching it.

## Publishing a plug-in update

1. Build and sign the CEP package through the package workflow.
2. Add the resulting ZIP to `MR2Hub/packages/`.
3. Update that plug-in's `version`, `packageUrl`, and `sha256` in `MR2Hub/catalog.json`; also update its changelog and compatibility fields when needed.
4. Push the package and catalog together to the feed branch `codex/mr2-hub-v0.1`.
5. Open the Hub and press **업데이트 확인**. An installed older version appears as an available update.

The `packageUrl` must identify the ZIP whose full-file SHA-256 is listed. The catalog is public and requires no paid server or API key.

## Hub preview self-update

The Windows build workflow publishes each build on `codex/mr2-hub-v0.1` as a GitHub pre-release with `MR2Hub.exe` and `latest.json`. `latest.json` contains the app version, release tag, HTTPS download URL, SHA-256, and brief change note. The app checks recent pre-releases with the `mr2hub-preview-` tag prefix. When an update is available, it verifies the executable hash and replaces the running executable after exit, preserving one previous executable beside it. Hub version changes must increment `<Version>` in `MR2Hub.App.csproj`.
