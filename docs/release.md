# Build and install a release

The public source package lives under `unity/com.bloodnity.live`. Build a snapshot for each release and use a single installation method per project.

## Install

- **Native archive** — Import the .unitypackage under **Assets → Import Package → Custom Package**. Select all files. The Editor compiles them into an Editor-only assembly. This requires the Newtonsoft JSON package and the Unity IMGUI and Image Conversion modules.
- **UPM** — Install the .tgz tarball from Package Manager or use the Git URL in the [README](../README.md). Unity resolves the dependencies declared in package.json.

The native archive is unsigned. Verify the downloaded file against its published SHA-256. Use the filenames from the chosen release. For example, from the directory with both 0.3.0 files on macOS use `shasum -a 256 -c Bloodnity-0.3.0.unitypackage.sha256`. On Linux use `sha256sum -c Bloodnity-0.3.0.unitypackage.sha256`. On Windows compare `Get-FileHash .\\Bloodnity-0.3.0.unitypackage` with the checksum.

For local-only use, choose the native archive and add these paths to the game's private `.git/info/exclude` before import. Prefix them with the Unity project subdirectory if the repository root is above it.

```gitignore
/Assets/BloodnityLive/
/Assets/BloodnityLive.meta
```

Keep game code independent of excluded files. To upgrade, remove the previous copy and import the new archive. To uninstall, remove dependent adapters first and then remove the imported folder via Unity or uninstall the UPM package.

## Build

Use Python 3.10+ and a licensed Unity 6 Editor. Set the stable version in `unity/com.bloodnity.live/package.json` and put the matching version first in `CHANGELOG.md` using a heading such as `## 0.3.0 — First public release`. Update `docs/release-notes.md` for the GitHub release. From the repository root, pass the executable path for your platform.

```sh
python3 tools/build_unitypackage.py "/path/to/Unity"
python3 tools/build_upm.py
python3 tools/verify_release.py
python3 tools/release_docs.py --write
python3 -m unittest discover -s tests -p 'test_*.py'
```

The exporter uses a disposable Unity project. Both archives and checksums go to `dist/`. The native package contains the Editor source, version and MIT license. The tarball adds the UPM manifest and readme. Neither contains project-specific adapters, native controller binaries or game assets.

## Publish a stable version

1. Confirm the two installers work in a disposable Unity project. Review the generated README section, both SHA-256 files, the changelog and the release notes. The README generator changes only text between the release markers.
2. Commit the reviewed files together. After publishing the release commit on main, wait for **Checks → verify** to pass. A documentation-only change needs no new version tag.
3. Create an annotated tag named `vMAJOR.MINOR.PATCH` on the verified commit, matching package.json. Publish that tag separately from the branch update. Never move a published tag or replace its installers.
4. The tag workflow checks both archives, validates the documentation and checks that the tag resolves to the tested commit. It publishes a GitHub release containing the Unity package, UPM tarball and both checksums.
5. Open the [latest release](https://github.com/Nagarajansampathkumar/Bloodnity/releases/latest) and test both download links. Check the published SHA-256 values against the local files.

### If a tag did not trigger a release

First check [Releases](https://github.com/Nagarajansampathkumar/Bloodnity/releases) for an existing release or draft. If none exists, go to **Actions → Checks → Run workflow**. Choose a ref pointing to the release commit and enter the existing tag in **release_tag**. A blank input runs checks only. The workflow refuses mismatched versions and commits. It never creates a tag.
