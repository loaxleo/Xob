<#
    Ipmok - Clean up C:
    Fast and always with an end: only deletes files directly, starts no long Windows tools.
    A step gets at most $StepSeconds; what is left then is done next time. Cancel works at any moment.
    Not in here on purpose: the component store (DISM) and Disk Cleanup (cleanmgr). They took longer
    than everything else together and could hang; Windows cleans the component store by itself.

    -Auto       from the app: runs without questions
    -Scheduled  started by the monthly reminder task: only asks when a cleanup is due
    -Progress   no window: progress goes to the app (see Lang.ps1)
#>
param(
    [switch]$Auto,
    [switch]$Confirmed,   # internal: confirmation already given
    [switch]$Scheduled,
    [switch]$Progress,
    [string]$Answers = ''
)

. (Join-Path $PSScriptRoot 'Lang.ps1')

$IntervalDays = 28
$StepSeconds  = 60
$TotalSteps   = 6
$SysDrive     = $env:SystemDrive
$Sys32        = "$env:WINDIR\System32"
$SecureDir    = Join-Path $env:ProgramData 'Etsik'      # admin-only folder
$StateFile    = Join-Path $SecureDir 'last-cleanup.txt'
$LogFile      = Join-Path $SecureDir ("logs\cleanup_{0:yyyyMMdd_HHmm}.log" -f (Get-Date))
$PsExe        = "$Sys32\WindowsPowerShell\v1.0\powershell.exe"
$AppExe       = Join-Path $env:LOCALAPPDATA 'Programs\Xob\etsik\etsik.exe'

function Get-FreeSpaceGB { [math]::Round((New-Object IO.DriveInfo $SysDrive).AvailableFreeSpace / 1GB, 2) }

function Set-LastRun {
    New-Item -ItemType Directory -Path $SecureDir -Force -ErrorAction SilentlyContinue | Out-Null
    (Get-Date).ToString('o') | Set-Content -LiteralPath $StateFile -ErrorAction SilentlyContinue
}

# ==============================================================================
# REMINDER (monthly task) & ADMIN RIGHTS
# ==============================================================================
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 3 }   # always started elevated

if ($Scheduled) {
    # Only ask when the last cleanup is long enough ago; a missed date (PC was off) is caught up at the next start.
    $last = [datetime]::MinValue
    try { $last = [datetime]::Parse((Get-Content -LiteralPath $StateFile -ErrorAction Stop | Select-Object -First 1)) } catch { }
    if ((Get-Date) -lt $last.AddDays($IntervalDays)) { exit }
    $culture  = [Globalization.CultureInfo]::GetCultureInfo($(if ($script:LangCode -eq 'en') { 'en-US' } else { 'de-DE' }))
    $lastText = if ($last -eq [datetime]::MinValue) { T 'cl.never' } else { $last.ToString('d', $culture) }

    Add-Type -AssemblyName System.Windows.Forms
    $owner  = New-Object System.Windows.Forms.Form -Property @{ TopMost = $true }   # never behind other windows
    $answer = [System.Windows.Forms.MessageBox]::Show($owner, (T 'cl.reminder' $lastText $SysDrive (Get-FreeSpaceGB) $IntervalDays), "Ipmok - $(T 'cl.title')", 'YesNoCancel', 'Question')
    $owner.Dispose()
    if ($answer -eq 'Cancel') { Set-LastRun }
    if ($answer -ne 'Yes') { exit }

    # continue without a window and open the app (via Explorer -> as the normal user), which shows the progress
    Start-Process -FilePath $PsExe -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$PSCommandPath`" -Auto -Confirmed -Progress"
    if (Test-Path -LiteralPath $AppExe) { Start-Process -FilePath "$env:WINDIR\explorer.exe" -ArgumentList "`"$AppExe`"" }
    exit
}

