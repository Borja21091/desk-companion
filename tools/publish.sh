#!/usr/bin/env bash
# Builds the Windows exe and installer (the installer needs makensis) and the two macOS apps. Works on Linux, Windows (Git Bash), and macOS.
#   tools/publish.sh [win-x64|osx-arm64|osx-x64]...   default: all three
#   VERSION=1.2.3 tools/publish.sh                   another version than the one in Directory.Build.props (used by the release workflow)
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
version="${VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}"
targets=("$@")
[ ${#targets[@]} -gt 0 ] || targets=(win-x64 osx-arm64 osx-x64)
mkdir -p dist

for rid in "${targets[@]}"; do
  out="publish/$rid"
  rm -rf "$out"
  if [[ $rid == win-* ]]; then
    dotnet publish src/DeskCompanion -c Release -r "$rid" --self-contained true -p:Version="$version" -p:PublishSingleFile=true \
      -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$out" -v quiet -nologo
    cp "$out/DeskCompanion.exe" "dist/DeskCompanion-$version.exe"
    # The installer's files: native libraries stay beside the exe (no unpacking into %TEMP% at start).
    setup="publish/$rid-setup"
    rm -rf "$setup"
    dotnet publish src/DeskCompanion -c Release -r "$rid" --self-contained true -p:Version="$version" -p:PublishSingleFile=true \
      -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$setup" -v quiet -nologo
    if command -v makensis >/dev/null; then
      core="${version%%-*}"
      makensis -V2 -DVERSION="$version" -DVERSION_NUM="$core.0" -DPUBLISHDIR="$PWD/$setup" -DAPPICON="$PWD/src/DeskCompanion/Assets/app.ico" \
        -DOUTFILE="$PWD/dist/DeskCompanion-Setup-$version.exe" installer/DeskCompanion.nsi
    else
      echo "makensis not found: no installer built"
    fi
  else
    dotnet publish src/DeskCompanion -c Release -r "$rid" --self-contained true -p:Version="$version" -p:DebugType=none -o "$out" -v quiet -nologo
    app="publish/app-$rid/Desk Companion.app"
    rm -rf "publish/app-$rid"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    cp -R "$out/." "$app/Contents/MacOS/"
    cp src/DeskCompanion/Assets/app.icns "$app/Contents/Resources/"
    cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Desk Companion</string>
  <key>CFBundleIdentifier</key><string>io.github.borja21091.deskcompanion</string>
  <key>CFBundleExecutable</key><string>DeskCompanion</string>
  <key>CFBundleIconFile</key><string>app</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$version</string>
  <key>CFBundleVersion</key><string>$version</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
EOF
    chmod +x "$app/Contents/MacOS/DeskCompanion"
    # On a Mac the whole app is signed ad hoc; elsewhere only the executable carries the ad-hoc signature of the .NET SDK.
    if command -v codesign >/dev/null; then codesign --force --deep --sign - "$app"; fi
    zipfile="$PWD/dist/DeskCompanion-$version-$rid.zip"
    rm -f "$zipfile"
    if command -v ditto >/dev/null; then ditto -c -k --keepParent "$app" "$zipfile"   # keeps the signature intact
    else (cd "publish/app-$rid" && zip -qry "$zipfile" "Desk Companion.app"); fi
  fi
done
ls -l dist
