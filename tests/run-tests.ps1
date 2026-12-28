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

$testDirectory = Join-Path $projectRoot 'tests\bin'
New-Item -ItemType Directory -Path $testDirectory -Force | Out-Null
$testExecutable = Join-Path $testDirectory 'SmokeTests.exe'
$fakeExecutable = Join-Path $testDirectory 'Weixin.exe'
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' |
    ForEach-Object { $_.FullName }
$testSource = Join-Path $PSScriptRoot 'SmokeTests.cs'
$fakeSource = Join-Path $PSScriptRoot 'FakeWeixin.cs'

& $compiler /nologo /target:exe /platform:x64 /warnaserror+ /codepage:65001 ('/out:' + $fakeExecutable) $fakeSource
if ($LASTEXITCODE -ne 0) {
    throw "Fake Weixin compilation failed. csc.exe exit code: $LASTEXITCODE"
}

$compilerArguments = @(
    '/nologo',
    '/target:exe',
    '/platform:x64',
    '/warnaserror+',
    '/codepage:65001',
    ('/main:' + 'StartWechatTray.Tests.SmokeTests'),
    ('/out:' + $testExecutable),
    '/reference:System.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll'
) + $sourceFiles + $testSource

& $compiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "Test compilation failed. csc.exe exit code: $LASTEXITCODE"
}

& $testExecutable
if ($LASTEXITCODE -ne 0) {
    throw "Smoke tests failed. Exit code: $LASTEXITCODE"
}
