# NDI Color Trigger Installer

Phase 7 packaging uses Inno Setup 6.

## Build Installer

Run from the repository root:

```powershell
.\installer\build-installer.ps1
```

The script publishes a self-contained `win-x64` build to:

```text
artifacts\publish\NdiColorTrigger
```

Then it compiles the installer to:

```text
artifacts\installer\NdiColorTriggerSetup.exe
```

## Requirements

- Inno Setup 6 installed, with `ISCC.exe` available.
- NDI runtime installed on the target PC.
- Optional: copy `Processing.NDI.Lib.x64.dll` to `src\NdiColorTrigger\NDI\` before publishing. The project copies it to output when present.

## Installer Behavior

- Installs the published app under `Program Files`.
- Adds Windows Firewall rules for the app, NDI discovery, OSC, and ArtNet.
- Offers an optional Windows startup shortcut.
- Launches the app after install unless running silently.
