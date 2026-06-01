# NDI Color Trigger

Reads a Resolume Layer/Clip NDI feed → detects dominant color → triggers:
- **GrandMA 3** via OSC (cue by name)
- **Pangolin Beyond** via ArtNet RGB (3 DMX channels)

---

## Prerequisites

| Requirement | Notes |
|---|---|
| Windows 10/11 x64 | App is x64-only (NDI SDK requirement) |
| .NET 8 Runtime | https://dotnet.microsoft.com/download/dotnet/8.0 |
| NDI Runtime | https://ndi.video/for-developers/ndi-sdk/ → install NDI Tools |
| NDI SDK 6 DLL | See Section 1 below |
| Resolume Arena/Avenue 7+ | Layer or Clip NDI output enabled in Resolume |

---

## 1. NDI SDK DLL Setup

The NDI SDK DLL is **not included** in this repo (license restriction).

1. Download **NDI SDK 6** from https://ndi.video/for-developers/ndi-sdk/
2. Install it (default path: `C:\Program Files\NDI\NDI 6 SDK\`)
3. Copy this file into the project:

```
C:\Program Files\NDI\NDI 6 SDK\Bin\x64\Processing.NDI.Lib.x64.dll
→ src/NdiColorTrigger/NDI/Processing.NDI.Lib.x64.dll
```

4. Add to `.gitignore`:
```
src/NdiColorTrigger/NDI/
```

---

## 2. Build

```powershell
cd NdiColorTrigger
dotnet build -c Debug -r win-x64
```

Run:
```powershell
dotnet run --project src/NdiColorTrigger -r win-x64
```

Publish self-contained:
```powershell
dotnet publish src/NdiColorTrigger -c Release -r win-x64 --self-contained true -o ./publish
```

---

## 3. Configure: Network Details

Use the app UI tabs on the right side:

- `Palette`: edit color name, HEX/RGB, MA3 cue name, and RGB filter ranges.
- `Outputs`: edit GrandMA 3 OSC IP/port/path and Pangolin Beyond ArtNet bind/target/universe/channel.
- `Analysis`: edit analysis FPS, hysteresis, dominance threshold, and downscale size.

Click **Save Configuration** to write `config.json` next to the exe. Manual JSON editing is still supported:

```jsonc
{
  // GrandMA 3 OSC
  "osc": {
    "target_ip":         "192.168.10.20",   // ← GrandMA 3 IP
    "target_port":        8000,             // ← MA3 OSC port (confirm in MA3 Setup)
    "command_template":  "/gma/cmd",        // ← verify path against your MA3 firmware
    "argument_template": "Go+ Cue {cue_name}"
  },

  // Pangolin Beyond ArtNet
  "artnet": {
    "bind_nic":      "192.168.10.5",  // ← IP of PC1's lighting network NIC
    "target_ip":     "192.168.10.30", // ← Pangolin Beyond IP
    "universe":      1,               // ← match Beyond ArtNet input universe
    "start_channel": 0               // ← R=ch+0, G=ch+1, B=ch+2 (0-indexed)
  },

  // Palette — edit osc_cue to match EXACT cue names in GrandMA 3
  "palette": [
    { "name": "Red",     "osc_cue": "Red",     ... },
    { "name": "Green",   "osc_cue": "Green",   ... },
    { "name": "Cyan",    "osc_cue": "Cyan",    ... },
    { "name": "Magenta", "osc_cue": "Magenta", ... },
    { "name": "Amber",   "osc_cue": "Amber",   ... }
  ]
}
```

---

## 4. Console Setup

### GrandMA 3
1. Menu → Setup → Network → OSC → **Enable OSC input** on port `8000`
2. Create one Cue per color, named **exactly** as in `config.json` → `osc_cue`
3. Verify OSC path: test with Protokol or TouchOSC sending `/gma/cmd` + string `"Go+ Cue Red"` before starting the app.

### Pangolin Beyond
1. Edit → Preferences → **ArtNet** → Enable ArtNet input
2. Set Universe to match `config.json` → `artnet.universe`
3. Map DMX channels:
   - `start_channel + 0` = Red intensity
   - `start_channel + 1` = Green intensity
   - `start_channel + 2` = Blue intensity
4. Verify with **DMX Workshop** sending test RGB values before starting the app.

---

## 5. Resolume Setup

1. Select a Layer or Clip → right-click → **NDI Output** → Enable
2. Note the NDI source name shown (e.g. `"PC1 (Resolume Layer 1)"`)
3. Enter that name in the app's NDI Source dropdown

---

## 6. Windows Firewall

Allow inbound NDI and outbound UDP:

```powershell
# Run as Administrator
netsh advfirewall firewall add rule name="NDI Inbound" dir=in action=allow protocol=TCP localport=5960
netsh advfirewall firewall add rule name="NDI mDNS"   dir=in action=allow protocol=UDP localport=5353
netsh advfirewall firewall add rule name="ArtNet Out"  dir=out action=allow protocol=UDP remoteport=6454
netsh advfirewall firewall add rule name="OSC Out"     dir=out action=allow protocol=UDP remoteport=8000
```

---

## 7. Build Phases

| Phase | Status | Goal |
|---|---|---|
| 1 — Spike | ✅ DONE | NDI receive → WPF preview. Confirm source discovery. |
| 2 — Analysis | ✅ DONE | RGB bounding-box classify + majority vote. |
| 3 — State | ✅ DONE | Hysteresis + idle handling. |
| 4 — Output | ✅ CODE DONE | OSC + ArtNet senders implemented; external tool/hardware verification still required. |
| 5 — Integration | 🔲 EXTERNAL TEST | Test against MA3 + Beyond on show network. |
| 6 — GUI | ✅ DONE | Full WPF UI: palette editor, output settings, analysis settings, logs, enable/disable. |
| 7 — Packaging | 🟡 IN PROGRESS | Publish script, Inno Setup script, firewall rules, autostart option added. Installer compile needs Inno Setup 6. |

## 7.1 Packaging

Run:

```powershell
.\installer\build-installer.ps1
```

The script publishes a self-contained Windows x64 build to `artifacts\publish\NdiColorTrigger` and compiles the installer to `artifacts\installer` when Inno Setup 6 (`ISCC.exe`) is installed.

---

## 8. Project Structure

```
NdiColorTrigger/
├── NdiColorTrigger.sln
├── config.json                          ← edit IPs + cue names here
├── README.md
└── src/NdiColorTrigger/
    ├── NdiColorTrigger.csproj
    ├── App.xaml / App.xaml.cs           ← startup, service wiring
    ├── Models/
    │   ├── AppConfig.cs                 ← typed config + palette color
    │   └── AnalysisResult.cs            ← per-frame analysis output
    ├── Infrastructure/
    │   └── NdiInterop.cs                ← NDI SDK P/Invoke declarations
    ├── Services/
    │   ├── NdiReceiver.cs               ← NDI source discovery + capture
    │   ├── FrameThrottle.cs             ← gate to 5 fps
    │   ├── ColorAnalyzer.cs             ← RGB bounding-box + majority vote
    │   ├── StateMachine.cs              ← hysteresis + idle + ColorChanged
    │   ├── OscSender.cs                 ← OSC UDP → GrandMA 3
    │   └── ArtNetSender.cs              ← ArtNet DMX512 → Pangolin Beyond
    ├── Config/
    │   └── ConfigManager.cs             ← load/save config.json
    ├── ViewModels/
    │   └── MainViewModel.cs             ← MVVM: binds pipeline to UI
    └── Views/
        ├── MainWindow.xaml              ← WPF layout
        └── MainWindow.xaml.cs           ← code-behind: log scroll, close
```
