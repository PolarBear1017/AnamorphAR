#!/bin/bash
set -euo pipefail

usage() {
    cat <<'HELP'
Usage: ./ci/mobile/deploy-iphone.sh [--device UDID] [--team TEAM_ID]

Build the current local First Light project, install it on an iPhone, and launch it.
Connect and unlock your iPhone before running. With one available iPhone and one
Apple Development signing team, no arguments are needed.

Optional environment variables: FIRST_LIGHT_IOS_TEAM, UNITY_EDITOR.
HELP
}

fail() {
    printf '%s\n' "$*" >&2
    exit 1
}

device=''
team=${FIRST_LIGHT_IOS_TEAM:-}
while [[ $# -gt 0 ]]; do
    case "$1" in
        -h|--help) usage; exit 0 ;;
        --device|--team)
            [[ $# -ge 2 && -n "$2" && "$2" != -* ]] || fail "Missing value for $1."
            if [[ "$1" == --device ]]; then device=$2; else team=$2; fi
            shift 2
            ;;
        *) usage >&2; fail "Unknown argument: $1" ;;
    esac
done

script_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
project="$script_dir/../../AnamorphAR_program"
version=$(awk '/^m_EditorVersion:/ { print $2; exit }' "$project/ProjectSettings/ProjectVersion.txt")
unity=${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}
editor_dir=$(cd "$(dirname "$unity")/../../.." && pwd) || fail "Unity $version was not found. Set UNITY_EDITOR if installed elsewhere."
[[ -x "$unity" ]] || fail "Unity executable was not found: $unity"
[[ -d "$editor_dir/PlaybackEngines/iOSSupport" ]] || fail "Install iOS Build Support for Unity $version in Unity Hub."

logs=$(mktemp -d "${TMPDIR:-/tmp}/first-light-logs.XXXXXX")
printf 'Logs: %s\n' "$logs"
printf 'Checking connected iPhones...\n'
xcrun xcdevice list --timeout 5 > "$logs/devices.json" 2> "$logs/devices.log" ||
    fail "Xcode could not list devices. Open Xcode, then check the USB connection and pairing."
device=$(xcrun python3 - "$logs/devices.json" "$device" <<'PY'
import json
import sys

with open(sys.argv[1]) as listing:
    phones = [
        device for device in json.load(listing)
        if device.get("platform") == "com.apple.platform.iphoneos"
        and device.get("modelCode", "").startswith("iPhone")
        and device.get("available")
    ]

requested = sys.argv[2]
matches = [phone for phone in phones if not requested or phone["identifier"] == requested]
if len(matches) == 1:
    print(matches[0]["identifier"])
else:
    for phone in phones:
        print(f'{phone["name"]}: {phone["identifier"]}', file=sys.stderr)
    sys.exit("Multiple iPhones found. Use --device UDID." if len(matches) > 1 else
             "No matching iPhone available. Connect and unlock it, trust this Mac, and check Developer Mode in Xcode.")
PY
) || exit 1

if [[ -z "$team" ]]; then
    team=$(xcrun python3 - <<'PY'
import re
import subprocess
import sys

def run(*args, **kwargs):
    return subprocess.run(args, text=True, capture_output=True, **kwargs)

identities = run("security", "find-identity", "-v", "-p", "codesigning").stdout
valid = set(re.findall(r'^\s*\d+\) ([0-9A-F]{40})\s+"(?:Apple Development|iPhone Developer):', identities, re.M))
if not valid:
    sys.exit("No valid Apple Development identity. In Xcode Settings → Accounts, add your Apple Account and create an Apple Development certificate under Manage Certificates.")

certificates = run("security", "find-certificate", "-a", "-p").stdout
teams = set()
for certificate in re.findall(r"-----BEGIN CERTIFICATE-----.*?-----END CERTIFICATE-----", certificates, re.S):
    details = run("/usr/bin/openssl", "x509", "-noout", "-sha1", "-fingerprint",
                  "-subject", "-nameopt", "RFC2253", input=certificate + "\n").stdout
    fingerprint = re.search(r"Fingerprint=([0-9A-F:]+)", details, re.I)
    team = re.search(r"(?:^|[=,])OU=([A-Z0-9]{10})(?:,|$)", details, re.M)
    if fingerprint and team and fingerprint[1].replace(":", "").upper() in valid:
        teams.add(team[1])

if len(teams) != 1:
    sys.exit("Could not choose one signing team. Use --team TEAM_ID or set FIRST_LIGHT_IOS_TEAM.")
print(teams.pop())
PY
    ) || exit 1
fi
[[ "$team" =~ ^[A-Z0-9]{10}$ ]] || fail "Expected a 10-character Apple Team ID."

work=$(mktemp -d /private/tmp/first-light-deploy.XXXXXX)
trap 'rm -rf -- "$work"' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

printf 'Copying current Unity project to local storage...\n'
mkdir "$work/project"
for directory in Assets Packages ProjectSettings; do
    ditto "$project/$directory" "$work/project/$directory"
done
cp "$script_dir/MobileBuild.cs" "$work/project/Assets/Editor/MobileBuild.cs"

printf 'Exporting First Light from Unity...\n'
if ! "$unity" -batchmode -nographics -quit -projectPath "$work/project" \
    -buildTarget iOS -executeMethod MobileBuild.Run -mobileVariant game \
    -mobileNumber "$(date +%s)" -logFile "$logs/unity.log"; then
    tail -n 30 "$logs/unity.log" >&2 || true
    fail "Unity export failed. See $logs/unity.log"
fi
xcode_project="$work/project/Builds/iOS/Unity-iPhone.xcodeproj"
[[ -f "$xcode_project/project.pbxproj" ]] || fail "Unity did not export the Xcode project. See $logs/unity.log"

printf 'Building and signing for iPhone...\n'
if ! xcodebuild -project "$xcode_project" -scheme Unity-iPhone \
    -configuration Release -destination "platform=iOS,id=$device" \
    -derivedDataPath "$work/derived" -allowProvisioningUpdates -allowProvisioningDeviceRegistration \
    DEVELOPMENT_TEAM="$team" CODE_SIGN_STYLE=Automatic COMPILER_INDEX_STORE_ENABLE=NO \
    build > "$logs/xcode.log" 2>&1; then
    grep -E 'error:|BUILD FAILED' "$logs/xcode.log" | tail -n 20 >&2 || true
    fail "Xcode build or signing failed. See $logs/xcode.log"
fi

apps=("$work"/derived/Build/Products/Release-iphoneos/*.app)
[[ ${#apps[@]} -eq 1 && -d "${apps[0]}" ]] || fail "Expected one built iPhone app. See $logs/xcode.log"
app=${apps[0]}
bundle=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$app/Info.plist")
[[ "$bundle" == com.anamorphar.firstlight ]] || fail "Unexpected bundle identifier: $bundle"
codesign --verify --strict "$app"

printf 'Installing First Light...\n'
if ! xcrun devicectl device install app --device "$device" "$app" > "$logs/install.log" 2>&1; then
    cat "$logs/install.log" >&2
    fail "Installation failed. See $logs/install.log"
fi
printf 'First Light installed. Opening it on iPhone...\n'
if ! xcrun devicectl device process launch --device "$device" --terminate-existing "$bundle" > "$logs/launch.log" 2>&1; then
    cat "$logs/launch.log" >&2
    fail "First Light was installed, but iOS declined automatic launch. Try opening it from the iPhone Home Screen. See $logs/launch.log"
fi
printf 'First Light installed and launched.\n'
