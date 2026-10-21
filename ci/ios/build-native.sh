#!/usr/bin/env bash
# GitHub 的临时 Mac 上做真实原生编译；不登录苹果账号，不自动创建设备/证书。
set -euo pipefail
umask 077

if [ "$(uname -s)" != Darwin ]; then
  echo 'A macOS runner and Xcode are required.' >&2
  exit 1
fi
: "${RUNNER_TEMP:?Missing GitHub runner temporary directory}"
mode="${IOS_BUILD_MODE:-unsigned}"
case "$mode" in unsigned|ad-hoc) ;; *) echo 'Unknown build mode.' >&2; exit 1 ;; esac
script_dir="$(cd "$(dirname "$0")" && pwd)"
source_json="$RUNNER_TEMP/apriori-source.json"
project="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["project"])' "$source_json")"
output="$RUNNER_TEMP/apriori-output"
if [ -e "$output" ]; then
  echo 'Build output already exists. Refusing to replace it.' >&2
  exit 1
fi
mkdir -p "$output"
cp "$source_json" "$output/source.json"
xcodebuild -version > "$output/xcode-version.txt"
xcrun --sdk iphoneos --show-sdk-version > "$output/iphoneos-sdk-version.txt"
python3 "$script_dir/ios-checks.py" preflight "$project"

task_dir="$(mktemp -d "$RUNNER_TEMP/apriori-sign.XXXXXX")"
task_keychain="$task_dir/signing.keychain-db"
installed_profile=''
cleanup() {
  if [ -f "$task_dir/original-keychains.json" ]; then
    python3 - "$task_dir/original-keychains.json" <<'PY' || true
import json, subprocess, sys
subprocess.run(['security', 'list-keychains', '-d', 'user', '-s'] + json.load(open(sys.argv[1])), check=False)
PY
  fi
  security delete-keychain "$task_keychain" >/dev/null 2>&1 || true
  if [ -n "$installed_profile" ]; then rm -f "$installed_profile"; fi
  rm -rf "$task_dir"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

signing_arguments=(CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY= DEVELOPMENT_TEAM= EMERGENCE_PROFILE=)
if [ "$mode" = ad-hoc ]; then
  : "${IOS_CERTIFICATE_P12_BASE64:?Set the distribution P12 Base64 repository secret}"
  : "${IOS_CERTIFICATE_PASSWORD:?Set the P12 password repository secret}"
  : "${IOS_PROVISION_PROFILE_BASE64:?Set the Ad Hoc profile Base64 repository secret}"
  python3 "$script_dir/ios-checks.py" decode "$task_dir"
  python3 - "$task_dir/original-keychains.json" <<'PY'
import json, shlex, subprocess, sys
listing = subprocess.check_output(['security', 'list-keychains', '-d', 'user'], text=True)
with open(sys.argv[1], 'w') as stream:
    json.dump(shlex.split(listing), stream)
PY
  task_password="$(uuidgen)"
  printf '::add-mask::%s\n' "$task_password"
  security create-keychain -p "$task_password" "$task_keychain"
  security set-keychain-settings -lut 21600 "$task_keychain"
  security unlock-keychain -p "$task_password" "$task_keychain"
  if ! security import "$task_dir/distribution.p12" -P "$IOS_CERTIFICATE_PASSWORD" -t cert -f pkcs12 \
      -k "$task_keychain" -T /usr/bin/codesign -T /usr/bin/security > "$task_dir/import.log" 2>&1; then
    echo 'Unable to import distribution certificate/private key. Check the P12 and its password.' >&2
    exit 1
  fi
  security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$task_password" "$task_keychain" > /dev/null 2>&1
  security list-keychains -d user -s "$task_keychain" "$HOME/Library/Keychains/login.keychain-db"
  python3 "$script_dir/ios-checks.py" identity "$task_dir" "$task_keychain"
  team="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["team"])' "$task_dir/signing.json")"
  profile_uuid="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["profile_uuid"])' "$task_dir/signing.json")"
  identity="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["certificate_sha1"])' "$task_dir/signing.json")"
  installed_profile="$HOME/Library/MobileDevice/Provisioning Profiles/$profile_uuid.mobileprovision"
  if [ -e "$installed_profile" ]; then
    installed_profile=''
    echo 'A provisioning profile with the same UUID already exists. Refusing to replace it.' >&2
    exit 1
  fi
  mkdir -p "$(dirname "$installed_profile")"
  cp "$task_dir/profile.mobileprovision" "$installed_profile"
  signing_arguments=(CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM="$team" CODE_SIGN_IDENTITY="$identity" EMERGENCE_PROFILE="$profile_uuid")
fi

# 复用本任务 build-ios.sh 的原始 archive/export 参数。
# Profile 只通过 app target 的 EMERGENCE_PROFILE 模板传入，绝不全局覆盖 framework profile。
xcodebuild -project "$project" -scheme Unity-iPhone -configuration Release \
  -sdk iphoneos -destination 'generic/platform=iOS' -jobs 3 \
  -derivedDataPath "$RUNNER_TEMP/apriori-derived" -archivePath "$output/A-priori.xcarchive" \
  archive ENABLE_BITCODE=NO COMPILER_INDEX_STORE_ENABLE=NO \
  "${signing_arguments[@]}" 2>&1 | tee "$output/archive.log"

if [ "$mode" = ad-hoc ]; then
  xcodebuild -exportArchive -archivePath "$output/A-priori.xcarchive" \
    -exportOptionsPlist "$task_dir/ExportOptions.plist" -exportPath "$task_dir/export" \
    2>&1 | tee "$output/export.log"
  ipa="$(python3 - "$task_dir/export" <<'PY'
from pathlib import Path
import sys
files = list(Path(sys.argv[1]).glob('*.ipa'))
assert len(files) == 1, 'Xcode must export exactly one IPA'
print(files[0])
PY
)"
  cp "$ipa" "$output/A-priori-AdHoc.ipa"
  mkdir "$task_dir/verify"
  ditto -x -k "$output/A-priori-AdHoc.ipa" "$task_dir/verify"
  app_root="$task_dir/verify/Payload"
  cat > "$output/README.txt" <<'EOF'
