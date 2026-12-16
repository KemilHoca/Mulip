<#
  Mulip'in kullandığı FFmpeg sürümünü indirir ve tools/ffmpeg/bin klasörüne açar.
  Yalnız aşağıda sabitlenen dosya kabul edilir; SHA-256 özeti tutmazsa hiçbir şey açılmaz.
  Sisteme kurulum yapmaz, PATH'i değiştirmez.
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$release = 'autobuild-2026-11-30-12-45'
$name = 'ffmpeg-n8.1.3-1018-g945159fc5b-win64-lgpl-shared-8.1'
$expected = 'ee25bbe9f737686b2184ff119cada3f3db3371e73d9a5839c63feaee84537d4e'
$url = "https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/$release/$name.zip"

$target = Join-Path $PSScriptRoot 'bin'
$stamp = Join-Path $target 'version.txt'
if ((Test-Path $stamp) -and ((Get-Content $stamp -Raw).Trim() -eq $name)) {
    Write-Output "FFmpeg zaten hazir: $name"
    exit 0
}

$work = Join-Path $PSScriptRoot ('indirme-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    $zip = Join-Path $work 'ffmpeg.zip'
    Write-Output "Indiriliyor (yaklasik 82 MB): $url"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing

    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $expected) {
        throw "SHA-256 tutmuyor. Beklenen $expected, gelen $actual. Dosya kullanilmadi."
    }

    Expand-Archive $zip $work
    $source = Join-Path $work $name
    New-Item -ItemType Directory $target -Force | Out-Null

    # ffplay gerekmez. Lisans metni programla birlikte durmalidir.
    Copy-Item (Join-Path $source 'bin\*.dll') $target -Force
    Copy-Item (Join-Path $source 'bin\ffmpeg.exe'), (Join-Path $source 'bin\ffprobe.exe') $target -Force
    Copy-Item (Join-Path $source 'LICENSE.txt') (Join-Path $target 'FFMPEG-LICENSE.txt') -Force
    Set-Content $stamp $name -Encoding ascii
    Write-Output "FFmpeg hazir: $target"
}
finally {
    Remove-Item $work -Recurse -Force
}
