$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkPath 'csc.exe'
$out = Join-Path $root 'build\ShelfFpsProbe.exe'
$refs = @(
    "/r:$frameworkPath\WPF\PresentationCore.dll",
    "/r:$frameworkPath\WPF\PresentationFramework.dll",
    "/r:$frameworkPath\WPF\WindowsBase.dll",
    "/r:$frameworkPath\System.Xaml.dll",
    '/r:System.dll', '/r:System.Core.dll'
)
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/out:$out" $refs (Join-Path $PSScriptRoot 'ShelfFpsProbe.cs')
if ($LASTEXITCODE -ne 0) { throw 'probe build failed' }
$cases = @(
    '--count=50 --static',
    '--count=50',
    '--count=50 --effect',
    '--count=50 --cache',
    '--count=50 --effect --cache',
    '--count=50 --effect --cache --mask',
    '--count=50 --effect --cache --opacity',
    '--count=50 --effect --cache --mask --opacity',
    '--count=50 --effect --cache --scale',
    '--count=10 --effect --cache',
    '--count=0'
)
foreach ($case in $cases) { & $out $case.Split(' ') }
