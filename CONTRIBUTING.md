# Contributing to Bloodnity

For a bug report, include the Unity version, operating system, package version, install method, and the smallest scene that reproduces it. Remove credentials and private game content. Use the [security reporting channel](SECURITY.md) for sensitive issues.

## Local setup

1. Clone this repository and open `sandbox/` in Unity 6000.6.8f1. The sandbox references the package source in `unity/com.bloodnity.live` directly.
2. Choose **Bloodnity Demo → Open Sandbox** and enter Play. Use the panel's local session for most changes.
3. Keep changes inside the Editor assembly. Use the game's owning component for new fields. Preserve arming, conflict checks, later-frame verification and Undo.
4. Run the checks below from the repository root with Python 3.10 or newer. The replay tests use recorded sandbox observations and do not launch Unity.

```sh
python3 -m unittest discover -s tests -p 'test_*.py'
python3 tools/verify_release.py
```

For package changes, [rebuild both archives](docs/release.md) before verifying them. Run the [local panel check](docs/standalone.md) with Unity. For changes to the optional controller, follow [its build instructions](controller/USAGE.md), close the sandbox Editor and run `python3 tests/images.py` and `python3 tests/m2.py --smoke` on macOS.

## Pull requests

Describe the user-visible behavior and what you tested. For UI changes include a screenshot using the sandbox. Note untested platforms and update relevant documentation. Keep generated Unity caches, local manifests, credentials, private integrations and unrelated changes out of commits. Contributions are provided under the [MIT license](LICENSE).
