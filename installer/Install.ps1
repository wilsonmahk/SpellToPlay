#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installs Spell to Play and its watchdog service on this computer. Run from an administrator account.

.DESCRIPTION
    - Copies the app to C:\Program Files\SpellToPlay (your child cannot change it there).
    - Creates C:\ProgramData\SpellToPlay for words, settings, pictures, the timer and the PIN.
      Only administrators and the watchdog service can change it; other users can only read it.
    - Saves your parent PIN (as a secure hash, never as plain text).
    - Installs the "Spell to Play watchdog" service, which starts the app when your child signs in
      and restarts it if it is closed. It does not block Task Manager, Ctrl+Alt+Delete or sign-out.
    Running it again updates the app and keeps your words, settings and pictures.
#>

$ErrorActionPreference = 'Stop'
$serviceName = 'SpellToPlayWatchdog'
$source = Join-Path $PSScriptRoot 'App'
$installDir = Join-Path $env:ProgramFiles 'SpellToPlay'
$dataDir = Join-Path $env:ProgramData 'SpellToPlay'
$appExe = Join-Path $installDir 'SpellToPlay.exe'
$watchdogExe = Join-Path $installDir 'Watchdog\SpellToPlay.Watchdog.exe'

Write-Host ''
Write-Host '=== Spell to Play setup ===' -ForegroundColor Cyan
Write-Host ''

if (-not (Test-Path (Join-Path $source 'SpellToPlay.exe'))) {
    throw 'The App folder is missing. Run Install.cmd from inside the Spell to Play package folder.'
}

# --- 1. Which account(s) does your child use? ---
$accounts = @(Get-LocalUser | Where-Object Enabled | Sort-Object Name)
if ($accounts.Count -eq 0) { throw 'No Windows accounts were found on this computer.' }

$adminSids = @()
try {
    $adminSids = @(Get-LocalGroupMember -SID 'S-1-5-32-544' -ErrorAction Stop | ForEach-Object { $_.SID.Value })
}
catch {
    Write-Warning 'Could not read the list of administrators. Please make sure your child uses a standard account.'
}

Write-Host 'Windows accounts on this computer:'
for ($i = 0; $i -lt $accounts.Count; $i++) {
    $a = $accounts[$i]
    $notes = @()
    if ($a.FullName) { $notes += $a.FullName }
    if ($adminSids -contains $a.SID.Value) { $notes += 'administrator' }
    if ($a.Name -eq $env:USERNAME) { $notes += 'you, signed in now' }
    $extra = if ($notes) { "  ($($notes -join ', '))" } else { '' }
    Write-Host ("  {0}. {1}{2}" -f ($i + 1), $a.Name, $extra)
}

do {
    $answer = Read-Host 'Type the number of your child''s account (for two children, e.g. 2,3)'
    $picked = @($answer -split '[,\s]+' | Where-Object { $_ } | ForEach-Object {
        $n = 0
        if ([int]::TryParse($_, [ref]$n) -and $n -ge 1 -and $n -le $accounts.Count) { $accounts[$n - 1] } else { $null }
    })
    $valid = $picked.Count -gt 0 -and ($picked -notcontains $null)
    if (-not $valid) { Write-Warning "Please type one or more numbers from 1 to $($accounts.Count)." }
} until ($valid)
$children = @($picked | Sort-Object Name -Unique)

foreach ($c in $children) {
    if ($c.Name -eq $env:USERNAME) {
        Write-Warning "'$($c.Name)' is the account you are using now. Spell to Play will also run when you sign in."
        Write-Warning 'To use the computer yourself: Parent button > your PIN > Exit. It stays closed until you sign out.'
        if ($adminSids -contains $c.SID.Value) {
            Write-Warning 'This is an administrator account, so anyone using it could stop the watchdog.'
            Write-Warning 'Lock the computer (Windows key + L) whenever you leave it signed in.'
        }
        if ((Read-Host 'Include this account? (y/n)') -ne 'y') { exit 1 }
    }
    elseif ($adminSids -contains $c.SID.Value) {
        Write-Warning "'$($c.Name)' is an administrator, so they could stop the watchdog."
        Write-Warning 'Make it a standard account (Settings > Accounts > Other users > Change account type).'
        if ((Read-Host 'Continue anyway? (y/n)') -ne 'y') { exit 1 }
    }
}
$childNames = @($children | ForEach-Object { $_.Name })
Write-Host "Spell to Play will look after: $($childNames -join ', ')"

# --- 2. Parent PIN ---
do {
    $first = [Net.NetworkCredential]::new('', (Read-Host 'Choose a parent PIN (4 to 8 digits)' -AsSecureString)).Password
    $second = [Net.NetworkCredential]::new('', (Read-Host 'Type the PIN again' -AsSecureString)).Password
    $pinOk = ($first -match '^\d{4,8}$') -and ($first -eq $second)
    if (-not $pinOk) { Write-Warning 'The PINs must match and be 4 to 8 digits. Please try again.' }
} until ($pinOk)

# --- 3. Stop anything already running so files can be replaced ---
$service = Get-Service $serviceName -ErrorAction SilentlyContinue
if ($service) {
    Write-Host 'Stopping the existing watchdog...'
    Stop-Service $serviceName -Force -ErrorAction SilentlyContinue
    sc.exe config $serviceName start= auto | Out-Null
    if ($LASTEXITCODE -eq 1072) {
        Write-Warning 'An earlier uninstall has not finished yet. Restart the computer, then run Install.cmd again.'
        exit 1
    }
}

