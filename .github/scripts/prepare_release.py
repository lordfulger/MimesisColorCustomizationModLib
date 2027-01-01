"""Checks that the version is the same everywhere and that its zip is right, then writes the release notes.

Usage: prepare_release.py <notes file>. Prints the version and the zip as key=value lines.
"""
import json
import pathlib
import re
import sys
import zipfile

manifest = json.loads(pathlib.Path("menulib/thunderstore/manifest.json").read_text(encoding="utf-8"))
version = manifest["version_number"]
if not re.fullmatch(r"\d+\.\d+\.\d+", version):
    sys.exit(f"Not a version number: {version!r}")

project = pathlib.Path("menulib/MimesisMenuLib.csproj").read_text(encoding="utf-8")
if f"<Version>{version}</Version>" not in project:
    sys.exit(f"MimesisMenuLib.csproj is not at version {version}")
if f'"MimesisMenuLib", "{version}"' not in pathlib.Path("menulib/src/LibMain.cs").read_text(encoding="utf-8"):
    sys.exit(f"LibMain.cs is not at version {version}")

package = pathlib.Path(f"dist/Lordfulger-{manifest['name']}-{version}.zip")
if not package.is_file():
    sys.exit(f"{package} is missing: build it and commit it with the new version")
with zipfile.ZipFile(package) as z:
    if json.loads(z.read("manifest.json")) != manifest:
        sys.exit(f"{package} was made from another manifest.json")
    # .NET keeps this text as UTF-8 in the MelonInfo attribute.
    if version.encode() not in z.read("Mods/MimesisMenuLib.dll"):
        sys.exit(f"The DLL in {package} is not version {version}")

changelog = pathlib.Path("CHANGELOG.md").read_text(encoding="utf-8")
section = re.search(rf"^## {re.escape(version)}[ \t]*\n(.*?)(?=^## |\Z)", changelog, re.M | re.S)
if not section or not section[1].strip():
    sys.exit(f"CHANGELOG.md says nothing about {version}")
pathlib.Path(sys.argv[1]).write_text(section[1].strip() + "\n", encoding="utf-8")

print(f"version={version}")
print(f"package={package}")
