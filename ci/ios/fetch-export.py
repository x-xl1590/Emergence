#!/usr/bin/env python3
"""只下载当前私有仓库的 Release asset，校验后安全解压完整 Unity 导出。"""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import subprocess
import zipfile


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def main():
    repository = os.environ["GITHUB_REPOSITORY"]
    require(repository.lower() == "x-xl1590/emergence", "This workflow only builds x-xl1590/Emergence assets.")
    asset_id = os.environ["IOS_ASSET_ID"]
    expected = os.environ["IOS_EXPORT_SHA256"].lower()
    require(re.fullmatch(r"[1-9][0-9]{0,19}", asset_id), "asset_id must be a positive numeric release asset ID.")
    require(re.fullmatch(r"[0-9a-f]{64}", expected), "sha256 must contain exactly 64 hexadecimal characters.")
    require(os.environ.get("GH_TOKEN"), "Missing repository read token.")
    task_root = Path(os.environ["RUNNER_TEMP"]).resolve()
    destination = task_root / "apriori-export"
    archive = task_root / "apriori-export.zip"
    require(not destination.exists() and not archive.exists(), "Export destination already exists.")
    # gh api's endpoint is constructed exclusively from our fixed repository and a numeric ID.
    # It handles GitHub's authenticated 200 / 302 asset response without logging the token.
    endpoint = f"repos/{repository}/releases/assets/{asset_id}"
    metadata = json.loads(subprocess.check_output(["gh", "api", endpoint], text=True))
    require(metadata.get("id") == int(asset_id) and metadata.get("state") == "uploaded", "Release asset is not ready.")
    require(str(metadata.get("name", "")).lower().endswith(".zip"), "Release asset must be a ZIP.")
    with archive.open("xb") as stream:
        subprocess.run(["gh", "api", endpoint, "-H", "Accept: application/octet-stream"], stdout=stream, check=True)
    require(archive.stat().st_size == metadata["size"], "Downloaded asset size differs from GitHub metadata.")
    with archive.open("rb") as stream:
        actual = hashlib.file_digest(stream, "sha256").hexdigest()
    require(actual == expected, "Downloaded Xcode ZIP does not match the expected SHA-256.")
    destination.mkdir()
    seen = set()
    with zipfile.ZipFile(archive) as bundle:
        for entry in bundle.infolist():
            relative = PurePosixPath(entry.filename)
            require(not relative.is_absolute() and ".." not in relative.parts and "\\" not in entry.filename,
                    "Unsafe path in export ZIP.")
            require(entry.filename not in seen, "Duplicate path in export ZIP.")
            seen.add(entry.filename)
            mode = entry.external_attr >> 16
            require(not stat.S_ISLNK(mode), "Symbolic links are not accepted in this export ZIP.")
            target = destination.joinpath(*relative.parts)
            require(target.resolve().is_relative_to(destination), "ZIP entry escaped the export directory.")
            if entry.is_dir():
                target.mkdir(parents=True, exist_ok=True)
            else:
                require(stat.S_IFMT(mode) in (0, stat.S_IFREG), "Unsupported special file in export ZIP.")
                target.parent.mkdir(parents=True, exist_ok=True)
                with bundle.open(entry) as source, target.open("xb") as output:
                    shutil.copyfileobj(source, output, 4 * 1024 * 1024)
                target.chmod(0o755 if mode & 0o111 else 0o644)
    projects = list(destination.rglob("Unity-iPhone.xcodeproj/project.pbxproj"))
    require(len(projects) == 1, "ZIP must contain exactly one complete Unity-iPhone Xcode project.")
    project = projects[0].parent
    require((project.parent / "Data").is_dir() and (project.parent / "Il2CppOutputProject/IL2CPP").is_dir(),
            "The exported Unity project is incomplete.")
    (task_root / "apriori-source.json").write_text(json.dumps({
        "repository": repository, "asset_id": int(asset_id), "asset_name": metadata["name"],
        "export_sha256": actual, "export_bytes": archive.stat().st_size,
        "project": str(project), "workflow_sha": os.environ.get("GITHUB_SHA", ""),
        "run_id": os.environ.get("GITHUB_RUN_ID", ""),
    }, indent=2) + "\n")
    archive.unlink()
    print("Complete Xcode export downloaded; SHA-256 and extraction paths verified.")


if __name__ == "__main__":
    main()
