#!/usr/bin/env bash
set -euo pipefail
: "${IOS_CERTIFICATE_P12:?Missing base64 distribution certificate}"
: "${IOS_PROFILE:?Missing base64 ad-hoc provisioning profile}"
task_keychain="$RUNNER_TEMP/emergence.keychain-db"
task_password="$(uuidgen)"
cleanup() {
  security delete-keychain "$task_keychain" 2>/dev/null || true
  rm -f "$RUNNER_TEMP/emergence.p12" "$RUNNER_TEMP/profile.mobileprovision" "$RUNNER_TEMP/profile.plist"
  if [ -n "${installed_profile:-}" ]; then rm -f "$installed_profile"; fi
}
trap cleanup EXIT
printf '%s' "$IOS_CERTIFICATE_P12" | base64 --decode > "$RUNNER_TEMP/emergence.p12"
printf '%s' "$IOS_PROFILE" | base64 --decode > "$RUNNER_TEMP/profile.mobileprovision"
security cms -D -i "$RUNNER_TEMP/profile.mobileprovision" > "$RUNNER_TEMP/profile.plist"
profile_uuid=$(/usr/libexec/PlistBuddy -c 'Print UUID' "$RUNNER_TEMP/profile.plist")
profile_name=$(/usr/libexec/PlistBuddy -c 'Print Name' "$RUNNER_TEMP/profile.plist")
team=$(/usr/libexec/PlistBuddy -c 'Print TeamIdentifier:0' "$RUNNER_TEMP/profile.plist")
app=$(/usr/libexec/PlistBuddy -c 'Print Entitlements:application-identifier' "$RUNNER_TEMP/profile.plist")
if [ "$app" != "$team.com.xxl1590.emergence" ]; then echo 'Profile bundle ID must be com.xxl1590.emergence'; exit 1; fi
security create-keychain -p "$task_password" "$task_keychain"
security set-keychain-settings -lut 21600 "$task_keychain"
security unlock-keychain -p "$task_password" "$task_keychain"
security import "$RUNNER_TEMP/emergence.p12" -P "$IOS_CERTIFICATE_PASSWORD" -A -t cert -f pkcs12 -k "$task_keychain"
security set-key-partition-list -S apple-tool:,apple: -k "$task_password" "$task_keychain" >/dev/null
security list-keychains -d user -s "$task_keychain" login.keychain-db
mkdir -p "$HOME/Library/MobileDevice/Provisioning Profiles"
installed_profile="$HOME/Library/MobileDevice/Provisioning Profiles/$profile_uuid.mobileprovision"
cp "$RUNNER_TEMP/profile.mobileprovision" "$installed_profile"
xcodebuild -project build/iOS/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' -archivePath build/Emergence.xcarchive archive CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM="$team" CODE_SIGN_IDENTITY='Apple Distribution' PROVISIONING_PROFILE_SPECIFIER="$profile_name"
export IOS_EXPORT_TEAM="$team" IOS_EXPORT_PROFILE="$profile_name"
python3 - <<'PY'
import os, plistlib
with open('build/ExportOptions.plist', 'wb') as f:
    plistlib.dump({'method':'ad-hoc','teamID':os.environ['IOS_EXPORT_TEAM'], 'signingStyle':'manual','provisioningProfiles':{'com.xxl1590.emergence':os.environ['IOS_EXPORT_PROFILE']}},f)
PY
xcodebuild -exportArchive -archivePath build/Emergence.xcarchive -exportOptionsPlist build/ExportOptions.plist -exportPath build/ipa
