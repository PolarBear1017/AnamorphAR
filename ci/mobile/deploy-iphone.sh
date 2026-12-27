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

step() {
    printf '\n[%s/6] %s（累計 %d 分 %02d 秒）\n' "$1" "$2" "$((SECONDS / 60))" "$((SECONDS % 60))"
}

# Keep verbose tool output in the logs. Only show recognizable build tasks.
watch_progress() {
    local log=$1 started=$SECONDS size=0 modified=0 previous='' elapsed task=''
    while sleep 10; do
        elapsed=$((SECONDS - started))
        printf '  已執行 %d 分 %02d 秒' "$((elapsed / 60))" "$((elapsed % 60))"
        if [[ -n "$log" ]]; then
            read -r size modified < <(stat -f '%z %m' "$log" 2>/dev/null || echo '0 0')
            if [[ "$size" != "$previous" && "$size" -gt 0 ]]; then
                previous=$size
                task=$(tail -c 65536 "$log" | awk '
                    /^Importing / { task="Unity 匯入資源" }
                    /^Processing assembly / { task="Unity 處理程式集" }
                    /^Compiling / { task=substr($0,1,80) }
                    /^CompileC / { sub(/^.*\//, "", $3); task="Xcode 編譯 " $3 }
                    /^PhaseScriptExecution / { task="Xcode 執行建置腳本" }
                    /^Ld / { task="Xcode 連結程式" }
                    /^GenerateDSYMFile / { task="產生除錯符號（dSYM）" }
                    /^CodeSign / { task="簽署 App 或框架" }
                    END { print task }
                ')
            fi
            if [[ -n "$task" ]]; then printf '｜%s' "$task"; fi
            if [[ "$size" == 0 ]]; then
                printf '｜等待日誌寫入'
            else
                printf '｜日誌 %d 秒前更新' "$(( $(date +%s) - modified ))"
            fi
        fi
        printf '\n'
    done
}

monitor=''
stop_progress() {
    if [[ -n "$monitor" ]]; then
        kill "$monitor" 2>/dev/null || true
        wait "$monitor" 2>/dev/null || true
        monitor=''
    fi
}

with_progress() {
    local log=$1 status=0
    shift
    watch_progress "$log" >&3 &
    monitor=$!
    "$@" || status=$?
    stop_progress
    return "$status"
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
# Keep progress visible even when the command redirects both streams to a log.
exec 3>&1
printf 'Logs: %s\n' "$logs"
step 1 '檢查 iPhone 和簽署憑證'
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
trap 'stop_progress; rm -rf -- "$work"' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

step 2 '複製 Unity 專案到本機'
mkdir "$work/project"
for directory in Assets Packages ProjectSettings; do
    printf '  %s\n' "$directory"
    with_progress '' ditto "$project/$directory" "$work/project/$directory"
done
cp "$script_dir/MobileBuild.cs" "$work/project/Assets/Editor/MobileBuild.cs"

step 3 'Unity 匯出 First Light'
if ! with_progress "$logs/unity.log" "$unity" -batchmode -nographics -quit -projectPath "$work/project" \
    -buildTarget iOS -executeMethod MobileBuild.Run -mobileVariant game -mobileDevelopment \
    -mobileNumber "$(date +%s)" -logFile "$logs/unity.log"; then
    tail -n 30 "$logs/unity.log" >&2 || true
    fail "Unity export failed. See $logs/unity.log"
fi
xcode_project="$work/project/Builds/iOS/Unity-iPhone.xcodeproj"
[[ -f "$xcode_project/project.pbxproj" ]] || fail "Unity did not export the Xcode project. See $logs/unity.log"

step 4 'Xcode 編譯與簽署'
if ! with_progress "$logs/xcode.log" xcodebuild -project "$xcode_project" -scheme Unity-iPhone \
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

step 5 '安裝 First Light 到 iPhone'
if ! with_progress "$logs/install.log" xcrun devicectl device install app --device "$device" "$app" > "$logs/install.log" 2>&1; then
    cat "$logs/install.log" >&2
    fail "Installation failed. See $logs/install.log"
fi
printf 'First Light installed.\n'
step 6 '在 iPhone 上開啟 First Light'
if ! with_progress "$logs/launch.log" xcrun devicectl device process launch --device "$device" --terminate-existing "$bundle" > "$logs/launch.log" 2>&1; then
    cat "$logs/launch.log" >&2
    fail "First Light was installed, but iOS declined automatic launch. Try opening it from the iPhone Home Screen. See $logs/launch.log"
fi
printf 'First Light installed and launched.\n'
printf '部署完成，共花了 %d 分 %02d 秒。\n' "$((SECONDS / 60))" "$((SECONDS % 60))"
