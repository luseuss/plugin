param(
    [Parameter(Mandatory = $true)]
    [string]$AexPath,
    [Parameter(Mandatory = $true)]
    [string]$MinimumAeVersion,
    [Parameter(Mandatory = $true)]
    [string]$MaximumAeVersion,
    [string]$Version = "0.1.0",
    [string]$OutputPath = (Join-Path $PSScriptRoot "MR2-Shimmer-Native-$Version.zip")
)

$ErrorActionPreference = "Stop"
$source = (Resolve-Path $AexPath).Path
if ([IO.Path]::GetExtension($source) -ine ".aex") { throw "AEX 파일을 지정해야 합니다." }
if (-not (Test-Path $source -PathType Leaf)) { throw "AEX 파일을 찾지 못했습니다: $source" }

$minimum = $null
$maximum = $null
if (-not [Version]::TryParse($MinimumAeVersion, [ref]$minimum)) { throw "최소 AE 버전 형식이 올바르지 않습니다." }
if (-not [Version]::TryParse($MaximumAeVersion, [ref]$maximum)) { throw "최대 AE 버전 형식이 올바르지 않습니다." }
if ($maximum -lt $minimum) { throw "최대 AE 버전이 최소 버전보다 낮습니다." }

$output = [IO.Path]::GetFullPath($OutputPath)
if (Test-Path $output) { throw "출력 파일이 이미 있습니다. 다른 OutputPath를 지정하세요: $output" }
$outputDirectory = Split-Path -Parent $output
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("MR2NativePack-" + [guid]::NewGuid().ToString("N"))
$payload = Join-Path $tempRoot "payload"
New-Item -ItemType Directory -Path $payload -Force | Out-Null
try {
    $packagedAex = Join-Path $payload "MR2Shimmer.aex"
    Copy-Item -LiteralPath $source -Destination $packagedAex
    $hash = (Get-FileHash -LiteralPath $packagedAex -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifest = [ordered]@{
        schemaVersion = 1
        id = "mr2.shimmer.native"
        name = "MR2 Shimmer"
        version = $Version
        host = [ordered]@{
            application = "Adobe After Effects"
            minimumVersion = $MinimumAeVersion
            maximumVersion = $MaximumAeVersion
        }
        installTarget = "ae-native-effect"
        payloadRoot = "payload"
        files = @(
            [ordered]@{
                source = "payload/MR2Shimmer.aex"
                target = "MR2Shimmer.aex"
                sha256 = $hash
            }
        )
    }
    $utf8 = [System.Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $tempRoot "mr2-package.json"), ($manifest | ConvertTo-Json -Depth 8), $utf8)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($tempRoot, $output)
    Write-Host "MR2 패키지 생성 완료: $output"
    Write-Host "SHA-256: $((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant())"
}
finally {
    if (Test-Path $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force }
}
