<#
  Windows paketlerini artifacts klasörüne yapar: taşınabilir ZIP ve kurulum programı.
  Önce: tools/ffmpeg/Get-FFmpeg.ps1 ve tools/package/Get-Tools.ps1
  Çalıştırma (PowerShell): .\tools\package\build-windows.ps1
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$artifacts = Join-Path $root 'artifacts'
$folder = Join-Path $artifacts "windows\Mulip-$version"
$name = "Mulip-$version-windows-x64"

foreach ($required in 'tools\ffmpeg\bin\ffmpeg.exe', 'tools\package\bin\InnoSetup\ISCC.exe') {
    if (-not (Test-Path (Join-Path $root $required))) { throw "Eksik: $required. Once Get-FFmpeg.ps1 ve Get-Tools.ps1 betiklerini calistirin." }
}

if (Test-Path (Join-Path $artifacts 'windows')) { Remove-Item (Join-Path $artifacts 'windows') -Recurse -Force }
New-Item -ItemType Directory $artifacts -Force | Out-Null

# Paket kilidi (packages.lock.json) tek bir isletim sistemi icin degismesin diye kilit baska yere yazilir.
dotnet publish (Join-Path $root 'src\Mulip.Desktop') -c Release -r win-x64 --self-contained true -o $folder `
    -p:DebugType=none -p:PublishReadyToRun=true '-p:NuGetLockFilePath=obj\publish.lock.json' --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz: $LASTEXITCODE" }
# Hata ayiklama simgeleri pakete girmez (100 MB).
Get-ChildItem $folder -Recurse -Filter *.pdb | Remove-Item
foreach ($required in 'Mulip.Desktop.exe', 'ffmpeg\ffmpeg.exe', 'ffmpeg\FFMPEG-LICENSE.txt', 'THIRD-PARTY-LICENSES.txt', 'LICENSE.txt') {
    if (-not (Test-Path (Join-Path $folder $required))) { throw "Pakette eksik dosya: $required" }
}

$zip = Join-Path $artifacts "$name.zip"
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($folder, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)

& (Join-Path $PSScriptRoot 'bin\InnoSetup\ISCC.exe') /Q "/DAppVersion=$version" "/DSourceFolder=$folder" "/DOutputFolder=$artifacts" "/DOutputName=$name-kurulum" `
    (Join-Path $PSScriptRoot 'windows\Mulip.iss')
if ($LASTEXITCODE -ne 0) { throw "Kurulum programi yapilamadi: $LASTEXITCODE" }

Get-ChildItem $artifacts -File -Filter "$name*" | ForEach-Object {
    '{0}  {1}  ({2:N0} MB)' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name, ($_.Length / 1MB)
}
