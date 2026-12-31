param(
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"
$AppName = "Submarine — Silencio en las Profundidades"
$AppVersion = "1.0.0"
$Publisher = "Carlos Mayorga Hernández (@cmayorgani)"
$InstallDir = Join-Path $env:LOCALAPPDATA "AI-Games\Submarine"
$ExePath = Join-Path $InstallDir "Submarine-Windows.exe"
$StartMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\AI-Games Series"
$StartMenuShortcut = Join-Path $StartMenuDir "$AppName.lnk"
$DesktopShortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "$AppName.lnk"
$UninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AI-Games-Submarine"

if ($Uninstall) {
    Write-Host "Desinstalando $AppName..."
    Remove-Item -Path $StartMenuShortcut -Force -ErrorAction SilentlyContinue
    Remove-Item -Path $DesktopShortcut -Force -ErrorAction SilentlyContinue
    Remove-Item -Path $UninstallKey -Force -ErrorAction SilentlyContinue
    Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Desinstalación completada."
    exit 0
}

$SourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Write-Host "Instalando $AppName v$AppVersion en $InstallDir ..."
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item -Path (Join-Path $SourceDir "app\*") -Destination $InstallDir -Recurse -Force
Copy-Item -Path (Join-Path $SourceDir "install-windows.ps1") -Destination $InstallDir -Force
Copy-Item -Path (Join-Path $SourceDir "Desinstalar-Submarine.bat") -Destination $InstallDir -Force

New-Item -ItemType Directory -Path $StartMenuDir -Force | Out-Null
$WshShell = New-Object -ComObject WScript.Shell

$Shortcut = $WshShell.CreateShortcut($StartMenuShortcut)
$Shortcut.TargetPath = $ExePath
$Shortcut.WorkingDirectory = $InstallDir
$Shortcut.Description = "Submarine — Silencio en las Profundidades v$AppVersion"
$Shortcut.Save()

$DesktopLink = $WshShell.CreateShortcut($DesktopShortcut)
$DesktopLink.TargetPath = $ExePath
$DesktopLink.WorkingDirectory = $InstallDir
$DesktopLink.Description = "Submarine — Silencio en las Profundidades v$AppVersion"
$DesktopLink.Save()

New-Item -Path $UninstallKey -Force | Out-Null
Set-ItemProperty -Path $UninstallKey -Name "DisplayName" -Value "$AppName"
Set-ItemProperty -Path $UninstallKey -Name "DisplayVersion" -Value "$AppVersion"
Set-ItemProperty -Path $UninstallKey -Name "Publisher" -Value "$Publisher"
Set-ItemProperty -Path $UninstallKey -Name "InstallLocation" -Value "$InstallDir"
Set-ItemProperty -Path $UninstallKey -Name "DisplayIcon" -Value "$ExePath"
Set-ItemProperty -Path $UninstallKey -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$InstallDir\install-windows.ps1`" -Uninstall"
Set-ItemProperty -Path $UninstallKey -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "NoRepair" -Value 1 -Type DWord

Write-Host "Instalación completada. Busca '$AppName' en el Menú Inicio o Escritorio."
