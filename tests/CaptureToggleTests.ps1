$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$build = Join-Path $projectRoot 'build'
$references = @(
    "/r:$framework\WPF\PresentationCore.dll", "/r:$framework\WPF\PresentationFramework.dll", "/r:$framework\WPF\WindowsBase.dll",
    "/r:$framework\System.Xaml.dll", "/r:$framework\System.Web.Extensions.dll", "/r:$framework\Microsoft.VisualBasic.dll",
    "/r:$projectRoot\vendor\WebView2\Microsoft.Web.WebView2.Core.dll", "/r:$projectRoot\vendor\WebView2\Microsoft.Web.WebView2.Wpf.dll",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Net.Http.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll'
)
$sources = (Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs').FullName
& (Join-Path $framework 'csc.exe') /nologo /target:exe /platform:x64 /codepage:65001 /main:ScreenLine.Tests.CaptureToggleTests "/out:$build\CaptureToggleTests.exe" $references $sources (Join-Path $PSScriptRoot 'CaptureToggleTests.cs')
if ($LASTEXITCODE -ne 0) { throw '开关测试构建失败' }
& (Join-Path $build 'CaptureToggleTests.exe')
if ($LASTEXITCODE -ne 0) { throw '开关测试未通过' }
