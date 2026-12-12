; DictaPad installer (Inno Setup 6). Built by release.ps1; the version comes from DictaPad.exe.
; Installs for the current user only, with no administrator prompt.

#define AppExe "..\DictaPad.exe"
#define AppVersion GetStringFileInfo(AppExe, "ProductVersion")

[Setup]
AppId={{72D33A79-2C93-4DB2-82C2-BE69BCA2C6BD}
AppName=DictaPad
AppVersion={#AppVersion}
AppVerName=DictaPad {#AppVersion}
AppPublisher=motormaroon
AppPublisherURL=https://github.com/motormaroon/DictaPad
AppSupportURL=https://github.com/motormaroon/DictaPad/issues
AppUpdatesURL=https://github.com/motormaroon/DictaPad/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\DictaPad
DisableDirPage=auto
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.15063
OutputDir=..\dist
OutputBaseFilename=DictaPad-Setup-{#AppVersion}
SetupIconFile=..\DictaPad.ico
UninstallDisplayIcon={app}\DictaPad.exe
UninstallDisplayName=DictaPad
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
LicenseFile=..\LICENSE
; Not remembered: a silent upgrade must not switch Start with Windows back on after it was turned off.
UsePreviousTasks=no
CloseApplications=no

[Tasks]
Name: startup; Description: "Start DictaPad when I sign in"; Flags: unchecked

[Files]
Source: "..\DictaPad.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\DictaPad"; Filename: "{app}\DictaPad.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "DictaPad"; ValueData: """{app}\DictaPad.exe"" --startup-visible"; Tasks: startup

[Run]
Filename: "{app}\DictaPad.exe"; Description: "Start DictaPad"; Flags: nowait postinstall skipifsilent
; A silent install is an update from Help > Check for updates: start the new copy straight away.
Filename: "{app}\DictaPad.exe"; Flags: nowait; Check: WizardSilent

[Code]
// Closes a running copy (it lets go of any held keys and saves its place) before files are replaced.
procedure CloseRunningCopy();
var
  ResultCode: Integer;
begin
  if FileExists(ExpandConstant('{app}\DictaPad.exe')) then
    Exec(ExpandConstant('{app}\DictaPad.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningCopy();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  CloseRunningCopy();
  Result := True;
end;

// Removes Start with Windows on uninstall, but only when it points at this installation.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usPostUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'DictaPad', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'DictaPad');
end;
