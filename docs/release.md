# Build and install a release

The public source package lives under `unity/com.bloodnity.live`. Build a snapshot for each release and use a single installation method per project.

## Install

- **Native archive** — Import the .unitypackage under **Assets → Import Package → Custom Package**. Select all files. The Editor compiles them into an Editor-only assembly. This requires the Newtonsoft JSON package and the Unity IMGUI and Image Conversion modules.
- **UPM** — Install the .tgz tarball from Package Manager or use the Git URL in the [README](../README.md). Unity resolves the dependencies declared in package.json.

The native archive is unsigned. Verify the downloaded file against its published SHA-256. From the directory with both files on macOS use `shasum -a 256 -c Bloodnity-0.3.0.unitypackage.sha256`. On Linux use `sha256sum -c Bloodnity-0.3.0.unitypackage.sha256`. On Windows compare `Get-FileHash .\\Bloodnity-0.3.0.unitypackage` with the checksum.

For local-only use, choose the native archive and add these paths to the game's private `.git/info/exclude` before import. Prefix them with the Unity project subdirectory if the repository root is above it.

```gitignore
/Assets/BloodnityLive/
/Assets/BloodnityLive.meta
```

Keep game code independent of excluded files. To upgrade, remove the previous copy and import the new archive. To uninstall, remove dependent adapters first and then remove the imported folder via Unity or uninstall the UPM package.

## Build

Use Python 3.10+ and a licensed Unity 6 Editor. From the repository root, pass the executable path for your platform.

```sh
python3 tools/build_unitypackage.py "/path/to/Unity"
python3 tools/build_upm.py
python3 tools/verify_release.py
```

The exporter uses a disposable Unity project. Both archives and checksums go to `dist/`. The native package contains the Editor source, version and MIT license. The tarball adds the UPM manifest and readme. Neither contains project-specific adapters, native controller binaries or game assets.
