; Mulip kurulum programı. build-windows.ps1 çağırır; sürüm ve klasörler oradan gelir.
; Yönetici izni istemez. Hesaplar ve demo %LOCALAPPDATA%\Mulip\MulipData içindedir; bu betik o klasöre hiç dokunmaz.

[Setup]
; Güncelleme ve kaldırma bu kimlikle tanınır; hiçbir zaman değiştirilmez.
AppId={{6F0C1E0B-3C55-4C5E-9E0D-6B7B0C7D4A21}
AppName=Mulip
AppVersion={#AppVersion}
AppVerName=Mulip {#AppVersion}
AppPublisher=Mulip
AppPublisherURL=https://github.com/KemilHoca/Mulip
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Mulip
DefaultGroupName=Mulip
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#OutputFolder}
OutputBaseFilename={#OutputName}
SetupIconFile=..\..\..\src\Mulip.Desktop\Assets\Mulip.ico
UninstallDisplayIcon={app}\Mulip.Desktop.exe
UninstallDisplayName=Mulip
Compression=lzma2/max
SolidCompression=yes
; Görünüm: Mulip'in koyu zemini, yeşil ışığı ve logosu. Görselleri Generate.cs üretir; her ekran ölçeği için ayrı boyut vardır.
WizardStyle=modern dark hidebevels
WizardBackImageFile=images\zemin-100.png,images\zemin-150.png,images\zemin-250.png
WizardBackImageOpacity=255
WizardImageFile=images\yan-100.png,images\yan-150.png,images\yan-250.png
WizardImageBackColor=none
WizardSmallImageFile=images\kose-100.png,images\kose-150.png,images\kose-250.png
WizardSmallImageBackColor=none
DisableWelcomePage=no
; Açık Mulip dosyaları kilitler; kurulum kapatılmasını önerir.
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
tr.WelcomeLabel1=Mulip'e hoş geldiniz
tr.WelcomeLabel2=Mulip, müziğinizi kendi bilgisayarınızda düzenler ve internetsiz çalar.%n%nŞimdi [name/ver] kurulacak. Yönetici izni gerekmez.%n%nMulip'in eski bir sürümü kuruluysa yenilenir; hesaplarınız ve müziğiniz yerinde kalır.
tr.SelectDirBrowseLabel=Devam etmek için Sonraki'ye, başka bir klasör seçmek için Göz at'a tıklayın.
tr.ReadyLabel2a=Kurulumu başlatmak için Kur'a, bir seçimi değiştirmek için Önceki'ye tıklayın.
tr.ReadyLabel2b=Kurulumu başlatmak için Kur'a tıklayın.
tr.FinishedHeadingLabel=Mulip hazır
tr.FinishedLabel=Kurulum tamamlandı. Mulip'i Başlat menüsünden açabilirsiniz.
tr.FinishedLabelNoIcons=Kurulum tamamlandı. Mulip'i Başlat menüsünden açabilirsiniz.
tr.ClickFinish=Kapatmak için Bitti'ye tıklayın.
en.WelcomeLabel1=Welcome to Mulip
en.WelcomeLabel2=Mulip organizes the music on your own computer and plays it without the internet.%n%n[name/ver] will now be installed. No administrator permission is needed.%n%nIf an older version of Mulip is installed, it is updated; your accounts and music stay where they are.
en.FinishedHeadingLabel=Mulip is ready
en.FinishedLabel=Setup is complete. You can open Mulip from the Start menu.
en.FinishedLabelNoIcons=Setup is complete. You can open Mulip from the Start menu.
en.ClickFinish=Click Finish to close.

[CustomMessages]
tr.DataKept=Mulip kaldırıldı. Hesaplarınız ve demo verileriniz silinmedi:%n%1%n%nMulip'i yeniden kurarsanız kaldığınız yerden devam edersiniz.
en.DataKept=Mulip was removed. Your accounts and demo data were not deleted:%n%1%n%nIf you install Mulip again, you continue where you left off.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceFolder}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Mulip"; Filename: "{app}\Mulip.Desktop.exe"
Name: "{autodesktop}\Mulip"; Filename: "{app}\Mulip.Desktop.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Mulip.Desktop.exe"; Description: "{cm:LaunchProgram,Mulip}"; Flags: nowait postinstall skipifsilent

[Code]
procedure OpenDeveloperPage(Sender: TObject);
var
  ErrorCode: Integer;
begin
  ShellExec('open', 'https://github.com/KemilHoca', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

procedure InitializeWizard();
var
  BuiltBy: TNewStaticText;
begin
  BuiltBy := TNewStaticText.Create(WizardForm);
  BuiltBy.Parent := WizardForm;
  BuiltBy.Caption := 'Built by KemilHoca';
  BuiltBy.Cursor := crHand;
  BuiltBy.OnClick := @OpenDeveloperPage;
  BuiltBy.Left := ScaleX(16);
  BuiltBy.Top := WizardForm.CancelButton.Top + (WizardForm.CancelButton.Height - BuiltBy.Height) div 2;
  BuiltBy.Anchors := [akLeft, akBottom];
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  Data := ExpandConstant('{localappdata}\Mulip\MulipData');
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent and DirExists(Data) then
    MsgBox(FmtMessage(CustomMessage('DataKept'), [Data]), mbInformation, MB_OK);
end;
