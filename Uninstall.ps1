# Removes MinScreenGrabber from the Start menu, autostart and the install folder.
# Your screenshots and videos are NOT touched.
#   powershell -ExecutionPolicy Bypass -File .\Uninstall.ps1

$ErrorActionPreference = 'Continue'

Get-Process MinScreenGrabber -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

$shortcuts = @(
    (Join-Path ([Environment]::GetFolderPath('Programs')) 'MinScreenGrabber.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'MinScreenGrabber.lnk')
)
foreach ($s in $shortcuts) {
    if (Test-Path $s) { Remove-Item $s -Force; Write-Host "Removed $s" }
}

$installFolder = Join-Path $env:LOCALAPPDATA 'MinScreenGrabber'
if (Test-Path $installFolder) {
    Remove-Item $installFolder -Recurse -Force
    Write-Host "Removed $installFolder"
}

Write-Host "MinScreenGrabber is uninstalled."
