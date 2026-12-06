#!/bin/bash
# Build self-contained Mac .app bundles for Apple Silicon and Intel.
# This can run on macOS, or on Linux (dotnet can publish osx RIDs from Linux).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/mac-packages"
APPNAME="ModFolderLauncher"
VERSION="1.2.0"

make_app() {
  local rid="$1"
  local label="$2"
  local pub="$OUT/publish-$rid"
  local app="$OUT/$APPNAME-$label.app"
  rm -rf "$pub" "$app"
  dotnet publish "$ROOT/src/ModFolderLauncher/ModFolderLauncher.csproj" \
    -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=false \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -o "$pub"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$pub"/. "$app/Contents/MacOS/"
  chmod +x "$app/Contents/MacOS/$APPNAME"
  cat > "$app/Contents/Info.plist" << PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key><string>en</string>
  <key>CFBundleExecutable</key><string>$APPNAME</string>
  <key>CFBundleIdentifier</key><string>com.joechip.modfolderlauncher</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>$APPNAME</string>
  <key>CFBundleDisplayName</key><string>ModFolderLauncher</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSPrincipalClass</key><string>NSApplication</string>
</dict>
</plist>
PLIST
  # Ad-hoc sign on Mac only; unsigned apps from Linux need right-click → Open.
  if command -v codesign >/dev/null 2>&1; then
    codesign --force --deep --sign - "$app" || true
  fi
  OUT="$OUT" APP_PATH="$app" ZIP_NAME="$APPNAME-$label-unsigned.zip" python3 - <<"PY"
import zipfile, os
from pathlib import Path
out = Path(os.environ["OUT"])
app = Path(os.environ["APP_PATH"])
zip_path = out / os.environ["ZIP_NAME"]
with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as z:
    for f in app.rglob("*"):
        if f.is_file():
            z.write(f, f.relative_to(out))
PY
  echo "Built $app"
}

mkdir -p "$OUT"
make_app osx-arm64 AppleSilicon
make_app osx-x64 Intel
echo "Packages are in $OUT"
