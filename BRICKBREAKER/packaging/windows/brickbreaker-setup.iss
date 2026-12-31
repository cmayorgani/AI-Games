; Script de instalador nativo Inno Setup 6 para Windows 11 (x64)
; Compilar en Windows con: iscc packaging\windows\brickbreaker-setup.iss

#define MyAppName "BrickBreaker — Muro Arcade"
#define MyAppShortName "BrickBreaker"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Carlos Mayorga Hernández (@cmayorgani)"
#define MyAppURL "https://github.com/cmayorgani/AI-Games"
#define MyAppExeName "BrickBreaker-Windows.exe"

[Setup]
AppId={{B71C4B20-8E5A-4D3F-9A1C-100000000011}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\AI-Games\BrickBreaker
DefaultGroupName=AI-Games Series
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\..\..\LICENSE
OutputDir=..\..\build\installers
OutputBaseFilename=BrickBreaker-Setup-Windows-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el Escritorio"; GroupDescription: "Accesos directos:"; Flags: unchecked

[Files]
Source: "..\..\build\windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Desinstalar {#MyAppShortName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent
