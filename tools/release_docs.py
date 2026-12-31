"""Render the README download block from package.json or verify it for CI."""
import argparse
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
REPO = "https://github.com/Nagarajansampathkumar/Bloodnity"
START = "<!-- release:start -->"
END = "<!-- release:end -->"


def render(version, name):
    if not re.fullmatch(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)", version):
        raise ValueError("Expected a stable major.minor.patch version")
    tag = "v" + version
    url = f"{REPO}/releases/download/{tag}"
    native = f"Bloodnity-{version}.unitypackage"
    upm = f"{name}-{version}.tgz"
    return f"""### [Bloodnity Live {tag}]({REPO}/releases/tag/{tag})

| Download | How to install | Verify |
| --- | --- | --- |
| [Package Manager (.tgz)]({url}/{upm}) | Open **Unity Package Manager**, then **+ → Install package from tarball**. Select the downloaded file. | [SHA-256]({url}/{upm}.sha256) |
| [Custom package (.unitypackage)]({url}/{native}) | Choose **Assets → Import Package → Custom Package**, select the file and import all items. | [SHA-256]({url}/{native}.sha256) |

<details>
<summary>Prefer a pinned Git URL?</summary>

In Package Manager, choose **Install package from Git URL** and paste this URL.

```text
{REPO}.git?path=/unity/com.bloodnity.live#{tag}
```

</details>

[All releases]({REPO}/releases) · [Version tags]({REPO}/tags)"""


def update(text, block):
    if text.count(START) != 1 or text.count(END) != 1 or text.index(START) > text.index(END):
        raise ValueError("Expected exactly one ordered pair of release markers")
    return text.split(START)[0] + START + "\n" + block + "\n" + END + text.split(END)[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Refresh only the README release block")
    parser.add_argument("--tag", help="Require this Git tag to match the package version")
    args = parser.parse_args()
    package = json.loads((ROOT / "unity/com.bloodnity.live/package.json").read_text(encoding="utf-8"))
    version = package["version"]
    block = render(version, package["name"])
    if args.tag is not None and args.tag != "v" + version:
        parser.error(f"Expected tag v{version}, got {args.tag}")
    changelog = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    first = next((line for line in changelog.splitlines() if line.startswith("## ")), "")
    if not re.match(r"^## " + re.escape(version) + r"(?:\s|$)", first):
        parser.error("The first changelog entry must match package.json")
    readme = ROOT / "README.md"
    current = readme.read_text(encoding="utf-8")
    expected = update(current, block)
    if current != expected:
        if not args.write:
            parser.error("Run python3 tools/release_docs.py --write")
        readme.write_text(expected, encoding="utf-8")
    print(f"README and changelog match v{version}")


if __name__ == "__main__":
    main()
