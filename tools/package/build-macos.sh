#!/usr/bin/env bash
# macOS paketini artifacts klasörüne yapar: Mulip.app içeren DMG. Yalnız Mac'te, çalıştığı Mac'in işlemcisi için çalışır.
# Gereken: .NET 10 SDK ve Xcode Komut Satırı Araçları. FFmpeg yoksa tools/ffmpeg/build-macos.sh ile derlenir.
set -euo pipefail

[ "$(uname -s)" = Darwin ] || { echo "Bu betik yalnız macOS'ta çalışır." >&2; exit 1; }
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
artifacts="$root/artifacts"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")"
[ "$(uname -m)" = arm64 ] && processor=arm64 || processor=x64
name="Mulip-$version-macos-$processor"

bash "$root/tools/ffmpeg/build-macos.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$artifacts" "$work/dmg"

app="$work/dmg/Mulip.app"
mkdir -p "$app/Contents/Resources"
dotnet publish "$root/src/Mulip.Desktop" -c Release -r "osx-$processor" --self-contained true -o "$app/Contents/MacOS" \
    -p:DebugType=none -p:PublishReadyToRun=true -p:NuGetLockFilePath=obj/publish.lock.json --nologo -v quiet
find "$app" -name '*.pdb' -delete
for required in Mulip.Desktop ffmpeg/ffmpeg ffmpeg/FFMPEG-LICENSE.txt THIRD-PARTY-LICENSES.txt LICENSE.txt; do
    [ -f "$app/Contents/MacOS/$required" ] || { echo "Pakette eksik dosya: $required" >&2; exit 1; }
done
chmod 755 "$app/Contents/MacOS/Mulip.Desktop" "$app/Contents/MacOS/ffmpeg/ffmpeg" "$app/Contents/MacOS/ffmpeg/ffprobe"
sed "s/@VERSION@/$version/g" "$root/tools/package/macos/Info.plist" > "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist" > /dev/null
cp "$root/tools/package/icons/mulip.icns" "$app/Contents/Resources/mulip.icns"

# Geliştirici sertifikası yoktur. Geçici imza, Apple Silicon'da uygulamanın çalışabilmesi için zorunludur; macOS yine
# "doğrulanamadı" uyarısı gösterir.
codesign --force --deep --sign - "$app"
codesign --verify --deep "$app"

ln -s /Applications "$work/dmg/Applications"
rm -f "$artifacts/$name.dmg"
hdiutil create -volname "Mulip $version" -srcfolder "$work/dmg" -format UDZO -quiet "$artifacts/$name.dmg"
shasum -a 256 "$artifacts/$name.dmg"
