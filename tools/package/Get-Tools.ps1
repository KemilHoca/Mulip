<#
  Paketleme araçlarını indirir ve tools/package/bin klasörüne koyar: Inno Setup (Windows kurulum programı) ve
  AppImage araçları (Linux). Yalnız aşağıda sabitlenen dosyalar kabul edilir; SHA-256 özeti tutmazsa kullanılmaz.
  Inno Setup bilgisayara kurulmaz; taşınabilir kipte bu klasöre açılır.
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$target = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory $target -Force | Out-Null

function Get-VerifiedFile($name, $url, $expected) {
    $path = Join-Path $target $name
    if ((Test-Path $path) -and (Get-FileHash $path -Algorithm SHA256).Hash -eq $expected) {
        Write-Output "Zaten hazir: $name"
        return
    }

    Write-Output "Indiriliyor: $url"
    Invoke-WebRequest $url -OutFile "$path.tmp" -UseBasicParsing
    $actual = (Get-FileHash "$path.tmp" -Algorithm SHA256).Hash
    if ($actual -ne $expected) {
        Remove-Item "$path.tmp"
        throw "SHA-256 tutmuyor ($name). Beklenen $expected, gelen $actual. Dosya kullanilmadi."
    }

    Move-Item "$path.tmp" $path -Force
}

Get-VerifiedFile 'innosetup-6.7.4.exe' `
    'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' `
    'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
Get-VerifiedFile 'appimagetool-x86_64.AppImage' `
    'https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage' `
    'ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0'
Get-VerifiedFile 'appimage-runtime-x86_64' `
    'https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64' `
    '2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d'

$inno = Join-Path $target 'InnoSetup'
if (-not (Test-Path (Join-Path $inno 'ISCC.exe'))) {
    # /PORTABLE=1: kayit defterine ve Baslat menusune yazmaz.
    $setup = Start-Process (Join-Path $target 'innosetup-6.7.4.exe') -Wait -PassThru -ArgumentList `
        '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/PORTABLE=1', "/DIR=`"$inno`""
    if ($setup.ExitCode -ne 0) { throw "Inno Setup acilamadi: $($setup.ExitCode)" }
}

Write-Output "Araclar hazir: $target"
