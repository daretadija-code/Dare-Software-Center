; ============================================================================
; Dare Software Center 2.2 — Inno Setup 6 Script
; Autor: Darko Tadić
; Licenca: GNU GPL-3.0-only
; ============================================================================

#define MyAppName "Dare Software Center"
#define MyAppVersion "2.2"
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
AllowNoIcons=yes
LicenseFile=..\LICENSE
InfoAfterFile=..\UPUTSTVO_ZA_KORISNIKE.txt
SetupIconFile=..\src\DareSoftwareCenter\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
OutputDir=..\Release
OutputBaseFilename=Dare Software Center 2.2 Setup
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=2.2.0.0
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Instalacioni paket za Dare Software Center 2.2 (self-contained x64)
VersionInfoCopyright=Copyright (c) 2026 Darko Tadić — GNU GPL-3.0-only

[Languages]
Name: "serbian"; MessagesFile: "compiler:Default.isl,SerbianCustom.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.AdditionalIcons=Additional shortcuts:
english.CreateDesktopIcon=Create a &desktop shortcut
english.LaunchProgram=Launch %1
english.OpenUserGuide=Open User Guide (UPUTSTVO_ZA_KORISNIKE.txt)
english.RemoveUserDataPrompt=Do you also want to remove Dare Software Center user settings and logs (%LOCALAPPDATA%\Dare Software Center)?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "Payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "portable.flag"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\Uputstvo za korisnike"; Filename: "{app}\UPUTSTVO_ZA_KORISNIKE.txt"
Name: "{group}\Licenca (GNU GPL-3.0)"; Filename: "{app}\LICENSE"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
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
