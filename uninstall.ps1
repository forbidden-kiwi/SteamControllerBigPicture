$ErrorActionPreference = "Stop"

$installDir = Join-Path $env:LOCALAPPDATA "SteamPuckButton"
$installExe = Join-Path $installDir "SteamPuckButton.exe"
$taskName = "SteamPuckButton"

if (Test-Path $installExe) {
    & $installExe --stop
    Start-Sleep -Seconds 1
}
Get-Process SteamPuckButton -ErrorAction SilentlyContinue | Stop-Process -Force

if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
}

$startupShortcut = Join-Path ([Environment]::GetFolderPath("Startup")) "SteamPuckButton.lnk"
if (Test-Path $startupShortcut) {
    Remove-Item $startupShortcut -Force
}

if (Test-Path $installDir) {
    Remove-Item $installDir -Recurse -Force
}

Write-Output "Steam Controller Big Picture was removed."
