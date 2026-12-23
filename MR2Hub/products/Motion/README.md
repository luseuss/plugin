# MR2 Motion 0.1.0 프리뷰

AE의 **창 → 확장 기능 → MR2 Motion**에서 사용합니다. 갤러리에서 적용 예시를 보고 검색이나 카테고리로 도구를 찾습니다. Motion은 카드에서 적용하고, Typography, Transition, AutoLayout은 별도 CEP 팝업에서 적용합니다.

- **키프레임 이징**은 선택된 위치, 스케일, 회전 키의 들어오기·나가기 이징을 조절합니다. 키의 값과 시간은 유지됩니다. 잠긴 레이어, 홀드 키, 로빙 키는 건너뜁니다.
- **레이어 시간차**는 위 또는 아래 레이어부터 현재 타이밍에 누적 지연을 더합니다. 선택한 순서의 첫 레이어가 기준입니다. 여러 레이어의 시작 시간을 같은 지점에 맞추려면 먼저 AE에서 정렬하세요.
- **통합 도구**의 Typography, Transition, AutoLayout 버튼을 누르면 해당 도구가 별도 팝업 창으로 열립니다. 이미 열린 도구의 버튼을 다시 누르면 해당 창으로 이동합니다. 창을 닫으려면 팝업 제목 표시줄의 닫기 버튼을 사용하세요.

## 빌드

Windows PowerShell에서 다음 명령을 실행하면 출시된 0.1.0 패키지 3종의 해시를 확인한 뒤 서명 전 CEP 폴더를 만듭니다. 기존 패키지의 화면과 적용 스크립트를 포함하므로 Motion 확장 설치 시 해당 확장 3종을 따로 설치할 필요가 없습니다. 기본 입력은 `MR2Hub/packages/dev`의 패키지이며 `-InputDirectory`로 바꿀 수 있습니다.

```powershell
.\MR2Hub\products\Motion\package.ps1 -StageDirectory .\dist\MR2-Motion-preview
```

허브용 ZIP을 만들려면 현재 PowerShell 세션에 `MR2_ZXP_PASSWORD`를 설정하고 서명 도구와 기존 서명 인증서를 지정합니다.

```powershell
.\MR2Hub\products\Motion\package.ps1 -ZxpSignCmd <ZXPSignCmd.exe 경로> -CertificatePath <인증서 경로>
```

성공하면 `MR2Hub/packages/dev/MR2-Motion-0.1.0.zip`과 SHA-256을 출력합니다. 공개 전에 서명 ZIP을 허브에 가져와 설치하고, AE 2026에서 패널 재실행, 각 버튼으로 팝업 열기·다시 선택·닫기 및 타임라인 동시 사용, 네 도구의 적용 및 실행 취소, 저장 후 재실행과 렌더링을 확인합니다.
