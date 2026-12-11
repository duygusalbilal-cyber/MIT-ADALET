; Unreal Game Forge — MİT Edition · Inno Setup kurulum betiği
; Derleme: iscc /DAppVersion=0.1.0 /DPublishDir=..\artifacts\publish packaging\UnrealGameForge.iss
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

[Setup]
AppId={{C4A8F7E2-3D61-4B9A-A2E5-7F19D0B6C8E4}
AppName=Unreal Game Forge MİT Edition
AppVersion={#AppVersion}
AppPublisher=Unreal Game Forge
AppPublisherURL=https://github.com/duygusalbilal-cyber/MIT-ADALET
DefaultDirName={autopf}\Unreal Game Forge MIT
DefaultGroupName=Unreal Game Forge MIT
; Yönetici yetkisi yalnızca kullanıcı "tüm kullanıcılar için" kurmayı seçerse istenir.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\artifacts
OutputBaseFilename=UNREAL-GAME-FORGE-MIT-SETUP
SetupIconFile=..\src\Forge.Desktop\Assets\forge.ico
UninstallDisplayIcon={app}\UnrealGameForgeMIT.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
DisableProgramGroupPage=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Unreal Game Forge MIT"; Filename: "{app}\UnrealGameForgeMIT.exe"
Name: "{autodesktop}\Unreal Game Forge MIT"; Filename: "{app}\UnrealGameForgeMIT.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\UnrealGameForgeMIT.exe"; Description: "{cm:LaunchProgram,Unreal Game Forge MIT}"; Flags: nowait postinstall skipifsilent

; Kaldırma yalnızca {app} klasörünü siler. Oyun projeleri, yedekler ve %LOCALAPPDATA%\UnrealGameForge
; içindeki ayarlar/loglar KASITLI OLARAK silinmez.
