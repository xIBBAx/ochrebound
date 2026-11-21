; Ochrebound Windows installer (Inno Setup 6). Built by tools/installer/build_installer.sh from the release build in
; unity/Ochrebound/Builds/Windows. Per-user install (no administrator prompt), Start-menu entry, optional desktop
; shortcut, a proper uninstaller. The version is the build stamp the game shows on its title.
#ifndef AppVersion
  #define AppVersion "M1"
#endif
[Setup]
AppId={{6E3F2B8A-4C1D-4E7A-9B5F-0C2D8A1E7F43}
AppName=Ochrebound
AppVersion={#AppVersion}
AppVerName=Ochrebound {#AppVersion}
AppPublisher=Ibrahim Sultan
DefaultDirName={localappdata}\Programs\Ochrebound
DefaultGroupName=Ochrebound
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\..\unity\Ochrebound\Builds\Installer
OutputBaseFilename=Ochrebound-Setup
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\Ochrebound.exe
UninstallDisplayName=Ochrebound

[Tasks]
Name: "desktopicon"; Description: "Put Ochrebound on the desktop"; GroupDescription: "Shortcuts:"

[Files]
Source: "..\..\unity\Ochrebound\Builds\Windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*_DoNotShip,*_ButDontShipItWithYourGame"

[Icons]
Name: "{group}\Ochrebound"; Filename: "{app}\Ochrebound.exe"
Name: "{autodesktop}\Ochrebound"; Filename: "{app}\Ochrebound.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Ochrebound.exe"; Description: "Open the Margin now"; Flags: nowait postinstall skipifsilent
