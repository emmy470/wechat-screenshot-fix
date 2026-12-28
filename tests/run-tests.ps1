[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compilerCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) {
    throw 'csc.exe from .NET Framework 4.x was not found.'
}

$testRoot = Join-Path $PSScriptRoot 'bin'
$testDirectory = Join-Path $testRoot ([Guid]::NewGuid().ToString('N'))
$testExecutable = Join-Path $testDirectory 'SmokeTests.exe'
$fakeExecutable = Join-Path $testDirectory 'Weixin.exe'
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | ForEach-Object { $_.FullName }
$compilerOptions = '/nologo', '/platform:x64', '/warnaserror+', '/codepage:65001'
$testArguments = @(
    '/target:exe', '/main:StartWechatTray.Tests.SmokeTests', ('/out:' + $testExecutable),
    '/reference:System.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll'
) + $sourceFiles + (Join-Path $PSScriptRoot 'SmokeTests.cs')

New-Item -ItemType Directory -Path $testDirectory -Force | Out-Null
try {
    & $compiler @compilerOptions /target:winexe ('/out:' + $fakeExecutable) (Join-Path $PSScriptRoot 'FakeWeixin.cs')
    if ($LASTEXITCODE -ne 0) {
        throw "Fake Weixin compilation failed. csc.exe exit code: $LASTEXITCODE"
    }

    & $compiler @compilerOptions @testArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Test compilation failed. csc.exe exit code: $LASTEXITCODE"
    }

    & $testExecutable
    if ($LASTEXITCODE -ne 0) {
        throw "Smoke tests failed. Exit code: $LASTEXITCODE"
    }
} finally {
    $resolved = (Resolve-Path -LiteralPath $testDirectory).Path
    if ([IO.Path]::GetDirectoryName($resolved) -eq $testRoot) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
