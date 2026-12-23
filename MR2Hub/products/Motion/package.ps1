[CmdletBinding(DefaultParameterSetName = 'Signed')]
param(
    [string]$InputDirectory = (Join-Path $PSScriptRoot '..\..\packages\dev'),
    [Parameter(Mandatory, ParameterSetName = 'Stage')]
    [string]$StageDirectory,
    [Parameter(Mandatory, ParameterSetName = 'Signed')]
    [string]$ZxpSignCmd,
    [Parameter(Mandatory, ParameterSetName = 'Signed')]
    [string]$CertificatePath,
    [Parameter(ParameterSetName = 'Signed')]
    [string]$OutputDirectory = $InputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$version = '0.1.0'
$parts = @(
    @{ Name = 'Typography'; Hash = '6b2ddcc6aa00a06c2c0a038054cc12a9e8fcdda9e1f6997de06d85a766e16f64' },
    @{ Name = 'Transition'; Hash = 'ef355901fdfe7ecae10e0c7bf54f836185fd6f5b8aaf62813823b60ac1c9211e' },
    @{ Name = 'AutoLayout'; Hash = 'ac6e92524da1d2f74ecfca8a1482566030b87eca98e3b1272acc101aad25b8bb' }
)
$utf8 = [Text.UTF8Encoding]::new($false)

function Read-PayloadText($Archive, [string]$Path) {
    $entries = @($Archive.Entries | Where-Object { $_.FullName.Replace('\', '/') -ceq $Path })
    if ($entries.Count -ne 1) {
        throw "Expected exactly one payload entry: $Path"
    }
    $reader = [IO.StreamReader]::new($entries[0].Open(), $utf8)
    try { $reader.ReadToEnd() }
    finally { $reader.Dispose() }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('MR2-Motion-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
try {
    $extension = Join-Path $work 'extension'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'cep') -Destination $extension -Recurse
    foreach ($part in $parts) {
        $package = Join-Path $InputDirectory "MR2-$($part.Name)-0.1.0.zip"
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $package).Hash -ine $part.Hash) {
            throw "Published package hash does not match: $package"
        }
        $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $package).ProviderPath)
        try {
            $toolPath = Join-Path $extension "tools\$($part.Name)"
            $jsxPath = Join-Path $toolPath 'jsx'
            [void][IO.Directory]::CreateDirectory($jsxPath)
            $html = Read-PayloadText $archive 'payload/index.html'
            $title = '<title>MR2 ' + $part.Name + '</title>' +
                '<script src="../window-title.js" defer></script>'
            [IO.File]::WriteAllText((Join-Path $toolPath 'index.html'), $html.Replace('<style>', $title + '<style>').Replace('</style>', '</style><link rel="stylesheet" href="../popup.css">'), $utf8)
            $script = Read-PayloadText $archive 'payload/jsx/host.jsx'
            [IO.File]::WriteAllText((Join-Path $jsxPath 'host.jsx'), $script, $utf8)
        } finally {
            $archive.Dispose()
        }
    }

    if ($PSCmdlet.ParameterSetName -eq 'Stage') {
        if (Test-Path -LiteralPath $StageDirectory) {
            throw "Staging directory already exists: $StageDirectory"
        }
        Copy-Item -LiteralPath $extension -Destination $StageDirectory -Recurse
        Write-Output (Resolve-Path -LiteralPath $StageDirectory).ProviderPath
        return
    }

    $signer = (Get-Command -Name $ZxpSignCmd -CommandType Application).Source
    $certificate = (Resolve-Path -LiteralPath $CertificatePath).ProviderPath
    if ([string]::IsNullOrEmpty($env:MR2_ZXP_PASSWORD)) {
        throw 'Set MR2_ZXP_PASSWORD in the current process before signing.'
    }
    $signed = Join-Path $work 'motion.zxp'
    & $signer -sign $extension $signed $certificate $env:MR2_ZXP_PASSWORD
    if ($LASTEXITCODE -ne 0) { throw 'CEP signing failed.' }
    & $signer -verify $signed
    if ($LASTEXITCODE -ne 0) { throw 'CEP signature verification failed.' }

    $payload = Join-Path $work 'payload'
    [IO.Compression.ZipFile]::ExtractToDirectory($signed, $payload)
    $files = @(Get-ChildItem -LiteralPath $payload -File -Recurse | Sort-Object FullName | ForEach-Object {
        $target = $_.FullName.Substring($payload.Length + 1).Replace('\', '/')
        [ordered]@{
            source = "payload/$target"
            target = $target
            sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLowerInvariant()
        }
    })
    $manifest = [ordered]@{
        schemaVersion = 1
        id = 'mr2.motion'
        name = 'MR2 Motion'
        version = $version
        host = [ordered]@{
            application = 'Adobe After Effects'
            minimumVersion = '25.0'
            maximumVersion = '27.99'
        }
        installTarget = 'cep-extension'
        payloadRoot = 'payload'
        files = $files
    }
    $manifestPath = Join-Path $work 'mr2-package.json'
    [IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5), $utf8)

    $output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    [void][IO.Directory]::CreateDirectory($output)
    $packagePath = Join-Path $output "MR2-Motion-$version.zip"
    if (Test-Path -LiteralPath $packagePath) {
        throw "Package already exists: $packagePath"
    }
    $builtPackage = Join-Path $work "MR2-Motion-$version.zip"
    $zip = [IO.Compression.ZipFile]::Open($builtPackage, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $manifestPath, 'mr2-package.json')
        foreach ($file in $files) {
            $from = Join-Path $payload $file.target
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $from, $file.source)
        }
    } finally {
        $zip.Dispose()
    }
    [IO.File]::Copy($builtPackage, $packagePath, $false)
    Get-FileHash -Algorithm SHA256 -LiteralPath $packagePath
} finally {
    [IO.Directory]::Delete($work, $true)
}
