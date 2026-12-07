$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root 'build\ShelfToggle.exe'
& (Join-Path $frameworkPath 'csc.exe') /nologo /target:exe /platform:anycpu /codepage:65001 "/out:$out" (Join-Path $PSScriptRoot 'ShelfToggle.cs')
if ($LASTEXITCODE -ne 0) { throw 'shelf toggle build failed' }
