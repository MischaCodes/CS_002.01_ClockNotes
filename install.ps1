<#
.SYNOPSIS
    Installiert oder entfernt ClockNotes fuer den aktuellen Benutzer (ohne Administratorrechte).

.DESCRIPTION
    Installieren: baut die Release-Version (dotnet publish), kopiert sie nach
    %LOCALAPPDATA%\Programs\ClockNotes, legt eine Startmenue-Verknuepfung an und startet auf Wunsch.
    Deinstallieren (-Uninstall): beendet das Programm und entfernt Programmordner, Verknuepfungen
    und Autostart. Die Daten (C#_002.02_ClockNotes) bleiben erhalten, ausser mit -RemoveData.
    Mit -WhatIf wird nur angezeigt, was passieren wuerde.

.EXAMPLE
    .\install.ps1
    Baut und installiert mit Startmenue-Verknuepfung.

.EXAMPLE
    .\install.ps1 -DesktopShortcut -Autostart -Start
    Zusaetzlich Desktop-Verknuepfung, Autostart und Programmstart.

.EXAMPLE
    .\install.ps1 -Uninstall -RemoveData -WhatIf
    Zeigt, was eine vollstaendige Deinstallation entfernen wuerde.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\ClockNotes'),
    [switch]$Uninstall,
    [switch]$NoBuild,          # vorhandenen Ordner "publish" verwenden statt neu zu bauen
    [switch]$NoStartMenu,
    [switch]$DesktopShortcut,
    [switch]$Autostart,
    [switch]$Start,
    [switch]$RemoveData        # nur mit -Uninstall: auch den Datenordner loeschen
)

$ErrorActionPreference = 'Stop'
$App      = 'ClockNotes'
$Exe      = 'ClockNotes.exe'
$Project  = 'src\ClockNotes\ClockNotes.csproj'
$DataName = 'C#_002.02_ClockNotes'
$Root     = $PSScriptRoot
$InstallDir = [IO.Path]::GetFullPath($InstallDir)

$StartMenuLnk = Join-Path ([Environment]::GetFolderPath('Programs')) "$App.lnk"
$DesktopLnk   = Join-Path ([Environment]::GetFolderPath('Desktop')) "$App.lnk"
$StartupLnk   = Join-Path ([Environment]::GetFolderPath('Startup')) "$App.lnk"
$RunKey       = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Get-DataDir {
    $base = $env:MWG_DATASPACE
    if ([string]::IsNullOrWhiteSpace($base)) { $base = 'D:\Dataspace' }
    Join-Path $base $DataName
}

function Stop-App {
    # Beendet nur Instanzen, die aus dem Installationsordner laufen.
    Get-Process -Name $App -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object {
            if ($PSCmdlet.ShouldProcess("$App (PID $($_.Id))", 'Beenden')) {
                $_ | Stop-Process -Force
                $_ | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
            }
        }
}

function Assert-SafeInstallDir {
    # Verhindert, dass ein falsch gesetzter Pfad einen fremden Ordner loescht.
    if (-not (Test-Path $InstallDir)) { return }
    $hasFiles = [bool](Get-ChildItem $InstallDir -Force -ErrorAction SilentlyContinue | Select-Object -First 1)
    if ($hasFiles -and -not (Test-Path (Join-Path $InstallDir $Exe))) {
        throw "Der Ordner '$InstallDir' enthaelt Dateien, aber kein $Exe. Aus Sicherheitsgruenden wird er nicht angefasst."
    }
}

function New-Shortcut([string]$Path) {
    if ($PSCmdlet.ShouldProcess($Path, 'Verknuepfung anlegen')) {
        $shell = New-Object -ComObject WScript.Shell
        $lnk = $shell.CreateShortcut($Path)
        $lnk.TargetPath = Join-Path $InstallDir $Exe
        $lnk.WorkingDirectory = $InstallDir
        $lnk.Description = $App
        $lnk.Save()
    }
}

function Remove-ShortcutIfOurs([string]$Path) {
    # Nur Verknuepfungen entfernen, die auf diese Installation zeigen.
    if (-not (Test-Path $Path)) { return }
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($Path).TargetPath
    if ($target -and $target.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase)) {
        if ($PSCmdlet.ShouldProcess($Path, 'Verknuepfung entfernen')) { Remove-Item $Path -Force }
    }
}

function Test-DesktopRuntime {
    $runtimes = & dotnet --list-runtimes 2>$null
    return [bool]($runtimes | Select-String 'Microsoft\.WindowsDesktop\.App 9\.')
}

