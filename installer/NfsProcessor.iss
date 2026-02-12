; Instalador Wizard NFS MONITOR
; Requer Inno Setup 6: https://jrsoftware.org/isdl.php
; Wizard completo com logo, execução como administrador

#define MyAppName "NFS MONITOR"
#define MyAppVersion "1.0"
#define MyAppPublisher "Portal Nacional"
#define MyAppExeName "NfsMonitor.exe"
#define MyAppURL "https://www.portalnacional.com.br"
#define MyAppComments "Monitora NFS-e e copia automaticamente para rede"

[Setup]
AppId={{A1B2C3D4-E5F6-7890-ABCD-EF1234567890}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
AppComments={#MyAppComments}
DefaultDirName={autopf}\{#MyAppPublisher}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=NfsMonitor-Setup
SetupIconFile=..\NfsProcessor.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
; Executar como administrador
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
Compression=lzma2/ultra64
SolidCompression=yes
; Wizard moderno
WizardStyle=modern
WizardSizePercent=125,100
; Imagens do wizard (banner lateral e logo)
WizardImageFile=WizardImage.bmp
WizardSmallImageFile=WizardSmallImage.bmp
; Português
ShowLanguageDialog=no
; Todas as páginas do wizard
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=no
DisableReadyPage=no
; Licença
InfoBeforeFile=License.txt

[Languages]
Name: "portuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar um atalho na Área de Trabalho"; GroupDescription: "Atalhos adicionais:";
Name: "startup"; Description: "Iniciar com o Windows"; GroupDescription: "Opções:"; 
Name: "pasta_nfs_tomados"; Description: "Criar pasta NFS Tomados na Área de Trabalho"; GroupDescription: "Pastas na Área de Trabalho:"
Name: "pasta_nfs_prestados"; Description: "Criar pasta NFS Prestados na Área de Trabalho"; GroupDescription: "Pastas na Área de Trabalho:"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
Name: "{userdesktop}\NFS Tomados"; Tasks: pasta_nfs_tomados
Name: "{userdesktop}\NFS Prestados"; Tasks: pasta_nfs_prestados

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{#MyAppComments}"
Name: "{group}\Desinstalar {#MyAppName}"; Filename: "{uninstallexe}"; Comment: "Remove {#MyAppName} do computador"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; Comment: "{#MyAppComments}"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: startup; Comment: "Inicia {#MyAppName} com o Windows"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Executar {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpFinished then
    WizardForm.FinishedLabel.Caption := 
      'NFS MONITOR foi instalado com sucesso!' + #13#10 + #13#10 +
      'O NFS MONITOR estará disponível no Menu Iniciar.' + #13#10 +
      'Ele roda na bandeja do sistema e monitora as pastas configuradas.' + #13#10 + #13#10 +
      'Clique em Concluir para fechar este assistente.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ConfigDir, ConfigPath, DesktopPath, PathTomados, PathPrestados: String;
  JsonContent: String;
  WriteTomados, WritePrestados: Boolean;
begin
  if CurStep = ssPostInstall then
  begin
    WriteTomados := WizardIsTaskSelected('pasta_nfs_tomados');
    WritePrestados := WizardIsTaskSelected('pasta_nfs_prestados');
    if WriteTomados or WritePrestados then
    begin
      ConfigDir := ExpandConstant('{localappdata}') + '\NfsProcessor';
      ConfigPath := ConfigDir + '\pending-paths.json';
      DesktopPath := ExpandConstant('{userdesktop}');
      PathTomados := '';
      PathPrestados := '';
      if WriteTomados then
      begin
        PathTomados := DesktopPath + '\NFS Tomados';
        StringChangeEx(PathTomados, '\', '/', True);
      end;
      if WritePrestados then
      begin
        PathPrestados := DesktopPath + '\NFS Prestados';
        StringChangeEx(PathPrestados, '\', '/', True);
      end;
      JsonContent := '{"UploadPathTomado":"' + PathTomados + '","UploadPathPrestado":"' + PathPrestados + '"}';
      ForceDirectories(ConfigDir);
      SaveStringToFile(ConfigPath, JsonContent, False);
    end;
  end;
end;
