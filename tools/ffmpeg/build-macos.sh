#!/usr/bin/env bash
# macOS için LGPL FFmpeg'i resmî kaynak kodundan derler ve tools/ffmpeg/bin-macos klasörüne koyar. Çalıştığı Mac'in
# işlemcisi (Apple Silicon veya Intel) için derler; 10-20 dakika sürebilir. Sisteme kurulum yapmaz.
# Gereken: Xcode Komut Satırı Araçları (xcode-select --install).
#
# Hazır macOS derlemeleri GPL kodlayıcı (libx264) içerdiği için kullanılmaz. Bu derlemede HDR videoyu çevirmek (zimg) ve
# AV1 videoyu açmak (dav1d) yoktur; öteki ses ve video biçimleri çalışır.
set -euo pipefail

[ "$(uname -s)" = Darwin ] || { echo "Bu betik yalnız macOS'ta çalışır." >&2; exit 1; }
xcode-select -p >/dev/null 2>&1 || { echo "Önce şunu çalıştırın: xcode-select --install" >&2; exit 1; }

name='ffmpeg-8.1.4-macos-lgpl'
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
target="$here/bin-macos"
if [ "$(cat "$target/version.txt" 2>/dev/null || true)" = "$name $(uname -m)" ]; then
    echo "FFmpeg zaten hazır: $name"
    exit 0
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
prefix="$work/kurulum"
export MACOSX_DEPLOYMENT_TARGET=14.0
export PATH="$prefix/bin:$PATH"
jobs="$(sysctl -n hw.ncpu)"

# Yalnız burada yazılı dosyalar kabul edilir.
source_of() {
    echo "İndiriliyor: $2"
    curl --fail --location --silent --show-error --output "$work/$1.tar" "$2"
    echo "$3  $work/$1.tar" | shasum -a 256 --check --quiet
    mkdir -p "$work/$1"
    tar -xf "$work/$1.tar" -C "$work/$1" --strip-components 1
    cd "$work/$1"
}
build() {
    echo "Derleniyor: $(basename "$PWD")"
    { ./configure --prefix="$prefix" "$@" && make -j"$jobs" && make install; } > "$work/derleme.log" 2>&1 \
        || { tail -40 "$work/derleme.log" >&2; exit 1; }
}

source_of pkgconf https://distfiles.ariadne.space/pkgconf/pkgconf-3.0.11.tar.xz \
    d0cd841bc8e55b9da888106c00dc256d05b7d1d8e5a46f4be4eb4c5125bd2dc4
# Sistem klasörleri verilmezse pkgconf bizim kurulum klasörümüzü sistem klasörü sayar ve yolunu derleyiciye söylemez;
# vorbis o zaman ogg'u bulamaz.
build --disable-shared --with-system-includedir=/usr/include --with-system-libdir=/usr/lib
ln -sf pkgconf "$prefix/bin/pkg-config"
if [ "$(uname -m)" = x86_64 ]; then
    source_of nasm https://www.nasm.us/pub/nasm/releasebuilds/3.02/nasm-3.02.tar.xz \
        87336eba53b4acfe917424ab5d500d2b0054d9f5148d35c2273ccf2cfb712f0d
    build
fi
source_of lame https://downloads.sourceforge.net/project/lame/lame/4.1/lame-4.1.tar.gz \
    9e429838b6f7d222c1c8b13aba22adf51a3dbb5e85ef835a1a9dc3d17967bb11
# Yalnız kodlayıcı gerekir; MP3 çözücüsü (mpg123) FFmpeg'in kendisinde var.
CFLAGS='-O2 -Wno-implicit-function-declaration' ac_cv_prog_cc_c23=no build --disable-shared --enable-static --disable-frontend --disable-decoder
source_of ogg https://ftp.osuosl.org/pub/xiph/releases/ogg/libogg-1.3.6.tar.gz \
    83e6704730683d004d20e21b8f7f55dcb3383cdf84c0daedf30bde175f774638
build --disable-shared --enable-static
source_of vorbis https://ftp.osuosl.org/pub/xiph/releases/vorbis/libvorbis-1.3.7.tar.xz \
    b33cc4934322bcbf6efcbacf49e3ca01aadbea4114ec9589d1b1e9d20f72954b
# Bugünkü Mac bağlayıcısı bu eski seçeneği tanımıyor.
sed -i '' 's/ -force_cpusubtype_ALL//g' configure
build --disable-shared --enable-static --with-ogg="$prefix"
source_of ffmpeg https://ffmpeg.org/releases/ffmpeg-8.1.4.tar.xz \
    8155bdaf6640bfcec206d543a152832d1737a225eb64edf7d9e4f912f0f04bac
export PKG_CONFIG_PATH="$prefix/lib/pkgconfig"
build --pkg-config-flags=--static --extra-cflags="-I$prefix/include" --extra-ldflags="-L$prefix/lib" \
    --disable-autodetect --enable-zlib --enable-audiotoolbox --enable-videotoolbox --enable-libmp3lame --enable-libvorbis \
    --enable-version3 --disable-doc --disable-ffplay --disable-network --disable-debug

# Ağ desteği bilerek yoktur: Mulip internete bağlanmaz.
mkdir -p "$target"
cp "$prefix/bin/ffmpeg" "$prefix/bin/ffprobe" "$target/"
cp "$work/ffmpeg/COPYING.LGPLv3" "$target/FFMPEG-LICENSE.txt"
# Çıktı önce değişkene alınır: "grep -q" boruyu erken kapatınca pipefail doğru sonucu hata sayabiliyor.
configuration="$("$target/ffmpeg" -hide_banner -buildconf)"
grep -qE -- '--enable-(gpl|nonfree)' <<< "$configuration" && { echo "GPL içeren derleme kullanılamaz." >&2; exit 1; }
encoders="$("$target/ffmpeg" -hide_banner -encoders 2>/dev/null)"
for encoder in h264_videotoolbox libmp3lame libvorbis aac wmav2 flac; do
    grep -q " $encoder " <<< "$encoders" || { echo "Eksik kodlayıcı: $encoder" >&2; exit 1; }
done
echo "$name $(uname -m)" > "$target/version.txt"
echo "FFmpeg hazır: $target"
