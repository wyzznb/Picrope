$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkPath 'csc.exe'
$out = Join-Path $root 'build\DisplayInfo.exe'
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/out:$out" (Join-Path $PSScriptRoot 'DisplayInfo.cs')
if ($LASTEXITCODE -ne 0) { throw 'display probe build failed' }
& $out
