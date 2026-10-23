#!/usr/bin/env python3
"""校验非敏感构建请求，绝不接受请求内密码、凭据或任意下载 URL。"""
import json
import os
from pathlib import Path
import re

request = json.loads(Path("ci/ios-build-request.json").read_text())
allowed = {"asset_id", "sha256", "mode", "bundle_id", "team_id", "version", "build", "source_commit", "merged_commit", "request_revision"}
assert set(request) <= allowed, "Unknown request field. Credentials must use repository Secrets."
mode = os.environ.get("INPUT_MODE") or request.get("mode", "unsigned")
assert mode in ("unsigned", "app-store-connect"), "Unsupported mode; Ad Hoc profiles are not TestFlight profiles."
assert re.fullmatch(r"[1-9][0-9]{0,19}", str(request["asset_id"])), "Invalid asset ID"
assert re.fullmatch(r"[a-f0-9]{64}", request["sha256"]), "Invalid ZIP SHA256"
assert request["bundle_id"] == "com.hecai65647.apriori", "Unexpected Bundle ID; retarget all configuration deliberately first."
assert request["team_id"] == "MTN7A329FZ", "The release must target the user's verified new developer Team."
assert request["source_commit"] == "fa82325d13f96a1ded4c1f0a64a01859956db2fb", "Unexpected source commit"
assert request["merged_commit"] == "f49bb85acb134b30582146b4da8c578a4a5e3beb", "Unexpected merge commit"
assert request["version"] == "0.15.0" and re.fullmatch(r"[1-9][0-9]{0,8}", str(request["build"])) and int(request["build"]) >= 15, "Invalid version/build"
values = {"IOS_ASSET_ID": request["asset_id"], "IOS_EXPORT_SHA256": request["sha256"],
          "IOS_BUILD_MODE": mode, "IOS_BUNDLE_ID": request["bundle_id"], "IOS_REQUESTED_TEAM_ID": request["team_id"], "IOS_VERSION": request["version"],
          "IOS_BUILD_NUMBER": request["build"], "IOS_SOURCE_COMMIT": request["source_commit"], "IOS_MERGED_COMMIT": request["merged_commit"]}
with open(os.environ["GITHUB_ENV"], "a") as stream:
    for key, value in values.items():
        stream.write(key + "=" + str(value) + "\n")
print("Validated pinned game version and cloud build request; mode: " + mode)
