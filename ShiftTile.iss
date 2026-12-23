#define Version "1.0.0"
[Setup]
AppId={{34DA5D65-03B2-473A-B962-5F7372DE147B}
AppName=ShiftTile
AppVersion={#Version}
AppPublisher=ehiser95
DefaultDirName={localappdata}\Programs\ShiftTile
DefaultGroupName=ShiftTile
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.22000
AppMutex=Local\ShiftTile_EC181
OutputDir=dist
OutputBaseFilename=ShiftTile-Setup-{#Version}-x64
UninstallDisplayIcon={app}\ShiftTile.exe
VersionInfoVersion={#Version}.0
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "startup"; Description: "Start ShiftTile when I sign in to Windows"

[Files]
Source: "dist\ShiftTile.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\ShiftTile"; Filename: "{app}\ShiftTile.exe"
Name: "{userstartup}\ShiftTile"; Filename: "{app}\ShiftTile.exe"; Tasks: startup

[Run]
Filename: "{app}\ShiftTile.exe"; Description: "Launch ShiftTile"; Flags: nowait postinstall skipifsilent
