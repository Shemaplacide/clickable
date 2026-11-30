; Clickable installer (Inno Setup 6.x). Build with scripts\build-release.ps1, or directly:
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=..\artifacts\publish\Clickable installer\Clickable.iss
;
; Design decisions:
; * Per-user install (no administrator prompt) into %LOCALAPPDATA%\Programs\Clickable.
; * Upgrades install over the previous version (same AppId); settings in %APPDATA% are untouched.
; * A running Clickable is asked to exit (Clickable.exe --exit) before files are replaced or removed.
; * Uninstall removes the "Start with Windows" entry and asks whether to keep settings.

#ifndef AppVersion
  #define AppVersion "1.1.1"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish\Clickable"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

#define AppName "Clickable"
#define AppPublisher "SHEMA"
#define AppExeName "Clickable.exe"
#define AppUrl "https://github.com/Shemaplacide/clickable"

[Setup]
; Never change AppId: Windows uses it to recognise upgrades and uninstall entries.
AppId={{B8E3C1D2-5A47-4F6E-9C21-7D4E8A1F3B60}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
AppCopyright=Copyright (c) 2026 {#AppPublisher}
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} Setup
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\LICENSE
SetupIconFile=..\src\Clickable.App\Assets\Clickable.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
OutputDir={#OutputDir}
OutputBaseFilename=Clickable-Setup-{#AppVersion}-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Fallback if --exit did not stop the app: Windows Restart Manager asks it to close.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Remove files from the previous version so upgrades never mix old and new runtime files.
Type: filesandordirs; Name: "{app}\Assets"
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Comment: "Pleasant keyboard sounds while you type"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Stop a running Clickable before its files are removed.
Filename: "{app}\{#AppExeName}"; Parameters: "--exit"; Flags: runhidden waituntilterminated; RunOnceId: "StopClickable"

[UninstallDelete]
Type: dirifempty; Name: "{app}"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';
  StartupValue = 'Clickable';

function HasCommandLineSwitch(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

{ Ask a running Clickable (from a previous install) to exit before files are replaced. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExistingExe: String;
  ResultCode: Integer;
begin
  Result := '';
  ExistingExe := ExpandConstant('{app}\{#AppExeName}');
  if FileExists(ExistingExe) then
    Exec(ExistingExe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  KeepSettings: Boolean;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  { Remove "Start with Windows" so nothing tries to launch a missing program. }
  RegDeleteValue(HKEY_CURRENT_USER, RunKey, StartupValue);
  RegDeleteValue(HKEY_CURRENT_USER, StartupApprovedKey, StartupValue);

  { Settings are kept unless the user says otherwise (silent uninstall keeps them unless /REMOVESETTINGS). }
  if UninstallSilent then
    KeepSettings := not HasCommandLineSwitch('/REMOVESETTINGS')
  else
    KeepSettings := MsgBox('Keep your Clickable settings and custom sound profiles?' + #13#10#13#10 +
      'Choose Yes if you may install Clickable again. Choose No to delete them.',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES;

  if not KeepSettings then
  begin
    DelTree(ExpandConstant('{userappdata}\Clickable'), True, True, True);
    DelTree(ExpandConstant('{localappdata}\Clickable'), True, True, True);
  end;
end;
