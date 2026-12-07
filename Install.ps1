# Builds MinScreenGrabber and adds it to the Start menu.
# Run from the project folder:
#   powershell -ExecutionPolicy Bypass -File .\Install.ps1
# Add -Autostart to also start it when Windows starts.

param([switch]$Autostart)

$ErrorActionPreference = 'Stop'

$projectFolder = $PSScriptRoot
$installFolder = Join-Path $env:LOCALAPPDATA 'MinScreenGrabber\app'
$exe = Join-Path $installFolder 'MinScreenGrabber.exe'

Write-Host "Stopping running copies..."
Get-Process MinScreenGrabber, ScreenGrab -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Write-Host "Building (Release)..."
dotnet publish (Join-Path $projectFolder 'MinScreenGrabber.csproj') -c Release -o $installFolder --nologo
if ($LASTEXITCODE -ne 0) { throw "Build failed - see the errors above." }

Write-Host "Creating Start menu shortcut..."
$shell = New-Object -ComObject WScript.Shell

function New-Shortcut([string]$path) {
    $link = $shell.CreateShortcut($path)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $installFolder
    $link.IconLocation = "$exe,0"
    $link.Description = 'Screenshots and screen video of a marked area'
    $link.Save()
}

New-Shortcut (Join-Path ([Environment]::GetFolderPath('Programs')) 'MinScreenGrabber.lnk')

if ($Autostart) {
    New-Shortcut (Join-Path ([Environment]::GetFolderPath('Startup')) 'MinScreenGrabber.lnk')
    Write-Host "Autostart enabled."
}

Write-Host ""
Write-Host "Done! Installed to: $installFolder"
Write-Host "Find it in the Start menu as 'MinScreenGrabber'."
Start-Process $exe
