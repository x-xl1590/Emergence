#!/usr/bin/env python3
"""仅下载同仓库 Release asset；Python 标准库实现，不依赖 gh 或本地账号状态。"""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import urllib.error
import urllib.parse
import urllib.request
import zipfile


def require(ok, message):
    if not ok:
        raise SystemExit(message)


class SafeRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, request, fp, code, msg, headers, new_url):
        parsed = urllib.parse.urlsplit(new_url)
        require(parsed.scheme == "https" and parsed.hostname and not parsed.username and not parsed.password,
                "Rejected unsafe asset redirect.")
        host = parsed.hostname.lower()
        require(host in ("api.github.com", "github.com", "release-assets.githubusercontent.com") or
                (host.startswith("github-production-release-asset-") and host.endswith(".s3.amazonaws.com")),
                "Rejected unexpected asset host.")
        redirected = super().redirect_request(request, fp, code, msg, headers, new_url)
        if urllib.parse.urlsplit(request.full_url).netloc != parsed.netloc:
            redirected.remove_header("Authorization")
        return redirected


def main():
    repository = os.environ["GITHUB_REPOSITORY"]
    require(repository.lower() == "x-xl1590/emergence", "Only this game's private repository is allowed.")
    asset_id, expected = os.environ["IOS_ASSET_ID"], os.environ["IOS_EXPORT_SHA256"]
    require(re.fullmatch(r"[1-9][0-9]{0,19}", asset_id) and re.fullmatch(r"[a-f0-9]{64}", expected), "Invalid asset request.")
    token = os.environ.get("GITHUB_TOKEN", "")
    require(token, "Missing scoped workflow token.")
    endpoint = f"https://api.github.com/repos/{repository}/releases/assets/{asset_id}"
    opener = urllib.request.build_opener(SafeRedirect())
    def response(binary=False):
        headers = {"Authorization": "Bearer " + token, "Accept": "application/octet-stream" if binary else "application/vnd.github+json",
                   "X-GitHub-Api-Version": "2022-11-28", "User-Agent": "apriori-ios-release"}
        return opener.open(urllib.request.Request(endpoint, headers=headers), timeout=120)
    metadata = json.loads(response().read())
    require(metadata.get("id") == int(asset_id) and metadata.get("state") == "uploaded"
            and metadata.get("name", "").endswith(".zip") and 0 < metadata.get("size", 0) < 8 * 1024**3,
            "Release asset metadata rejected.")
    task = Path(os.environ["RUNNER_TEMP"]).resolve()
    archive, destination = task / "apriori-export.zip", task / "apriori-export"
    require(not archive.exists() and not destination.exists(), "Output already exists.")
    with response(True) as original, archive.open("xb") as target:
        shutil.copyfileobj(original, target, 4 * 1024**2)
    require(archive.stat().st_size == metadata["size"], "Downloaded ZIP size differs from metadata.")
    with archive.open("rb") as stream:
        actual = hashlib.file_digest(stream, "sha256").hexdigest()
    require(actual == expected, "Export ZIP SHA256 mismatch.")
    destination.mkdir()
    seen = set()
    with zipfile.ZipFile(archive) as bundle:
        require(sum(item.file_size for item in bundle.infolist()) <= 16 * 1024**3, "Export exceeds extraction budget.")
        for entry in bundle.infolist():
            relative = PurePosixPath(entry.filename)
            require(entry.filename and not relative.is_absolute() and ".." not in relative.parts and
                    "\\" not in entry.filename and ":" not in entry.filename, "Unsafe ZIP path.")
            key = entry.filename.rstrip("/").casefold()
            require(key not in seen, "Duplicate or case-ambiguous ZIP entry.")
            seen.add(key)
            mode = entry.external_attr >> 16
            require(not stat.S_ISLNK(mode) and stat.S_IFMT(mode) in (0, stat.S_IFDIR, stat.S_IFREG), "Unsupported ZIP special file.")
            target = destination.joinpath(*relative.parts)
            require(target.resolve().is_relative_to(destination), "ZIP escaped extraction directory.")
            if entry.is_dir():
                target.mkdir(parents=True, exist_ok=True)
            else:
                target.parent.mkdir(parents=True, exist_ok=True)
                with bundle.open(entry) as original, target.open("xb") as output:
                    shutil.copyfileobj(original, output, 4 * 1024**2)
                target.chmod(0o755 if mode & 0o111 else 0o644)
    projects = list(destination.rglob("Unity-iPhone.xcodeproj/project.pbxproj"))
    require(len(projects) == 1, "One complete Unity Xcode export is required.")
    project = projects[0].parent
    require((project.parent / "Data").is_dir() and (project.parent / "Il2CppOutputProject/IL2CPP").is_dir(), "Incomplete Unity export.")
    evidence = json.loads((project.parent / "CloudBuildEvidence/build-identity.json").read_text())
    for field, env in (("source_commit", "IOS_SOURCE_COMMIT"), ("merged_commit", "IOS_MERGED_COMMIT"),
                       ("bundle_id", "IOS_BUNDLE_ID"), ("version", "IOS_VERSION"), ("build", "IOS_BUILD_NUMBER")):
        require(str(evidence.get(field)) == os.environ[env], "Export identity does not match request: " + field)
    data = {"repository": repository, "asset_id": int(asset_id), "asset_name": metadata["name"], "export_sha256": actual,
            "export_bytes": archive.stat().st_size, "project": str(project), "workflow_sha": os.environ.get("GITHUB_SHA", ""),
            "run_id": os.environ.get("GITHUB_RUN_ID", ""), "game_identity": evidence}
    (task / "apriori-source.json").write_text(json.dumps(data, indent=2) + "\n")
    archive.unlink()
    print("Complete pinned Xcode export verified and safely extracted.")


if __name__ == "__main__":
    try:
        main()
    except urllib.error.HTTPError as error:
        raise SystemExit("GitHub asset request failed; HTTP status " + str(error.code)) from None
    except urllib.error.URLError:
        raise SystemExit("GitHub asset connection failed.") from None
