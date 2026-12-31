# Bloodnity Live 0.3.0

Unity 6 Editor tools for Windows, Linux and macOS. Local editing requires only the package and its Unity Package Manager dependencies. It runs in the Editor and is excluded from player builds.

## Install

In Package Manager, use the plus menu to install from tarball and select the .tgz file. Alternatively extract it and install from disk using package/package.json. Use one installation per project. An existing embedded copy under Packages/com.bloodnity.live takes precedence, so replace that copy with the extracted package while Unity is closed. Allow the initial import to complete.

## First live edit

1. Open a scene containing a perspective camera and enter Play Mode.
2. Open Window → Bloodnity → Panel. Choose Start local session and Arm live edits.
3. Select the camera in the Hierarchy. Set the field of view with the slider and press Apply. Confirm the history row shows applied, then try Undo. Physical and orthographic cameras need an adapter. Light intensity works the same way.
4. Select an active SpriteRenderer or a Simple UI Image with a sprite. Choose Load PNG, then Swap or Add. Add places a preview next to the selected sprite. A mask or layout can clip it. Use Undo in reverse order.
5. Disconnect clears image previews. Numeric edits remain live until undone or Play Mode ends. Closing the window leaves the session running. Window → Bloodnity → Disarm blocks writes.

Only scene cameras and lights whose names begin with “[Bloodnity] ” are candidates for Keep. They must be eligible non-prefab objects in a saved, unchanged scene at Play entry. Review and apply staged numeric changes in Edit Mode. PNG previews never overwrite original assets.

One target and up to eight trusted local PNG files per connection. Limit each to 8 MiB and 2048 pixels per side, with 8,388,608 total pixels. Decoding runs on the main thread. Disconnect to change the image target.

## Optional integrations

Local sessions open no socket and create no controller manifest. They require no Hermes, Python, Blood compiler, account or separate service. Registered LiveAdapters float fields also appear in the panel. The separate external controller connection uses Unix file permissions and is offered on macOS and Linux only. It requires a separately built controller. Windows uses the local panel.

Test the tool in a development scene before using it in a working project. This release targets Unity 6. The runtime smoke test was performed in Unity 6000.6.8f1 on macOS. Native Windows and Linux Editor checks are still pending.
