; Script Inno Setup 6 para Windows 11 (x64)
#define MyAppName "Skyline CEO — Gestión Global de Aerolíneas"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Carlos Mayorga Hernández (@cmayorgani)"
#define MyAppURL "https://github.com/cmayorgani/AI-Games"
#define MyAppExeName "AirlineTycoon-Windows.exe"

[Setup]
AppId={{D4A27018-8C3E-4B1F-9E2A-100000000018}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
DefaultDirName={localappdata}\AI-Games\AirlineTycoon
DefaultGroupName=AI-Games Series
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\..\LICENSE
OutputDir=..\..\build\installers
OutputBaseFilename=AirlineTycoon-Setup-Windows-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\..\build\windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
