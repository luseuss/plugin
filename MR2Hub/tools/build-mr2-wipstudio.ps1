param(
    [Parameter(Mandatory = $true)][string]$SignerPath,
    [Parameter(Mandatory = $true)][string]$OutputPath
)

$ErrorActionPreference = "Stop"
$sourceRoot = Join-Path $PSScriptRoot "..\products\MR2WipStudio"
$workRoot = Join-Path $env:TEMP ("MR2-WIP-Studio-" + [Guid]::NewGuid().ToString("N"))
$extensionRoot = Join-Path $workRoot "extension"
$zxpPath = Join-Path $workRoot "MR2-WIP-Studio-0.1.3.zxp"
$certPath = Join-Path $workRoot "mr2-wipstudio-signing.p12"
$expandedRoot = Join-Path $workRoot "signed-extension"
$packageRoot = Join-Path $workRoot "package"
$payloadRoot = Join-Path $packageRoot "payload"

try {
    if (!(Test-Path $SignerPath -PathType Leaf)) { throw "ZXPSignCmd was not found." }
    $manifestPath = Join-Path $sourceRoot "CSXS\manifest.xml"
    if (!(Test-Path $manifestPath -PathType Leaf)) { throw "MR2 WIP Studio CEP manifest is missing." }
    [xml]$manifestXml = Get-Content -LiteralPath $manifestPath -Raw
    if (!$manifestXml.ExtensionManifest.ExecutionEnvironment.HostList.Host -or
        !$manifestXml.ExtensionManifest.DispatchInfoList.Extension.DispatchInfo.Resources.MainPath -or
        !$manifestXml.ExtensionManifest.DispatchInfoList.Extension.DispatchInfo.Resources.ScriptPath) {
        throw "CEP manifest must define ExecutionEnvironment and DispatchInfoList/Extension/DispatchInfo resources."
    }

    New-Item -ItemType Directory -Path $workRoot, $extensionRoot, $expandedRoot, $payloadRoot -Force | Out-Null
    foreach ($entry in @("CSXS","index.html","jsx","mimetype")) {
        Copy-Item -LiteralPath (Join-Path $sourceRoot $entry) -Destination $extensionRoot -Recurse -Force
    }

    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 24
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    $password = [BitConverter]::ToString($bytes).Replace("-", "")
    if ($env:GITHUB_ACTIONS) { Write-Output "::add-mask::$password" }
    & $SignerPath -selfSignedCert US California MR2 "MR2 WIP Studio Development" $password $certPath -validityDays 3650
    if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd could not create the self-signed certificate." }

    & $SignerPath -sign $extensionRoot $zxpPath $certPath $password -tsa "http://timestamp.digicert.com"
    if ($LASTEXITCODE -ne 0) {
        if (Test-Path $zxpPath) { Remove-Item $zxpPath -Force }
        Write-Output "Timestamp service unavailable; signing with the 10-year development certificate."
        & $SignerPath -sign $extensionRoot $zxpPath $certPath $password
        if ($LASTEXITCODE -ne 0) { throw "ZXPSignCmd could not sign MR2 WIP Studio." }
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
        $relative = $_.FullName.Substring($payloadRoot.Length + 1).Replace("\", "/")
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $packageFiles += [PSCustomObject]@{ source = "payload/$relative"; target = $relative; sha256 = $hash }
    }
    if ($packageFiles.Count -lt 5) { throw "The signed MR2 WIP Studio extension contains too few files." }

    $manifest = [PSCustomObject]@{
        schemaVersion = 1
        id = "mr2.wipstudio"
        name = "MR2 WIP Studio"
        version = "0.1.3"
        host = [PSCustomObject]@{ application = "Adobe After Effects"; minimumVersion = "25.0"; maximumVersion = "27.99" }
        installTarget = "cep-extension"
        payloadRoot = "payload"
        files = $packageFiles
    }
    [IO.File]::WriteAllText((Join-Path $packageRoot "mr2-package.json"), ($manifest | ConvertTo-Json -Depth 10), [Text.UTF8Encoding]::new($false))

    $outputDirectory = Split-Path -Parent $OutputPath
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    if (Test-Path $OutputPath) { Remove-Item $OutputPath -Force }
    Compress-Archive -Path (Join-Path $packageRoot "*") -DestinationPath $OutputPath -CompressionLevel Optimal
    $archiveHash = (Get-FileHash -LiteralPath $OutputPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Output "MR2 WIP Studio package created: $OutputPath"
    Write-Output "Package SHA-256: $archiveHash"
    Write-Output "Payload files, including signature metadata: $($packageFiles.Count)"
}
finally {
    if (Test-Path -LiteralPath $workRoot) {
        $resolved = (Resolve-Path -LiteralPath $workRoot).Path
        if ((Split-Path $resolved -Parent) -eq (Resolve-Path -LiteralPath $env:TEMP).Path -and
            (Split-Path $resolved -Leaf) -match '^MR2-WIP-Studio-[a-f0-9]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
