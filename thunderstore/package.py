import json
import re
import struct
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

dll = Path(sys.argv[1])
plugin_source = Path(sys.argv[2])
assets = Path(__file__).resolve().parent
manifest_file = assets / "manifest.json"
manifest = json.loads(manifest_file.read_text(encoding="utf-8"))
name = manifest["name"]
version = manifest["version_number"]
version_pattern = r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)"

if not isinstance(name, str) or name != dll.stem or not re.fullmatch(r"[A-Za-z0-9_]{1,128}", name):
    sys.exit("The manifest name must be a valid package name matching the DLL name.")
if not isinstance(version, str) or not re.fullmatch(version_pattern, version):
    sys.exit("The manifest version must use Major.Minor.Patch.")
description = manifest["description"]
if not isinstance(description, str) or not description.strip() or len(description) > 250:
    sys.exit("The manifest description must contain 1 to 250 characters.")
if not isinstance(manifest["website_url"], str):
    sys.exit("The manifest website_url must be a string.")
dependencies = manifest["dependencies"]
if not isinstance(dependencies, list) or not all(
    isinstance(dependency, str)
    and re.fullmatch(rf"[A-Za-z0-9_]+-[A-Za-z0-9_]+-{version_pattern}", dependency)
    for dependency in dependencies
):
    sys.exit("Manifest dependencies must use Team-Package-Version.")
if not any(
    dependency.startswith("denikson-BepInExPack_Valheim-") for dependency in dependencies
):
    sys.exit("The manifest must specify a version of denikson-BepInExPack_Valheim.")

project_version = ET.parse(f"{name}.csproj").findtext("PropertyGroup/Version")
plugin_version = re.search(
    r'\bconst\s+string\s+Version\s*=\s*"([^"]+)"\s*;',
    plugin_source.read_text(encoding="utf-8-sig"),
)
if project_version != version or not plugin_version or plugin_version[1] != version:
    sys.exit("The manifest, project, and BepInEx plugin versions must match.")

icon = assets / "icon.png"
png_header = b"\x89PNG\r\n\x1a\n" + struct.pack(">I4sII", 13, b"IHDR", 256, 256)
with icon.open("rb") as image:
    if image.read(len(png_header)) != png_header:
        sys.exit("icon.png must be a 256 x 256 PNG.")

readme = Path("README.md")
readme_text = readme.read_text(encoding="utf-8")
if not readme_text.strip():
    sys.exit("README.md must contain text.")

raw_repository = "https://raw.githubusercontent.com/romaindurand/CraftingBook/main/"
screenshot_link = rf"!\[[^\]]*\]\({re.escape(raw_repository)}(docs/screenshots/[\w.-]+\.png)\)"
screenshots = sorted(set(re.findall(screenshot_link, readme_text)))
for screenshot in screenshots:
    if not Path(screenshot).is_file():
        sys.exit(f"README screenshot is missing: {screenshot}")

changelog = Path("CHANGELOG.md")
if changelog.is_file():
    changelog.read_text(encoding="utf-8")
with dll.open("rb") as assembly:
    if assembly.read(2) != b"MZ":
        sys.exit(f"{dll} is not a Windows assembly.")

dist = Path("dist")
dist.mkdir(exist_ok=True)
output = dist / f"{name}-{version}.zip"
with TemporaryDirectory(dir=dist) as temporary:
    package = Path(temporary) / output.name
    with ZipFile(package, "w", ZIP_DEFLATED) as archive:
        archive.write(manifest_file, "manifest.json")
        archive.write(readme, "README.md")
        archive.write(icon, "icon.png")
        archive.write(dll, f"plugins/{dll.name}")
        for screenshot in screenshots:
            archive.write(screenshot)
        if changelog.is_file():
            archive.write(changelog, "CHANGELOG.md")
    with ZipFile(package) as archive:
        broken_file = archive.testzip()
        if broken_file:
            sys.exit(f"ZIP verification failed for {broken_file}.")
    package.replace(output)

print(f"Verified {output}")
