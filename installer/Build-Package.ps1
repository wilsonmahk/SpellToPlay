<#
.SYNOPSIS
    Builds the Spell to Play install package on this (development) computer.

.DESCRIPTION
    Creates dist\SpellToPlay, ready to copy to your child's computer (for example on a USB stick).
    The package is self-contained, so the child's computer does not need .NET installed.
    Nothing is installed on this computer.
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\dist\SpellToPlay')
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$Output = [IO.Path]::GetFullPath($Output)

if (Test-Path $Output) {
    Remove-Item $Output -Recurse -Force
}

Write-Host 'Building Spell to Play...'
dotnet publish (Join-Path $root 'src\SpellToPlay\SpellToPlay.csproj') -c Release -r win-x64 --self-contained true -o (Join-Path $Output 'App') -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Building the app failed.' }

Write-Host 'Building the watchdog service...'
dotnet publish (Join-Path $root 'src\SpellToPlay.Watchdog\SpellToPlay.Watchdog.csproj') -c Release -r win-x64 --self-contained true -o (Join-Path $Output 'App\Watchdog') -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Building the watchdog failed.' }

foreach ($file in 'Install.ps1', 'Uninstall.ps1', 'Reset.ps1', 'Install.cmd', 'Uninstall.cmd', 'Reset.cmd', 'README.txt') {
    Copy-Item (Join-Path $PSScriptRoot $file) $Output
}

Write-Host ''
Write-Host "Package ready: $Output"
Write-Host 'Copy this whole folder to your child''s computer, then right-click Install.cmd and choose "Run as administrator".'
