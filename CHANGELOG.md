# Changelog

## 0.3.0 — First public release

- Start local editing from a dockable Unity 6 panel without a separate controller.
- Tune perspective field of view and light intensity during Play Mode.
- Preview PNGs on world sprites and Simple UI Images with Swap, Add and Undo.
- Check changes on a later frame and detect conflicting writes.
- Stage eligible camera and light edits for review in Edit Mode.
- Register game-owned float settings with the Editor adapter API.
- Install from a native Unity archive, UPM tarball or pinned Git URL.

The local panel was exercised on macOS. Windows and Linux still need native Editor runs. PNG previews are temporary. See the [test guide](docs/standalone.md).

## Earlier development

The pre-public prototypes introduced the optional local controller, measured the Play Mode editing loop and added temporary PNG previews. The first supported public installation is 0.3.0.
