# MR2 Native Effects 0.1.0

Windows x64용 After Effects 2026 네이티브 효과입니다. AE 26.5 SDK로 빌드했습니다. 일곱 효과 모두 8/16 bpc용이며 32 bpc 부동소수점 처리는 지원하지 않습니다. 실제 AE에서의 로딩과 렌더링은 아직 확인하지 않았습니다.

## MR2 Bokeh

야경이나 나뭇잎 사이의 빛처럼 작은 광원이 있는 영상에 적용하세요. 레이어 전체를 흐리고 밝은 픽셀의 비중을 높여 빛망울을 만듭니다. 원본 알파를 유지하므로 투명한 영역으로 빛을 퍼뜨리려면 배경과 광원을 먼저 프리컴포즈하세요.

- **Radius**는 빛망울의 세로 반경(px)입니다. **Width**는 가로 반경을 조절합니다. **Hexagon**은 0에서 원형, 100에서 육각형입니다.
- **Threshold**는 가장 밝은 RGB 채널을 기준으로 강조할 광원을 고릅니다. **Highlight Boost**를 높이면 작은 빛이 더 잘 보입니다. 0이면 강조 없이 흐려집니다.
- **Mix**로 원본과 혼합합니다. Mix 또는 Radius가 0이면 원본입니다.
- 야경은 Radius 18, Width 80, Threshold 80, Highlight Boost 8, Hexagon 25로 시작하세요. 인물이 선명해야 한다면 배경 레이어에만 적용하세요.

## MR2 Vignette

레이어 중심부를 유지하면서 가장자리를 어둡게 하거나 원하는 색으로 물들입니다. 원본 알파를 유지합니다.

- **Strength**는 색 혼합 강도입니다. 0이면 원본이 유지됩니다.
- **Radius**는 원본이 유지되는 타원의 반경입니다. **Feather**가 클수록 색이 천천히 섞이며 0이면 경계가 선명합니다.
- **Width / Height**는 레이어 비율을 기준으로 타원을 가로로 늘리거나 줄입니다. **Center X/Y**로 타원의 위치를 정하고 **Edge Color**로 가장자리 색을 지정합니다.
- 인물 사진에서 피사체가 화면 오른쪽에 있으면 Center X 65, Radius 55, Feather 65, Strength 50으로 시작하세요.

## MR2 Atmosphere

빛 안개와 깊이가 다른 두 겹의 먼지를 합성합니다. **Mix**는 전체 강도, **Haze**와 **Dust**는 각 요소의 양입니다. **Drift**는 픽셀/초 단위 속도이며 0은 정지, 음수는 역방향입니다. **Scale**은 무늬와 입자를 함께 확대합니다. **Light Color**는 빛 색상입니다.

- 실내 빛 연출은 Mix 55, Haze 24, Dust 50, Drift 18로 시작하세요.
- 원본 알파를 유지합니다. 투명한 부분까지 화면 전체를 덮으려면 검은색 솔리드에 적용하고 레이어 혼합 모드를 스크린으로 설정하세요.

## MR2 Impact Shake

레이어 시간 **Hit Time**에 한 번 충격을 주고 **Duration** 동안 흔들림이 줄어듭니다. 두 값의 단위는 초입니다. **Strength**는 이동 거리(px), **Frequency**는 진동수(Hz), **Direction**은 충격 방향, **Rotation**은 회전 각도입니다. 회전을 포함해 전체 효과를 끄려면 Strength를 0으로 설정하세요.

- 1초 지점에 짧은 타격을 주려면 Hit Time 1, Duration 0.35, Strength 24, Frequency 8, Rotation 1을 사용하세요.
- 화면 밖은 가장자리를 거울처럼 반사합니다. 인물이나 텍스트가 가장자리에서 반복되면 강도를 줄이세요. 여러 번 타격하려면 효과를 복제해 Hit Time을 다르게 지정하세요.

## MR2 Chromatic

초록과 원래 투명도를 유지하고 빨강과 파랑을 반대 방향으로 이동합니다. **Separation**은 채널별 이동 거리(px)이며 음수는 이동 방향을 뒤집습니다. **Radial**이 0이면 **Angle** 방향의 평행 이동, 100이면 **Center X/Y**를 중심으로 한 방사형입니다. **Mix**로 원본과 혼합합니다.

- 렌즈 가장자리를 강조하려면 Separation 4, Radial 100, Mix 65로 시작하세요.
- 타격 순간에 Impact Shake와 함께 쓰려면 Separation에 충격 직전 0, 충격 프레임 12, 4프레임 후 0으로 키프레임을 설정하세요.

