; Builds the Windows installer with Inno Setup 6.
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=..\publish\app installer\Unhunch.iss
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\app"
#endif

[Setup]
AppId={{7C1B1E0B-6E55-4B0F-9C0A-2B6C8A2F5D31}
AppName=Unhunch
AppVersion={#AppVersion}
AppPublisher=Unhunch contributors
VersionInfoVersion={#AppVersion}
; Program Files by default; the user can pick any folder, and can install without admin rights.
DefaultDirName={autopf}\Unhunch
DisableDirPage=no
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
MinVersion=10.0.17763
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SetupIconFile=..\src\Unhunch.App\Unhunch.ico
UninstallDisplayIcon={app}\Unhunch.exe
UninstallDisplayName=Unhunch
OutputDir=..\publish
OutputBaseFilename=Unhunch-{#AppVersion}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Tasks]
Name: desktopicon; Description: "Put a shortcut on the desktop"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Unhunch"; Filename: "{app}\Unhunch.exe"; IconFilename: "{app}\Unhunch.exe"
Name: "{autodesktop}\Unhunch"; Filename: "{app}\Unhunch.exe"; IconFilename: "{app}\Unhunch.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Unhunch.exe"; Description: "Start Unhunch"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Registry]
; The app adds this itself when "Start with Windows" is on. Here it is only cleaned up on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Unhunch"; ValueType: none; Flags: uninsdeletevalue dontcreatekey

[Code]
// Asks a running copy to close, and waits until it has, so its file can be replaced or removed.
procedure CloseUnhunch;
var
  Code, Tries: Integer;
begin
  if FileExists(ExpandConstant('{app}\Unhunch.exe')) then
  begin
    Exec(ExpandConstant('{app}\Unhunch.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Tries := 0;
    while CheckForMutexes('Unhunch-running') and (Tries < 50) do
    begin
      Sleep(100);
      Tries := Tries + 1;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseUnhunch;
  Result := '';
  if CheckForMutexes('Unhunch-running') then
    Result := 'Unhunch is still running. Right-click its icon near the clock, choose Quit Unhunch, then try again.';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    CloseUnhunch;
  if (CurUninstallStep = usPostUninstall) and DirExists(ExpandConstant('{localappdata}\Unhunch')) and not UninstallSilent then
    if MsgBox('Also delete your Unhunch settings, stats and own exercises?' + #13#10 + 'Choose No to keep them in case you install it again.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{localappdata}\Unhunch'), True, True, True);
end;
