# Bloodnity — Keep Playing. Keep Building.

[![Release](https://img.shields.io/github/v/release/Nagarajansampathkumar/Bloodnity?label=stable)](https://github.com/Nagarajansampathkumar/Bloodnity/releases/latest)
[![Checks](https://github.com/Nagarajansampathkumar/Bloodnity/actions/workflows/checks.yml/badge.svg)](https://github.com/Nagarajansampathkumar/Bloodnity/actions/workflows/checks.yml)
[![Unity 6](https://img.shields.io/badge/Unity-6-272b30)](unity/com.bloodnity.live)
[![Blood controller](https://img.shields.io/badge/controller-Blood-a51d38)](controller/main.blood)
[![MIT](https://img.shields.io/badge/license-MIT-26734d)](LICENSE)

**Bloodnity Live is a Unity 6 Editor toolkit for uninterrupted game development.** Preview a sprite, adjust a light, or tune a gameplay setting while the game keeps running. See the result in the Game view and undo it without restarting Play Mode.

Use the standalone panel inside Unity, or automate edits with the **[optional controller built with the Blood programming language](#how-bloodnity-uses-blood)**. The panel needs no external tools, account, or AI assistant. It stays out of player builds.

## Install

**Choose one installer.** For a first install, use Unity Package Manager. It resolves the required Unity dependencies automatically.

<!-- release:start -->
### [Bloodnity Live v0.3.0](https://github.com/Nagarajansampathkumar/Bloodnity/releases/tag/v0.3.0)

| Download | How to install | Verify |
| --- | --- | --- |
| [Package Manager (.tgz)](https://github.com/Nagarajansampathkumar/Bloodnity/releases/download/v0.3.0/com.bloodnity.live-0.3.0.tgz) | Open **Unity Package Manager**, then **+ → Install package from tarball**. Select the downloaded file. | [SHA-256](https://github.com/Nagarajansampathkumar/Bloodnity/releases/download/v0.3.0/com.bloodnity.live-0.3.0.tgz.sha256) |
| [Custom package (.unitypackage)](https://github.com/Nagarajansampathkumar/Bloodnity/releases/download/v0.3.0/Bloodnity-0.3.0.unitypackage) | Choose **Assets → Import Package → Custom Package**, select the file and import all items. | [SHA-256](https://github.com/Nagarajansampathkumar/Bloodnity/releases/download/v0.3.0/Bloodnity-0.3.0.unitypackage.sha256) |

<details>
<summary>Prefer a pinned Git URL?</summary>

In Package Manager, choose **Install package from Git URL** and paste this URL.

```text
https://github.com/Nagarajansampathkumar/Bloodnity.git?path=/unity/com.bloodnity.live#v0.3.0
```

</details>

[All releases](https://github.com/Nagarajansampathkumar/Bloodnity/releases) · [Version tags](https://github.com/Nagarajansampathkumar/Bloodnity/tags)
<!-- release:end -->

The custom package is unsigned and requires Newtonsoft JSON, IMGUI, and Image Conversion. For a local-only install that stays out of a game repository, [set up private Git exclusions before importing](docs/release.md#install).

## Try your first edit

1. After Unity finishes compiling, press **Play** and open **Window → Bloodnity → Panel**.
2. Click **Start local session**, then **Arm live edits**.
3. Select a perspective camera in the Hierarchy. Change **Field of view** from 60° to 72°, or choose a value that suits your scene.
4. Click **Apply**. Check the Game view, then click **Undo** on the history row to restore the previous value.

**Try an image next.** Select a SpriteRenderer or a Simple UI Image that already has a sprite. Click **Load PNG**. Choose **Swap** to replace the image or **Add** to compare it beside the original. [See PNG limits and controls](docs/images.md)

No project ready? Open [sandbox](sandbox) in Unity and choose **Bloodnity Demo → Open Sandbox**. The spinning marker gives you a moving reference as you edit.

## What can I change?

| Target | Live controls | Can I keep the edit? |
| --- | --- | --- |
| Perspective camera | Field of view, 20°–110° | Yes, for eligible scene cameras |
| Light | Intensity, 0–5 | Yes, for eligible scene lights |
| World sprite or Simple UI Image | Load, swap, compare, undo | Preview only. Original assets stay unchanged |
| Game-owned setting | Tune a float through a [custom adapter](docs/m4.md) | Live session only |

**Keep a camera or light setting.** Before entering Play Mode, give the non-prefab scene object a name starting with `[Bloodnity] `, such as `[Bloodnity] Sun`. Save the scene. After applying a live change, click **Keep**. Leave Play Mode and choose **Review → Apply & save this field**. [Review and persistence guide](docs/m3.md)

**End a session.** Disconnect clears image previews. Numeric edits remain until you undo them or leave Play Mode. Closing the panel leaves editing active. Use **Window → Bloodnity → Disarm** to block further writes.

## How Bloodnity uses Blood

The local panel works entirely in C#. For a repeatable test or an external tool, choose **Connect external controller** and **Arm live edits**. Here’s how a command reaches the running scene.

| Component | Role |
| --- | --- |
| [Python launcher](controller/bloodnity) | Finds the selected Unity Editor session and prepares an authenticated request. |
| [Native transport written in Blood](controller/main.blood) | Uses Blood’s `std.sys.Net` to send the request over local TCP and return the Editor’s reply. |
| [C# Editor bridge](unity/com.bloodnity.live/Editor/Bridge.cs) | Applies the edit, checks the value on a later frame, and records it for Undo. |

For example, use the [sandbox adapter](sandbox/Assets/Editor/MarkerAdapter.cs) to change the spinning marker from 60° to 180° per second. Undo the change while the frame counter keeps advancing. [Controller setup](controller/USAGE.md) · [Adapter walkthrough](docs/m4.md) · [Protocol](protocol/README.md) · [Security](SECURITY.md)

## Troubleshooting

| What you see | What to check |
| --- | --- |
| The menu is missing | Check the Unity Console for compilation errors. Remove duplicate installs and confirm the [dependencies](docs/release.md#install). |
| A camera has no controls | Select a nonphysical perspective camera in the active scene. Orthographic zoom needs a game-specific adapter. |
| A value changes back | Another component may own that setting. Inspect its controller before trying again. Undo protects changes made by other scripts. |
| You need to preview a different sprite | Disconnect, reconnect and arm editing, then select the new target. |

Bloodnity edits live values. Changing C# source can still trigger Unity recompilation and a domain reload.

## Compatibility and development

Tested in **Unity 6000.6.8f1 on macOS**. Windows and Linux Editor configurations compiled against Unity's managed assemblies. Native Editor runs on those platforms are pending. [Test details](docs/standalone.md)

The optional external controller is available on macOS and Linux, with end-to-end testing on macOS.

[Build and publish](docs/release.md#build) · [Changelog](CHANGELOG.md) · [Contribute](CONTRIBUTING.md) · [Report a problem](https://github.com/Nagarajansampathkumar/Bloodnity/issues/new/choose)

## License

[MIT](LICENSE) © Nagarajan Sampathkumar · 2KD2. Bloodnity is an independent project and is not affiliated with Unity Technologies.
