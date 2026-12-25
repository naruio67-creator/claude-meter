; Inno Setup script. Makes ClaudeMeterSetup.exe, which installs for the current person without admin rights.
#ifndef Version
  #define Version "0.0.0"
#endif
[Setup]
AppId={{6B0F3C52-0C5E-4C4B-9E0B-3D7F7C1A5E42}
AppName=Claude Meter
AppVersion={#Version}
AppPublisherURL=https://github.com/naruio67-creator/claude-meter
DefaultDirName={localappdata}\Programs\Claude Meter
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
AppMutex=ClaudeMeter.SingleInstance
SetupIconFile=meter.ico
UninstallDisplayIcon={app}\ClaudeMeter.exe
OutputDir=out
OutputBaseFilename=ClaudeMeterSetup
WizardStyle=modern
[Tasks]
Name: startup; Description: "Start Claude Meter with Windows"; Flags: unchecked
Name: desktop; Description: "Put a shortcut on the desktop"; Flags: unchecked
[Files]
Source: "out\ClaudeMeter.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "fonts\*-OFL.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\Claude Meter"; Filename: "{app}\ClaudeMeter.exe"
Name: "{autodesktop}\Claude Meter"; Filename: "{app}\ClaudeMeter.exe"; Tasks: desktop
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ClaudeMeter"; ValueData: """{app}\ClaudeMeter.exe"""; Tasks: startup
; The app can also turn this on by itself, so always clear it when uninstalling.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "ClaudeMeter"; Flags: uninsdeletevalue dontcreatekey
[Run]
Filename: "{app}\ClaudeMeter.exe"; Description: "Start Claude Meter"; Flags: nowait postinstall skipifsilent
[UninstallDelete]
Type: files; Name: "{app}\ClaudeMeter.exe.old"
Type: files; Name: "{app}\ClaudeMeter.exe.new"
