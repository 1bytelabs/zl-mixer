; ZL Mixer - instalador no padrão dos programas ZL (modelo de Marca_ZL\Padrao_Instalador).
; Antes de compilar: rodar os dois "dotnet publish" para ..\publish e `python -I gerar-lateral.py <versão>` (gera side_pt.bmp).
; Compilar: ISCC.exe ZLMixer.iss
#define Nome     "ZL Mixer"
#define Versao   "0.1.13"
#define Exe      "ZLMixer.exe"
#define Publish  "..\publish\ZLMixer"          ; pasta com o programa pronto
#define Icone    "..\Resources\zlmixer.ico"    ; copiado da logo oficial ZM
#define Tamanho  "300 MB"
#define DriverInstaller "USBip-0.9.8.1-x64.exe"
; Só se o programa abre um tipo próprio de arquivo (senão apague a linha):
;#define Ext     "zlx"

[Setup]
AppName={#Nome}
AppVersion={#Versao}
; Programa que já foi distribuído: mantenha o AppId antigo, para atualizar por cima.
AppId={{5C1E7A92-3B8D-4F60-9E2A-7D4B1C8F0A21}
AppPublisher=1Byte Labs
DefaultDirName={autopf}\{#Nome}
DefaultGroupName={#Nome}
OutputDir=..\..\dist
OutputBaseFilename={#StringChange(Nome, " ", "")}-Setup-{#Versao}
SetupIconFile={#Icone}
UninstallDisplayIcon={app}\{#Exe}
Compression=lzma2/max
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
WizardStyle=modern dark
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
#ifdef Ext
ChangesAssociations=yes
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
en.DesktopIcon=Create a desktop shortcut
pt.DesktopIcon=Criar atalho na Área de Trabalho
es.DesktopIcon=Crear un acceso directo en el escritorio
en.RunApp=Open {#Nome}
pt.RunApp=Abrir o {#Nome}
es.RunApp=Abrir {#Nome}

en.StartTitle=Let's install
pt.StartTitle=Vamos instalar
es.StartTitle=Vamos a instalar
en.StartSub=Free. It takes less than a minute.
pt.StartSub=Gratuito. Leva menos de um minuto.
es.StartSub=Gratuito. Tarda menos de un minuto.
en.InstallIn=Install in
pt.InstallIn=Instalar em
es.InstallIn=Instalar en
#ifdef Ext
en.Assoc=Open project files (.{#Ext}) with {#Nome}
pt.Assoc=Abrir arquivos de projeto (.{#Ext}) com o {#Nome}
es.Assoc=Abrir archivos de proyecto (.{#Ext}) con {#Nome}
#endif
en.AutoStart=Start {#Nome} when Windows starts
pt.AutoStart=Iniciar o {#Nome} com o Windows
es.AutoStart=Iniciar {#Nome} al iniciar Windows
en.DriverStep=Installing the USB/IP driver (usbip-win2)...
pt.DriverStep=Instalando o driver USB/IP (usbip-win2)...
es.DriverStep=Instalando el controlador USB/IP (usbip-win2)...
pt.RemoveDriver=Também remover o driver USB/IP (usbip-win2)?%n%nO ZL Mixer instalou esse driver. Se nenhum outro programa o usa, clique em Sim.
en.RemoveDriver=Also remove the USB/IP driver (usbip-win2)?%n%nZL Mixer installed this driver. If no other program uses it, click Yes.
es.RemoveDriver=¿Quitar también el controlador USB/IP (usbip-win2)?%n%nZL Mixer instaló este controlador. Si ningún otro programa lo usa, haga clic en Sí.
en.Space=Takes about {#Tamanho}
pt.Space=Ocupa cerca de {#Tamanho}
es.Space=Ocupa unos {#Tamanho}
en.Installing=Installing…
pt.Installing=Instalando…
es.Installing=Instalando…
en.DoneTitle={#Nome} installed
pt.DoneTitle={#Nome} instalado
es.DoneTitle={#Nome} instalado
en.DoneBoth=It is in the Start Menu and on the Desktop.
pt.DoneBoth=Já está no Menu Iniciar e na Área de Trabalho.
es.DoneBoth=Ya está en el Menú Inicio y en el Escritorio.
en.DoneStart=It is in the Start Menu.
pt.DoneStart=Já está no Menu Iniciar.
es.DoneStart=Ya está en el Menú Inicio.
#ifdef Ext
en.ProjFile={#Nome} project
pt.ProjFile=Projeto do {#Nome}
es.ProjFile=Proyecto de {#Nome}
#endif

[Files]
; Aplicativo (self-contained: não precisa de .NET instalado)
Source: "{#Publish}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; BeforeInstall: MostraArquivo
; Servidor de canais USB/IP (escuta somente em 127.0.0.1:3240 e o feed em 127.0.0.1:3241)
Source: "..\publish\usbip-prototipo\*"; DestDir: "{app}\usbip"; Flags: ignoreversion recursesubdirs createallsubdirs; BeforeInstall: MostraArquivo
; Driver usbip-win2 (instalado em silêncio no passo [Run] e apagado depois)
Source: "..\downloads\{#DriverInstaller}"; DestDir: "{tmp}"; Flags: deleteafterinstall
; Documentação: portas e notas
Source: "LEIA-ME.txt"; DestDir: "{app}"; Flags: ignoreversion
; lateral gerada pelo gerar-lateral.py (frase só em português: o mesmo BMP serve aos três idiomas)
Source: "side_pt.bmp"; DestDir: "{tmp}"; DestName: "side_pt.bmp"; Flags: dontcopy
Source: "side_pt.bmp"; DestDir: "{tmp}"; DestName: "side_en.bmp"; Flags: dontcopy
Source: "side_pt.bmp"; DestDir: "{tmp}"; DestName: "side_es.bmp"; Flags: dontcopy

[Icons]
Name: "{group}\{#Nome}"; Filename: "{app}\{#Exe}"
Name: "{group}\{cm:UninstallProgram,{#Nome}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nome}"; Filename: "{app}\{#Exe}"; Check: WantDesktop

[Registry]
; Marca que o ZL Mixer instalou o driver (só então a desinstalação pode removê-lo).
Root: HKLM; Subkey: "Software\ZL Mixer"; ValueType: dword; ValueName: "InstalledUsbip"; ValueData: "1"; Flags: uninsdeletekey; Check: DriverWasMissing
; Iniciar com o Windows (apenas se a opção estiver marcada). Some ao desinstalar.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ZLMixer"; ValueData: """{app}\{#Exe}"""; Flags: uninsdeletevalue; Check: WantAutostart
#ifdef Ext
Root: HKA; Subkey: "Software\Classes\.{#Ext}"; ValueType: string; ValueData: "{#Nome}.Arquivo"; Flags: uninsdeletevalue; Check: WantAssoc
#endif

[Run]
Filename: "{tmp}\{#DriverInstaller}"; Parameters: "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"; StatusMsg: "{cm:DriverStep}"; Flags: waituntilterminated

[UninstallRun]
; Devolve a saída de áudio padrão antes de encerrar, para o Windows não ficar com "ZL Mixer - Jogo".
Filename: "{app}\{#Exe}"; Parameters: "--restore-default"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreDefaultOutput"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM usbip-prototipo.exe"; Flags: runhidden; RunOnceId: "StopChannelServer"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#Exe}"; Flags: runhidden; RunOnceId: "StopZLMixer"

[UninstallDelete]
; Dados do usuário: idioma, presets de EQ e estado do mixer.
Type: filesandordirs; Name: "{localappdata}\ZLMixer"

[Code]
// ---------- instalador em três telas: início, instalando (barra de progresso) e pronto ----------
var
  StartPage: TWizardPage;
  DirBox: TNewEdit;
  CkDesktop, CkAssoc, CkAutostart: TNewCheckBox;
  WasMissing: Boolean;
  RemoveDriver: Boolean;
  Side: TBitmapImage;
  FileList: TNewMemo;
  PctLabel, DoneText: TNewStaticText;
  OpenBtn: TNewButton;

function WantDesktop: Boolean;
begin
  Result := CkDesktop.Checked;
end;

function WantAutostart: Boolean;
begin
  Result := CkAutostart.Checked;
end;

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

#ifdef Ext
function WantAssoc: Boolean;
begin
  Result := CkAssoc.Checked;
end;
#endif

// lista dos arquivos que vão sendo copiados (só os 500 mais recentes ficam na tela)
procedure MostraArquivo;
var
  f, base: String;
begin
  f := ExpandConstant(CurrentFileName);
  base := AddBackslash(ExpandConstant('{app}'));
  if Pos(Lowercase(base), Lowercase(f)) = 1 then Delete(f, 1, Length(base));
  if FileList.Lines.Count > 500 then FileList.Lines.Delete(0);
  FileList.Lines.Add(f);
  FileList.SelStart := Length(FileList.Text);
  SendMessage(FileList.Handle, $00B7, 0, 0);
end;

function NewText(AParent: TWinControl; const Caption: String; X, Y, W, H, Size: Integer; Bold: Boolean): TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := AParent;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.Left := X;
  Result.Top := Y;
  Result.Width := W;
  Result.Height := H;
  if Size > 0 then Result.Font.Size := Size;
  if Bold then Result.Font.Style := [fsBold];
  Result.Caption := Caption;
end;

procedure BrowseClick(Sender: TObject);
var
  d: String;
begin
  d := DirBox.Text;
  if BrowseForFolder('', d, True) then
  begin
    if CompareText(ExtractFileName(d), '{#Nome}') <> 0 then d := AddBackslash(d) + '{#Nome}';
    DirBox.Text := d;
  end;
end;

procedure OpenClick(Sender: TObject);
var
  code: Integer;
begin
  ExecAsOriginalUser(ExpandConstant('{app}\{#Exe}'), '', '', SW_SHOWNORMAL, ewNoWait, code);
  WizardForm.NextButton.OnClick(WizardForm.NextButton);
end;

procedure InitializeWizard;
var
  art, w, h, x: Integer;
  P: TNewNotebookPage;
  Browse: TNewButton;
  lang: String;
begin
  art := ScaleX(220);
  WizardForm.ClientWidth := ScaleX(680);
  WizardForm.ClientHeight := ScaleY(430);
  WizardForm.MainPanel.Visible := False;
  WizardForm.Bevel1.Visible := False;
  WizardForm.Bevel.Visible := False;
  WizardForm.OuterNotebook.SetBounds(art, 0, WizardForm.ClientWidth - art, WizardForm.ClientHeight - ScaleY(48));
  x := ScaleX(26);
  w := WizardForm.OuterNotebook.Width - 2 * x;
  h := WizardForm.OuterNotebook.Height - ScaleY(30);
  WizardForm.InnerNotebook.SetBounds(x, ScaleY(24), w, h);

  lang := ActiveLanguage;
  ExtractTemporaryFile('side_' + lang + '.bmp');
  Side := TBitmapImage.Create(WizardForm);
  Side.Parent := WizardForm;
  Side.SetBounds(0, 0, art, WizardForm.ClientHeight);
  Side.Stretch := True;
  Side.Bitmap.LoadFromFile(ExpandConstant('{tmp}\side_' + lang + '.bmp'));
  Side.BringToFront;

  // 1 · início
  StartPage := CreateCustomPage(wpWelcome, CustomMessage('StartTitle'), '');
  NewText(StartPage.Surface, CustomMessage('StartTitle'), 0, 0, w, ScaleY(32), 16, True);
  NewText(StartPage.Surface, CustomMessage('StartSub'), 0, ScaleY(36), w, ScaleY(20), 0, False);
  NewText(StartPage.Surface, CustomMessage('InstallIn'), 0, ScaleY(78), w, ScaleY(18), 0, False);
  DirBox := TNewEdit.Create(WizardForm);
  DirBox.Parent := StartPage.Surface;
  DirBox.SetBounds(0, ScaleY(98), w - ScaleX(104), ScaleY(23));
  DirBox.Text := WizardForm.DirEdit.Text;
  Browse := TNewButton.Create(WizardForm);
  Browse.Parent := StartPage.Surface;
  Browse.SetBounds(w - ScaleX(96), ScaleY(96), ScaleX(96), ScaleY(27));
  Browse.Caption := SetupMessage(msgButtonWizardBrowse);
  Browse.OnClick := @BrowseClick;
  CkDesktop := TNewCheckBox.Create(WizardForm);
  CkDesktop.Parent := StartPage.Surface;
  CkDesktop.SetBounds(0, ScaleY(142), w, ScaleY(21));
  CkDesktop.Caption := CustomMessage('DesktopIcon');
  CkDesktop.Checked := True;
  CkAutostart := TNewCheckBox.Create(WizardForm);
  CkAutostart.Parent := StartPage.Surface;
  CkAutostart.SetBounds(0, ScaleY(170), w, ScaleY(21));
  CkAutostart.Caption := CustomMessage('AutoStart');
  CkAutostart.Checked := False;
#ifdef Ext
  CkAssoc := TNewCheckBox.Create(WizardForm);
  CkAssoc.Parent := StartPage.Surface;
  CkAssoc.SetBounds(0, ScaleY(198), w, ScaleY(21));
  CkAssoc.Caption := CustomMessage('Assoc');
  CkAssoc.Checked := True;
#endif
  NewText(StartPage.Surface, CustomMessage('Space'), 0, StartPage.SurfaceHeight - ScaleY(22), w, ScaleY(18), 0, False);

  // 2 · instalando
  P := WizardForm.InstallingPage;
  WizardForm.StatusLabel.Visible := False;
  WizardForm.FilenameLabel.Visible := False;
  NewText(P, CustomMessage('Installing'), 0, 0, w, ScaleY(32), 16, True);
  PctLabel := NewText(P, '0%', 0, ScaleY(36), w, ScaleY(18), 0, False);
  WizardForm.ProgressGauge.SetBounds(0, ScaleY(62), w, ScaleY(10));
  FileList := TNewMemo.Create(WizardForm);
  FileList.Parent := P;
  FileList.SetBounds(0, ScaleY(88), w, WizardForm.InnerNotebook.Height - ScaleY(88));
  FileList.ReadOnly := True;
  FileList.TabStop := False;
  FileList.WordWrap := False;
  FileList.ScrollBars := ssNone;
  FileList.Font.Name := 'Consolas';
  FileList.Font.Size := 8;

  // 3 · pronto
  WizardForm.WizardBitmapImage2.Visible := False;
  WizardForm.FinishedHeadingLabel.SetBounds(x, ScaleY(110), w, ScaleY(36));
  WizardForm.FinishedHeadingLabel.Caption := CustomMessage('DoneTitle');
  WizardForm.FinishedLabel.Visible := False;
  WizardForm.RunList.Visible := False;
  DoneText := NewText(WizardForm.FinishedPage, '', x, ScaleY(152), w, ScaleY(40), 0, False);
  OpenBtn := TNewButton.Create(WizardForm);
  OpenBtn.Parent := WizardForm.FinishedPage;
  OpenBtn.SetBounds(x, ScaleY(212), w, ScaleY(40));
  OpenBtn.Caption := CustomMessage('RunApp');
  OpenBtn.Font.Style := [fsBold];
  OpenBtn.OnClick := @OpenClick;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  Side.BringToFront;
  if CurPageID = StartPage.ID then
  begin
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
    WizardForm.BackButton.Visible := False;
  end;
  if CurPageID = wpFinished then
  begin
    if WantDesktop then DoneText.Caption := CustomMessage('DoneBoth') else DoneText.Caption := CustomMessage('DoneStart');
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = StartPage.ID then WizardForm.DirEdit.Text := DirBox.Text;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  if MaxProgress > 0 then PctLabel.Caption := IntToStr((CurProgress div 100) * 100 div ((MaxProgress div 100) + 1)) + '%';
end;

