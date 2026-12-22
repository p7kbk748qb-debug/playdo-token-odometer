#ifndef AppVersion
  #error AppVersion must match the packaged desktop app
#endif
#ifndef PayloadDir
  #error PayloadDir must point to the extracted Windows release ZIP
#endif

#define AppName "PlayDo's Token Odometer"

[Setup]
AppId={{8AC6E87A-6F43-40AC-B530-5D32C10AFD2D}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}.0
AppPublisher=PlayDo
AppPublisherURL=https://github.com/p7kbk748qb-debug/playdo-token-odometer
DefaultDirName={localappdata}\Programs\PlayDo\TokenOdometer
DisableProgramGroupPage=yes
DisableStartupPrompt=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\PlayDoTokenOdometer.exe
OutputBaseFilename=PlayDo-Token-Odometer-Setup-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[InstallDelete]
; Clear the previous version's program files. Only in a folder Setup installed to.
Type: files; Name: "{app}\*.dll"; Check: IsUpdate
Type: filesandordirs; Name: "{app}\Licenses"; Check: IsUpdate

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\PlayDoTokenOdometer.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\PlayDoTokenOdometer.exe"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
function IsUpdate: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\unins000.dat'))
    and FileExists(ExpandConstant('{app}\PlayDoTokenOdometer.exe'));
end;
