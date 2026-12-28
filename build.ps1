[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$compilerCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

if (-not $compiler) {
    throw 'csc.exe from .NET Framework 4.x was not found. Run this on Windows 10/11 x64.'
}

$iconPath = Join-Path $projectRoot 'assets\app.ico'
if (-not (Test-Path -LiteralPath $iconPath)) {
    & (Join-Path $projectRoot 'tools\New-AppIcon.ps1') -OutputPath $iconPath
}

$outputDirectory = Join-Path $projectRoot 'dist'
$productCodePoints = @(0x622A, 0x56FE, 0x9690, 0x85CF, 0x53D6, 0x6D88, 0x7A0B, 0x5E8F)
$productName = -join ($productCodePoints | ForEach-Object { [char]$_ })
$outputPath = Join-Path $outputDirectory ($productName + '.exe')
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' |
    Sort-Object Name |
    ForEach-Object { $_.FullName }

$compilerArguments = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    '/warnaserror+',
    '/codepage:65001',
    ('/win32icon:' + $iconPath),
    ('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')),
    ('/out:' + $outputPath),
    '/reference:System.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll'
) + $sourceFiles

& $compiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed. csc.exe exit code: $LASTEXITCODE"
}

$artifact = Get-Item -LiteralPath $outputPath
$hash = Get-FileHash -LiteralPath $outputPath -Algorithm SHA256
$checksumPath = $outputPath + '.sha256'
$checksumText = $hash.Hash.ToLowerInvariant() + '  ' + $artifact.Name + "`n"
[System.IO.File]::WriteAllText($checksumPath, $checksumText, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ("Built: {0} ({1} bytes)" -f $artifact.FullName, $artifact.Length)
Write-Host ("SHA-256: {0}" -f $hash.Hash)

if (-not $SkipTests) {
    & (Join-Path $projectRoot 'tests\run-tests.ps1')
}