## MR2 Pulse

레이어의 RGB를 지정한 색의 빛으로 밝힙니다. 투명도와 완전한 흰색은 유지됩니다. 중간 밝기의 영상이나 색이 있는 로고로 확인하기 좋습니다.

- **Strength**로 최대 광량을 조절합니다. 0이면 원본입니다.
- **Tempo (BPM)**는 분당 박자 수입니다. 기본 60에서는 레이어 시간 0초, 1초, 2초에 가장 밝습니다. 음악의 각 박자에 맞추려면 음악의 BPM을 입력합니다.
- **Pulse Width**는 한 박자 중 빛이 들어오는 구간의 비율입니다. 100에 가까울수록 천천히 변합니다.
- **Phase**는 한 주기를 100으로 본 시간 이동량입니다. 50은 반 박자 차이입니다. Tempo를 0으로 놓고 Phase를 0에서 100으로 애니메이션하면 반복 속도를 직접 정할 수 있습니다.
- **Light Color**로 빛의 RGB 비율을 바꿉니다.

부드러운 강조에는 Strength 25, Tempo 60, Pulse Width 100으로 시작하세요. 강한 밝기 변화가 반복되는 장면은 재생 전에 강도를 낮춰 확인하세요.

## MR2 Duotone

픽셀 밝기에 따라 어두운 부분은 **Shadows**, 밝은 부분은 **Highlights** 색으로 바꾸고 중간값을 보간합니다. 알파는 유지합니다.

- **Mix**가 0이면 원본, 100이면 두 색으로만 표현됩니다.
- **Balance**를 높이면 밝은 쪽 색이 넓어집니다.
- **Contrast**를 높이면 색 경계가 선명해집니다.

기본값은 짙은 남색과 살구색입니다. 원래 영상의 색을 남기려면 Mix 60, Balance -10, Contrast 20으로 시작하세요.

## AE 확인 순서

1. 같은 효과를 허브와 수동으로 중복 설치하지 마세요. 허브에서 대상 버전을 AE 2026으로 선택하고 AE를 종료한 뒤 설치하세요.
2. 설치된 효과는 AE의 **효과 및 사전 설정 → MR2 Effects**에서 이름으로 검색합니다.
3. 색상 그라디언트와 반투명 텍스트에 각각 적용합니다. Pulse는 시간에 따른 밝기 변화를, Duotone은 명암별 색 변화를 확인합니다.
4. 8 bpc와 16 bpc에서 각각 미리보기와 출력 결과를 비교합니다. 프로젝트를 다시 열고 조절값과 키프레임이 유지되는지 확인합니다.

## 개발 및 배포

Windows x64용 Visual Studio 개발자 명령 프롬프트에서 AE_SDK_ROOT를 Examples 폴더의 상위 경로로 지정하고 build.cmd를 실행합니다. bin에 .aex 일곱 개가 생기고 Checks.exe가 각 바이너리의 진입점과 PiPL 리소스, 매개변수 등록, 픽셀 결과를 검사합니다.

x64 개발자 PowerShell에서 `.\package.ps1 -SdkRoot <SDK 경로> -Effects Bokeh`를 실행하면 빌드와 검사를 거친 뒤 `MR2Hub/packages/native/MR2-Bokeh-0.1.0.mr2`를 생성합니다. `bin/catalog.preview.json`은 공개 카탈로그에 반영하기 전 검토용입니다.

저장소 루트에서 dotnet run --project MR2Hub/tests/NativeChecks.csproj -c Release로 임시 폴더 설치와 제거를 검사합니다. 실행 전 AE를 종료하세요. 배포 시 실제 빌드의 SHA-256과 패키지 URL을 확인하고 검토한 항목만 최신 공개 카탈로그에 병합하세요.

## MR2 Bokeh Overlay

### 0.3.1 Look 미리보기 및 썸네일

중앙 미리보기는 배경까지 완성한 프레임을 한 번에 표시한다. Current와 기본 5종 및 My Presets에 표시되는 정지 썸네일은 1920×1080 기준 1.25초의 빛망울을 검정 배경에 축소한 예시다. 썸네일은 창이 열려 있는 동안 재사용한다.

### 0.3.0 내장 Look 창

MR2 Bokeh Overlay 효과 컨트롤에서 Load Preset 아래 Look... 버튼을 누른다. 별도 CEP 패널이나 JSX가 필요 없다.

