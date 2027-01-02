; ============================================================================
; Dare Software Center 4.4 — Inno Setup 6 Script
; Author: Darko Tadić
; License: GNU GPL-3.0-only
; PERMANENT RULE: ENGLISH IS THE DEFAULT LANGUAGE OF DARE SOFTWARE CENTER.
; - Setup always starts and finishes in English regardless of Windows OS language or country.
; - Supports interactive installation AND 100% silent wizard-free automatic
;   updates via /VERYSILENT /AUTOUPDATE=1 (matching Dare World Radio).
; ============================================================================

#define MyAppName "Dare Software Center"
#define MyAppVersion "4.4"
#define MyAppPublisher "Darko Tadić"
#define MyAppExeName "DareSoftwareCenter.exe"

[Setup]
AppId={{8F5E3A21-7C4B-4D9E-A82F-1C6E9B4D2026}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppCopyright=Copyright (c) 2026 {#MyAppPublisher} — GNU GPL-3.0-only
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
UsePreviousLanguage=no
ShowLanguageDialog=no
LanguageDetectionMethod=none
UsePreviousGroup=yes
UsePreviousTasks=yes
DirExistsWarning=no
AllowNoIcons=yes
LicenseFile=..\LICENSE
InfoAfterFile=..\USER_GUIDE.txt
SetupIconFile=..\src\DareSoftwareCenter\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
OutputDir=..\Release
OutputBaseFilename=Dare Software Center {#MyAppVersion} Setup
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no
VersionInfoVersion=4.4.0.0
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Installer package for Dare Software Center 4.4 (self-contained x64)
VersionInfoCopyright=Copyright (c) 2026-2027 Darko Tadić — GNU GPL-3.0-only

[Languages]
; PERMANENT RULE: English MUST remain first so Setup always starts and finishes in English.
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "serbian"; MessagesFile: "compiler:Default.isl,SerbianCustom.isl"

[CustomMessages]
english.AdditionalIcons=Additional shortcuts:
english.CreateDesktopIcon=Create a &desktop shortcut
english.LaunchProgram=Launch %1
english.OpenUserGuide=Open User Guide (USER_GUIDE.txt)
english.RemoveUserDataPrompt=Do you also want to remove Dare Software Center user settings and logs (%LOCALAPPDATA%\Dare Software Center)?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "Payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "portable.flag"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\User Guide"; Filename: "{app}\USER_GUIDE.txt"
Name: "{group}\License (GNU GPL-3.0)"; Filename: "{app}\LICENSE"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function IsDareSoftwareCenterRunning: Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq {#MyAppExeName}" /NH 2>NUL | find /I "{#MyAppExeName}" >NUL', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := (ResultCode = 0);
  end;
end;

procedure StopRunningDareSoftwareCenter;
var
  ResultCode, Attempt: Integer;
begin
  if not IsDareSoftwareCenterRunning then
    Exit;

  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM "{#MyAppExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for Attempt := 1 to 10 do
  begin
    Sleep(200);
    if not IsDareSoftwareCenterRunning then
    begin
      Sleep(300);
      Exit;
    end;
  end;

  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM "{#MyAppExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for Attempt := 1 to 15 do
  begin
    Sleep(200);
    if not IsDareSoftwareCenterRunning then
    begin
      Sleep(400);
      Exit;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningDareSoftwareCenter;
  Result := '';
end;

function InitializeUninstall: Boolean;
begin
  StopRunningDareSoftwareCenter;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    UserDataDir := ExpandConstant('{localappdata}\Dare Software Center');
    if DirExists(UserDataDir) and (not UninstallSilent) then
    begin
      if MsgBox(CustomMessage('RemoveUserDataPrompt'), mbConfirmation, MB_YESNO) = IDYES then
      begin
        DelTree(UserDataDir, True, True, True);
      end;
    end;
  end;
end;
