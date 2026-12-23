; NERP Enterprise V3 — Zero-Code Dual-Mode Windows Setup Wizard (Inno Setup 6)
; Supports:
;   1) Client Saja (Cloud / LAN) — Desktop WPF pre-configured with Server URL
;   2) Server + Client (All-in-One Kantor) — Desktop WPF + NERP.Api Windows Service + Auto JWT Secret + LAN Firewall

#ifndef MyAppVersion
  #define MyAppVersion "3.0.0-rc.1"
#endif

#ifndef PublishDir
  #define PublishDir "..\..\artifacts\publish\win-x64"
#endif

#ifndef ApiPublishDir
  #define ApiPublishDir "..\..\artifacts\publish\api-win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\..\artifacts\installer"
#endif

#ifndef DefaultServerUrl
  #define DefaultServerUrl "http://localhost:8080"
#endif

#define MyAppName "NERP Enterprise V3"
#define MyAppPublisher "NERP Enterprise"
#define MyAppExeName "NERP.Desktop.Wpf.exe"

[Setup]
AppId={{8D4F6A2E-7C91-4B3A-9E15-2026NERPV301}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\NERP Enterprise V3
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=NERP-Enterprise-V3-Setup-{#MyAppVersion}-win-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no

[Types]
Name: "allinone"; Description: "Server + Client (All-in-One Komputer Utama Kantor — Rekomendasi)"
Name: "client"; Description: "Client Saja (Hubungkan ke Server Cloud / LAN)"

[Components]
Name: "client"; Description: "NERP Enterprise V3 Desktop Client"; Types: client allinone; Flags: fixed
Name: "server"; Description: "NERP Local API Server (Windows Service Auto-Start)"; Types: allinone

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &Desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Components: client; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#ApiPublishDir}\*"; DestDir: "{app}\server"; Components: server; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "install-local-api-service.ps1"; DestDir: "{app}\server"; Components: server; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\server\install-local-api-service.ps1"" -ApiExePath ""{app}\server\NERP.Api.exe"" -Port 8080"; Components: server; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
var
  ServerUrlPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  ServerUrlPage := CreateInputQueryPage(wpSelectComponents,
    'Konfigurasi Server NERP Enterprise V3',
    'Masukkan alamat server NERP Anda (otomatis disimpan tanpa perlu edit file manual).',
    'Jika Anda memilih Server + Client (All-in-One), biarkan http://localhost:8080.');
  ServerUrlPage.Add('Server API URL:', False);
  ServerUrlPage.Values[0] := '{#DefaultServerUrl}';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ConfigJson: string;
  ModeStr: string;
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsComponentSelected('server') then
      ModeStr := 'AllInOne'
    else
      ModeStr := 'Client';

    ConfigJson := '{' + #13#10 +
      '  "defaultServerUrl": "' + ServerUrlPage.Values[0] + '",' + #13#10 +
      '  "lastTenantCode": "",' + #13#10 +
      '  "installMode": "' + ModeStr + '"' + #13#10 +
      '}';
    SaveStringToFile(ExpandConstant('{app}\client-config.json'), ConfigJson, False);
  end;
end;
