#!/usr/bin/env python3
"""校验 App Store 分发材料和原生构建。拒绝 Ad Hoc、开发及企业 profile，不输出UDID。"""
import base64
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import plistlib
import re
import subprocess
import sys


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def command(arguments):
    if arguments[0] == 'codesign':
        print('Signature check operation: ' + arguments[1], flush=True)
    result = subprocess.run(arguments, capture_output=True)
    if result.returncode and arguments[0] == 'codesign':
        # codesign receives no password or private-key data. Preserve its reason
        # so a failed post-export check is distinguishable from archive failure.
        print(result.stderr.decode('utf-8', errors='replace')[-8192:], file=sys.stderr, flush=True)
    require(result.returncode == 0, "Validation command failed: " + arguments[0])
    return result.stdout


def utc(value):
    require(isinstance(value, dt.datetime), "Invalid provisioning profile validity date.")
    return value.replace(tzinfo=dt.timezone.utc) if value.tzinfo is None else value.astimezone(dt.timezone.utc)


def profile_rules(profile, bundle, expected_team):
    now = dt.datetime.now(dt.timezone.utc)
    teams, prefixes = profile.get("TeamIdentifier", []), profile.get("ApplicationIdentifierPrefix", [])
    require(len(teams) == 1 and re.fullmatch(r"[A-Z0-9]{10}", teams[0]), "Invalid profile Team ID.")
    team = teams[0]
    require(re.fullmatch(r"[A-Z0-9]{10}", expected_team or "") and team == expected_team,
            "Profile does not belong to the explicitly configured new developer team (IOS_TEAM_ID).")
    require(len(prefixes) == 1 and re.fullmatch(r"[A-Z0-9]{10}", prefixes[0]), "Invalid App ID prefix.")
    entitlements = profile.get("Entitlements", {})
    require(entitlements.get("application-identifier") == prefixes[0] + "." + bundle,
            "App Store profile must match this exact registered Bundle ID; wildcard profiles are not accepted.")
    require(entitlements.get("com.apple.developer.team-identifier") == team, "Profile Team entitlement differs.")
    require(entitlements.get("get-task-allow") is False, "Development profiles cannot be used for TestFlight.")
    require("ProvisionedDevices" not in profile, "Ad Hoc/device profiles cannot be used for TestFlight, even when they contain one device.")
    require(not profile.get("ProvisionsAllDevices", False), "Enterprise profiles cannot be used for TestFlight.")
    require(entitlements.get("beta-reports-active") is True, "Use an App Store Connect distribution profile with beta-reports-active=true.")
    require("iOS" in profile.get("Platform", []), "Profile must target iOS/iPadOS.")
    require(utc(profile.get("ExpirationDate")) > now and utc(profile.get("CreationDate")) <= now + dt.timedelta(minutes=5), "Profile expired or not yet valid.")
    require(re.fullmatch(r"[A-Fa-f0-9-]{36}", profile.get("UUID", "")), "Invalid profile UUID.")
    require(isinstance(profile.get("Name"), str) and profile["Name"] and not any(c in profile["Name"] for c in "\r\n"), "Invalid profile name.")
    require(isinstance(profile.get("DeveloperCertificates"), list) and profile["DeveloperCertificates"], "Profile has no distribution certificate.")
    return profile


def read_profile(path):
    require(os.environ.get("IOS_EXPECTED_TEAM_ID") == "MTN7A329FZ", "IOS_TEAM_ID must explicitly select the verified new Team MTN7A329FZ.")
    requested = os.environ.get("IOS_REQUESTED_TEAM_ID", "MTN7A329FZ")
    require(requested == "MTN7A329FZ", "Cloud request belongs to a different developer Team.")
    decoded = plistlib.loads(command(["security", "cms", "-D", "-i", str(path)]))
    return profile_rules(decoded, os.environ["IOS_BUNDLE_ID"], os.environ.get("IOS_EXPECTED_TEAM_ID", ""))


