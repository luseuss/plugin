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

Absolute paths, empty path segments, `.` or `..` path segments, symlinks, undeclared files or folders anywhere in the ZIP, duplicate paths and hash mismatches are rejected. The Hub also blocks installation unless every detected After Effects version can be parsed and falls within the package's declared host range. Because CEP uses a shared user folder, one unsupported detected AE version blocks installation. The installer does not change CEP trust/debug settings or Windows PowerShell policy.


## 네이티브 AE 효과

`ae-native-effect` 설치 대상은 MR2 전용 네이티브 After Effects 효과를 설치합니다. manifest의 `files`에는 루트 대상 이름을 가진 단일 `.aex` 파일만 선언할 수 있습니다. Hub가 AE 설치의 앱별 `PluginInstallPath`를 감지해 `<Plug-ins>\MR2\<package-id>` 전용 폴더에 설치합니다. manifest에서 절대 설치 경로를 지정할 수는 없습니다.

네이티브 효과는 manifest 호환 범위 안에 있고 앱별 플러그인 경로가 확인되는 AE 중 가장 최신 버전 하나에 설치됩니다. 설치·업데이트·제거 전에 AE 실행 여부를 확인하고, 기존 MR2 전용 폴더를 백업한 뒤 해당 폴더만 교체합니다. `Program Files` 경로에 쓰기 권한이 없으면 Hub를 관리자 권한으로 실행해야 합니다. 공용 MediaCore나 제3자 플러그인 폴더는 수정하지 않습니다.

