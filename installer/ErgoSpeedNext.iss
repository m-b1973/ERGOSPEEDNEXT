; Installer di ErgoSpeed Next (Inno Setup 6). Non lanciarlo a mano: usare strumenti\crea-installer.ps1,
; che pubblica l'app e passa la versione letta da Directory.Build.props.
; L'archivio dell'utente (atleti, sessioni, backup) sta fuori dalla cartella del programma e non viene mai toccato:
; resta anche dopo la disinstallazione.

#ifndef Versione
  #error Versione mancante: creare l'installer con strumenti\crea-installer.ps1
#endif
#define Pubblicazione "..\artifacts\pubblicazione"

[Setup]
AppId={{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}
AppName=ErgoSpeed Next
AppVersion={#Versione}
AppVerName=ErgoSpeed Next {#Versione}
AppPublisher=Spinitalia
VersionInfoVersion={#Versione}
VersionInfoCompany=Spinitalia
VersionInfoProductName=ErgoSpeed Next
DefaultDirName={autopf}\ErgoSpeed Next
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\src\ErgoSpeed.App\Risorse\ErgoSpeedNext.ico
UninstallDisplayIcon={app}\ErgoSpeedNext.exe
UninstallDisplayName=ErgoSpeed Next
OutputDir=..\artifacts\installer
OutputBaseFilename=ErgoSpeedNext-{#Versione}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "italiano"; MessagesFile: "compiler:Languages\Italian.isl"

[Tasks]
Name: "desktop"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Pubblicazione}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\ErgoSpeed Next"; Filename: "{app}\ErgoSpeedNext.exe"
Name: "{autodesktop}\ErgoSpeed Next"; Filename: "{app}\ErgoSpeedNext.exe"; Tasks: desktop

[Run]
Filename: "{app}\ErgoSpeedNext.exe"; Description: "{cm:LaunchProgram,ErgoSpeed Next}"; Flags: nowait postinstall skipifsilent
