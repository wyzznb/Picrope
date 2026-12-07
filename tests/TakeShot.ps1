$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root 'build\ScreenShot.exe'
& (Join-Path $frameworkPath 'csc.exe') /nologo /target:exe /platform:anycpu "/out:$out" "/r:System.Drawing.dll" (Join-Path $PSScriptRoot 'ScreenShot.cs')
if ($LASTEXITCODE -ne 0) { throw 'screenshot tool build failed' }
& $out 2560 300 "D:\picrope\rope-check.png"
