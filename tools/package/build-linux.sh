#!/usr/bin/env bash
# Linux paketlerini artifacts klasörüne yapar: DEB ve AppImage (x64). Linux'ta çalıştırılır.
# Önce: tools/ffmpeg/get-ffmpeg-linux.sh. AppImage araçları tools/package/bin içindedir (Get-Tools.ps1 veya aşağıdaki adresler).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
here="$root/tools/package"
artifacts="$root/artifacts"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")"
name="Mulip-$version-linux-x64"

# Windows'tan paylaşılan klasörde dosya izinleri tutulmaz; paketler Linux'un kendi diskinde hazırlanır.
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$artifacts" "$here/bin"

fetch() {
    [ -f "$here/bin/$1" ] || curl --fail --location --silent --show-error --output "$here/bin/$1" "$2"
    echo "$3  $here/bin/$1" | sha256sum --check --quiet
}
fetch appimagetool-x86_64.AppImage \
    https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage \
    ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0
fetch appimage-runtime-x86_64 \
    https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64 \
    2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d

[ -f "$root/tools/ffmpeg/bin-linux/version.txt" ] || { echo "Eksik: tools/ffmpeg/bin-linux. Önce get-ffmpeg-linux.sh çalıştırın." >&2; exit 1; }

app="$work/app"
dotnet publish "$root/src/Mulip.Desktop" -c Release -r linux-x64 --self-contained true -o "$app" \
    -p:DebugType=none -p:PublishReadyToRun=true -p:NuGetLockFilePath=obj/publish.lock.json --nologo -v quiet
find "$app" -name '*.pdb' -delete
find "$app" -type d -exec chmod 755 {} +
find "$app" -type f -exec chmod 644 {} +
chmod 755 "$app/Mulip.Desktop" "$app/ffmpeg/ffmpeg" "$app/ffmpeg/ffprobe"
if [ -f "$app/createdump" ]; then chmod 755 "$app/createdump"; fi
for required in Mulip.Desktop ffmpeg/ffmpeg ffmpeg/FFMPEG-LICENSE.txt THIRD-PARTY-LICENSES.txt LICENSE.txt; do
    [ -f "$app/$required" ] || { echo "Pakette eksik dosya: $required" >&2; exit 1; }
done

# İki paketin ortak klasör düzeni
layout() {
    mkdir -p "$1/usr/lib" "$1/usr/share/applications"
    cp -a "$app" "$1/usr/lib/mulip"
    install -m 644 "$here/linux/mulip.desktop" "$1/usr/share/applications/mulip.desktop"
    for size in 48 128 256 512; do
        mkdir -p "$1/usr/share/icons/hicolor/${size}x$size/apps"
        install -m 644 "$here/icons/mulip-$size.png" "$1/usr/share/icons/hicolor/${size}x$size/apps/mulip.png"
    done
}

# DEB: program /usr/lib/mulip içine kurulur. Kaldırma betiği yoktur; kullanıcının ~/.local/share/Mulip verisine dokunulmaz.
deb="$work/deb"
layout "$deb"
mkdir -p "$deb/DEBIAN" "$deb/usr/bin" "$deb/usr/share/doc/mulip"
ln -s ../lib/mulip/Mulip.Desktop "$deb/usr/bin/mulip"
ln -s ../../../lib/mulip/THIRD-PARTY-LICENSES.txt "$deb/usr/share/doc/mulip/copyright"
cat > "$deb/DEBIAN/control" <<CONTROL
Package: mulip
Version: $version
Architecture: amd64
Maintainer: Mulip <https://github.com/KemilHoca/Mulip>
Homepage: https://github.com/KemilHoca/Mulip
Section: sound
Priority: optional
Installed-Size: $(du -sk "$deb/usr" | cut -f1)
Depends: libc6 (>= 2.31), libstdc++6, zlib1g, libfontconfig1, libx11-6, libice6, libsm6, libasound2t64 | libasound2, libicu78 | libicu76 | libicu74 | libicu72 | libicu71 | libicu70 | libicu67
Recommends: libpulse0, libgl1, gnome-keyring | kwalletmanager
Description: Local, offline music library
 Mulip keeps your music library on your own computer, in encrypted accounts.
 It imports music as FLAC, plays it, shows lyrics and videos and keeps
 statistics. It never connects to the internet.
CONTROL
dpkg-deb --build --root-owner-group -Zxz "$deb" "$artifacts/$name.deb" > /dev/null

# AppImage: tek dosya, kurulum gerektirmez.
image="$work/Mulip.AppDir"
layout "$image"
cp "$here/linux/AppRun" "$image/AppRun"
chmod 755 "$image/AppRun"
cp "$here/linux/mulip.desktop" "$image/mulip.desktop"
cp "$here/icons/mulip-256.png" "$image/mulip.png"
ln -s mulip.png "$image/.DirIcon"
cp "$here/bin/appimagetool-x86_64.AppImage" "$work/appimagetool"
chmod 755 "$work/appimagetool"
(cd "$work" && ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 ./appimagetool --no-appstream --runtime-file "$here/bin/appimage-runtime-x86_64" \
    "$image" "$work/$name.AppImage" > "$work/appimagetool.log" 2>&1) || { cat "$work/appimagetool.log" >&2; exit 1; }
cp "$work/$name.AppImage" "$artifacts/$name.AppImage"
chmod 755 "$artifacts/$name.AppImage"

(cd "$artifacts" && sha256sum "$name.deb" "$name.AppImage" && ls -lh "$name.deb" "$name.AppImage")
