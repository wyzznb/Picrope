param([string]$Log = "D:\picrope\fps.log")
$ErrorActionPreference = 'Stop'
Stop-Process -Name PicRope -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 900
if (Test-Path $Log) { Remove-Item $Log -Force }
$env:PICROPE_FPS_LOG = $Log
Start-Process "C:\Users\14179\AppData\Local\Programs\PicRope\PicRope.exe"
Start-Sleep -Seconds 10
Get-Process PicRope | Select-Object Id, StartTime | Format-Table -AutoSize | Out-String
"log exists: " + (Test-Path $Log)
