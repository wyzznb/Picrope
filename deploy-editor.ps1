# 部署编辑器脚本到实际加载的目录（安装版 + 构建产物）
# 用法：在终端里执行 .\deploy-editor.ps1
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$targets = @(
  (Join-Path $env:LOCALAPPDATA 'Programs\PicRope'),
  (Join-Path $projectRoot 'build')
)
$files = @('index.html', 'editor.css', 'editor.js', 'translations.js')
$deployed = 0
foreach ($target in $targets) {
  $editor = Join-Path $target 'editor'
  if (-not (Test-Path $editor)) { continue }
  foreach ($file in $files) {
    Copy-Item -LiteralPath (Join-Path $projectRoot "src\editor\$file") -Destination (Join-Path $editor $file) -Force
  }
  Copy-Item -LiteralPath (Join-Path $projectRoot 'vendor\Filerobot\filerobot-image-editor.min.js') -Destination (Join-Path $editor 'filerobot-image-editor.min.js') -Force
  # 清掉 WebView2 的编辑器缓存，确保下次打开加载最新脚本
  $cache = Join-Path $target 'data\EditorCache'
  if (Test-Path $cache) { Remove-Item $cache -Recurse -Force -ErrorAction SilentlyContinue }
  Write-Host "已部署: $editor"
  $deployed++
}
if ($deployed -eq 0) { Write-Host '没有找到可部署的目录' }
