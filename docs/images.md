# Live PNG previews

## Use in Play Mode

1. Wait for the intended scene to load. Open **Window → Bloodnity → Panel**, choose **Start local session** and arm. For controller commands choose **Connect external controller** instead. Leave the panel docked or reopen it later. A scene unload ends the connection.
2. Select an active scene object with an existing SpriteRenderer sprite or a Simple Unity UI Image with a sprite. Avoid animated or externally driven targets. Click **Load PNG** and choose a trusted local PNG. The picker may take focus. Loading a PNG assigns a numbered slot without changing the target.
3. **Swap** replaces the target sprite. **Add** displays a separate child one original width to the right. Subsequent Add actions replace that child’s image. UI previews ignore pointer input. A mask or layout group can clip or reposition them.
4. Use **Undo** in reverse order. Disconnect clears both previews, releases temporary textures and allows another target. An external sprite change prevents stale Undo. Disarm blocks further writes. Closing the panel alone leaves the bridge connected.
5. Live images are temporary. Keep does not write PNGs or sprite assignments. Original files and shared assets stay untouched. Permanent art changes still use the normal project import and review process.

One target per connection, eight PNGs maximum. Each PNG may be up to 8 MiB and 2048 pixels on either side, with a combined 8,388,608 pixel budget. Decode is synchronous and can hitch. World sprites preserve the original width and normalized pivot. The original UI rectangle remains unchanged. Use similar aspect ratios for comparisons.

## Optional controller

After local selection, use the existing controller's targets command. Look for `image.swap` and `image.add`. Both use `png-slot`, an integer from zero to the number of locally approved files. Zero restores the original or removes the added preview. Use the matching handle, current observed value, fresh request ID and live mode. Verify the later-frame response and retain its undo token. Never send file paths over the bridge. The local panel lists filenames in slot order.
