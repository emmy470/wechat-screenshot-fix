[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$ForRelease
)

$ErrorActionPreference = 'Stop'
$compilerCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) {
    throw 'csc.exe from .NET Framework 4.x was not found. Run this on Windows 10/11 x64.'
}

$iconPath = Join-Path $PSScriptRoot 'assets\app.ico'
if (-not (Test-Path -LiteralPath $iconPath)) {
    & (Join-Path $PSScriptRoot 'tools\New-AppIcon.ps1') -OutputPath $iconPath
}

$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | ForEach-Object { $_.FullName }
$outputDirectory = Join-Path $PSScriptRoot 'dist'
$staging = Join-Path $outputDirectory ('.build-' + [Guid]::NewGuid().ToString('N'))
$binary = Join-Path $staging 'JietuYincangQuxiaoChengxu.exe'
$compilerArguments = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warnaserror+', '/codepage:65001',
    ('/win32icon:' + $iconPath),
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'src\app.manifest')),
    ('/resource:' + (Join-Path $PSScriptRoot 'LICENSE')),
    ('/out:' + $binary),
    '/reference:System.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll'
) + $sourceFiles

function Publish-Build([string]$Source, [string]$Target) {
    $backups = @{}
    $published = @()
    try {
        foreach ($suffix in '.sha256', '') {
            $destination = $Target + $suffix
            if ([IO.File]::Exists($destination)) {
                $backup = $Source + $suffix + '.previous'
                [IO.File]::Move($destination, $backup)
                $backups[$destination] = $backup
            }
            [IO.File]::Move($Source + $suffix, $destination)
            $published += $destination
        }
    } catch {
        foreach ($destination in $published) {
            [IO.File]::Delete($destination)
        }
        foreach ($destination in $backups.Keys) {
            [IO.File]::Move($backups[$destination], $destination)
        }
        throw
    }
}

New-Item -ItemType Directory -Path $staging -Force | Out-Null
try {
    & $compiler @compilerArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed. csc.exe exit code: $LASTEXITCODE"
    }

    if (-not $SkipTests) {
        & (Join-Path $PSScriptRoot 'tests\run-tests.ps1')
    }

    $artifact = Get-Item -LiteralPath $binary
    $size = $artifact.Length
    $fileName = if ($ForRelease) { $artifact.Name } else { $artifact.VersionInfo.ProductName + '.exe' }
    $outputPath = Join-Path $outputDirectory $fileName
    $hash = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksum = $hash + '  ' + $fileName + [char]10
    [IO.File]::WriteAllText($binary + '.sha256', $checksum, [Text.UTF8Encoding]::new($false))

    $lockPath = Join-Path $outputDirectory '.publish.lock'
    $publishLock = [IO.FileStream]::new($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::Write,
        [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
    try {
        Publish-Build $binary $outputPath
    } finally {
        $publishLock.Dispose()
    }
    Write-Host ("Built: {0} ({1} bytes)" -f $outputPath, $size)
    Write-Host ("SHA-256: {0}" -f $hash)
} finally {
    $resolved = (Resolve-Path -LiteralPath $staging).Path
    if ([IO.Path]::GetDirectoryName($resolved) -eq $outputDirectory) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
