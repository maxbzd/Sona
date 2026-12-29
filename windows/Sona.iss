#define Version GetFileVersion("portable\Sona.exe")
#define ShortVersion Copy(Version, 1, Len(Version) - 2)
[Setup]
AppId=Sona.Desktop.x64
AppName=Sona
AppVersion={#ShortVersion}
AppPublisher=Sona
AppPublisherURL=https://maxbzd.github.io/Sona/
AppUpdatesURL=https://github.com/maxbzd/Sona/releases
VersionInfoVersion={#Version}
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
#if Ver >= EncodeVer(6, 6, 0)
WizardStyle=modern dark
#else
WizardStyle=modern
#endif
WizardResizable=no
ShowLanguageDialog=no
DisableWelcomePage=no
DisableReadyPage=yes
DisableStartupPrompt=yes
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
Source: "bin\SonaScene.dll"; Flags: dontcopy
Source: "portable\*"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Sona"; Filename: "{app}\Sona.exe"; AppUserModelID: "Sona.Player"
Name: "{userdesktop}\Sona"; Filename: "{app}\Sona.exe"; Check: DesktopSelected; AppUserModelID: "Sona.Player"
[Run]
Filename: "{app}\Sona.exe"; Description: "{cm:LaunchProgram,Sona}"; Flags: nowait postinstall skipifsilent
#include "setup\Scene.iss"
