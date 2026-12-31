# Standalone Editor checks · 0.3.0

Install the archive in a new Unity 6 project with no Bloodnity controller or Hermes. The local connection does not bind a socket or create a manifest. It uses Unity Editor updates to verify the next frame. The optional Unix controller mode retains its existing opt-in target rules.

## Release verification

| Check | Result |
| --- | --- |
| Unity Package Manager local tarball, fresh project | Passed on macOS 6000.6.8f1 |
| Graphical Editor, panel open, local session | Passed after waiting for Editor startup |
| Disarmed writes, camera, light, PNG swap, added sprite, undo, disconnect, reconnect | Passed via panel handlers |
| Windows and Linux Editor symbols | Managed assemblies compiled with Roslyn against the installed Unity references on macOS |
| Native Windows and Linux Editors | Pending |
| macOS optional controller | PNG suite and M2 smoke checks passed |

The first immediate Play entry logged a Unity SearchDatabase initialization exception. Waiting for idle startup cleared it on the graphical rerun. The automation exercises the handlers and state, not physical mouse clicks or native file dialogs.

## Reproduce on each desktop OS

Use a disposable project. Install the package, then copy tests/PortableTrial.cs.txt to Assets/Editor/PortableTrial.cs. Start the Unity Editor executable with the following arguments using that project’s absolute path.

```text
-projectPath "<temporary project>" -executeMethod PortableTrial.Begin -logFile "<absolute log path>"
```

The fixture opens an empty scene, starts Play, runs automatically and closes that Editor. Look for “PASS portable panel” and check for exceptions. Do not install the fixture in a working game. Confirm the native picker separately using a PNG with a non-ASCII filename. Try Swap, Add, Undo and Disconnect. Verify that an ordinary selected camera or light can be edited without renaming it and that a newly connected session is disarmed.
