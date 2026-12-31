# Bloodnity Live

[![Checks](https://github.com/Nagarajansampathkumar/Bloodnity/actions/workflows/checks.yml/badge.svg)](https://github.com/Nagarajansampathkumar/Bloodnity/actions/workflows/checks.yml)
[![MIT](https://img.shields.io/badge/license-MIT-26734d)](LICENSE)
[![Unity 6](https://img.shields.io/badge/Unity-6-272b30)](unity/com.bloodnity.live)

**Preview a new sprite, tune a camera, or adjust a light while your Unity scene keeps running.** Bloodnity gives you a dockable Editor panel with per-edit Undo. It works in the existing Game view and stays out of player builds.

[Download the Unity package](https://github.com/Nagarajansampathkumar/Bloodnity/raw/refs/heads/main/dist/Bloodnity-0.3.0.unitypackage) · [UPM tarball](dist/com.bloodnity.live-0.3.0.tgz) · [Release notes](CHANGELOG.md) · [Report a problem](https://github.com/Nagarajansampathkumar/Bloodnity/issues/new/choose)

## Try it in a minute

1. Install **one** of the options below. Allow Unity to finish compiling.
2. Enter Play Mode and open **Window → Bloodnity → Panel**.
3. Choose **Start local session** and **Arm live edits**.
4. Select a perspective camera in the Hierarchy. Move the field-of-view slider and press **Apply**. Watch the Game view, then press **Undo**.
5. Select a SpriteRenderer with a sprite. Choose **Load PNG**, then **Swap** to preview it or **Add** to compare it alongside the original.

Local sessions run entirely inside Unity. No account, external process, AI assistant or network listener is required. Closing the panel leaves the session active. Use **Window → Bloodnity → Disarm** to block writes.

## Install

| Method | Instructions |
| --- | --- |
| Custom package | In **Assets → Import Package → Custom Package**, import [Bloodnity-0.3.0.unitypackage](dist/Bloodnity-0.3.0.unitypackage). Files go under `Assets/BloodnityLive`. |
| Unity Package Manager | Use **Install package from tarball** and select [com.bloodnity.live-0.3.0.tgz](dist/com.bloodnity.live-0.3.0.tgz). This resolves Unity package dependencies automatically. |
| Git URL | Choose **Install package from Git URL** and paste the pinned URL below. |

```text
https://github.com/Nagarajansampathkumar/Bloodnity.git?path=/unity/com.bloodnity.live#v0.3.0
```

The custom package requires Unity's Newtonsoft JSON package, IMGUI and Image Conversion modules. Use UPM if those dependencies are missing. The custom archive is unsigned. [Check its SHA-256](dist/Bloodnity-0.3.0.unitypackage.sha256) before importing. See the [installation and upgrade guide](docs/release.md) for local Git exclusions.

## What changes survive Play Mode?

| Control | Live behavior | Persistence |
| --- | --- | --- |
| Camera | Adjust perspective field of view from 20° to 110° | Eligible saved scene cameras can stage a change |
| Light | Adjust intensity from 0 to 5 | Eligible saved scene lights can stage a change |
| PNG | Swap a world sprite or Simple UI Image, or add a comparison child | Temporary. Disconnect restores the original when still owned by Bloodnity |
| Registered float | A project adapter reads and writes a game-owned setting | Temporary |

To enable **Keep**, give a non-prefab camera or light a name beginning with `[Bloodnity] ` before saving the scene. Start Play from a clean scene. Keep stages one field for review. After leaving Play, use **Review → Apply & save this field**. [How staged edits work](docs/m3.md)

Undo checks the current value before restoring it. If another script has changed the target, inspect the conflict before editing again. Disconnect clears PNG previews. Numeric edits remain live until undone or Play ends. Bloodnity does not patch C# methods or prevent Unity from recompiling changed scripts.

## Compatibility

Bloodnity targets Unity 6. The graphical Editor and Play Mode tests ran on **macOS with Unity 6000.6.8f1**. Windows and Linux Editor configurations compiled against Unity's managed assemblies. Native Editor testing on those systems is still pending.

The optional external controller is separate from the local panel. Its Unix connection mode is available on macOS and Linux, with end-to-end tests run on macOS. [Controller setup](controller/USAGE.md) · [Wire protocol](protocol/README.md) · [Security](SECURITY.md)

## Explore the project

- Open [sandbox](sandbox) as a Unity project and choose **Bloodnity Demo → Open Sandbox**. The spinning marker gives you a moving reference while you edit.
- Learn how to [register a game-owned setting](docs/m4.md) or [preview images](docs/images.md).
- [Build the packages](docs/release.md), [reproduce the standalone checks](docs/standalone.md), or [contribute](CONTRIBUTING.md).

## License

[MIT](LICENSE) © Nagarajan Sampathkumar · 2KD2. Bloodnity is an independent project and is not affiliated with Unity Technologies.
