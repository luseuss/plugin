param([string]$SdkRoot = $env:AE_SDK_ROOT)
$ErrorActionPreference = 'Stop'
$env:AE_SDK_ROOT = (Resolve-Path $SdkRoot).Path
& "$PSScriptRoot\build.cmd"
if ($LASTEXITCODE -ne 0) { throw "Native build or tests failed." }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$hub = (Resolve-Path "$PSScriptRoot\..\..").Path
$utf8 = [Text.UTF8Encoding]::new($false)
$catalog = Get-Content "$hub\catalog.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$version = '0.1.0'
foreach ($effect in @('Pulse','Duotone')) {
    $file = "MR2$effect.aex"
    $binary = Join-Path "$PSScriptRoot\bin" $file
    $id = "mr2.$($effect.ToLowerInvariant()).native"
    $manifest = [ordered]@{
        schemaVersion = 1
        id = $id
        name = "MR2 $effect"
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
    $pulse = $effect -eq 'Pulse'
    $catalog.plugins = @($catalog.plugins | Where-Object { $_.id -ne $id }) + @([ordered]@{
        id=$id; name=$manifest.name; version=$version
        description=$(if($pulse){'박자에 맞춰 레이어를 부드럽게 밝힙니다. 템포, 지속 폭, 위상과 빛 색상을 조절합니다.'}else{'그림자와 하이라이트에 두 색을 입힙니다. 원본 혼합량, 명암 균형과 대비를 조절합니다.'})
        category=$(if($pulse){'빛 효과'}else{'색보정'})
        hostRange='After Effects 26.x'; installTarget=$manifest.installTarget
        packageUrl="https://raw.githubusercontent.com/luseuss/plugin/codex/mr2-hub-v0.1/MR2Hub/packages/native/$name"
        sha256=(Get-FileHash $dest).Hash.ToLowerInvariant()
        changelog='첫 프리뷰 · Windows x64 · 8/16 bpc'
    })
    Write-Host "Built $dest"
}
$catalog.catalogVersion = [DateTime]::UtcNow.ToString('yyyy.MM.dd.HHmmss')
$catalog.generatedUtc = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
[IO.File]::WriteAllText("$PSScriptRoot\bin\catalog.preview.json",($catalog | ConvertTo-Json -Depth 8),$utf8)
