$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root 'build\HotkeySender.exe'
& (Join-Path $frameworkPath 'csc.exe') /nologo /target:exe /platform:anycpu "/out:$out" (Join-Path $PSScriptRoot 'HotkeySender.cs')
if ($LASTEXITCODE -ne 0) { throw 'hotkey sender build failed' }