# The watchdog first (or it would restart the app), then the app.
Get-Process SpellToPlay.Watchdog -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Get-Process SpellToPlay -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
if (@(Get-Process SpellToPlay, SpellToPlay.Watchdog -ErrorAction SilentlyContinue).Count -gt 0) {
    Write-Warning 'Spell to Play is still running. Restart the computer, then run Install.cmd again.'
    exit 1
}

# --- 4. Copy the app to Program Files ---
Write-Host "Copying Spell to Play to $installDir..."
New-Item -ItemType Directory -Force $installDir | Out-Null
robocopy $source $installDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying the files failed (robocopy code $LASTEXITCODE)." }

# --- 5. Protected data folder: administrators and the service can change it, everyone else can only read ---
Write-Host "Setting up $dataDir..."
New-Item -ItemType Directory -Force $dataDir, (Join-Path $dataDir 'timers'), (Join-Path $dataDir 'Images'), (Join-Path $dataDir 'Signs') | Out-Null
# Files left by an earlier install belong to SYSTEM: take ownership and clear read-only so they can be updated.
takeown /F $dataDir /R /A /D Y 2>&1 | Out-Null
attrib -R "$dataDir\*" /S /D 2>&1 | Out-Null
icacls $dataDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-32-545:(OI)(CI)RX' /T /Q | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Setting folder permissions failed.' }

# --- 6. Words and settings: keep existing ones, else bring over your child's, else use the defaults ---
$oldData = $null
$backupDir = Join-Path $PSScriptRoot 'Backup'   # made by Reset.cmd
if (Test-Path (Join-Path $backupDir 'words.json')) { $oldData = $backupDir }
foreach ($c in $children) {
    if ($oldData) { break }
    $profilePath = (Get-CimInstance Win32_UserProfile | Where-Object SID -eq $c.SID.Value | Select-Object -First 1).LocalPath
    $candidate = if ($profilePath) { Join-Path $profilePath 'AppData\Local\SpellToPlay' } else { $null }
    if ($candidate -and (Test-Path (Join-Path $candidate 'words.json'))) { $oldData = $candidate; break }
}
foreach ($file in 'words.json', 'settings.json') {
    $target = Join-Path $dataDir $file
    if (Test-Path $target) { continue }
    $old = if ($oldData) { Join-Path $oldData $file } else { $null }
    if ($old -and (Test-Path $old)) {
        Copy-Item $old $target
        Write-Host "  Kept your existing $file"
    }
    else {
        Copy-Item (Join-Path $installDir "Data\$file") $target
    }
}
# The list of app words already offered travels with the words, so deleted words do not come back.
$offered = 'offered-words.json'
if ($oldData -and (Test-Path (Join-Path $oldData $offered)) -and -not (Test-Path (Join-Path $dataDir $offered))) {
    Copy-Item (Join-Path $oldData $offered) $dataDir
}
foreach ($folder in 'Images', 'Signs') {
    if ($oldData -and (Test-Path (Join-Path $oldData $folder))) {
        Copy-Item (Join-Path $oldData "$folder\*") (Join-Path $dataDir $folder) -Force -ErrorAction SilentlyContinue
    }
}

# Which users the watchdog looks after. Its presence also switches the app into protected mode.
$configPath = Join-Path $dataDir 'protected.json'
$configJson = [ordered]@{ watchedUsers = $childNames; appPath = $appExe } | ConvertTo-Json
try {
    if (Test-Path $configPath) { Remove-Item $configPath -Force }
    [IO.File]::WriteAllText($configPath, $configJson)
}
catch {
    Write-Warning "Could not write $configPath : $($_.Exception.Message)"
    Write-Host 'Details for troubleshooting:'
    Write-Host "  Running as: $([Security.Principal.WindowsIdentity]::GetCurrent().Name)"
    Write-Host "  Still running: $((Get-Process SpellToPlay, SpellToPlay.Watchdog -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name) ($($_.Id))" }) -join ', ')"
    icacls $dataDir
    if (Test-Path $configPath) { icacls $configPath }
    throw 'Setup could not finish. Restart the computer and run Install.cmd again. If it fails again, send the details above.'
}

# --- 7. Save the PIN (sent on standard input, so it never appears on a command line) ---
$first | & $watchdogExe set-pin
if ($LASTEXITCODE -ne 0) { throw 'Saving the PIN failed.' }
Remove-Variable first, second

# --- 8. Remove the old per-user start-up entry, if your child is signed in (the watchdog replaces it) ---
foreach ($c in $children) {
    $runKey = "Registry::HKEY_USERS\$($c.SID.Value)\Software\Microsoft\Windows\CurrentVersion\Run"
    if (Test-Path $runKey) {
        Remove-ItemProperty -Path $runKey -Name 'SpellToPlay' -ErrorAction SilentlyContinue
    }
}

# --- 9. Install and start the watchdog service ---
if (-not $service) {
    New-Service -Name $serviceName -BinaryPathName "`"$watchdogExe`"" -DisplayName 'Spell to Play watchdog' `
        -Description 'Starts Spell to Play when the chosen child account signs in, and restarts it if it is closed.' `
        -StartupType Automatic | Out-Null
}
sc.exe failure $serviceName reset= 86400 actions= restart/5000/restart/5000/restart/5000 | Out-Null
Start-Service $serviceName

Write-Host ''
Write-Host 'Spell to Play is installed.' -ForegroundColor Green
Write-Host "  - It will start automatically when $($childNames -join ' or ') signs in."
Write-Host '  - Use the Parent button (padlock) and your PIN to change words, settings or to exit.'
Write-Host '  - To remove it later, run Uninstall.cmd as administrator.'
Write-Host ''
