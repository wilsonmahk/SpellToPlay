#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Removes Spell to Play and its watchdog service from this computer. Run from an administrator account.
#>

$ErrorActionPreference = 'Stop'
$serviceName = 'SpellToPlayWatchdog'
$installDir = Join-Path $env:ProgramFiles 'SpellToPlay'
$dataDir = Join-Path $env:ProgramData 'SpellToPlay'

Write-Host ''
Write-Host '=== Remove Spell to Play ===' -ForegroundColor Cyan

if (Get-Service $serviceName -ErrorAction SilentlyContinue) {
    Write-Host 'Stopping and removing the watchdog service...'
    Stop-Service $serviceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $serviceName | Out-Null
}

# Make sure nothing is still running: the watchdog first (or it would restart the app), then the app.
Get-Process SpellToPlay.Watchdog -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Get-Process SpellToPlay -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
$still = @(Get-Process SpellToPlay, SpellToPlay.Watchdog -ErrorAction SilentlyContinue)
if ($still.Count -gt 0) {
    Write-Warning 'Spell to Play is still running. Restart the computer, then run Uninstall.cmd again.'
    exit 1
}

if (Test-Path $installDir) {
    Write-Host "Removing $installDir..."
    Remove-Item $installDir -Recurse -Force
}

if (Test-Path $dataDir) {
    # Always remove the protection settings, so nothing runs in protected mode without the service.
    Remove-Item (Join-Path $dataDir 'protected.json') -Force -ErrorAction SilentlyContinue

    $keep = Read-Host "Keep your words, pictures and settings in $dataDir for a future install? (y/n)"
    if ($keep -ne 'y') {
        # Files written by the watchdog belong to SYSTEM. Take ownership first so they can be deleted.
        takeown /F $dataDir /R /A /D Y 2>&1 | Out-Null
        icacls $dataDir /grant '*S-1-5-32-544:(OI)(CI)F' /T /C /Q 2>&1 | Out-Null
        Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $dataDir) {
            Write-Warning "Some files in $dataDir could not be removed. Restart the computer, then run Uninstall.cmd again."
        }
        else {
            Write-Host 'Words, pictures and settings removed.'
        }
    }
}

Write-Host ''
Write-Host 'Spell to Play has been removed.' -ForegroundColor Green
Write-Host ''
