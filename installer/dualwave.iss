; DualWave installer (Inno Setup 6)
; Build with: ISCC.exe installer\dualwave.iss
; The publish output must exist at ..\artifacts\publish (run build\package.ps1).
;
; VB-CABLE is NOT bundled. Lite mode is the default and needs no driver.
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif
#ifndef ArtifactOutputDir
  #define ArtifactOutputDir "..\artifacts"
#endif

#define AppName "DualWave"
#define AppVersion "0.9.0-beta"
#define AppPublisher "DualWave"
#define AppExe "DualWave.exe"

[Setup]
AppId={{A7E3B1B4-6D7A-4A2E-9C1B-2A7E5F6C8D90}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
; Keep the original install directory and AppId so upgrades find the existing installation.
DefaultDirName={localappdata}\Programs\DualWave
DefaultGroupName=DualWave
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#ArtifactOutputDir}
OutputBaseFilename=DualWave-Setup
SetupIconFile=..\assets\branding\dualwave.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
WizardImageFile=..\assets\branding\wizard-side.png
WizardSmallImageFile=..\assets\branding\wizard-small.png
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
AppMutex=AuraLink.SingleInstance.v2
VersionInfoVersion=0.9.0.0
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion=0.9.0.0
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Start DualWave with Windows"; GroupDescription: "Startup:"; Flags: unchecked

[InstallDelete]
; Remove files and shortcuts left by the prior AuraLink build during in-place upgrade.
Type: files; Name: "{app}\AuraLink.exe"
Type: files; Name: "{autoprograms}\AuraLink.lnk"
Type: files; Name: "{autodesktop}\AuraLink.lnk"

[Files]
Source: "{#PublishDir}\DualWave.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\tuning.default.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\Inter-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\DualWave.cdx.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\Licenses\*"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "{#PublishDir}\Assets\dualwave.svg"; DestDir: "{app}\Assets"; Flags: ignoreversion


[Icons]
Name: "{autoprograms}\DualWave"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\DualWave"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Existing registrations migrate in CurStepChanged.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "DualWave"; ValueData: """{app}\{#AppExe}"" --tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,DualWave}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\{#AppExe}"; Parameters: "--restore-defaults"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreDefaults"
Filename: "{sys}\reg.exe"; Parameters: "delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v DualWave /f"; Flags: runhidden; RunOnceId: "RemoveDualWaveAutostart"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  RunValue: string;
begin
  if CurStep = ssPostInstall then
  begin
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraLink', RunValue) then
    begin
      if (CompareText(RunValue, '"' + ExpandConstant('{app}\AuraLink.exe') + '" --tray') = 0) or
         (CompareText(RunValue, '"' + ExpandConstant('{app}\DualWave.exe') + '" --tray') = 0) then
      begin
        if RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'DualWave', '"' + ExpandConstant('{app}\DualWave.exe') + '" --tray') then
          RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraLink');
      end;
    end;
  end;
end;