def decode(directory):
    directory = Path(directory)
    for variable, name in (("IOS_APPSTORE_CERTIFICATE_P12_BASE64", "distribution.p12"), ("IOS_APPSTORE_PROFILE_BASE64", "profile.mobileprovision")):
        value = os.environ.get(variable, "")
        require(value, "Missing App Store signing secret: " + variable)
        try:
            data = base64.b64decode("".join(value.split()), validate=True)
        except ValueError:
            raise SystemExit("Invalid signing-secret Base64: " + variable)
        require(data, "Signing material is empty.")
        path = directory / name
        with path.open("xb") as stream:
            stream.write(data)
        path.chmod(0o600)


def identity(directory, keychain):
    directory = Path(directory)
    profile = read_profile(directory / "profile.mobileprovision")
    identities = command(["security", "find-identity", "-v", "-p", "codesigning", keychain]).decode()
    valid = {item.upper() for item in re.findall(r"\b([A-Fa-f0-9]{40})\b", identities)}
    selected = None
    for index, certificate in enumerate(profile["DeveloperCertificates"]):
        fingerprint = hashlib.sha1(certificate).hexdigest().upper()
        if fingerprint not in valid:
            continue
        path = directory / ("profile-certificate-" + str(index) + ".der")
        path.write_bytes(certificate)
        path.chmod(0o600)
        subject = command(["openssl", "x509", "-inform", "DER", "-in", str(path), "-noout", "-subject", "-nameopt", "RFC2253"]).decode()
        subject = re.sub(r"^subject\s*=\s*", "", subject).strip()
        require(re.search(r"(?:^|,)CN=(?:Apple Distribution|iPhone Distribution):", subject), "Matching private-key identity must be Apple Distribution.")
        require(re.search(r"(?:^|,)OU=" + re.escape(profile["TeamIdentifier"][0]) + r"(?:,|$)", subject), "Distribution certificate Team differs from profile.")
        command(["openssl", "x509", "-inform", "DER", "-in", str(path), "-noout", "-checkend", "0"])
        selected = fingerprint
        break
    require(selected, "No valid distribution private-key identity matches this App Store profile.")
    settings = {"team": profile["TeamIdentifier"][0], "profile_uuid": profile["UUID"], "certificate_sha1": selected,
                "application_identifier": profile["Entitlements"]["application-identifier"],
                "profile_expires_utc": utc(profile["ExpirationDate"]).isoformat()}
    (directory / "signing.json").write_text(json.dumps(settings))
    (directory / "signing.json").chmod(0o600)
    options = {"method": "app-store-connect", "destination": "export", "teamID": settings["team"],
               "signingStyle": "manual", "signingCertificate": selected,
               "provisioningProfiles": {os.environ["IOS_BUNDLE_ID"]: settings["profile_uuid"]},
               "manageAppVersionAndBuildNumber": False, "stripSwiftSymbols": True, "uploadSymbols": True}
    (directory / "ExportOptions.plist").write_bytes(plistlib.dumps(options))
    print("App Store profile type, new developer Team, exact App ID and valid matching private key verified.")


def preflight(project):
    objects = json.loads(command(["plutil", "-convert", "json", "-o", "-", str(Path(project) / "project.pbxproj")]))["objects"]
    targets = {item.get("name"): item for item in objects.values() if item.get("isa") == "PBXNativeTarget"}
    for name in ("Unity-iPhone", "UnityFramework"):
        require(name in targets, "Missing Xcode target: " + name)
        ids = objects[targets[name]["buildConfigurationList"]]["buildConfigurations"]
        releases = [objects[key]["buildSettings"] for key in ids if objects[key]["name"] == "Release"]
        require(len(releases) == 1, "Unique Release target configuration required.")
        settings = releases[0]
        if name == "Unity-iPhone":
            require(settings.get("PRODUCT_BUNDLE_IDENTIFIER") == os.environ["IOS_BUNDLE_ID"], "Xcode app Bundle ID differs.")
            require(settings.get("PROVISIONING_PROFILE_SPECIFIER") == "$(EMERGENCE_PROFILE)", "App signing template missing.")
        else:
            require(not settings.get("PROVISIONING_PROFILE_SPECIFIER") and not settings.get("PROVISIONING_PROFILE"), "Framework must not use the app profile.")
    print("Original app/framework signing boundaries verified.")


