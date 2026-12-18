#!/usr/bin/env bash
# Builds Eendraad.app (self-contained, ad-hoc signed) and a zip of it. macOS only.
# Usage: build/package-macos.sh [osx-arm64|osx-x64]
set -euo pipefail
cd "$(dirname "$0")/.."

RID="${1:-osx-arm64}"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)"
OUT="artifacts/Eendraad-$VERSION-$RID"
APP="$OUT/Eendraad.app"

rm -rf "$OUT" "artifacts/publish-$RID"
dotnet publish src/Eendraad.Desktop -c Release -r "$RID" --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "artifacts/publish-$RID"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "artifacts/publish-$RID/Eendraad" "$APP/Contents/MacOS/Eendraad"

# Icon: build an .icns from the PNG
ICONSET="$OUT/icon.iconset"
mkdir -p "$ICONSET"
for s in 16 32 64 128 256 512; do
  sips -z $s $s src/Eendraad.App/Assets/icon.png --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
  sips -z $((s*2)) $((s*2)) src/Eendraad.App/Assets/icon.png --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/Eendraad.icns"
rm -rf "$ICONSET"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Eendraad</string>
  <key>CFBundleDisplayName</key><string>Eendraad</string>
  <key>CFBundleIdentifier</key><string>io.github.eendraad.app</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleExecutable</key><string>Eendraad</string>
  <key>CFBundleIconFile</key><string>Eendraad</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

# Ad-hoc signature: required for arm64 to run at all. It is not a notarised developer signature.
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"

ditto -c -k --keepParent "$APP" "$OUT.zip"
echo "Built $OUT.zip"
