# Security

Report sensitive issues privately through [GitHub security advisories](https://github.com/Nagarajansampathkumar/Bloodnity/security/advisories/new) when available. If that channel is unavailable, open an issue asking the maintainer for a private contact method without publishing exploit details, logs or credentials.

Include the affected version, platform and a minimal reproduction using a disposable project. The current release is the maintenance target.

## Trust boundaries

- Local sessions use the Unity Editor process only. The external controller requires an explicit connection. It listens on loopback and uses a per-session credential in the current user's private manifest directory.
- Treat local controller access like access to the Editor. Never share session files, expose the port to the network or forward it to a remote service. Disarm when idle and disconnect when finished.
- Choose trusted PNGs locally. The controller can refer to approved slots. It cannot supply file paths or arbitrary code.
- Review staged changes before applying them. Avoid editing scenes with unsaved work. Never put credentials or production data in reproduction projects.
