<#
    Xob - install, update and uninstall. Runs without a window and asks nothing:
    Install:   double-click "Install.cmd" - Xob opens at the end, that is the confirmation
    Update:    started by Xob (-Update), keeps everything
    Uninstall: Windows Settings > Apps > Xob > Uninstall
    Installed Ipmok and Xifez move in: settings, battery history, times, sites, tasks.
    A new install turns nothing on - Xob asks at the first start what you want.
#>
param(
    [switch]$Uninstall,
    [switch]$Update,
    [string]$CleanupFolder = ''   # -Update: downloaded release folder to delete afterwards
)

$SourceDir   = $PSScriptRoot
$AppName     = 'Xob'
$AppVersion  = [regex]::Match((Get-Content -LiteralPath (Join-Path $SourceDir 'Version.cs') -Raw -ErrorAction SilentlyContinue), 'const string Version = "([0-9.]+)"').Groups[1].Value
$InstallDir  = Join-Path $env:LOCALAPPDATA "Programs\$AppName"
$DataDir     = Join-Path $env:LOCALAPPDATA $AppName
$IpmokDir    = Join-Path $InstallDir 'etsik'
$Exe         = Join-Path $InstallDir 'xob.exe'
$IpmokExe    = Join-Path $IpmokDir 'etsik.exe'
$UninstKey   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Xob'
$RunKey      = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$Programs    = [Environment]::GetFolderPath('Programs')
$Desktop     = [Environment]::GetFolderPath('Desktop')
$StartLink   = Join-Path $Programs "$AppName.lnk"
$DesktopLink = Join-Path $Desktop "$AppName.lnk"
$HotkeyLinks = @('Ipmok Fokusmodus (*).lnk', 'Ipmok Focus mode (*).lnk', 'Etsik Fokusmodus (*).lnk', 'Etsik Focus mode (*).lnk' | ForEach-Object { Get-ChildItem -Path $Programs -Filter $_ -ErrorAction SilentlyContinue } | ForEach-Object { $_.FullName })   # the shortcut can be changed in Xob
$PsExe       = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
$IpmokState  = Join-Path $env:LOCALAPPDATA 'Etsik'   # Ipmok was called Etsik: data folder and admin tasks keep that name
$IpmokSecure = Join-Path $env:ProgramData 'Etsik'
$CleanupTask = 'Etsik - Cleanup'
$UpdateTask  = 'Etsik - App updates'

# the apps on their own, before Xob
$Old = @{
    IpmokDir  = Join-Path $env:LOCALAPPDATA 'Programs\Etsik'   # Ipmok on its own, under its first name
    IpmokKey  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Etsik'
    XifezDir  = Join-Path $env:LOCALAPPDATA 'Programs\Xifez'
    XifezKey  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\loaleoXifez'
    Links     = @((Join-Path $Programs 'Etsik.lnk'), (Join-Path $Desktop 'Etsik.lnk'), (Join-Path $Programs 'Xifez.lnk'), (Join-Path $Desktop 'Xifez.lnk'))
}

$En = (Get-UICulture).TwoLetterISOLanguageName -ne 'de'
function Tx([string]$De, [string]$EnText) { if ($script:En) { $EnText } else { $De } }

