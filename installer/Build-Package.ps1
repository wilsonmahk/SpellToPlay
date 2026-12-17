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

# Your BSL fingerspelling pictures in installer\Signs are built into the app (App\Signs). Report what is there.
$have = Get-ChildItem (Join-Path $PSScriptRoot 'Signs') -File -ErrorAction SilentlyContinue |
    Where-Object { $_.BaseName -match '^[a-zA-Z]$' -and $_.Extension -in '.png', '.jpg', '.jpeg' } |
    ForEach-Object { $_.BaseName.ToLower() } | Sort-Object -Unique
$missing = [char[]]'abcdefghijklmnopqrstuvwxyz' | ForEach-Object { "$_" } | Where-Object { $have -notcontains $_ }
Write-Host "Sign pictures included: $(@($have).Count) of 26."
if ($missing) { Write-Host "  Still needed: $($missing -join ' ')" }

foreach ($file in 'Install.ps1', 'Uninstall.ps1', 'Reset.ps1', 'Install.cmd', 'Uninstall.cmd', 'Reset.cmd', 'README.txt') {
    Copy-Item (Join-Path $PSScriptRoot $file) $Output
}

Write-Host ''
Write-Host "Package ready: $Output"
Write-Host 'Copy this whole folder to your child''s computer, then right-click Install.cmd and choose "Run as administrator".'
