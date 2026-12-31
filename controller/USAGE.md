# Bloodnity controller

For the optional controller on macOS, start from the repository root, with Python 3.9+ and Blood 0.0.28:

```sh
cd controller
BLOOD="${BLOOD:-blood}"
"$BLOOD" check && "$BLOOD" lint
BLOOD_NO_VERDICT_CACHE=1 "$BLOOD" test
"$BLOOD" build -o .bloodnity-tcp
python3 -B test_cli.py -v
cd ..
controller/bloodnity "$(cd sandbox && pwd -P)" '{"op":"ping","id":"p1"}'
```

`bloodnity` is the executable Python launcher. Do **not** build over it. The native `.bloodnity-tcp` sibling performs all TCP I/O with Blood `std.sys.Net` on IPv4 loopback. The tests use a temporary HOME and an independent fixture server, not Unity. Rebuild the ignored native binary on a new machine.

Pass an absolute project path and one JSON object with string `op` and `id`. The launcher matches the canonical project against owner-only `~/.bloodnity/PID.json` files (mode 0600), checks the live PID and version, and refuses multiple matches. Select the intended Editor by adding `"editorPid":12345` to the JSON body, using the PID displayed in the panel. This local selector is not transmitted. It supplies `version`, `token`, `session` and numeric `deadline` (Unix milliseconds, two seconds ahead). Never pass credentials. Use an explicit `session` to pin a generation or exercise stale-session rejection:

```sh
controller/bloodnity "$PWD/sandbox" '{"op":"ping","id":"p2","session":"previous"}'
```

For `stage`, `diff`, `discard` and Edit Mode `apply`, see the [Keep walkthrough](../docs/m3.md).

The credential goes to Blood by stdin, not argv. Each connection carries one UTF-8 JSON line in each direction (64 KiB including LF at the Editor). Exit 0 means a correlated Editor response, **not** a successful edit: check `status` and readback. Exit 2 means a local JSON diagnostic, e.g. `no_session`, `invalid_request`, `invalid_response`, `transport_error` or `timeout`. No automatic retries. If a write may have reached the Editor, check the result by original ID or inspect the target before attempting another edit.

## Sandbox shortcut

Run from the project root after selecting **Connect external controller** in the panel.

```sh
bn() { ./controller/bloodnity "$PWD/sandbox" "$1"; }
```
