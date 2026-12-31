# Bloodnity v1 (macOS sandbox)

Send one UTF-8 JSON object followed by LF over TCP to 127.0.0.1, then read one LF-terminated response. Limit: 65,536 bytes including LF. No HTTP. The CLI adds `version:1`, `session`, `token` and an absolute `deadline` (Unix milliseconds). Private discovery: `~/.bloodnity/<editor-pid>.json`, 0600 in a 0700 directory. Never paste its contents. The session changes on every connection. The optional Edit Mode review connection is separate and must be opened locally with pending patches. Disconnect on exiting Play, assembly reload, or scene unload. Pause disarms. Arming and disarming invalidate old queued commands. Keep the TCP connection open until the response: observed EOF before dispatch cancels a queued request, but a disconnect after mutation cannot roll it back. A timeout is not evidence of failure. The endpoint is Editor-only.

`capabilities` reports `hotReload:false` and `provider:none`. `patch` is refusal-only: `requires_reload`, `applied:false`, `nextAction:review_in_edit_mode`. No code is loaded or queued. General C# hot reload is unavailable.

Use a unique string `id` per command. See ping.json and wrong-session.json for CLI bodies. `status` returns `armed`, `ready`, `rows`, `frame`. `targets` lists active-scene fixtures registered at Connect. Built-in components require the exact name prefix `[Bloodnity] `; duplicate names are intentional. [Game adapters](../docs/m4.md) declare their own eligibility rules. Check `canKeep` before offering persistence. Choose the opaque `target` by component and indexed path, not name. `inspect` takes `target`. `preview` and `set` take `target`, `mode:live`, `property`, `expected`, `value`, `unit`:

| property | unit | range |
|---|---|---|
| camera.fieldOfView | degrees | 20–110, perspective nonphysical only |
| light.intensity | intensity | 0–5, built-in sandbox |
| image.swap / image.add | png-slot | 0 for original, then locally approved slots 1–8 |
| marker.spinSpeed | degrees/second | 0–360, sandbox Marker, live only |

`applied` and `undone` report `writeFrame`, `immediate`, subsequent `frame` and `observed`. Use the returned `undo` key with `op:undo`. These live operations do not persist changes. See [M3](../docs/m3.md) for explicit staging and application. If interrupted, send `op:result` with a new `id` and original `requestId`. On `unknown` inspect instead of blindly retrying. `conflict` or `overridden`: inspect the field and its owner. `stale_session`: rediscover and reselect. `disarmed`: require local authorization. `busy`: allow outstanding readback to complete. Repeated command IDs replay the result unless the payload changed (`id_conflict`). One in-flight verified edit, 64 queued requests, four dequeues per update, 4,096 cached operations per connection. Ping and result are out-of-band queries, not journal entries.