# ==============================================================================
# HELPERS
# ==============================================================================
$Clock     = [Diagnostics.Stopwatch]::StartNew()
$LastLook  = 0
$StepEnd   = [long]0
$Restart   = @()      # services that were running and must run again

function Write-Log([string]$Text) {
    try { [IO.File]::AppendAllText($LogFile, ("{0,6:N1} s  {1}`r`n" -f $Clock.Elapsed.TotalSeconds, $Text)) } catch { }
}

# looks for "cancel" a few times per second; false when the time of this step is over
function Test-GoOn {
    $ms = $Clock.ElapsedMilliseconds
    if ($ms - $script:LastLook -ge 250) {
        $script:LastLook = $ms
        if (Test-Cancel) { throw 'ipmok-cancel' }
    }
    return ($ms -lt $script:StepEnd)
}

# starts a Windows tool without a window; it never runs longer than $Seconds
function Invoke-Tool([string]$Exe, [string]$Arguments, [int]$Seconds) {
    $psi = New-Object Diagnostics.ProcessStartInfo $Exe, $Arguments
    $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $p = [Diagnostics.Process]::Start($psi)
    $end = $Clock.ElapsedMilliseconds + 1000 * $Seconds
    try {
        while (-not $p.WaitForExit(200)) {
            if (-not (Test-GoOn) -or $Clock.ElapsedMilliseconds -gt $end) { Write-Log "stopped (time): $Exe $Arguments"; return $false }
        }
        return ($p.ExitCode -eq 0)
    } finally {
        if (-not $p.HasExited) { try { $p.Kill() } catch { } }
        $p.Dispose()
    }
}

