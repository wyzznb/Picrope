$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkPath 'csc.exe'
$out = Join-Path $root 'build\FpsProbe.exe'
$refs = @(
    "/r:$frameworkPath\WPF\PresentationCore.dll",
    "/r:$frameworkPath\WPF\PresentationFramework.dll",
    "/r:$frameworkPath\WPF\WindowsBase.dll",
    "/r:$frameworkPath\System.Xaml.dll",
    '/r:System.dll', '/r:System.Core.dll'
)
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/out:$out" $refs (Join-Path $PSScriptRoot 'FpsProbe.cs')
if ($LASTEXITCODE -ne 0) { throw '探针编译失败' }
& $out
& $out --override
& $out --animation
& $out --override --animation
& $out --opaque
& $out --opaque --animation
& $out --big
& $out --big --full
& $out --big --full --animation
