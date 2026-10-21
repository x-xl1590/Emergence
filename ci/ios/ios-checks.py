#!/usr/bin/env python3
"""签名前检查描述文件/私钥身份；签名后检查 IPA。永不输出设备 UDID。"""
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

BUNDLE = "com.xxl1590.emergence"


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def command(arguments, **kwargs):
    result = subprocess.run(arguments, capture_output=True, **kwargs)
    require(result.returncode == 0, "Validation command failed: " + arguments[0])
    return result.stdout


def now():
    return dt.datetime.now(dt.timezone.utc)


def utc(value):
    return value.replace(tzinfo=dt.timezone.utc) if value.tzinfo is None else value.astimezone(dt.timezone.utc)


def decode_secrets(directory):
    directory = Path(directory)
    for variable, filename in (("IOS_CERTIFICATE_P12_BASE64", "distribution.p12"),
                               ("IOS_PROVISION_PROFILE_BASE64", "profile.mobileprovision")):
        value = os.environ.get(variable, "")
        require(value, "Missing repository secret: " + variable)
        try:
            content = base64.b64decode("".join(value.split()), validate=True)
        except ValueError:
            raise SystemExit("Repository secret has invalid Base64: " + variable)
        require(content, "Empty signing material: " + variable)
        target = directory / filename
        with target.open("xb") as stream:
            stream.write(content)
        target.chmod(0o600)


def inspect_profile(profile_path):
    data = command(["security", "cms", "-D", "-i", str(profile_path)])
    profile = plistlib.loads(data)
    team = profile.get("TeamIdentifier", [""])[0]
    prefix = profile.get("ApplicationIdentifierPrefix", [""])[0]
    entitlements = profile.get("Entitlements", {})
    devices = profile.get("ProvisionedDevices", [])
    require(re.fullmatch(r"[A-Z0-9]{10}", team), "Invalid provisioning Team ID.")
    require(prefix and entitlements.get("application-identifier") == prefix + "." + BUNDLE,
            "Profile must use the explicit App ID com.xxl1590.emergence.")
    require(entitlements.get("com.apple.developer.team-identifier") == team, "Profile team entitlement does not match.")
    require(entitlements.get("get-task-allow") is False, "Use an Ad Hoc distribution profile, not a Development profile.")
    require(not profile.get("ProvisionsAllDevices", False), "Enterprise profiles are not supported.")
    require("iOS" in profile.get("Platform", []), "Provisioning profile must target iOS/iPadOS.")
    require(isinstance(devices, list) and len(devices) > 0, "Ad Hoc profile must contain registered test device UDIDs.")
    require(all(isinstance(device, str) and re.fullmatch(r"[A-Fa-f0-9-]{20,50}", device) for device in devices),
            "Provisioning profile contains an invalid device identifier.")
    require(utc(profile["ExpirationDate"]) > now(), "Provisioning profile has expired.")
    require(utc(profile["CreationDate"]) <= now() + dt.timedelta(minutes=5), "Provisioning profile is not valid yet.")
    require(re.fullmatch(r"[A-Fa-f0-9-]{36}", profile.get("UUID", "")), "Invalid provisioning profile UUID.")
    require(isinstance(profile.get("Name"), str) and profile["Name"] and "\n" not in profile["Name"], "Invalid profile name.")
    return profile


def select_identity(directory, keychain):
    directory = Path(directory)
    profile = inspect_profile(directory / "profile.mobileprovision")
    identities = command(["security", "find-identity", "-v", "-p", "codesigning", keychain]).decode()
    valid_identities = {item.upper() for item in re.findall(r"\b([A-Fa-f0-9]{40})\b", identities)}
    selected = None
    for index, certificate in enumerate(profile.get("DeveloperCertificates", [])):
        fingerprint = hashlib.sha1(certificate).hexdigest().upper()
        if fingerprint not in valid_identities:
            continue
        cert_path = directory / ("profile-certificate-" + str(index) + ".der")
        cert_path.write_bytes(certificate)
        cert_path.chmod(0o600)
        subject = command(["openssl", "x509", "-inform", "DER", "-in", str(cert_path),
                           "-noout", "-subject", "-nameopt", "RFC2253"]).decode().strip()
        subject = re.sub(r"^subject\s*=\s*", "", subject)
        require(re.search(r"(?:^|,)CN=(?:Apple Distribution|iPhone Distribution):", subject),
                "The matching private-key identity must be an Apple Distribution certificate.")
        require(re.search(r"(?:^|,)OU=" + re.escape(profile["TeamIdentifier"][0]) + r"(?:,|$)", subject),
                "Distribution certificate team does not match the profile.")
        command(["openssl", "x509", "-inform", "DER", "-in", str(cert_path), "-noout", "-checkend", "0"])
        selected = fingerprint
        break
    require(selected, "No valid distribution certificate/private-key identity matches this profile.")
    settings = {
        "team": profile["TeamIdentifier"][0], "profile_uuid": profile["UUID"], "profile_name": profile["Name"],
        "certificate_sha1": selected, "device_count": len(profile["ProvisionedDevices"]),
        "profile_expires_utc": utc(profile["ExpirationDate"]).isoformat(),
        "application_identifier": profile["Entitlements"]["application-identifier"],
    }
    (directory / "signing.json").write_text(json.dumps(settings))
    (directory / "signing.json").chmod(0o600)
    export_options = {
        "method": "release-testing", "destination": "export", "teamID": settings["team"],
        "signingStyle": "manual", "signingCertificate": selected,
        "provisioningProfiles": {BUNDLE: settings["profile_uuid"]},
        "manageAppVersionAndBuildNumber": False, "stripSwiftSymbols": True,
        "thinning": "<none>",
    }
    (directory / "ExportOptions.plist").write_bytes(plistlib.dumps(export_options))
    print("Ad Hoc profile, expiry, registered device count, team and matching private key verified.")