- 왼쪽에서 Current settings로 열 때의 값으로 복원하거나 기본 5종과 My Presets를 선택한다. 이름 입력 후 Save preset을 누르면 Windows 현재 사용자 계정(HKCU\Software\MR2\BokehOverlay\LooksV1)에 저장한다. 저장은 Apply와 별개다.
- 가운데는 레이어 크기와 현재 시간을 기준으로 기존 CPU 렌더러를 사용한 축소 미리보기다. 원본 영상은 표시하지 않는다. Lights Only를 켜면 체크무늬를 표시한다.
- 오른쪽에서 슬라이더 드래그, 숫자 입력, 색상 변경, 출력 모드 전환이 가능하다. Apply는 이 창을 연 효과의 바뀐 값만 반영한다. Cancel은 레이어 변경 없이 닫는다.
- MR2_TEST_LOOK=1로 빌드하면 테스트 호스트에서 창을 열어 적용과 취소를 검사한다. MR2_REQUIRE_CUDA=1은 기존 CUDA 전용 검사를 활성화한다.

### 0.2.0 프리셋과 움직임

Load Preset에서 선택하면 수치가 적용되고 메뉴는 Custom으로 돌아간다. Seed, Lights Only, Renderer는 유지한다. 키프레임 작업 전 프리셋을 먼저 고르는 것을 권장한다.

| 프리셋 | 연출 | 가로 / 세로(px) | 궤도(Hz) |
|---|---|---|---|
| Golden Dust | 작은 금빛 입자 | 65 / 100 | 0.06 |
| Ocean Drift | 푸른 빛의 가로 흐름 | 220 / 45 | 0.045 |
| Rose Glow | 부드러운 분홍빛 | 45 / 62 | 0.035 |
| Fireflies | 작고 빠르게 반짝이는 연둣빛 | 90 / 145 | 0.16 |
| City Lights | 윤곽이 뚜렷한 주황빛 | 160 / 12 | -0.08 |

- Light & Shape에서 불투명도, 반경, 개수, 부드러움, 배치 시드와 색을 바꾼다.
- Motion의 Horizontal, Vertical은 각 축의 최대 이동 폭이다. 둘 다 0이면 기존 위치를 유지한다. Orbit Speed는 초당 회전 수로 음수는 역방향이다. 0이면 현재 시간과 관계없이 초기 위상에서 정지한다. 속도를 키프레임으로 바꾸면 시간에 곱해진 위상이 변한다.
- Breathing에서 강도와 속도를 조절한다. 이동과 별도로 작동한다.
- Output에서 Lights Only와 Renderer를 선택한다. Auto는 CUDA 드라이버의 첫 장치에서 빛망울을 합성하고 실패 시 CPU로 처리한다. CUDA only는 실패 시 오류를 표시한다. CPU는 CUDA를 사용하지 않는다. 8/16 bpc Windows x64 전용이다.
- AE의 일반 렌더 콜백에서 CPU로 좌표를 계산한 뒤 NVIDIA 드라이버로 프레임을 전송한다. 전송 비용 때문에 항상 더 빠르지는 않다. 빌드 테스트 시 MR2_REQUIRE_CUDA=1을 지정하면 CUDA 실패를 허용하지 않고 1080p 비교도 수행한다.


AE 26.x Windows x64, 8/16 bpc. 일러스트에 직접 적용하면 원본 위에 Screen 방식으로 빛망울을 합성한다. 별도 전경으로 쓰려면 컴포지션 크기의 솔리드를 맨 위에 놓고 효과 적용 후 Lights Only를 켠 뒤 레이어 모드를 Screen으로 지정한다. AE 셰이프 레이어를 생성하지 않는다.

Lights는 개수, Radius는 기준 반경, Softness는 가장자리 흐림, Seed는 고정 배치, Light Color와 Opacity는 색과 불투명도다. 빛망울 전체의 이동은 전경 레이어의 위치로 조절한다.

0.1.1부터 Breathing (%)을 0보다 높이면 빛망울마다 다른 타이밍으로 커지면서 밝아지고 작아지면서 어두워진다. 기본 0%는 정지 상태다. 100%에서 반경은 ±25%, 합성 강도는 ±50%까지 변하며 불투명도는 100%로 제한된다. Breath Speed (Hz)는 초당 반복 횟수다. 0.25는 4초, 0.5는 2초에 한 번 반복한다. 빌드 시 package.ps1의 -Effects BokehOverlay를 사용한다.
