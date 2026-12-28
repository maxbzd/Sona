#define Version GetFileVersion("portable\Sona.exe")
[Setup]
AppId=Sona.Desktop.x64
AppName=Sona
AppVersion={#Version}
AppPublisher=Sona
AppPublisherURL=https://maxbzd.github.io/Sona/
AppUpdatesURL=https://github.com/maxbzd/Sona/releases
VersionInfoVersion=1.1.0.0
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Sona
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=Sona.ico
UninstallDisplayIcon={app}\Sona.exe
OutputDir=..\dist
OutputBaseFilename=SonaSetup
DisableProgramGroupPage=yes
DisableDirPage=yes
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "portable\*"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Sona"; Filename: "{app}\Sona.exe"; AppUserModelID: "Sona.Player"
Name: "{userdesktop}\Sona"; Filename: "{app}\Sona.exe"; Tasks: desktopicon; AppUserModelID: "Sona.Player"
[Run]
Filename: "{app}\Sona.exe"; Description: "{cm:LaunchProgram,Sona}"; Flags: nowait postinstall skipifsilent
