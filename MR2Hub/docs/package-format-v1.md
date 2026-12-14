# MR2 Package Format v1 (draft)

ZIP root:

```text
mr2-package.json
payload/<files>
```

Example manifest:

```json
{
  "schemaVersion": 1,
  "id": "mr2.example-plugin",
  "name": "Example Plugin",
  "version": "0.1.0",
  "host": {
    "application": "Adobe After Effects",
    "minimumVersion": "25.0",
    "maximumVersion": null
  },
  "installTarget": "cep-extension",
  "payloadRoot": "payload",
  "files": [
    {
      "source": "payload/CSXS/manifest.xml",
      "target": "CSXS/manifest.xml",
      "sha256": "<64 hexadecimal characters>"
    }
  ]
}
```

The v0.1 installer currently maps `cep-extension` to a dedicated per-user folder named from the package ID under `%APPDATA%\Adobe\CEP\extensions`. `scriptui-panel` and `ae-scripts` can be inspected and catalogued, but installation is rejected until those targets receive explicit path mappings.

Absolute paths, `..` path segments, symlinks, undeclared payload files, duplicate paths and hash mismatches are rejected. The installer does not change CEP trust/debug settings or Windows PowerShell policy.