# Deletes the contents of a folder, file by file: locked files are skipped, junctions and
# symlinks are NEVER followed. $OlderThanDays 1 = only files older than 24 h (running installers).
function Remove-Contents([string]$Path, [int]$OlderThanDays = 0) {
    if (-not [IO.Directory]::Exists($Path)) { return }
    if ([IO.File]::GetAttributes($Path) -band [IO.FileAttributes]::ReparsePoint) { return }
    $t0 = $Clock.ElapsedMilliseconds
    $cutoff  = [datetime]::UtcNow.AddDays(-$OlderThanDays)
    $bytes = [long]0; $count = 0; $skipped = 0; $inTime = $true
    $todo = New-Object 'Collections.Generic.Stack[string]'
    $dirs = New-Object 'Collections.Generic.List[string]'
    $todo.Push($Path)
    while ($inTime -and $todo.Count) {
        $here = $todo.Pop()
        try { $entries = (New-Object IO.DirectoryInfo $here).GetFileSystemInfos() } catch { $skipped++; continue }
        foreach ($e in $entries) {
            if (-not (Test-GoOn)) { $inTime = $false; break }
            if ($e.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            if ($e -is [IO.DirectoryInfo]) {
                $todo.Push($e.FullName)
                if ($e.LastWriteTimeUtc -lt $cutoff) { $dirs.Add($e.FullName) }
                continue
            }
            if ($e.LastWriteTimeUtc -ge $cutoff) { continue }
            try {
                $size = $e.Length
                if ($e.Attributes -band [IO.FileAttributes]::ReadOnly) { $e.Attributes = 'Normal' }
                $e.Delete(); $bytes += $size; $count++
            } catch { $skipped++ }
        }
    }
    # empty folders from the inside out; Delete($d, $false) refuses folders that are not empty
    for ($i = $dirs.Count - 1; $i -ge 0 -and (Test-GoOn); $i--) { try { [IO.Directory]::Delete($dirs[$i], $false) } catch { } }
    Write-Log ("{0:N0} MB, {1} files, {2} skipped, {3:N1} s{4}: {5}" -f ($bytes / 1MB), $count, $skipped, (($Clock.ElapsedMilliseconds - $t0) / 1000), $(if ($inTime) { '' } else { ' (time is over)' }), $Path)
}

function Test-PlainFolder([string]$Path) {
    # exists and is not redirected (junction/symlink) anywhere below the user profile -
    # this script runs elevated and must not be led to another place
    if (-not [IO.Directory]::Exists($Path)) { return $false }
    $p = $Path
    while ($p -and $p.Length -gt $env:USERPROFILE.Length) {
        try { if ([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint) { return $false } } catch { return $false }
        $p = Split-Path $p -Parent
    }
    return $true
}

# cache folders in the user profile; skipped while one of the programs is running
function Clear-UserCache([string[]]$Paths, [string[]]$Processes = @(), [int]$OlderThanDays = 0) {
    $there = @($Paths | Where-Object { Test-PlainFolder $_ })
    if (-not $there) { return }
    if ($Processes -and (Get-Process -Name $Processes -ErrorAction SilentlyContinue)) { Write-Log "is running, skipped: $($Processes[0])"; return }
    foreach ($p in $there) { Remove-Contents $p $OlderThanDays }
}

function Stop-ServiceFor([string]$Name) {
    # true when the service stands still; never waits longer than 15 s
    $s = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if (-not $s -or $s.Status -eq 'Stopped') { return $true }
    $script:Restart += $Name
    Invoke-Tool "$Sys32\sc.exe" "stop $Name" 5 | Out-Null
    for ($i = 0; $i -lt 60; $i++) {
        $s.Refresh(); if ($s.Status -eq 'Stopped') { return $true }
        if (-not (Test-GoOn)) { break }
        Start-Sleep -Milliseconds 250
    }
    Write-Log "service does not stop: $Name"
    return $false
}

function Restore-Services {
    foreach ($n in $script:Restart) { try { Start-Process "$Sys32\sc.exe" "start $n" -WindowStyle Hidden } catch { } }
    $script:Restart = @()
}

function Remove-OldInstallers {
    # Installers that apps leave behind after updating themselves, older than 7 days.
    # An update that is still waiting to be installed is never touched.
    $old = (Get-Date).AddDays(-7)
    $found = @()

    # Electron apps: %LOCALAPPDATA%\<app>-updater\installer.exe (waiting updates sit in "pending")
    foreach ($d in (Get-ChildItem -LiteralPath $env:LOCALAPPDATA -Filter '*-updater' -Directory -ErrorAction SilentlyContinue)) {
        if (-not (Test-PlainFolder $d.FullName)) { continue }
        if (Test-Path -LiteralPath (Join-Path $d.FullName 'pending\update-info.json')) { continue }
        $found += Get-Item -LiteralPath (Join-Path $d.FullName 'installer.exe') -ErrorAction SilentlyContinue
    }

    # PowerToys: only installers that are not newer than the installed version
    $dir = Join-Path $env:LOCALAPPDATA 'Microsoft\PowerToys\Updates'
    $exe = @("$env:LOCALAPPDATA\PowerToys\PowerToys.exe", "$env:ProgramFiles\PowerToys\PowerToys.exe") |
           Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($exe -and (Test-PlainFolder $dir)) {
        $vi = (Get-Item -LiteralPath $exe).VersionInfo
        $installed = [version]('{0}.{1}.{2}.{3}' -f $vi.FileMajorPart, $vi.FileMinorPart, $vi.FileBuildPart, $vi.FilePrivatePart)
        foreach ($f in (Get-ChildItem -LiteralPath $dir -Filter 'powertoys*setup-*.exe' -File -ErrorAction SilentlyContinue)) {
            if ($f.Name -notmatch '-(\d+\.\d+\.\d+)(\.\d+)?-') { continue }
            $v = [version]($Matches[1] + $(if ($Matches[2]) { $Matches[2] } else { '.0' }))
            if ($v -le $installed) { $found += $f }
        }
    }

    foreach ($f in $found) {
        if (-not $f -or $f.LastWriteTime -ge $old -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue }
        $mb = $f.Length / 1MB
        try { $f.Delete(); Write-Log ("{0:N0} MB: {1}" -f $mb, $f.FullName) } catch { Write-Log "locked: $($f.FullName)" }
    }
}

# one step of the app's scale; an error only ends this step, not the cleanup
$script:StepNo = 0
function Step([string]$Text, [scriptblock]$Do) {
    $script:StepNo++
    $script:LastLook = 0
    $script:StepEnd = [long]::MaxValue
    Test-GoOn | Out-Null
    $script:StepEnd = $Clock.ElapsedMilliseconds + 1000 * $StepSeconds
    Send-Progress 'STEP' $script:StepNo $TotalSteps $Text
    Write-Log "--- $Text"
    try { & $Do } catch {
        if ("$_" -eq 'ipmok-cancel') { throw }
        Write-Log "ERROR: $_ $($_.InvocationInfo.PositionMessage)"
    }
}

# ==============================================================================
# CLEANUP
# ==============================================================================
if ($Progress) { Start-Progress (Join-Path $SecureDir 'progress\cleanup.txt') $Answers }
New-Item -ItemType Directory -Path (Split-Path $LogFile) -Force -ErrorAction SilentlyContinue | Out-Null
try { (Get-Process -Id $PID).PriorityClass = 'Normal' } catch { }   # started by a task: Windows would slow it down

$local = $env:LOCALAPPDATA
$low   = "$env:USERPROFILE\AppData\LocalLow"
$start = Get-FreeSpaceGB
Write-Log "$([Security.Principal.WindowsIdentity]::GetCurrent().Name), free: $start GB"

try {
    Step (T 'cl.s.temp') {
        Remove-Contents "$env:WINDIR\Temp" 1
        Remove-Contents ([IO.Path]::GetFullPath($env:TEMP)) 1
        Clear-UserCache "$local\CrashDumps"
        # Prefetch is deliberately NOT deleted: hardly any space, and apps start slower until Windows rebuilds it.
    }

    Step (T 'cl.s.bin') {
        Invoke-Tool $PsExe '-NoProfile -NonInteractive -Command "Clear-RecycleBin -Force -ErrorAction SilentlyContinue"' $StepSeconds | Out-Null
    }

    Step (T 'cl.s.caches') {
        Clear-UserCache @("$local\NVIDIA\DXCache", "$local\NVIDIA\GLCache", "$low\NVIDIA\PerDriverVersion\DXCache",
            "$local\AMD\DxCache", "$local\AMD\DxcCache", "$local\AMD\VkCache", "$local\AMD\GLCache",
            "$low\Intel\ShaderCache", "$local\D3DSCache")
        # Windows Update: only when both services really stand still, otherwise an update is being loaded
        $still = (Stop-ServiceFor 'wuauserv') -and (Stop-ServiceFor 'bits')
        if ($still) { Remove-Contents "$env:WINDIR\SoftwareDistribution\Download" }
        Restore-Services
        # Delivery optimization: official cmdlet instead of deleting the folder (the service keeps files open)
        Invoke-Tool $PsExe '-NoProfile -NonInteractive -Command "Delete-DeliveryOptimizationCache -Force -ErrorAction SilentlyContinue"' 20 | Out-Null
    }

    Step (T 'cl.s.browser') {
        foreach ($b in @(
            @('msedge',  "$local\Microsoft\Edge\User Data"),
            @('chrome',  "$local\Google\Chrome\User Data"),
            @('brave',   "$local\BraveSoftware\Brave-Browser\User Data"),
            @('vivaldi', "$local\Vivaldi\User Data"))) {
            # profiles: "Default", "Profile 1", ...; logins and history are not in these folders
            $caches = foreach ($d in (Get-ChildItem -LiteralPath $b[1] -Directory -ErrorAction SilentlyContinue)) {
                if ($d.Name -eq 'Default' -or $d.Name -like 'Profile *') { foreach ($s in 'Cache', 'Code Cache', 'GPUCache') { Join-Path $d.FullName $s } }
            }
            if ($caches) { Clear-UserCache $caches $b[0] }
        }
        $caches = Get-ChildItem -LiteralPath "$local\Mozilla\Firefox\Profiles" -Directory -ErrorAction SilentlyContinue | ForEach-Object { Join-Path $_.FullName 'cache2' }
        if ($caches) { Clear-UserCache $caches 'firefox' }
    }

    Step (T 'cl.s.apps') {
        # All of this is rebuilt or downloaded again when needed; settings, boards and projects stay
        $spotify = @("$local\Spotify\Data") + @(Get-ChildItem -LiteralPath "$local\Packages" -Filter 'SpotifyAB.SpotifyMusic*' -Directory -ErrorAction SilentlyContinue |
            ForEach-Object { Join-Path $_.FullName 'LocalCache\Spotify\Data' })
        Clear-UserCache $spotify 'Spotify'
        Clear-UserCache "$local\pip\cache" @('pip', 'python')
        Clear-UserCache "$local\npm-cache\_cacache" 'node'
        Clear-UserCache "$local\Microsoft\vscode-cpptools\ipch" @('Code', 'Code - Insiders', 'VSCodium', 'cpptools')
        Clear-UserCache @("$local\Arduino15\staging\packages", "$local\Arduino15\staging\libraries") @('Arduino IDE', 'arduino', 'arduino-cli')
        Clear-UserCache "$env:APPDATA\BambuStudio\log" 'bambu-studio' 7
        Remove-OldInstallers
    }

    Step (T 'cl.s.windows') {
        # what Disk Cleanup deleted and is worth it: error reports, memory dumps, Internet cache of Windows
        foreach ($r in "$env:ProgramData\Microsoft\Windows\WER", "$local\Microsoft\Windows\WER") {
            foreach ($s in 'ReportArchive', 'ReportQueue', 'Temp') { Remove-Contents "$r\$s" 1 }
        }
        foreach ($d in 'Minidump', 'LiveKernelReports') { Remove-Contents "$env:WINDIR\$d" 1 }
        $dump = New-Object IO.FileInfo "$env:WINDIR\MEMORY.DMP"
        if ($dump.Exists -and $dump.LastWriteTimeUtc -lt [datetime]::UtcNow.AddDays(-1)) { try { $dump.Delete() } catch { } }
        Clear-UserCache "$local\Microsoft\Windows\INetCache\IE"

        # restore points: at most 5 % of the drive
        Invoke-Tool "$Sys32\vssadmin.exe" "resize shadowstorage /for=$SysDrive /on=$SysDrive /maxsize=5%" 20 | Out-Null

        # Storage Sense: weekly, never touches Downloads
        $ss = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'
        if (-not (Test-Path $ss)) { New-Item -Path $ss -Force | Out-Null }
        #   on, weekly, temporary app files, recycle bin after 30 days, Downloads never
        foreach ($v in @('01', 1), @('2048', 7), @('04', 1), @('08', 1), @('256', 30), @('32', 0)) { Set-ItemProperty -Path $ss -Name $v[0] -Value $v[1] -Type DWord }
    }

    $free = Get-FreeSpaceGB
    $freed = [math]::Round($free - $start, 2)
    Set-LastRun
    Write-Log "done, freed: $freed GB"
    Send-Progress 'DONE' "freed=$freed" "free=$free"   # "$x" always writes 1.23 (not 1,23)
} catch {
    if ("$_" -eq 'ipmok-cancel') {
        $free = Get-FreeSpaceGB
        Write-Log 'cancelled'
        Send-Progress 'DONE' 'cancelled=1' "freed=$([math]::Round($free - $start, 2))" "free=$free"
    } else {
        Write-Log "ERROR: $_"
        Send-Progress 'ERROR' "$_"
    }
} finally {
    Restore-Services
}
