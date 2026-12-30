#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Clears away every part of Spell to Play, even after an install or uninstall that did not finish.

.DESCRIPTION
    - Stops and removes the watchdog service, and stops Spell to Play.
    - Backs up your words, settings and pictures into the Backup folder next to this script
      (Install.cmd uses that backup automatically next time).
    - Removes C:\Program Files\SpellToPlay and C:\ProgramData\SpellToPlay.
    - If anything still cannot be removed, shows which program is using it.
#>

$ErrorActionPreference = 'Continue'
$serviceName = 'SpellToPlayWatchdog'
$installDir = Join-Path $env:ProgramFiles 'SpellToPlay'
$dataDir = Join-Path $env:ProgramData 'SpellToPlay'
$backupDir = Join-Path $PSScriptRoot 'Backup'
$restartNeeded = $false

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class FileUsers
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RmUniqueProcess { public int ProcessId; public System.Runtime.InteropServices.ComTypes.FILETIME StartTime; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RmProcessInfo
    {
        public RmUniqueProcess Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string ServiceShortName;
        public int ApplicationType;
        public uint AppStatus;
        public uint SessionId;
        [MarshalAs(UnmanagedType.Bool)] public bool Restartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint handle, int flags, StringBuilder sessionKey);
    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint handle);
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(uint handle, uint fileCount, string[] files, uint appCount, IntPtr apps, uint serviceCount, string[] services);
    [DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(uint handle, out uint needed, ref uint count, [In, Out] RmProcessInfo[] info, ref uint rebootReasons);

    /// <summary>The programs that have this file open, using Windows' Restart Manager.</summary>
    public static string[] Of(string path)
    {
        var result = new List<string>();
        uint handle;
        if (RmStartSession(out handle, 0, new StringBuilder(64)) != 0) return result.ToArray();
        try
        {
            if (RmRegisterResources(handle, 1, new[] { path }, 0, IntPtr.Zero, 0, null) != 0) return result.ToArray();
            uint needed, count = 0, reasons = 0;
            if (RmGetList(handle, out needed, ref count, null, ref reasons) == 234 && needed > 0)
            {
                var info = new RmProcessInfo[needed];
                count = needed;
                if (RmGetList(handle, out needed, ref count, info, ref reasons) == 0)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var name = string.IsNullOrEmpty(info[i].ServiceShortName) ? info[i].AppName : info[i].AppName + " / service " + info[i].ServiceShortName;
                        result.Add(name + " (process " + info[i].Process.ProcessId + ", session " + info[i].SessionId + ")");
                    }
                }
            }
        }
        finally
        {
            RmEndSession(handle);
        }
        return result.ToArray();
    }
}
'@

Write-Host ''
Write-Host '=== Reset Spell to Play ===' -ForegroundColor Cyan

# --- 1. The watchdog service: no automatic restarts, stop it, remove it ---
if (Get-Service $serviceName -ErrorAction SilentlyContinue) {
    Write-Host 'Removing the watchdog service...'
    sc.exe failure $serviceName reset= 0 actions= '""' | Out-Null
    sc.exe config $serviceName start= disabled | Out-Null
    Stop-Service $serviceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $serviceName | Out-Null
    if ($LASTEXITCODE -eq 1072) {
        Write-Host '  It is already waiting to be removed; a restart will finish that.'
        $restartNeeded = $true
    }
}

# --- 2. Stop the programs, in every account ---
Get-Process SpellToPlay.Watchdog -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Get-Process SpellToPlay -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
$running = @(Get-Process SpellToPlay, SpellToPlay.Watchdog -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Warning "Still running: $(($running | ForEach-Object { "$($_.Name) (process $($_.Id))" }) -join ', ')"
    $restartNeeded = $true
}

# --- 3. Back up words, settings and pictures ---
if (Test-Path $dataDir) {
    Write-Host "Taking ownership of $dataDir..."
    takeown /F $dataDir /R /A /D Y 2>&1 | Out-Null
    icacls $dataDir /reset /T /C /Q 2>&1 | Out-Null
    icacls $dataDir /grant '*S-1-5-32-544:(OI)(CI)F' /T /C /Q 2>&1 | Out-Null
    attrib -R -S -H "$dataDir\*" /S /D 2>&1 | Out-Null

    $toSave = @('words.json', 'settings.json', 'offered-words.json') | Where-Object { Test-Path (Join-Path $dataDir $_) }
    $folders = @('Images', 'Signs') | Where-Object { Test-Path (Join-Path $dataDir $_) }
    if ($toSave -or $folders) {
        New-Item -ItemType Directory -Force $backupDir | Out-Null
        foreach ($file in $toSave) { Copy-Item (Join-Path $dataDir $file) $backupDir -Force -ErrorAction SilentlyContinue }
        foreach ($folder in $folders) {
            New-Item -ItemType Directory -Force (Join-Path $backupDir $folder) | Out-Null
            Copy-Item (Join-Path $dataDir "$folder\*") (Join-Path $backupDir $folder) -Force -ErrorAction SilentlyContinue
        }
        Write-Host "Backed up your words, settings, pictures and signs to $backupDir"
    }
}

# --- 4. Remove the folders ---
foreach ($dir in $installDir, $dataDir) {
    if (Test-Path $dir) {
        Write-Host "Removing $dir..."
        Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# --- 5. Report anything left, and who is using it ---
$left = @(foreach ($dir in $installDir, $dataDir) { if (Test-Path $dir) { Get-ChildItem $dir -Recurse -Force -File -ErrorAction SilentlyContinue } })
$foldersLeft = @($installDir, $dataDir | Where-Object { Test-Path $_ })

Write-Host ''
if ($foldersLeft.Count -eq 0) {
    Write-Host 'Spell to Play has been cleared away.' -ForegroundColor Green
    if ($restartNeeded) { Write-Host 'Please restart the computer before installing again.' }
    else { Write-Host 'You can now run Install.cmd as administrator.' }
}
else {
    Write-Warning 'Some items could not be removed:'
    foreach ($file in $left | Select-Object -First 15) {
        $users = [FileUsers]::Of($file.FullName)
        $who = if ($users.Count -gt 0) { "in use by: $($users -join '; ')" } else { 'not in use by any program' }
        Write-Host "  $($file.FullName)  ->  $who"
    }
    if ($left.Count -eq 0) { Write-Host "  (empty folders) $($foldersLeft -join ', ')" }
    Write-Host ''
    Write-Host 'Permissions on what is left:'
    foreach ($item in @($foldersLeft) + @($left | Select-Object -First 2 | ForEach-Object FullName)) { icacls $item }
    Write-Host ''
    Write-Host 'Please restart the computer and run Reset.cmd again. If items are still left, send everything shown above.'
}
Write-Host ''
