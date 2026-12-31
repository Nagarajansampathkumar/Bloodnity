"""Verify release archives without extracting untrusted paths or starting Unity."""
import hashlib
import json
from pathlib import Path
import tarfile

root = Path(__file__).resolve().parents[1]
source = root / "unity/com.bloodnity.live"
metadata = json.loads((source / "package.json").read_text())
version = metadata["version"]
license_text = (root / "LICENSE").read_bytes()


def require(value, message):
    if not value:
        raise ValueError(message)


def read_archive(name):
    path = root / "dist" / name
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    require(Path(str(path) + ".sha256").read_text().strip() == f"{digest}  {name}", name)
    entries = {}
    with tarfile.open(path, "r:gz") as archive:
        for member in archive:
            require(member.isfile() and member.name not in entries, member.name)
            require(member.size <= 1024 * 1024 and len(entries) < 128, member.name)
            entries[member.name] = archive.extractfile(member).read()
    return entries


require(metadata["license"] == "MIT", "License metadata")
require((source / "LICENSE.md").read_bytes() == license_text, "License text")
assembly = json.loads((source / "Editor/Bloodnity.Editor.asmdef").read_text())
require(assembly["includePlatforms"] == ["Editor"], "Editor assembly")
package = read_archive(f"{metadata['name']}-{version}.tgz")
files = {p.relative_to(source).as_posix(): p.read_bytes()
         for p in source.rglob("*") if p.is_file() and not p.name.startswith(".")}
require(package == {"package/" + k: v for k, v in files.items()}, "UPM source mismatch")

entries = read_archive(f"Bloodnity-{version}.unitypackage")
base = "Assets/BloodnityLive"
expected = {base: None, base + "/Editor": None,
            base + "/Version.txt": (version + "\n").encode(), base + "/LICENSE.md": license_text}
for path, data in files.items():
    if path.startswith("Editor/") and not path.endswith(".meta"):
        expected[base + "/" + path] = data
for key in list(entries):
    if not key.endswith("/pathname"):
        continue
    name = entries.pop(key).decode().rstrip("\x00\n")
    require(name in expected, name)
    data = expected.pop(name)
    prefix = key.removesuffix("pathname")
    meta = entries.pop(prefix + "asset.meta")
    require(("guid: " + prefix[:-1]).encode() in meta, name)
    if data is not None:
        require(entries.pop(prefix + "asset") == data, name)
require(not entries and not expected, "Extra or missing files")
print(f"Verified Bloodnity {version} archives, checksums, Editor scope and MIT license")