# --- Xob's own settings (einstellungen.ini) ----------------------------------------
$SettingsFile = Join-Path $DataDir 'einstellungen.ini'
function Get-XobSetting([string]$Key, [string]$Default = '') {
    try { foreach ($l in (Get-Content -LiteralPath $SettingsFile -Encoding UTF8 -ErrorAction Stop)) { if ($l -match "^$([regex]::Escape($Key))=(.*)$") { return $Matches[1].Trim() } } } catch { }
    return $Default
}
function Set-XobSetting([string]$Key, [string]$Value) {
    $lines = @()
    try { $lines = @(Get-Content -LiteralPath $SettingsFile -Encoding UTF8 -ErrorAction Stop) } catch { }
    $lines = @($lines | Where-Object { $_ -notmatch "^$([regex]::Escape($Key))=" }) + "$Key=$Value"
    New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
    [IO.File]::WriteAllLines($SettingsFile, [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
}
$lang = Get-XobSetting 'sprache' ''
if ($lang) { $En = $lang -eq 'en' }

function Show-Box([string]$Text, [string]$Buttons = 'OK', [string]$Icon = 'Information') {
    if ($env:LOALEO_CI) { Write-Host "[box] $Text"; return 'No' }   # automatic test on GitHub: nobody to click
    Add-Type -AssemblyName System.Windows.Forms
    $owner = New-Object System.Windows.Forms.Form -Property @{ TopMost = $true }
    try { return [System.Windows.Forms.MessageBox]::Show($owner, $Text, $AppName, $Buttons, $Icon) }
    finally { $owner.Dispose() }
}

function Test-TaskExists([string]$Name) { return [bool](Get-ScheduledTask -TaskName $Name -ErrorAction SilentlyContinue) }

function Remove-Retry([string]$Path, [switch]$Recurse) {
    for ($i = 0; $i -lt 10 -and (Test-Path -LiteralPath $Path); $i++) {
        try { Remove-Item -LiteralPath $Path -Force -Recurse:$Recurse -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
    }
}

function Stop-Apps {
    foreach ($n in 'xob', 'etsik', 'Xifez', 'loaleo-pc-tool') {
        Get-Process -Name $n -ErrorAction SilentlyContinue | ForEach-Object {
            $_ | Stop-Process -Force -ErrorAction SilentlyContinue
            try { [void]$_.WaitForExit(5000) } catch { }
        }
    }
    Start-Sleep -Milliseconds 300
}

function Invoke-Admin([string]$Actions) {
    # One admin prompt for all of Ipmok's admin actions
    try {
        Start-Process -FilePath $PsExe -Verb RunAs -Wait -WindowStyle Hidden -ErrorAction Stop `
            -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$IpmokDir\Admin.ps1`" -Actions $Actions" | Out-Null
        return $true
    } catch { return $false }   # admin prompt declined
}

# Compiles on this PC with the C# compiler that comes with Windows (.NET Framework 4)
function Invoke-Csc([string]$Out, [string]$Icon, [string[]]$Extra, [string[]]$Sources) {
    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (-not (Test-Path -LiteralPath "$fw\csc.exe")) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $new = "$Out.new"
    $opt = @('/nologo', '/target:winexe', '/optimize+', '/codepage:65001', "/win32icon:$Icon", "/out:$new", "/lib:$fw\WPF",
             '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
             '/r:Microsoft.CSharp.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll') + $Extra + $Sources
    $said = & "$fw\csc.exe" $opt   # not $out: PowerShell names ignore case
    if ($LASTEXITCODE -ne 0) { throw (@($said | Where-Object { $_ -match 'error' }) | Select-Object -First 1) }
    Remove-Retry $Out
    Move-Item -LiteralPath $new -Destination $Out -Force
}

function Build-Apps {
    $common = @("$InstallDir\Version.cs", "$InstallDir\Zeiten.cs")
    # etsik.exe: Ipmok's background tasks (Wi-Fi rules, cleanup, Ctrl+Alt+M) - opens Xob when started without a task
    Invoke-Csc $IpmokExe "$IpmokDir\etsik.ico" @() (@("$IpmokDir\App.cs") + $common)
    # xob.exe: the window with Ipmok and Xifez inside
    $xifez = 'App.cs', 'Acts.cs', 'Rules.cs', 'Bridge.cs' | ForEach-Object { "$InstallDir\xifez\$_" }
    Invoke-Csc $Exe "$InstallDir\xob.ico" @('/define:XOB', '/main:XobApp.Program', '/r:UIAutomationClient.dll', '/r:UIAutomationTypes.dll', '/r:WindowsBase.dll') `
        (@("$InstallDir\Xob.cs", "$InstallDir\Tasten.cs", "$InstallDir\Palette.cs", "$InstallDir\Symbol.cs", "$IpmokDir\App.cs") + $xifez + $common)
}

function New-Shortcut([string]$Path) {
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut($Path)
    $l.TargetPath = $Exe; $l.Arguments = ''; $l.WorkingDirectory = $InstallDir; $l.IconLocation = "$Exe,0"
    $l.Description = Tx 'Ipmok, Xifez und mehr in einem Fenster' 'Ipmok, Xifez and more in one window'
    $l.Save()
}

function Remove-Later([string]$Folder, [string]$File) {
    # Deletes once this setup (and the Install.cmd window around it) has closed -
    # until then the folder is in use and only its content could be removed.
    $ids = @($PID)
    try {
        $parentId = [int](Get-CimInstance Win32_Process -Filter "ProcessId=$PID" -ErrorAction Stop).ParentProcessId
        $parentProc = Get-Process -Id $parentId -ErrorAction Stop
        if ($parentProc.ProcessName -ieq 'cmd') { $ids += $parentId }
    } catch { }
    $q = { param($s) "'" + ($s -replace "'", "''") + "'" }
    $script = @"
foreach (`$i in @($($ids -join ','))) { try { Wait-Process -Id `$i -Timeout 3600 -ErrorAction Stop } catch { } }
`$folder = $(& $q $Folder); `$zip = $(& $q $File)
# only what came with the download; a folder only when it is empty afterwards
`$own = 'Install.cmd', 'README.md', 'LICENSE', '.gitattributes', '.gitignore', 'src', 'docs', '.github'
for (`$n = 0; `$n -lt 10; `$n++) {
    Start-Sleep -Seconds 1
    if (`$zip) { Remove-Item -LiteralPath `$zip -Force -ErrorAction SilentlyContinue }
    if (`$folder -like (Join-Path `$env:TEMP 'xob-update-*')) { Remove-Item -LiteralPath `$folder -Recurse -Force -ErrorAction SilentlyContinue }   # our own update download
    elseif (`$folder -and (Test-Path -LiteralPath `$folder)) {
        `$inner = @(Get-ChildItem -LiteralPath `$folder -Directory -Force -ErrorAction SilentlyContinue | Where-Object { Test-Path -LiteralPath (Join-Path `$_.FullName 'Install.cmd') })
        foreach (`$d in @(`$inner | ForEach-Object { `$_.FullName }) + `$folder) {
            foreach (`$o in `$own) { Remove-Item -LiteralPath (Join-Path `$d `$o) -Recurse -Force -ErrorAction SilentlyContinue }
            if (-not (Get-ChildItem -LiteralPath `$d -Force -ErrorAction SilentlyContinue)) { Remove-Item -LiteralPath `$d -Force -ErrorAction SilentlyContinue }
        }
    }
    if (-not ((`$zip -and (Test-Path -LiteralPath `$zip)) -or (`$folder -and (Test-Path -LiteralPath `$folder)))) { break }
}
"@
    $enc = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
    Start-Process -FilePath $PsExe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand $enc" `
        -WorkingDirectory $env:TEMP -WindowStyle Hidden
}

function Test-XobZip([string]$Path) {
    # a ZIP of Xob: contains Install.cmd and src/Xob.cs
    try {
        Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop
        $z = [IO.Compression.ZipFile]::OpenRead($Path)
        try {
            $names = @($z.Entries | ForEach-Object { $_.FullName -replace '\\', '/' })
            return [bool](($names -match '(^|/)Install\.cmd$') -and ($names -match '(^|/)src/Xob\.cs$'))
        } finally { $z.Dispose() }
    } catch { return $false }
}

function Get-DownloadToDelete {
    # The extracted folder (with Install.cmd) and the ZIP it came from.
    $root = Split-Path $SourceDir -Parent
    if (-not (Test-Path -LiteralPath (Join-Path $root 'Install.cmd'))) { return $null }
    if (Test-Path -LiteralPath (Join-Path $root '.git')) { return $null }   # a clone of the source: never delete
    $blocked = @($InstallDir, $env:USERPROFILE, [Environment]::GetFolderPath('Desktop'),
                 [Environment]::GetFolderPath('MyDocuments'), (Join-Path $env:USERPROFILE 'Downloads')) |
               Where-Object { $_ } | ForEach-Object { $_.TrimEnd('\') }
    $isBlocked = { param($d) ($d.Length -le 3) -or ($blocked -contains $d.TrimEnd('\')) }
    if (& $isBlocked $root) { return $null }
    for ($n = 0; $n -lt 2; $n++) {
        $parent = Split-Path $root -Parent
        if (-not $parent -or (& $isBlocked $parent)) { break }
        $items = @(Get-ChildItem -LiteralPath $parent -Force -ErrorAction SilentlyContinue)
        if ($items.Count -eq 1 -and $items[0].FullName.TrimEnd('\') -ieq $root.TrimEnd('\')) { $root = $parent } else { break }
    }
    $leaf = Split-Path $root -Leaf
    $plain = { param($s) ($s -replace '\s*\(\d+\)$', '').Trim() }
    $dirs = @((Split-Path $root -Parent), (Join-Path $env:USERPROFILE 'Downloads')) | Select-Object -Unique
    $zip = ''
    foreach ($d in $dirs) {
        $exact = Join-Path $d "$leaf.zip"
        if ((Test-Path -LiteralPath $exact) -and (Test-XobZip $exact)) { $zip = $exact; break }
    }
    if (-not $zip) {
        $all = @(foreach ($d in $dirs) { Get-ChildItem -LiteralPath $d -Filter '*.zip' -File -ErrorAction SilentlyContinue }) |
               Where-Object { Test-XobZip $_.FullName } | Sort-Object LastWriteTime -Descending
        $match = @($all | Where-Object { (& $plain $_.BaseName) -ieq (& $plain $leaf) })
        if ($match.Count -gt 0) { $zip = $match[0].FullName }
        elseif ($all.Count -gt 0) { $zip = $all[0].FullName }
    }
    return @{ Folder = $root; Zip = $zip }
}

# ==============================================================================
# UNINSTALL
# ==============================================================================
if ($Uninstall) {
    # Windows already asked "uninstall?" - no second question
    Set-Location $env:TEMP
    Stop-Apps
    foreach ($h in $HotkeyLinks) { Remove-Item -LiteralPath $h -ErrorAction SilentlyContinue }
    if (Test-Path -LiteralPath "$IpmokDir\Background.ps1") { & $PsExe -NoProfile -ExecutionPolicy Bypass -File "$IpmokDir\Background.ps1" -Remove }
    if ((Test-TaskExists $CleanupTask) -or (Test-TaskExists $UpdateTask) -or (Test-Path -LiteralPath $IpmokSecure)) {
        if (-not (Invoke-Admin 'remove-all')) { [void](Show-Box (Tx "Die Aufgaben mit Adminrechten konnten nicht entfernt werden.`n$IpmokSecure" "The tasks with admin rights could not be removed.`n$IpmokSecure") 'OK' 'Warning') }
    }
    Remove-Item -LiteralPath $StartLink, $DesktopLink -ErrorAction SilentlyContinue
    Remove-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $UninstKey -Recurse -ErrorAction SilentlyContinue
    # Ipmok's battery history stays if you want it
    $keep = $false
    if (Test-Path -LiteralPath (Join-Path $IpmokState 'battery-history.txt')) {
        $keep = (Show-Box (Tx 'Akku-Verlauf und Einstellungen behalten?' 'Keep battery history and settings?') 'YesNo' 'Question') -eq 'Yes'
    }
    if ($keep) {
        Get-ChildItem -LiteralPath $IpmokState -Force -ErrorAction SilentlyContinue |
            Where-Object { @('battery-history.txt', 'settings.ini') -notcontains $_.Name } | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    } else {
        Remove-Retry $IpmokState -Recurse
        Remove-Retry (Join-Path $env:LOCALAPPDATA 'loaleo\zeiten.ini')
    }
    Remove-Retry (Join-Path $env:LOCALAPPDATA 'Xifez') -Recurse
    Remove-Retry $DataDir -Recurse
    Remove-Retry $InstallDir -Recurse
    if (Test-Path -LiteralPath $InstallDir) { [void](Show-Box (Tx "Der Ordner konnte nicht ganz gelöscht werden:`n$InstallDir" "The folder could not be removed completely:`n$InstallDir") 'OK' 'Warning') }
    exit
}

# ==============================================================================
# INSTALL / UPDATE
# ==============================================================================
$isUpdate  = Test-Path -LiteralPath $UninstKey
$hadIpmok  = (Test-Path -LiteralPath $Old.IpmokKey) -or (Test-Path -LiteralPath (Join-Path $Old.IpmokDir 'etsik.exe'))
$hadXifez  = (Test-Path -LiteralPath $Old.XifezKey) -or (Test-Path -LiteralPath (Join-Path $Old.XifezDir 'Xifez.exe'))
$xifezAuto = [bool](Get-ItemProperty -Path $RunKey -Name 'Xifez' -ErrorAction SilentlyContinue)
$wantDesktop = (-not $isUpdate) -or (Test-Path -LiteralPath $DesktopLink) -or (Test-Path -LiteralPath $Old.Links[1]) -or (Test-Path -LiteralPath $Old.Links[3])
$hadHotkey = $HotkeyLinks.Count -gt 0
$download  = if ($Update) { $null } else { Get-DownloadToDelete }

try {
    Stop-Apps
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Copy-Item -Path (Join-Path $SourceDir '*') -Destination $InstallDir -Recurse -Force -ErrorAction Stop
    Get-ChildItem -LiteralPath $InstallDir -File -Recurse | Unblock-File -ErrorAction SilentlyContinue
    Build-Apps

    # first install: the language of Windows; Ipmok and Xifez speak it too
    if (-not (Get-XobSetting 'sprache' '')) { Set-XobSetting 'sprache' $(if ($En) { 'en' } else { 'de' }) }

    # Ipmok and Xifez move in: what was installed is on, everything else stays off
    if ($hadIpmok) { Set-XobSetting 'etsik' '1' }
    if ($hadXifez) { Set-XobSetting 'xifez' '1' }
    if ($hadIpmok -or $hadXifez) { Set-XobSetting 'start' 'fertig' }
    if ($hadXifez -and ($xifezAuto -or -not (Get-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue))) {
        Set-ItemProperty -Path $RunKey -Name $AppName -Value "`"$Exe`" --still"
    }
    if ($hadIpmok -or $hadXifez) {
        Remove-ItemProperty -Path $RunKey -Name 'Xifez' -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $Old.Links -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $Old.IpmokKey, $Old.XifezKey -Recurse -ErrorAction SilentlyContinue
        Remove-Retry $Old.IpmokDir -Recurse
        Remove-Retry $Old.XifezDir -Recurse
    }
    # an autostart entry of Xob always points to this xob.exe
    if (Get-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue) { Set-ItemProperty -Path $RunKey -Name $AppName -Value "`"$Exe`" --still" }

    New-Shortcut $StartLink
    if ($wantDesktop) { New-Shortcut $DesktopLink } else { Remove-Item -LiteralPath $DesktopLink -ErrorAction SilentlyContinue }

    # shortcuts pinned to the taskbar keep their own copy: Ipmok, Xifez and Xob point to Xob now
    $pinned = Join-Path $env:APPDATA 'Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar'
    $shell  = New-Object -ComObject WScript.Shell
    Get-ChildItem -LiteralPath $pinned -Filter '*.lnk' -ErrorAction SilentlyContinue | ForEach-Object {
        $l = $shell.CreateShortcut($_.FullName)
        $ours = ($l.TargetPath -like "$InstallDir*") -or ($l.TargetPath -like "$($Old.IpmokDir)*") -or ($l.TargetPath -like "$($Old.XifezDir)*")
        if ($ours -and $l.Arguments -notlike '*--toggle*') {
            $l.TargetPath = $Exe; $l.Arguments = ''; $l.WorkingDirectory = $InstallDir; $l.IconLocation = "$Exe,0"; $l.Save()
        }
    }
    Start-Process -FilePath "$env:WINDIR\System32\ie4uinit.exe" -ArgumentList '-show' -WindowStyle Hidden -ErrorAction SilentlyContinue

    # Entry under Windows Settings > Apps (for uninstalling)
    New-Item -Path $UninstKey -Force | Out-Null
    $sizeKB = [int]((Get-ChildItem -LiteralPath $InstallDir -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
    $props = @{
        DisplayName     = $AppName
        DisplayVersion  = $AppVersion
        Publisher       = 'loaleo'
        DisplayIcon     = "$Exe,0"
        InstallLocation = $InstallDir
        UninstallString = "`"$PsExe`" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$InstallDir\Setup.ps1`" -Uninstall"
        InstallDate     = (Get-Date -Format 'yyyyMMdd')
    }
    foreach ($p in $props.GetEnumerator()) { Set-ItemProperty -Path $UninstKey -Name $p.Key -Value $p.Value }
    Set-ItemProperty -Path $UninstKey -Name EstimatedSize -Value $sizeKB -Type DWord
    Set-ItemProperty -Path $UninstKey -Name NoModify      -Value 1 -Type DWord
    Set-ItemProperty -Path $UninstKey -Name NoRepair      -Value 1 -Type DWord

    # the icon of this version for all shortcuts, also in the taskbar (Symbol.cs)
    $p = Start-Process -FilePath $Exe -ArgumentList '--symbol' -PassThru
    if (-not $p.WaitForExit(20000)) { $p | Stop-Process -Force -ErrorAction SilentlyContinue }
} catch {
    if ($env:LOALEO_CI) { Write-Host $_.InvocationInfo.PositionMessage }
    [void](Show-Box (Tx "Xob konnte nicht installiert werden.`n`n$($_.Exception.Message)" "Xob could not be installed.`n`n$($_.Exception.Message)") 'OK' 'Error')
    exit 1
}

# --- Ipmok's background work: only while Ipmok is on ------------------------------------
if ((Get-XobSetting 'etsik' '0') -eq '1') {
    if ($hadHotkey -or $hadIpmok) {
        foreach ($h in $HotkeyLinks) { Remove-Item -LiteralPath $h -ErrorAction SilentlyContinue }
        Start-Process -FilePath $IpmokExe -ArgumentList '--hotkey on' -Wait
    }
    & $PsExe -NoProfile -ExecutionPolicy Bypass -File "$IpmokDir\Background.ps1" -Sync -Apply

    # Admin part (only if it was turned on in Ipmok): one prompt, and only when something there really changes
    $wantSchedule = Test-TaskExists $CleanupTask
    $wantUpdates  = Test-TaskExists $UpdateTask
    function Test-SecureCurrent {
        if (-not (Test-Path -LiteralPath (Join-Path $IpmokSecure 'etsik.exe'))) { return $false }
        foreach ($f in 'Clean-CDrive.ps1', 'Update-Apps.ps1', 'Lang.ps1', 'lang\de.txt', 'lang\en.txt') {
            $a = Join-Path $IpmokSecure $f
            if (-not (Test-Path -LiteralPath $a)) { return $false }
            if ((Get-FileHash -LiteralPath $a).Hash -ne (Get-FileHash -LiteralPath (Join-Path $IpmokDir $f)).Hash) { return $false }
        }
        return $true
    }
    if ($wantSchedule -or $wantUpdates) {
        if (-not (Test-SecureCurrent)) {
            $actions = @()
            if ($wantSchedule) { $actions += 'install-cleanup' }
            if ($wantUpdates) { $actions += 'install-updates' }
            [void](Invoke-Admin ($actions -join ','))
        }
    }
}

# --- Done: Xob opens - that is the confirmation ---------------------------------------
if ($Update -and $CleanupFolder -and $CleanupFolder -like "$env:TEMP*") { Remove-Later $CleanupFolder '' }
if ($download) { Remove-Later $download.Folder $download.Zip }   # the downloaded ZIP and folder, nothing else
if (-not $env:LOALEO_NO_START) { Start-Process -FilePath $Exe -WorkingDirectory $InstallDir }
exit 0
