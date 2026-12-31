#!/bin/zsh
# Makes out/Jilo Prototype.app for this Mac with an ad hoc signature.
cd "${0:A:h}" && . ./sdk.sh || exit 1
case "$(uname -m)" in
    arm64) runtime=osx-arm64 ;;
    x86_64) runtime=osx-x64 ;;
    *) print -u2 "Unsupported macOS architecture."; exit 1 ;;
esac

app="out/Jilo Prototype.app"
dotnet publish -c Release -m:1 -p:UseSharedCompilation=false -r "$runtime" --self-contained -v q --nologo -o "$app/Contents/MacOS" || exit 1
cat > "$app/Contents/Info.plist" <<'P' || exit 1
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Jilo Prototype</string>
<key>CFBundleDisplayName</key><string>Jilo Prototype</string>
<key>CFBundleIdentifier</key><string>app.jilo.prototype.macos</string>
<key>CFBundleExecutable</key><string>JiloMacPrototype</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>0.0.1</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
codesign --force --deep --sign - "$app" || exit 1
codesign --verify --deep --strict "$app"
