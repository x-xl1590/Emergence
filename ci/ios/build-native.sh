#!/usr/bin/env bash
# 云 Mac 负责原生编译和可选 App Store 签名；不登录 Apple、不上传 ASC、不发测试邀请。
set -euo pipefail
umask 077
test "$(uname -s)" = Darwin || { echo 'macOS/Xcode required.' >&2; exit 1; }
: "${RUNNER_TEMP:?Missing runner temp directory}"
mode="${IOS_BUILD_MODE:-unsigned}"
case "$mode" in unsigned|app-store-connect) ;; *) echo 'Unsupported iOS mode.' >&2; exit 1 ;; esac
script_dir="$(cd "$(dirname "$0")" && pwd)"
source_json="$RUNNER_TEMP/apriori-source.json"
project="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["project"])' "$source_json")"
output="$RUNNER_TEMP/apriori-output"
test ! -e "$output" || { echo 'Refusing to overwrite existing build output.' >&2; exit 1; }
mkdir -p "$output"
cp "$source_json" "$output/source.json"
xcodebuild -version > "$output/xcode-version.txt"
xcrun --sdk iphoneos --show-sdk-version > "$output/iphoneos-sdk-version.txt"
python3 - "$output" <<'PY'
from pathlib import Path
import sys,re
root=Path(sys.argv[1])
xcode=re.search(r'^Xcode (\d+)',(root/'xcode-version.txt').read_text(),re.M)
assert xcode and int(xcode[1]) >= 26, 'This release requires Xcode26+ for ASC/TestFlight.'
assert int((root/'iphoneos-sdk-version.txt').read_text().split('.')[0]) >= 26, 'iOS26+ SDK required.'
PY
python3 "$script_dir/ios-checks.py" preflight "$project"
task_dir="$(mktemp -d "$RUNNER_TEMP/apriori-sign.XXXXXX")"
task_keychain="$task_dir/signing.keychain-db"
installed_profile=''
cleanup() {
  if [ -f "$task_dir/original-keychains.json" ]; then
    python3 - "$task_dir/original-keychains.json" <<'PY' || true
import json,subprocess,sys
subprocess.run(['security','list-keychains','-d','user','-s']+json.load(open(sys.argv[1])),check=False)
PY
  fi
  security delete-keychain "$task_keychain" >/dev/null 2>&1 || true
  if [ -n "$installed_profile" ]; then rm -f "$installed_profile"; fi
  case "$task_dir" in "$RUNNER_TEMP"/apriori-sign.*) rm -rf "$task_dir" ;; esac
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
signing=(CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY= DEVELOPMENT_TEAM= EMERGENCE_PROFILE=)
if [ "$mode" = app-store-connect ]; then
  : "${IOS_APPSTORE_CERTIFICATE_PASSWORD:?Configure the App Store P12 password repository secret}"
  : "${IOS_EXPECTED_TEAM_ID:?Configure IOS_TEAM_ID for the new developer account}"
  python3 "$script_dir/ios-checks.py" decode "$task_dir"
  python3 - "$task_dir/original-keychains.json" <<'PY'
import json,shlex,subprocess,sys
with open(sys.argv[1],'w') as f:
    json.dump(shlex.split(subprocess.check_output(['security','list-keychains','-d','user'],text=True)),f)
PY
  task_password="$(uuidgen)"
  printf '::add-mask::%s\n' "$task_password"
  security create-keychain -p "$task_password" "$task_keychain"
  security set-keychain-settings -lut 21600 "$task_keychain"
  security unlock-keychain -p "$task_password" "$task_keychain"
  if ! security import "$task_dir/distribution.p12" -P "$IOS_APPSTORE_CERTIFICATE_PASSWORD" -t cert -f pkcs12 \
       -k "$task_keychain" -T /usr/bin/codesign -T /usr/bin/security > "$task_dir/import.log" 2>&1; then
    echo 'Cannot import App Store distribution identity; check the P12 and its password.' >&2
    exit 1
  fi
  security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$task_password" "$task_keychain" >/dev/null 2>&1
  python3 - "$task_dir/original-keychains.json" "$task_keychain" <<'PY'
