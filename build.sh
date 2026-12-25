#!/bin/bash
# 构建 下班倒计时（macOS 菜单栏版）
# 产物：XiabanCountdown.app（arm64 + x86_64 通用二进制）
set -euo pipefail
cd "$(dirname "$0")"

APP_NAME="XiabanCountdown"
APP="$APP_NAME.app"
BUNDLE_ID="com.xiaochen.xiaban-countdown"

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

# 1. 编译 arm64 与 x86_64，合并为通用二进制
swiftc -O -swift-version 5 -target arm64-apple-macos13.0 -framework AppKit \
  -o .build-arm64 Sources/xiaban_countdown.swift
swiftc -O -swift-version 5 -target x86_64-apple-macos13.0 -framework AppKit \
  -o .build-x86_64 Sources/xiaban_countdown.swift
lipo -create .build-arm64 .build-x86_64 -output "$APP/Contents/MacOS/$APP_NAME"
rm -f .build-arm64 .build-x86_64

# 2. 图标
cp assets/AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"

# 3. Info.plist（LSUIElement=1：不显示 Dock 图标，只在菜单栏显示）
cat > "$APP/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleIdentifier</key><string>$BUNDLE_ID</string>
    <key>CFBundleName</key><string>下班倒计时</string>
    <key>CFBundleDisplayName</key><string>下班倒计时</string>
    <key>CFBundleExecutable</key><string>$APP_NAME</string>
    <key>CFBundleIconFile</key><string>AppIcon</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>1.0.0</string>
    <key>CFBundleVersion</key><string>1</string>
    <key>LSMinimumSystemVersion</key><string>13.0</string>
    <key>LSUIElement</key><true/>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF

# 4. 本机临时签名（对外分发仍需 Apple Developer ID 签名 + 公证）
codesign --force --sign - "$APP"

echo "✅ 构建完成：$(pwd)/$APP"
echo "运行：open \"$APP\""