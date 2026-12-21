#!/usr/bin/env python3
"""Builds the files offered for download in the README from the package folder.

    python Tools/build_packages.py

Output, at the repository root:
    localization-<version>.tgz        Package Manager tarball (older tarballs are deleted)
    Localization-Package.zip          the package folder, to extract into Packages/Localization
    LocalizationSystem.unitypackage   scripts, demo scene, demo table and sync settings under Assets/Localization
    Localization.unitypackage         the same file under its earlier name
"""
import io
import json
import os
import re
import tarfile
import time
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACKAGE = os.path.join(ROOT, "Packages", "Localization")

# Folder IDs of the Unity package. Kept stable so re-importing updates the same folders.
UNITY_FOLDERS = [
    ("Assets/Localization", "a1b2c3d4e5f60718293a4b5c6d7e8f90"),
    ("Assets/Localization/Scripts", "b1c2d3e4f5061728394a5b6c7d8e9f01"),
    ("Assets/Localization/Editor", "e1c2d3e4f5061728394a5b6c7d8e9f02"),
    ("Assets/Localization/Data", "c1d2e3f405162738495a6b7c8d9e0f12"),
    ("Assets/Localization/Scenes", "d1e2f30415263748596a7b8c9d0e1f23"),
]

# Demo content that ships in the Unity package next to the scripts: (file in this project, path in the package).
UNITY_DEMO_FILES = [
    ("Assets/Data/LocalizationDemo.csv", "Assets/Localization/Data/LocalizationDemo.csv"),
    ("Assets/Data/LocalizationDemo.xlsx", "Assets/Localization/Data/LocalizationDemo.xlsx"),
    ("Assets/Scenes/LocalizationDemo.unity", "Assets/Localization/Scenes/LocalizationDemo.unity"),
    ("Assets/Editor/LocalizationSyncSettings.asset", "Assets/Localization/Editor/LocalizationSyncSettings.asset"),
]

# Files that had their own IDs in the Unity packages released before this script existed. Keeping
# those IDs lets a re-import replace the files instead of adding copies next to them.
UNITY_GUID_OVERRIDES = {
    "Assets/Localization/package.json": "e1f2a3b4c5d60718293a4b5c6d7e8f01",
    "Assets/Localization/README.md": "f1a2b3c4d5e60718293a4b5c6d7e8f02",
}

FOLDER_META = (
    "fileFormatVersion: 2\n"
    "guid: %s\n"
    "folderAsset: yes\n"
    "DefaultImporter:\n"
    "  externalObjects: {}\n"
    "  userData: \n"
    "  assetBundleName: \n"
    "  assetBundleVariant: \n"
)


def read(path):
    with io.open(path, "rb") as f:
        return f.read()


def package_files():
    """Every file of the package folder as (absolute path, path relative to the package)."""
    files = []
    for folder, _, names in os.walk(PACKAGE):
        for name in names:
            full = os.path.join(folder, name)
            files.append((full, os.path.relpath(full, PACKAGE).replace(os.sep, "/")))
    return sorted(files, key=lambda item: item[1])


def add_bytes(archive, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mtime = int(time.time())
    info.mode = 0o644
    archive.addfile(info, io.BytesIO(data))


def build_tarball(version):
    for name in os.listdir(ROOT):
        if re.fullmatch(r"localization-[0-9][0-9A-Za-z.\-]*\.tgz", name):
            os.remove(os.path.join(ROOT, name))
    target = os.path.join(ROOT, "localization-%s.tgz" % version)
    with tarfile.open(target, "w:gz") as archive:
        for full, relative in package_files():
            add_bytes(archive, "package/" + relative, read(full))
    return target


def build_zip():
    target = os.path.join(ROOT, "Localization-Package.zip")
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
        for full, relative in package_files():
            archive.write(full, relative)
    return target


def meta_guid(meta_bytes, source):
    match = re.search(rb"^guid: ([0-9a-f]{32})", meta_bytes, re.M)
    if not match:
        raise SystemExit("No guid in the meta file of " + source)
    return match.group(1).decode("ascii")


def with_guid(meta_bytes, guid):
    """The meta file with its guid replaced, or unchanged when guid is None."""
    if not guid:
        return meta_bytes
    return re.sub(rb"^guid: [0-9a-f]{32}", b"guid: " + guid.encode("ascii"), meta_bytes, count=1, flags=re.M)


def unity_entries():
    """(path in the Unity package, asset bytes, meta bytes) for every file of the Unity package."""
    entries = []
    for full, relative in package_files():
        if relative.endswith(".meta") or relative.startswith("Samples~/"):
            continue
        if not os.path.exists(full + ".meta"):
            raise SystemExit("Missing meta file: %s.meta (open the project in Unity once, or add it)" % relative)
        target = "Assets/Localization/" + relative
        entries.append((target, read(full), with_guid(read(full + ".meta"), UNITY_GUID_OVERRIDES.get(target))))
    for source, target in UNITY_DEMO_FILES:
        full = os.path.join(ROOT, source)
        entries.append((target, read(full), read(full + ".meta")))
    return entries


def build_unity_package(name):
    target = os.path.join(ROOT, name)
    seen = set()
    with tarfile.open(target, "w:gz") as archive:
        for path, guid in UNITY_FOLDERS:
            seen.add(guid)
            add_bytes(archive, guid + "/pathname", path.encode("utf-8"))
            add_bytes(archive, guid + "/asset.meta", (FOLDER_META % guid).encode("utf-8"))
        for path, asset, meta in unity_entries():
            guid = meta_guid(meta, path)
            if guid in seen:
                raise SystemExit("Two files share the guid %s (%s)" % (guid, path))
            seen.add(guid)
            add_bytes(archive, guid + "/pathname", path.encode("utf-8"))
            add_bytes(archive, guid + "/asset.meta", meta)
            add_bytes(archive, guid + "/asset", asset)
    return target


def main():
    with io.open(os.path.join(PACKAGE, "package.json"), encoding="utf-8") as f:
        version = json.load(f)["version"]
    built = [build_tarball(version), build_zip(),
             build_unity_package("LocalizationSystem.unitypackage"), build_unity_package("Localization.unitypackage")]
    for path in built:
        print("%8d bytes  %s" % (os.path.getsize(path), os.path.relpath(path, ROOT)))


if __name__ == "__main__":
    main()
