#!/bin/zsh
# Makes out/Jilo Prototype.app for this Mac: a program with its own menu in the system's bar. Not signed for others.
cd "${0:A:h}" && . ../../.tools/env.sh || exit 1
app="out/Jilo Prototype.app/Contents"
dotnet publish -c Release -r osx-arm64 --self-contained -v q --nologo -o "$app/MacOS" || exit 1
cat > "$app/Info.plist" <<'P'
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
codesign --force --deep -s - "out/Jilo Prototype.app" 2>&1 | tail -1
