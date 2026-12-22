param([string]$SdkRoot = $env:AE_SDK_ROOT,
      [ValidateSet('Pulse','Duotone','Atmosphere','ImpactShake','Chromatic','Vignette','Bokeh','BokehOverlay')]
      [string[]]$Effects = @('Atmosphere','ImpactShake','Chromatic'))
$ErrorActionPreference = 'Stop'
$env:AE_SDK_ROOT = (Resolve-Path $SdkRoot).Path
& "$PSScriptRoot\build.cmd"
if ($LASTEXITCODE -ne 0) { throw "Native build or tests failed." }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$hub = (Resolve-Path "$PSScriptRoot\..\..").Path
$utf8 = [Text.UTF8Encoding]::new($false)
$catalog = Get-Content "$hub\catalog.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$info = @{
    BokehOverlay = @('Bokeh Overlay','빛 효과','프리셋 5종으로 빛망울을 만들고 이동과 숨쉬기를 조절합니다. 투명 배경으로 빛망울만 출력할 수도 있습니다.')
    Bokeh = @('Bokeh','빛 효과','밝은 광원을 원형 또는 육각형 빛망울로 흐립니다. 반경, 밝기 기준, 강조 강도와 가로 비율을 조절합니다.')
    Atmosphere = @('Atmosphere','입자 · 대기','두 겹의 먼지와 흐르는 안개를 더합니다. 입자량, 안개, 이동 속도와 색을 조절합니다.')
    ImpactShake = @('Impact Shake','액션','지정한 시점에 화면을 흔들고 서서히 멈춥니다. 강도, 방향, 지속 시간, 진동수와 회전을 조절합니다.')
    Chromatic = @('Chromatic','색수차','빨강과 파랑 채널을 반대 방향으로 이동합니다. 직선형과 방사형 색수차를 혼합합니다.')
    Pulse = @('Pulse','빛 효과','설정한 BPM에 맞춰 레이어를 부드럽게 밝힙니다.')
    Duotone = @('Duotone','색보정','그림자와 하이라이트에 두 색을 입힙니다.')
    Vignette = @('Vignette','빛 효과','가장자리를 어둡게 하거나 색을 입힙니다. 중심, 타원 비율, 반경과 경계의 부드러움을 조절합니다.')
}
foreach ($effect in $Effects) {
    $version = if ($effect -eq 'BokehOverlay') { '0.2.0' } else { '0.1.0' }
    $file = "MR2$effect.aex"
    $binary = Join-Path "$PSScriptRoot\bin" $file
    $id = "mr2.$($effect.ToLowerInvariant()).native"
    $manifest = [ordered]@{
        schemaVersion = 1
        id = $id
        name = "MR2 $($info[$effect][0])"
        version = $version
        installTarget = 'ae-native-effect'
        payloadRoot = 'payload'
        host = [ordered]@{application='Adobe After Effects'; minimumVersion='26.0'; maximumVersion='26.99'}
        files = @([ordered]@{source="payload/$file"; target=$file; sha256=(Get-FileHash $binary).Hash.ToLowerInvariant()})
    }
    $name = "MR2-$effect-$version.mr2"
    $dest = Join-Path "$hub\packages\native" $name
    $tmp = "$PSScriptRoot\bin\$name.tmp"
    $stream = [IO.File]::Create($tmp)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach($key in @('mr2-package.json',"payload/$file")) {
                $entry = $zip.CreateEntry($key)
                $entry.LastWriteTime = [DateTimeOffset]::new(2026,1,1,0,0,0,[TimeSpan]::Zero)
                $output = $entry.Open()
                try {
                    if ($key -eq 'mr2-package.json') { $bytes = $utf8.GetBytes(($manifest | ConvertTo-Json -Depth 6)) }
                    else { $bytes = [IO.File]::ReadAllBytes($binary) }
                    $output.Write($bytes,0,$bytes.Length)
                } finally { $output.Dispose() }
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Copy-Item -LiteralPath $tmp -Destination $dest -Force
    $catalog.plugins = @($catalog.plugins | Where-Object { $_.id -ne $id }) + @([ordered]@{
        id=$id; name=$manifest.name; version=$version
        description=$info[$effect][2]
        category=$info[$effect][1]
        hostRange='After Effects 26.x'; installTarget=$manifest.installTarget
        packageUrl="https://raw.githubusercontent.com/luseuss/plugin/codex/mr2-hub-v0.1/MR2Hub/packages/native/$name"
        sha256=(Get-FileHash $dest).Hash.ToLowerInvariant()
        changelog=if ($effect -eq 'BokehOverlay') { '프리셋 5종 · 가로/세로 이동과 궤도 속도 · CUDA 자동 가속 및 CPU 선택 · 설정 그룹화' } else { '첫 프리뷰 · Windows x64 · 8/16 bpc · AE 실사용 검증 전' }
    })
    Write-Host "Built $dest"
}
$catalog.catalogVersion = [DateTime]::UtcNow.ToString('yyyy.MM.dd.HHmmss')
$catalog.generatedUtc = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
[IO.File]::WriteAllText("$PSScriptRoot\bin\catalog.preview.json",($catalog | ConvertTo-Json -Depth 8),$utf8)