A priori — Ad Hoc iOS/iPadOS IPA
Native Xcode archive, export and cryptographic signature checks passed.
Install only on devices registered in the embedded Ad Hoc provisioning profile.
The signature/profile expires on the date recorded in validation.json.
Device runtime testing has not yet been performed by this automated job.
EOF
else
  mkdir "$task_dir/Payload"
  app="$(python3 - "$output/A-priori.xcarchive/Products/Applications" <<'PY'
from pathlib import Path
import sys
apps = list(Path(sys.argv[1]).glob('*.app'))
assert len(apps) == 1, 'Archive must contain exactly one application'
print(apps[0])
PY
)"
  ditto "$app" "$task_dir/Payload/$(basename "$app")"
  ditto -c -k --keepParent "$task_dir/Payload" "$output/A-priori-UNSIGNED-NOT-INSTALLABLE.ipa"
  app_root="$task_dir/Payload"
  cat > "$output/README.txt" <<'EOF'
A priori — UNSIGNED native compilation validation
This archive verifies the complete Unity export compiled and linked in Xcode.
THIS IPA CANNOT BE INSTALLED OR PLAYED ON AN IPHONE OR IPAD.
Run the same workflow in ad-hoc mode after configuring the distribution P12,
P12 password and Ad Hoc profile that contains the intended devices' UDIDs.
EOF
fi
app="$(python3 - "$app_root" <<'PY'
from pathlib import Path
import sys
apps = list(Path(sys.argv[1]).glob('*.app'))
assert len(apps) == 1, 'Payload must contain exactly one application'
print(apps[0])
PY
)"
python3 "$script_dir/ios-checks.py" validate "$app" "$mode" "$task_dir" "$output"
(cd "$output" && shasum -a 256 ./*.ipa > SHA256SUMS.txt)
if [ "$mode" = ad-hoc ]; then
  echo 'Ad Hoc IPA exported and signature verified. Physical device test remains.'
else
  echo 'Unsigned native compilation passed. This IPA cannot be installed on an Apple device.'
fi
