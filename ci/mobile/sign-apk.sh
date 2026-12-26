#!/usr/bin/env bash
set -euo pipefail

# Always sign on a fresh runner, outside Unity. Inputs contain the APK, never build scripts.
input=$1
output=$2
case "$3" in
  ar) package=com.anamorphar.firstlight.ar ;;
  game) package=com.anamorphar.firstlight ;;
  *) exit 2 ;;
esac
version=$4
tools=$(find "$ANDROID_HOME/build-tools" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)
umask 077
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
printf '%s' "$ANDROID_KEYSTORE_B64" | base64 --decode > "$work/test.p12"
unset ANDROID_KEYSTORE_B64
"$tools/aapt" dump badging "$input" > "$work/manifest"
grep -F "package: name='$package' versionCode='$version' versionName='0.1.$version'" "$work/manifest"
grep -F "arm64-v8a" "$work/manifest"
if [[ $3 == ar ]]; then
  grep -F android.permission.CAMERA "$work/manifest"
  unzip -Z1 "$input" > "$work/files"
  grep -Fx lib/arm64-v8a/libUnityARCore.so "$work/files"
  grep -Fx lib/arm64-v8a/libarcore_sdk_c.so "$work/files"
fi
"$tools/zipalign" -P 16 -f 4 "$input" "$work/aligned.apk"
"$tools/apksigner" sign --ks "$work/test.p12" --ks-key-alias firstlight \
  --ks-pass env:ANDROID_STORE_PASSWORD --key-pass env:ANDROID_STORE_PASSWORD \
  --out "$work/mobile.apk" "$work/aligned.apk"
"$tools/apksigner" verify --verbose --print-certs "$work/mobile.apk" > "$work/verification"
grep -F "Signer #1 certificate SHA-256 digest: $ANDROID_CERT_SHA256" "$work/verification"
mv "$work/mobile.apk" "$output"
shasum -a 256 "$output"