def validate(app, mode, directory, output):
    app, directory, output = Path(app), Path(directory), Path(output)
    info = plistlib.loads((app / "Info.plist").read_bytes())
    require(info.get("CFBundleIdentifier") == os.environ["IOS_BUNDLE_ID"], "Built app Bundle ID differs.")
    require(str(info.get("CFBundleShortVersionString")) == os.environ["IOS_VERSION"] and str(info.get("CFBundleVersion")) == os.environ["IOS_BUILD_NUMBER"], "Built version/build differs.")
    for binary in (app / info["CFBundleExecutable"], app / "Frameworks/UnityFramework.framework/UnityFramework"):
        require(binary.is_file(), "Built app/framework executable missing.")
        require("arm64" in command(["lipo", "-archs", str(binary)]).decode().split(), "Native arm64 app/framework required.")
    require(int(str(info.get("MinimumOSVersion", "0")).split(".")[0]) >= 13, "Deployment iOS must be 13 or later.")
    require(int(str(info.get("DTSDKName", "iphoneos0")).removeprefix("iphoneos").split(".")[0]) >= 26, "Built SDK must be iOS26 or later.")
    result = {"bundle_id": info["CFBundleIdentifier"], "version": info["CFBundleShortVersionString"], "build": info["CFBundleVersion"],
              "native_build": "PASS", "mode": mode, "device_runtime_tested": False, "uploaded_to_app_store_connect": False,
              "testflight_approved": False, "direct_installable": False, "sdk": info.get("DTSDKName"), "minimum_ios": info.get("MinimumOSVersion")}
    if mode == "app-store-connect":
        settings = json.loads((directory / "signing.json").read_text())
        profile = read_profile(app / "embedded.mobileprovision")
        require(profile["UUID"] == settings["profile_uuid"], "Export embedded a different profile.")
        command(["codesign", "--verify", "--deep", "--strict", str(app)])
        entitlements = plistlib.loads(command(["codesign", "-d", "--entitlements", ":-", str(app)]))
        require(entitlements.get("application-identifier") == settings["application_identifier"] and
                entitlements.get("com.apple.developer.team-identifier") == settings["team"], "Signature application/Team entitlement differs.")
        require(entitlements.get("get-task-allow", False) is False and entitlements.get("beta-reports-active") is True, "Signature is not suitable for TestFlight.")
        prefix = str(directory / "export-certificate-")
        command(["codesign", "-d", "--extract-certificates=" + prefix, str(app)])
        require(hashlib.sha1(Path(prefix + "0").read_bytes()).hexdigest().upper() == settings["certificate_sha1"], "Different signing certificate used.")
        result.update({"signature": "PASS", "profile_type": "App Store Connect", "profile_expires_utc": settings["profile_expires_utc"],
                       "signed_ipa_produced": True, "ready_for_upload_validation": True})
    else:
        require(not (app / "embedded.mobileprovision").exists(), "Unsigned archive unexpectedly contains a device provisioning profile.")
        result.update({"signature": "UNSIGNED", "signed_ipa_produced": False, "ready_for_upload_validation": False})
    (output / "validation.json").write_text(json.dumps(result, indent=2) + "\n")
    print("Native app/framework structure and requested distribution mode verified.")


if __name__ == "__main__":
    operation, *arguments = sys.argv[1:]
    operations = {"decode": decode, "identity": identity, "preflight": preflight, "validate": validate}
    require(operation in operations, "Unknown validation operation.")
    operations[operation](*arguments)
