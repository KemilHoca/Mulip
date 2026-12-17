#!/usr/bin/env bash
# Mulip'in Linux'ta kullandığı FFmpeg'i indirir ve tools/ffmpeg/bin-linux klasörüne açar.
# Yalnız aşağıda sabitlenen dosya kabul edilir; SHA-256 özeti tutmazsa hiçbir şey açılmaz.
# Sisteme kurulum yapmaz. Windows için: Get-FFmpeg.ps1
set -euo pipefail

release='autobuild-2026-11-30-12-45'
name='ffmpeg-n8.1.3-1018-g945159fc5b-linux64-lgpl-shared-8.1'
expected='179ac9ed630bb93420b17fd21a4c790cf32e10e6a171ea40decff096d103f727'
url="https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/$release/$name.tar.xz"

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
target="$here/bin-linux"
if [ "$(cat "$target/version.txt" 2>/dev/null || true)" = "$name" ]; then
    echo "FFmpeg zaten hazır: $name"
    exit 0
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
echo "İndiriliyor (yaklaşık 49 MB): $url"
curl --fail --location --silent --show-error --output "$work/ffmpeg.tar.xz" "$url"
echo "$expected  $work/ffmpeg.tar.xz" | sha256sum --check --quiet
tar -xJf "$work/ffmpeg.tar.xz" -C "$work"

# Programlar kitaplıkları kendi klasörlerinde arasın diye hepsi yan yana durur; kitaplığın yalnız programın
# istediği adı (ör. libavcodec.so.62) kopyalanır, bağlantı dosyası bırakılmaz.
mkdir -p "$target"
cp "$work/$name/bin/ffmpeg" "$work/$name/bin/ffprobe" "$target/"
for library in "$work/$name/lib/"*.so.[0-9]*; do
    case "$(basename "$library")" in
        *.so.*.*) ;;
        *) cp -L "$library" "$target/" ;;
    esac
done
cp "$work/$name/LICENSE.txt" "$target/FFMPEG-LICENSE.txt"
echo "$name" > "$target/version.txt"
echo "FFmpeg hazır: $target"