def preflight(project):
    project = Path(project)
    data = json.loads(command(["plutil", "-convert", "json", "-o", "-", str(project / "project.pbxproj")]))
    objects = data["objects"]
    targets = {item.get("name"): item for item in objects.values() if item.get("isa") == "PBXNativeTarget"}
    for name in ("Unity-iPhone", "UnityFramework"):
        require(name in targets, "Missing Xcode target: " + name)
        configurations = objects[targets[name]["buildConfigurationList"]]["buildConfigurations"]
        release = [objects[item]["buildSettings"] for item in configurations if objects[item]["name"] == "Release"]
        require(len(release) == 1, "Missing unique Release target configuration.")
        settings = release[0]
        if name == "Unity-iPhone":
            require(settings.get("PRODUCT_BUNDLE_IDENTIFIER") == BUNDLE, "Xcode app Bundle ID is incorrect.")
            require(settings.get("PROVISIONING_PROFILE_SPECIFIER") == "$(EMERGENCE_PROFILE)",
                    "App target must consume EMERGENCE_PROFILE.")
        else:
            require(not settings.get("PROVISIONING_PROFILE_SPECIFIER") and not settings.get("PROVISIONING_PROFILE"),
                    "UnityFramework must not have an app provisioning profile.")
    print("Unity-iPhone signing template and unprovisioned UnityFramework target verified.")


def validate_app(app, mode, directory, output):
    app, directory, output = Path(app), Path(directory), Path(output)
    with (app / "Info.plist").open("rb") as stream:
        info = plistlib.load(stream)
    require(info.get("CFBundleIdentifier") == BUNDLE, "Built application Bundle ID is incorrect.")
    executable = app / info["CFBundleExecutable"]
    require(executable.is_file() and executable.stat().st_size > 0, "Application executable is missing.")
    architecture = command(["lipo", "-archs", str(executable)]).decode().strip()
    require("arm64" in architecture.split(), "Application has no iOS arm64 executable.")
    result = {"bundle_id": BUNDLE, "version": info.get("CFBundleShortVersionString"),
              "build": info.get("CFBundleVersion"), "minimum_ios": info.get("MinimumOSVersion"),
              "architectures": architecture, "mode": mode, "native_build": "PASS", "device_runtime_tested": False,
              "direct_installable": mode == "ad-hoc"}
    if mode == "ad-hoc":
        settings = json.loads((directory / "signing.json").read_text())
        profile = inspect_profile(app / "embedded.mobileprovision")
        require(profile["UUID"] == settings["profile_uuid"], "Export used a different provisioning profile.")
        command(["codesign", "--verify", "--deep", "--strict", str(app)])
        entitlements = plistlib.loads(command(["codesign", "-d", "--entitlements", ":-", str(app)]))
        require(entitlements.get("application-identifier") == settings["application_identifier"],
                "Signed application entitlement does not match the profile.")
        require(entitlements.get("get-task-allow", False) is False, "Exported app has Development entitlements.")
        prefix = str(directory / "export-certificate-")
        command(["codesign", "-d", "--extract-certificates", prefix, str(app)])
        certificate = Path(prefix + "0").read_bytes()
        require(hashlib.sha1(certificate).hexdigest().upper() == settings["certificate_sha1"],
                "Exported application signature uses a different certificate.")
        result.update({"signature": "PASS", "profile": "Ad Hoc", "registered_device_count": settings["device_count"],
                       "profile_expires_utc": settings["profile_expires_utc"]})
    else:
        result["signature"] = "UNSIGNED - cannot be installed on an iPhone or iPad"
    (output / "validation.json").write_text(json.dumps(result, indent=2) + "\n")
    print("Built application structure and arm64 executable verified; mode: " + mode)


if __name__ == "__main__":
    operation, *arguments = sys.argv[1:]
    if operation == "decode":
        decode_secrets(*arguments)
    elif operation == "identity":
        select_identity(*arguments)
    elif operation == "preflight":
        preflight(*arguments)
    elif operation == "validate":
        validate_app(*arguments)
    else:
        raise SystemExit("Unknown iOS validation operation.")