# ---------------------------------------------------------------- Deinstallieren
if ($Uninstall) {
    Write-Host "Deinstalliere $App aus $InstallDir ..."
    Stop-App
    Remove-ShortcutIfOurs $StartMenuLnk
    Remove-ShortcutIfOurs $DesktopLnk
    Remove-ShortcutIfOurs $StartupLnk
    if (Get-ItemProperty -Path $RunKey -Name $App -ErrorAction SilentlyContinue) {
        $entry = (Get-ItemProperty -Path $RunKey -Name $App).$App
        if ($entry -and $entry.Trim('"').StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase)) {
            if ($PSCmdlet.ShouldProcess("$RunKey\$App", 'Autostart-Eintrag entfernen')) { Remove-ItemProperty -Path $RunKey -Name $App }
        }
    }
    Assert-SafeInstallDir
    if (Test-Path $InstallDir) {
        if ($PSCmdlet.ShouldProcess($InstallDir, 'Programmordner loeschen')) { Remove-Item $InstallDir -Recurse -Force }
    }
    $data = Get-DataDir
    if ($RemoveData) {
        if (Test-Path $data) {
            if ($PSCmdlet.ShouldProcess($data, 'Datenordner loeschen')) { Remove-Item $data -Recurse -Force }
        }
    } else {
        Write-Host "Die Daten bleiben erhalten: $data  (zum Loeschen: -RemoveData)"
    }
    Write-Host 'Fertig.'
    return
}

# ---------------------------------------------------------------- Installieren
if (-not (Test-DesktopRuntime)) {
    throw '.NET-9-Desktop-Runtime nicht gefunden (dotnet --list-runtimes). Installation: https://dotnet.microsoft.com/download/dotnet/9.0 (".NET Desktop Runtime", x64).'
}

if ($NoBuild) {
    $source = Join-Path $Root 'publish'
    if (-not (Test-Path (Join-Path $source $Exe))) { throw "Kein $Exe unter '$source'. Zuerst bauen oder -NoBuild weglassen." }
} else {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (& dotnet --list-sdks 2>$null | Select-String '^9\.')) {
        throw '.NET-9-SDK nicht gefunden (zum Bauen noetig). Alternativ ein fertiges publish-Verzeichnis mit -NoBuild verwenden.'
    }
    $source = Join-Path ([IO.Path]::GetTempPath()) "$App-publish"
    if (Test-Path $source) { Remove-Item $source -Recurse -Force }
    Write-Host "Baue $App ..."
    & dotnet publish (Join-Path $Root $Project) -c Release -o $source --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish ist fehlgeschlagen (Exit $LASTEXITCODE)." }
}

Assert-SafeInstallDir
Stop-App

if ($PSCmdlet.ShouldProcess($InstallDir, "Programmdateien kopieren (aus $source)")) {
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Copy-Item (Join-Path $source '*') $InstallDir -Recurse -Force
}

if (-not $NoStartMenu)  { New-Shortcut $StartMenuLnk }
if ($DesktopShortcut)   { New-Shortcut $DesktopLnk }
if ($Autostart) {
    # ClockNotes gleicht den Run-Eintrag beim Start mit settings.json ab. Deshalb beides setzen,
    # sonst wuerde der Eintrag beim naechsten Start wieder entfernt.
    $exePath = Join-Path $InstallDir $Exe
    if ($PSCmdlet.ShouldProcess($RunKey, "Autostart-Eintrag $App setzen")) {
        Set-ItemProperty -Path $RunKey -Name $App -Value ('"' + $exePath + '"')
    }
    $dataDir = Get-DataDir
    $settingsFile = Join-Path $dataDir 'settings.json'
    $qualifier = Split-Path $dataDir -Qualifier
    if (-not (Test-Path $qualifier)) {
        Write-Warning "Datenlaufwerk $qualifier fehlt. In den Einstellungen von $App 'Mit Windows starten' pruefen."
    } elseif ($PSCmdlet.ShouldProcess($settingsFile, 'Autostart in settings.json auf true setzen')) {
        New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
        $settings = if (Test-Path $settingsFile) { Get-Content $settingsFile -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }
        $settings | Add-Member -NotePropertyName Autostart -NotePropertyValue $true -Force
        $settings | ConvertTo-Json -Depth 5 | Set-Content $settingsFile -Encoding UTF8
    }
}

Write-Host "$App installiert nach $InstallDir"
Write-Host "Daten: $(Get-DataDir)"
if ($Start) {
    if ($PSCmdlet.ShouldProcess((Join-Path $InstallDir $Exe), 'Starten')) { Start-Process (Join-Path $InstallDir $Exe) }
}