import json,subprocess,sys
subprocess.run(['security','list-keychains','-d','user','-s',sys.argv[2]]+json.load(open(sys.argv[1])),check=True)
PY
  python3 "$script_dir/ios-checks.py" identity "$task_dir" "$task_keychain"
  team="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["team"])' "$task_dir/signing.json")"
  profile_uuid="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["profile_uuid"])' "$task_dir/signing.json")"
  identity="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["certificate_sha1"])' "$task_dir/signing.json")"
  profile_path="$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles/$profile_uuid.mobileprovision"
  test ! -e "$profile_path" || { echo 'Matching profile already installed; refusing to replace it.' >&2; exit 1; }
  mkdir -p "$(dirname "$profile_path")"
  installed_profile="$profile_path"
  cp "$task_dir/profile.mobileprovision" "$profile_path"
  signing=(CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM="$team" CODE_SIGN_IDENTITY="$identity" EMERGENCE_PROFILE="$profile_uuid")
fi
xcodebuild -project "$project" -scheme Unity-iPhone -configuration Release -sdk iphoneos \
  -destination 'generic/platform=iOS' -jobs 3 -derivedDataPath "$RUNNER_TEMP/apriori-derived" \
  -archivePath "$output/A-priori.xcarchive" archive ENABLE_BITCODE=NO COMPILER_INDEX_STORE_ENABLE=NO \
  "${signing[@]}" 2>&1 | tee "$output/archive.log"
app_root="$output/A-priori.xcarchive/Products/Applications"
if [ "$mode" = app-store-connect ]; then
  xcodebuild -exportArchive -archivePath "$output/A-priori.xcarchive" \
    -exportOptionsPlist "$task_dir/ExportOptions.plist" -exportPath "$task_dir/export" 2>&1 | tee "$output/export.log"
  ipa="$(python3 - "$task_dir/export" <<'PY'
from pathlib import Path
import sys
files=list(Path(sys.argv[1]).glob('*.ipa'))
assert len(files)==1, 'Exactly one exported IPA required'
print(files[0])
PY
)"
  cp "$ipa" "$output/A-priori-AppStoreConnect.ipa"
  mkdir "$task_dir/verify"
  ditto -x -k "$output/A-priori-AppStoreConnect.ipa" "$task_dir/verify"
  app_root="$task_dir/verify/Payload"
fi
app="$(python3 - "$app_root" <<'PY'
from pathlib import Path
import sys
apps=list(Path(sys.argv[1]).glob('*.app'))
assert len(apps)==1, 'Exactly one built app required'
print(apps[0])
PY
)"
python3 "$script_dir/ios-checks.py" validate "$app" "$mode" "$task_dir" "$output" 2>&1 | tee "$output/validation.log"
ditto -c -k --keepParent "$output/A-priori.xcarchive" "$output/A-priori.xcarchive.zip"
if [ "$mode" = unsigned ]; then
  cat > "$output/README.txt" <<'EOF'
UNSIGNED native xcarchive — compilation evidence and reusable build output only.
Not an IPA. Not installable. Not signed. Not uploaded to App Store Connect.
The complete native archive is preserved for subsequent verified export/signing.
No device runtime or TestFlight review has been performed.
EOF
else
  cat > "$output/README.txt" <<'EOF'
App Store Connect distribution IPA — native archive/export and signature checks passed.
Upload this IPA to App Store Connect, then configure TestFlight beta testing.
This IPA is not an Ad Hoc direct-install build. ASC processing and acceptance remain.
No upload, external invitation, review approval or device runtime test was performed here.
EOF
fi
(cd "$output" && shasum -a 256 ./*.xcarchive.zip ./*.ipa 2>/dev/null > SHA256SUMS.txt) || {
  if [ "$mode" = unsigned ]; then (cd "$output" && shasum -a 256 ./*.xcarchive.zip > SHA256SUMS.txt); else exit 1; fi
}
echo 'Native build complete. Read validation.json for signing/upload/testing limits.'
