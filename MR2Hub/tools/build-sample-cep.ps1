param(
    [Parameter(Mandatory = $true)][string]$SignerPath,
    [Parameter(Mandatory = $true)][string]$OutputPath
)

$ErrorActionPreference = "Stop"
$sourceRoot = Join-Path $PSScriptRoot "..\samples\MR2HubSampleCEP"
$workRoot = Join-Path $env:TEMP ("MR2Hub-SignedSample-" + [Guid]::NewGuid().ToString("N"))
$extensionRoot = Join-Path $workRoot "extension"
$zxpPath = Join-Path $workRoot "MR2-Hub-Sample-Panel-0.2.0.zxp"
$certPath = Join-Path $workRoot "mr2-sample-signing.p12"
$expandedRoot = Join-Path $workRoot "signed-extension"
$packageRoot = Join-Path $workRoot "package"
$payloadRoot = Join-Path $packageRoot "payload"

try {
    if (!(Test-Path $SignerPath -PathType Leaf)) { throw "ZXPSignCmd was not found." }
    if (!(Test-Path (Join-Path $sourceRoot "CSXS\manifest.xml") -PathType Leaf)) { throw "CEP manifest is missing." }

    New-Item -ItemType Directory -Path $workRoot, $extensionRoot, $expandedRoot, $payloadRoot -Force | Out-Null
    Copy-Item -Path (Join-Path $sourceRoot "*") -Destination $extensionRoot -Recurse -Force

    $password = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    Write-Output "::add-mask::$password"

    & $SignerPath -selfSignedCert US California MR2 "MR2 Development Sample" $password $certPath -validityDays 3650
    if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd could not create a self-signed certificate." }

    & $SignerPath -sign $extensionRoot $zxpPath $certPath $password -tsa "http://timestamp.digicert.com"
    if ($LASTEXITCODE -ne 0) {
        if (Test-Path $zxpPath) { Remove-Item $zxpPath -Force }
        Write-Output "Trusted timestamp service unavailable; signing with the 10-year sample certificate."
        & $SignerPath -sign $extensionRoot $zxpPath $certPath $password
        if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd could not sign the sample extension." }
    }

    & $SignerPath -verify $zxpPath
    if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd rejected the signed ZXP." }

    $zipPath = [IO.Path]::ChangeExtension($zxpPath, ".zip")
    Copy-Item $zxpPath $zipPath -Force
    Expand-Archive -LiteralPath $zipPath -DestinationPath $expandedRoot -Force

    & $SignerPath -verify $expandedRoot
    if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd rejected the extracted signed extension." }

    Copy-Item -Path (Join-Path $expandedRoot "*") -Destination $payloadRoot -Recurse -Force

    $packageFiles = @()
    Get-ChildItem -Path $payloadRoot -File -Recurse | Sort-Object FullName | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($payloadRoot, $_.FullName).Replace("\", "/")
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $packageFiles += [PSCustomObject]@{
            source = "payload/$relative"
            target = $relative
            sha256 = $hash
        }
    }
    if ($packageFiles.Count -lt 3) { throw "The signed extension contains too few files." }

    $manifest = [PSCustomObject]@{
        schemaVersion = 1
        id = "mr2.hub-sample"
        name = "MR2 Hub Sample Panel (개발용)"
        version = "0.2.0"
        host = [PSCustomObject]@{
            application = "Adobe After Effects"
            minimumVersion = "25.0"
            maximumVersion = "27.99"
        }
        installTarget = "cep-extension"
        payloadRoot = "payload"
        files = $packageFiles
    }
    $manifestJson = $manifest | ConvertTo-Json -Depth 10
    [IO.File]::WriteAllText(
        (Join-Path $packageRoot "mr2-package.json"),
        $manifestJson,
        [Text.UTF8Encoding]::new($false)
    )

    $outputDirectory = Split-Path -Parent $OutputPath
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    if (Test-Path $OutputPath) { Remove-Item $OutputPath -Force }
    Compress-Archive -Path (Join-Path $packageRoot "*") -DestinationPath $OutputPath -CompressionLevel Optimal

    $archiveHash = (Get-FileHash -LiteralPath $OutputPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Output "Signed sample package created: $OutputPath"
    Write-Output "Package SHA-256: $archiveHash"
    Write-Output "Payload files, including signature metadata: $($packageFiles.Count)"
}
finally {
    if (Test-Path $workRoot) { Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
}
