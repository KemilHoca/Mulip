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
WizardStyle=modern
; Açık Mulip dosyaları kilitler; kurulum kapatılmasını önerir.
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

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
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  Data := ExpandConstant('{localappdata}\Mulip\MulipData');
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent and DirExists(Data) then
    MsgBox(FmtMessage(CustomMessage('DataKept'), [Data]), mbInformation, MB_OK);
end;
