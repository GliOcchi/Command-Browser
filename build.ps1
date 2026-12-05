param([string]$GameAssembly = '', [switch]$OfflineAudit, [string]$QualityAssembly = '')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    $restoreArgs = @('--locked-mode', '--nologo')
    if ($OfflineAudit) { $restoreArgs += '-p:NuGetAudit=false' }
    foreach ($project in @('src/CommandBrowser.csproj', 'tests/Verify.csproj')) {
        & dotnet restore $project @restoreArgs
        if ($LASTEXITCODE -ne 0) { throw "Restore failed: $project" }
    }
    & dotnet build src/CommandBrowser.csproj -c Release --no-restore --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed' }
    $dll = Join-Path $PSScriptRoot 'src/bin/Release/netstandard2.1/CommandBrowser.dll'
    $verifyArgs = @($dll)
    if ($GameAssembly) { $verifyArgs += (Resolve-Path -LiteralPath $GameAssembly).Path }
    if ($QualityAssembly) {
        if (-not $GameAssembly) { throw 'QualityAssembly verification requires GameAssembly' }
        $verifyArgs += (Resolve-Path -LiteralPath $QualityAssembly).Path
    }
    & dotnet run --project tests/Verify.csproj -c Release --no-restore -- @verifyArgs
    if ($LASTEXITCODE -ne 0) { throw 'Static verification failed' }
    $dist = Join-Path $PSScriptRoot 'dist'
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    Copy-Item -LiteralPath $dll -Destination (Join-Path $dist 'CommandBrowser.dll') -Force
    $manifest = Get-Content thunderstore/manifest.json -Raw | ConvertFrom-Json
    $assemblyVersion = [System.Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
    if ($manifest.name -ne 'CommandBrowser' -or $manifest.version_number -ne $assemblyVersion) { throw 'Manifest version mismatch' }
    $files = [ordered]@{
        'manifest.json' = 'thunderstore/manifest.json'
        'icon.png' = 'thunderstore/icon.png'
        'README.md' = 'README.md'
        'CHANGELOG.md' = 'CHANGELOG.md'
        'LICENSE' = 'LICENSE'
        'docs/ARCHITECTURE.md' = 'docs/ARCHITECTURE.md'
        'docs/VALIDATION.md' = 'docs/VALIDATION.md'
        'docs/IN_GAME_TESTS.md' = 'docs/IN_GAME_TESTS.md'
        'docs/CommandBrowser.categories.example.tsv' = 'docs/CommandBrowser.categories.example.tsv'
        'docs/CommandBrowser.effects.example.tsv' = 'docs/CommandBrowser.effects.example.tsv'
        'BepInEx/plugins/CommandBrowser/CommandBrowser.dll' = $dll
    }
    Add-Type -AssemblyName System.IO.Compression
    $zipPath = Join-Path $dist "CommandBrowser-$($manifest.version_number).zip"
    $stream = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::Create)
    $zip = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entryName in $files.Keys) {
            $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $entryStream = $entry.Open()
            try {
                $bytes = [System.IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $files[$entryName]).Path)
                $entryStream.Write($bytes, 0, $bytes.Length)
            } finally { $entryStream.Dispose() }
        }
    } finally { $zip.Dispose(); $stream.Dispose() }
    Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $dist 'CommandBrowser.dll'), $zipPath
} finally { Pop-Location }
