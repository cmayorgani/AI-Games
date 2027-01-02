; Script Inno Setup 6 para Windows 11 (x64)
#define MyAppName "Rail Dispatch — Despacho y Red Ferroviaria"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Carlos Mayorga Hernández (@cmayorgani)"
#define MyAppURL "https://github.com/cmayorgani/AI-Games"
#define MyAppExeName "RailDispatch-Windows.exe"

[Setup]
AppId={{D4A27019-8C3E-4B1F-9E2A-100000000021}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
DefaultDirName={localappdata}\AI-Games\RailDispatch
DefaultGroupName=AI-Games Series
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\..\LICENSE
OutputDir=..\..\build\installers
OutputBaseFilename=RailDispatch-Setup-Windows-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\..\build\windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
