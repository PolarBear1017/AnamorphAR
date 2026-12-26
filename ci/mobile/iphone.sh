#!/bin/bash
set -euo pipefail

# Usage: bash ci/mobile/iphone.sh XCODE_DIRECTORY OUTPUT_DIRECTORY ar|game BUILD_NUMBER
cd "$1"
out=$2
case "$3" in
  ar) bundle=com.anamorphar.planestest ;;
  game) bundle=com.anamorphar.firstlight ;;
  *) exit 2 ;;
esac
number=$4
test -f Unity-iPhone.xcodeproj/project.pbxproj
grep -q 'libUnityARKit.a' Unity-iPhone.xcodeproj/project.pbxproj
mkdir -p "$out"
out=$(cd "$out" && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone \
  -sdk iphoneos -destination 'generic/platform=iOS' -configuration Release \
  -derivedDataPath "$work/derived" -jobs 3 \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" \
  COMPILER_INDEX_STORE_ENABLE=NO build

mkdir "$work/Payload"
app="$work/Payload/FirstLight.app"
ditto "$work/derived/Build/Products/Release-iphoneos/"*.app "$app"
plist="$app/Info.plist"
read_key() { /usr/libexec/PlistBuddy -c "Print :$1" "$plist"; }
test "$(read_key CFBundleIdentifier)" = "$bundle"
test "$(read_key CFBundleVersion)" = "$number"
test "$(read_key CFBundleShortVersionString)" = "0.1.$number"
test "$(read_key CFBundleSupportedPlatforms:0)" = "iPhoneOS"
test -n "$(read_key NSCameraUsageDescription)"
test -n "$(read_key NSLocationWhenInUseUsageDescription)"
test ! -f "$app/embedded.mobileprovision"
lipo -verify_arch arm64 "$app/$(read_key CFBundleExecutable)"
lipo -verify_arch arm64 "$app/Frameworks/UnityFramework.framework/UnityFramework"
cd "$work"
zip -qry -y FirstLight.ipa Payload
unzip -tq FirstLight.ipa
mv FirstLight.ipa "$out/"
shasum -a 256 "$out/FirstLight.ipa"
