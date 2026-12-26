"""Prepare an offline SideStore source candidate. Never uploads or signs anything."""
import argparse
import datetime
import hashlib
import json
import pathlib
import plistlib
import zipfile
from urllib.parse import urlsplit


def app_entry(ipa, base_url, directory, date):
    with zipfile.ZipFile(ipa) as package:
        plists = [p for p in package.namelist()
                  if p.startswith("Payload/") and p.endswith(".app/Info.plist") and p.count("/") == 2]
        if len(plists) != 1:
            raise ValueError(f"Expected exactly one iPhone application in {ipa}")
        info = plistlib.loads(package.read(plists[0]))
        bundle = info["CFBundleIdentifier"]
        name = info["CFBundleDisplayName"]
        version = info["CFBundleShortVersionString"]
        build = info["CFBundleVersion"]
        if bundle not in ("com.anamorphar.firstlight", "com.anamorphar.planestest"):
            raise ValueError("Unexpected application identifier")
        if info["CFBundleSupportedPlatforms"] != ["iPhoneOS"] or version != f"0.1.{build}":
            raise ValueError("Unexpected iPhone platform or version")
        folder = plists[0].removesuffix("Info.plist")
        icon = bundle + ".png"
        (directory / icon).write_bytes(package.read(folder + "AppIcon60x60@2x.png"))
    filename = f"{bundle}-{version}.ipa"
    with ipa.open("rb") as source:
        checksum = hashlib.file_digest(source, "sha256").hexdigest()
    print(f"{filename}  SHA256 {checksum}")
    return {
        "name": name,
        "bundleIdentifier": bundle,
        "developerName": "AnamorphAR",
        "subtitle": "First Light 團隊測試",
        "localizedDescription": "真機平面偵測與放置測試" if bundle.endswith("planestest") else "錯視解謎遊戲測試",
        "iconURL": f"{base_url}/{icon}",
        "versions": [{
            "version": version, "buildVersion": build, "date": date,
            "localizedDescription": f"測試版 {version}",
            "downloadURL": f"{base_url}/{filename}",
            "size": ipa.stat().st_size, "minOSVersion": info["MinimumOSVersion"]
        }],
        "appPermissions": {
            "entitlements": [],
            "privacy": {key: value for key, value in info.items() if key.endswith("UsageDescription")}
        }
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("https_directory")
    parser.add_argument("output", type=pathlib.Path)
    parser.add_argument("ipas", type=pathlib.Path, nargs="+")
    args = parser.parse_args()
    url = urlsplit(args.https_directory)
    if (url.scheme != "https" or not url.hostname or url.username is not None
            or url.password is not None or url.query or url.fragment):
        parser.error("Use an HTTPS directory without credentials or query strings")
    base = args.https_directory.rstrip("/")
    args.output.mkdir(exist_ok=False, parents=True)
    date = datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds")
    apps = [app_entry(ipa, base, args.output, date) for ipa in args.ipas]
    if len({app["bundleIdentifier"] for app in apps}) != len(apps):
        parser.error("Supply only the latest IPA of each app")
    source = {
        "name": "First Light", "identifier": "com.anamorphar.mobile.tests",
        "sourceURL": f"{base}/source.json", "iconURL": apps[0]["iconURL"], "apps": apps, "news": []
    }
    (args.output / "source.json").write_text(json.dumps(source, ensure_ascii=False, indent=2) + "\n")


if __name__ == "__main__":
    main()
