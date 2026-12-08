; ZL Mixer - instalador (Inno Setup 6)
; Compilar: ISCC.exe ZLMixer.iss   (antes, rodar os dois "dotnet publish" para ..\publish)

#define AppName "ZL Mixer"
#define AppVersion "1.0.0"
#define AppExe "ZLMixer.exe"
#define DriverInstaller "USBip-0.9.8.1-x64.exe"

[Setup]
AppId={{5C1E7A92-3B8D-4F60-9E2A-7D4B1C8F0A21}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=ZL
DefaultDirName={autopf}\ZL Mixer
DefaultGroupName=ZL Mixer
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=ZLMixer-Setup-{#AppVersion}
SetupIconFile=..\Resources\zlmixer.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ShowLanguageDialog=yes

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
pt.AutoStartTask=Iniciar o ZL Mixer com o Windows
en.AutoStartTask=Start ZL Mixer when Windows starts
es.AutoStartTask=Iniciar ZL Mixer al iniciar Windows
pt.DriverStep=Instalando o driver USB/IP (usbip-win2)...
en.DriverStep=Installing the USB/IP driver (usbip-win2)...
es.DriverStep=Instalando el controlador USB/IP (usbip-win2)...
pt.LaunchApp=Abrir o ZL Mixer agora
en.LaunchApp=Launch ZL Mixer now
es.LaunchApp=Abrir ZL Mixer ahora
pt.RemoveDriver=Também remover o driver USB/IP (usbip-win2)?%n%nO ZL Mixer instalou esse driver. Se nenhum outro programa o usa, clique em Sim.
en.RemoveDriver=Also remove the USB/IP driver (usbip-win2)?%n%nZL Mixer installed this driver. If no other program uses it, click Yes.
es.RemoveDriver=¿Quitar también el controlador USB/IP (usbip-win2)?%n%nZL Mixer instaló este controlador. Si ningún otro programa lo usa, haga clic en Sí.

[Tasks]
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Code]
var
  WasMissing: Boolean;
  RemoveDriver: Boolean;

// Chamada pelo [Registry] durante a instalação, mas o valor é o que existia ANTES do driver ser instalado.
function DriverWasMissing(): Boolean;
begin
  Result := WasMissing;
end;

function InitializeSetup(): Boolean;
begin
  WasMissing := not FileExists(ExpandConstant('{commonpf}\USBip\usbip.exe'));
  Result := True;
end;

function InitializeUninstall(): Boolean;
var
  Installed: Cardinal;
begin
  Result := True;
  RemoveDriver := False;
  // Só pergunta se foi o ZL Mixer que instalou o driver (gravado na instalação).
  if RegQueryDWordValue(HKLM, 'Software\ZL Mixer', 'InstalledUsbip', Installed) and (Installed = 1) then
  begin
    if UninstallSilent then
      RemoveDriver := True
    else
      RemoveDriver := MsgBox(CustomMessage('RemoveDriver'), mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if (CurUninstallStep = usPostUninstall) and RemoveDriver then
  begin
    Exec(ExpandConstant('{commonpf}\USBip\unins000.exe'), '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART',
         '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;

[Files]
; Aplicativo (self-contained: não precisa de .NET instalado)
Source: "..\publish\ZLMixer\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Servidor de canais USB/IP (escuta somente em 127.0.0.1:3240 e o feed em 127.0.0.1:3241)
Source: "..\publish\usbip-prototipo\*"; DestDir: "{app}\usbip"; Flags: ignoreversion recursesubdirs createallsubdirs
; Driver usbip-win2 (instalado em silêncio no passo [Run] e apagado depois)
Source: "..\downloads\{#DriverInstaller}"; DestDir: "{tmp}"; Flags: deleteafterinstall
; Documentação: portas e notas
Source: "LEIA-ME.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\ZL Mixer"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,ZL Mixer}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\ZL Mixer"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Marca que o ZL Mixer instalou o driver (só então a desinstalação pode removê-lo).
Root: HKLM; Subkey: "Software\ZL Mixer"; ValueType: dword; ValueName: "InstalledUsbip"; ValueData: "1"; Flags: uninsdeletekey; Check: DriverWasMissing
; Iniciar com o Windows (apenas se a opção estiver marcada). Some ao desinstalar.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ZLMixer"; ValueData: """{app}\{#AppExe}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{tmp}\{#DriverInstaller}"; Parameters: "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"; StatusMsg: "{cm:DriverStep}"; Flags: waituntilterminated
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Devolve a saída de áudio padrão antes de encerrar, para o Windows não ficar com "ZL Mixer - Jogo".
Filename: "{app}\{#AppExe}"; Parameters: "--restore-default"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreDefaultOutput"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM usbip-prototipo.exe"; Flags: runhidden; RunOnceId: "StopChannelServer"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "StopZLMixer"

[UninstallDelete]
; Dados do usuário: idioma, presets de EQ e estado do mixer.
Type: filesandordirs; Name: "{localappdata}\ZLMixer"
