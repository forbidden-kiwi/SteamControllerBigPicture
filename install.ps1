$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceExe = Join-Path $root "SteamPuckButton.exe"
if (-not (Test-Path $sourceExe)) {
    $sourceExe = Join-Path $root "dist\SteamPuckButton.exe"
}
if (-not (Test-Path $sourceExe)) {
    throw "SteamPuckButton.exe was not found next to install.ps1 or in dist\."
}

$installDir = Join-Path $env:LOCALAPPDATA "SteamPuckButton"
$installExe = Join-Path $installDir "SteamPuckButton.exe"
$taskName = "SteamPuckButton"

New-Item -ItemType Directory -Force -Path $installDir | Out-Null

if (Test-Path $installExe) {
    & $installExe --stop
    Start-Sleep -Seconds 1
}
Get-Process SteamPuckButton -ErrorAction SilentlyContinue | Stop-Process -Force

Copy-Item $sourceExe $installExe -Force

$action = New-ScheduledTaskAction -Execute $installExe -WorkingDirectory $installDir
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero)
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Limited
Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force | Out-Null

$startupShortcut = Join-Path ([Environment]::GetFolderPath("Startup")) "SteamPuckButton.lnk"
if (Test-Path $startupShortcut) {
    Remove-Item $startupShortcut -Force
}

Start-Process -FilePath $installExe
Write-Output "Installed to $installExe"
Write-Output "Steam starts in Big Picture after a short press of the Steam button, if Steam is closed."
