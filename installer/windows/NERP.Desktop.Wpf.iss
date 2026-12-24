; NERP Enterprise V3 — Zero-Code Dual-Mode Windows Setup Wizard (Inno Setup 6)
; Supports:
;   1) Client Saja (Cloud / LAN) — Desktop WPF pre-configured with Server URL
;   2) Server + Client (All-in-One Kantor) — Desktop WPF + Local NERP.Api (127.0.0.1) + Optional PostgreSQL 16 + Auto JWT Secret

#ifndef MyAppVersion
  #define MyAppVersion "3.1.1"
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
Name: "server"; Description: "NERP Local API Server (Auto-Start 127.0.0.1)"; Types: allinone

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
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\server\install-local-api-service.ps1"" -ApiExePath ""{app}\server\NERP.Api.exe"" -Port 8080 -BindAddress ""127.0.0.1"""; Components: server; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM NERP.Desktop.Wpf.exe"; Flags: runhidden; RunOnceId: "StopNerpDesktop"
Filename: "taskkill.exe"; Parameters: "/F /IM NERP.Api.exe"; Flags: runhidden; RunOnceId: "StopNerpApi"
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -Command ""Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Startup')) 'NerpV3Api.lnk') -Force -ErrorAction SilentlyContinue"""; Flags: runhidden; RunOnceId: "RemoveNerpStartupShortcut"

[Code]
var
  ServerUrlPage: TInputQueryWizardPage;
  PostgresPage: TInputQueryWizardPage;

function EscapeJsonString(const S: string): string;
var
  R: string;
begin
  R := S;
  StringChangeEx(R, '\', '\\', True);
  StringChangeEx(R, '"', '\"', True);
  Result := R;
end;

procedure InitializeWizard;
begin
  ServerUrlPage := CreateInputQueryPage(wpSelectComponents,
    'Konfigurasi Server NERP Enterprise V3',
    'Masukkan alamat server NERP Anda (otomatis disimpan tanpa perlu edit file manual).',
    'Jika Anda memilih Server + Client (All-in-One), biarkan http://localhost:8080.');
  ServerUrlPage.Add('Server API URL:', False);
  ServerUrlPage.Values[0] := '{#DefaultServerUrl}';

  PostgresPage := CreateInputQueryPage(ServerUrlPage.ID,
    'Konfigurasi Database PostgreSQL 16 (Opsional)',
    'Hubungkan NERP Local Server ke PostgreSQL 16 agar data tersimpan permanen.',
    'Kosongkan Password jika ingin memakai mode cepat InMemory terlebih dahulu. Password disimpan lokal di server-secrets.json (tidak pernah lewat CLI).');
  PostgresPage.Add('PostgreSQL Host:', False);
  PostgresPage.Add('PostgreSQL Port:', False);
  PostgresPage.Add('Nama Database:', False);
  PostgresPage.Add('Username Aplikasi (mis. nerp_app):', False);
  PostgresPage.Add('Password PostgreSQL (opsional):', True);
  PostgresPage.Values[0] := 'localhost';
  PostgresPage.Values[1] := '5432';
  PostgresPage.Values[2] := 'nerp_v3';
  PostgresPage.Values[3] := 'nerp_app';
  PostgresPage.Values[4] := '';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if PageID = PostgresPage.ID then
    Result := not WizardIsComponentSelected('server');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  // Stop running NERP.Api.exe and NERP.Desktop.Wpf.exe cleanly before file copy/upgrade (BUG-P1-38)
  Exec('sc.exe', 'stop NerpV3Api', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM NERP.Desktop.Wpf.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM NERP.Api.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ConfigJson: string;
  ModeStr: string;
  LocalDataDir: string;
  DbConnFile: string;
  PgHost, PgPort, PgDb, PgUser, PgPass, ConnStr: string;
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsComponentSelected('server') then
      ModeStr := 'AllInOne'
    else
      ModeStr := 'Client';

    ConfigJson := '{' + #13#10 +
      '  "defaultServerUrl": "' + EscapeJsonString(Trim(ServerUrlPage.Values[0])) + '",' + #13#10 +
      '  "lastTenantCode": "",' + #13#10 +
      '  "installMode": "' + ModeStr + '"' + #13#10 +
      '}';
    SaveStringToFile(ExpandConstant('{app}\client-config.json'), ConfigJson, False);

    if WizardIsComponentSelected('server') then
    begin
      PgHost := Trim(PostgresPage.Values[0]);
      PgPort := Trim(PostgresPage.Values[1]);
      PgDb := Trim(PostgresPage.Values[2]);
      PgUser := Trim(PostgresPage.Values[3]);
      PgPass := PostgresPage.Values[4];

      if (PgHost <> '') and (PgDb <> '') and (PgUser <> '') and (PgPass <> '') then
      begin
        if PgPort = '' then PgPort := '5432';
        LocalDataDir := ExpandConstant('{localappdata}\NERP.Enterprise.V3');
        ForceDirectories(LocalDataDir);
        DbConnFile := LocalDataDir + '\pending-db-config.json';
        ConnStr := 'Host=' + PgHost + ';Port=' + PgPort + ';Database=' + PgDb + ';Username=' + PgUser + ';Password=' + PgPass;
        SaveStringToFile(DbConnFile,
          '{"connectionString":"' + EscapeJsonString(ConnStr) + '"}', False);
      end;
    end;
  end;
end;
