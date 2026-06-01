# Project Brief — NDI Color Detection → OSC + ArtNet Lighting Trigger

> **Status:** Phase 6 complete; Phase 7 packaging scaffold started
> **Last updated:** 2026-05-31 (Phase 6 GUI completed; Phase 7 publish/installer scripts added)
> **Purpose of this doc:** Hand-off brief so the project can continue in another session without losing context. Current implementation uses editable RGB bounding-box filters instead of the original LAB classifier.

---

## 1. Goal (one sentence)

A Windows application that reads a **specific Layer/Clip NDI feed** from Resolume (running on the **same PC1**), analyzes the dominant color of each frame at **5 fps**, and triggers the detected color in real time via **OSC** to **GrandMA 3** (cue by name) and via **ArtNet RGB** to **Pangolin Beyond** (Direct RGB channels).

---

## 2. Functional Flow

```
[PC1: Resolume — Layer/Clip NDI feed]
          │
          │  NDI preview/low-bandwidth stream
          ▼
  [NdiReceiver — selectable source]
          │
  [FrameThrottle — gate to 5 fps]
          │
  [ColorAnalyzer]
    downscale → 256×144
    per-pixel classify → editable RGB bounding-box filters
    majority vote → dominant color
          │
  [StateMachine]
    hysteresis: 2/5 frames (≈400 ms)
    idle threshold: <30% dominance → hold last color
          │
    ┌─────┴─────┐
    ▼           ▼
[OscSender]  [ArtNetSender]
 GrandMA 3    Pangolin Beyond
 OSC UDP      ArtNet unicast
 trigger      Direct RGB
 cue by name  3ch R/G/B
    └─────┬─────┘
          ▼
     [WPF GUI]
  NDI preview | active color indicator
  enable/disable toggle | log panel
```

Pipeline steps:
1. **Capture** — receive NDI preview stream from a user-selected Resolume Layer/Clip source.
2. **Throttle** — process at 5 fps; skip intermediate frames.
3. **Downscale** — shrink to 256×144 before analysis.
4. **Analyze** — per-pixel classify against editable RGB min/max filters, then majority vote.
5. **Classify** — unmatched pixels are ignored; matched pixels vote for one of the 5 preset colors.
6. **Debounce** — emit change only after color is stable for 2 consecutive frames.
7. **Send (OSC)** — send OSC message to GrandMA 3 to trigger matching cue by name.
8. **Send (ArtNet)** — send ArtNet RGB packet to Pangolin Beyond (3 DMX channels).
9. **Trigger** — GrandMA 3 fires cue; Beyond activates matching laser look.

---

## 3. Requirements (confirmed)

| # | Requirement | Value |
|---|---|---|
| 1 | NDI source type | **Specific Layer/Clip NDI feed** (user-selectable, not hardcoded) |
| 2 | App location | **PC1** — same machine as Resolume |
| 3 | NDI stream type | **Preview/low-bandwidth** to reduce CPU competition with Resolume |
| 4 | Analysis frame rate | **5 fps** |
| 5 | Downscale resolution | **256×144** |
| 6 | Color matching | **RGB bounding box** with editable min/max thresholds per palette color |
| 7 | Dominance method | **Per-pixel classify → majority vote** |
| 8 | Idle threshold | **< 30%** dominance → hold last color |
| 9 | Hysteresis | **2 of 5 frames** (≈400 ms) before emitting change |
| 10 | Palette size | **5 colors** (see Section 4) |
| 11 | GrandMA 3 protocol | **OSC UDP** — trigger cue by name |
| 12 | Pangolin Beyond protocol | **ArtNet unicast** — Direct RGB (3 channels) |
| 13 | ArtNet mode | **Unicast** to each target IP |
| 14 | Tech stack | **C# / .NET 8 / WPF** |
| 15 | GUI | Yes — preview, color status, enable/disable toggle, log |
| 16 | Platform | **Windows** (installer via Inno Setup) |

---

## 4. Palette (LOCKED)

> HEX values are editable in the GUI palette editor. For Beyond, RGB is derived directly from the HEX. For MA3, only the cue name matters — RGB value is not sent via OSC.

| Name | HEX | R | G | B | MA3 Cue Name | Beyond DMX R/G/B |
|---|---|---|---|---|---|---|
| **Red** | `#FF0000` | 255 | 0 | 0 | `"Red"` *(fill in MA3)* | ch+0=255, ch+1=0, ch+2=0 |
| **Green** | `#00FF00` | 0 | 255 | 0 | `"Green"` *(fill in MA3)* | ch+0=0, ch+1=255, ch+2=0 |
| **Cyan** | `#00FFFF` | 0 | 255 | 255 | `"Cyan"` *(fill in MA3)* | ch+0=0, ch+1=255, ch+2=255 |
| **Magenta** | `#FF00FF` | 255 | 0 | 255 | `"Magenta"` *(fill in MA3)* | ch+0=255, ch+1=0, ch+2=255 |
| **Amber** | `#FFBF00` | 255 | 191 | 0 | `"Amber"` *(fill in MA3)* | ch+0=255, ch+1=191, ch+2=0 |

---

## 5. Open Decisions (RESOLVED ✅ + PENDING 🔲)

### 5.1 NDI Source ✅
- [x] NDI source: **specific Layer/Clip NDI feed** (selectable from dropdown in GUI)
- [x] App location: **PC1** — request NDI preview/low-bandwidth stream
- [ ] 🔲 Resolume version (Arena/Avenue, 7.x or 8.x)? *(non-blocker, confirm during spike)*
- [ ] 🔲 Layer/Clip NDI output name in Resolume? *(set in GUI at runtime)*
- [ ] 🔲 Resolume output resolution? *(non-blocker — app always downscales to 256×144)*

### 5.2 Color Detection ✅
- [x] Palette: **Red, Green, Cyan, Magenta, Amber** (5 colors, HEX editable in GUI)
- [x] Method: **per-pixel RGB bounding-box classify + majority vote**
- [x] Idle: **hold last color** when dominance < 30%
- [x] Hysteresis: **2 of 5 frames**, configurable

### 5.3 OSC Output — GrandMA 3 ✅ / 🔲
- [x] Protocol: **OSC UDP**
- [x] Method: **trigger cue by name**
- [ ] 🔲 GrandMA 3 IP address
- [ ] 🔲 OSC port (default MA3 = `8000`, confirm)
- [ ] 🔲 Exact cue names in MA3 for each color (must match exactly)
- [ ] 🔲 OSC command format: `/gma/cmd "Go+ Cue [name]"` or MA3-specific path — verify against MA3 OSC spec

### 5.4 ArtNet Output — Pangolin Beyond ✅ / 🔲
- [x] Protocol: **ArtNet unicast**
- [x] Method: **Direct RGB** — 3 consecutive DMX channels
- [ ] 🔲 Pangolin Beyond IP address
- [ ] 🔲 ArtNet Net / Subnet / Universe
- [ ] 🔲 Start DMX channel for R (G = start+1, B = start+2)

### 5.5 Network ✅ / 🔲
- [x] ArtNet mode: **unicast**
- [ ] 🔲 PC1 NIC IP on the lighting network (for bind address)
- [ ] 🔲 GrandMA 3 and Beyond on the same subnet? (affects ArtNet universe routing)

### 5.6 Operations / UX ✅
- [x] GUI: **WPF window** — NDI preview, color status, enable/disable toggle, log panel
- [x] Live enable/disable: **yes** (panic button)
- [x] Show detected color + frame thumbnail: **yes**
- [ ] 🔲 ArtNet keepalive: send continuously @5fps or only on change? *(recommend: continuous for Beyond compatibility — decide before integration test)*

### 5.7 Tech Stack ✅
- [x] **C# / .NET 8 / WPF**

---

## 6. Architecture

### 6.1 Modules

| Module (class/service) | Responsibility |
|---|---|
| `NdiReceiver` | Discover NDI sources on LAN; connect to user-selected Layer/Clip feed; request low-bandwidth stream; expose latest frame via event/buffer. |
| `FrameThrottle` | Gate frames to exactly 5 fps; drop excess frames. |
| `ColorAnalyzer` | Downscale to 256x144 → classify pixels against editable RGB min/max boxes → majority vote → return dominant `PaletteColor`. |
| `StateMachine` | Hysteresis (2/5 frames), idle detection (<30%), "current color" state, raises `ColorChanged` event. |
| `OscSender` | Build and send OSC UDP packet to GrandMA 3 IP:port — format `/gma/cmd "Go+ Cue [name]"` (verify MA3 path). |
| `ArtNetSender` | Build and send ArtNet DMX512 packet (unicast) to Pangolin Beyond — 3 channels starting at configured address (R, G, B). |
| `Mappings` | Per palette color: OSC cue name + RGB byte triple. Loaded from config; editable in GUI. |
| `Config` | Load/save `config.json`; expose typed settings object; validate on load. |
| `MainWindow` (WPF) | NDI frame preview (`WriteableBitmap`); active color indicator (colored rectangle + name); enable/disable toggle; scrolling log; NDI source dropdown; settings panel. |

### 6.2 Tech Stack — Libraries

| Component | Library / Approach |
|---|---|
| NDI receive | NewTek NDI SDK 6 — P/Invoke managed wrapper (`Ndi.Sdk` NuGet or manual DllImport) |
| Image / color | `SixLabors.ImageSharp` for pixel access; editable RGB bounding-box classifier |
| OSC send | `OscCore` (NuGet) or `SharpOSC` — lightweight UDP OSC sender only |
| ArtNet send | Custom UDP (raw `UdpClient`) — ArtNet packet is < 530 bytes, no library needed |
| GUI | WPF / .NET 8 — `WriteableBitmap` for NDI preview, standard MVVM |
| Config | `System.Text.Json` — serialize/deserialize `config.json` |
| Packaging | Inno Setup 6 + Windows Firewall rule scripts |

### 6.3 Config Schema (`config.json`)

```json
{
  "ndi_source_name": "PC1 (Resolume - Layer 1)",
  "analysis_fps": 5,
  "downscale": [256, 144],
  "dominance_method": "rgb_bounding_box_majority",
  "min_dominance_threshold": 0.30,
  "hysteresis_frames": 2,
  "idle_behavior": "hold_last",

  "palette": [
    { "name": "Red",     "hex": "#FF0000", "osc_cue": "Red",     "rgb": [255,   0,   0], "r_min": 160, "r_max": 255, "g_min": 0,   "g_max": 90,  "b_min": 0,   "b_max": 90  },
    { "name": "Green",   "hex": "#00FF00", "osc_cue": "Green",   "rgb": [  0, 255,   0], "r_min": 0,   "r_max": 90,  "g_min": 140, "g_max": 255, "b_min": 0,   "b_max": 110 },
    { "name": "Cyan",    "hex": "#00FFFF", "osc_cue": "Cyan",    "rgb": [  0, 255, 255], "r_min": 0,   "r_max": 120, "g_min": 140, "g_max": 255, "b_min": 140, "b_max": 255 },
    { "name": "Magenta", "hex": "#FF00FF", "osc_cue": "Magenta", "rgb": [255,   0, 255], "r_min": 140, "r_max": 255, "g_min": 0,   "g_max": 110, "b_min": 140, "b_max": 255 },
    { "name": "Amber",   "hex": "#FFBF00", "osc_cue": "Amber",   "rgb": [255, 191,   0], "r_min": 180, "r_max": 255, "g_min": 110, "g_max": 230, "b_min": 0,   "b_max": 90  }
  ],

  "osc": {
    "target_ip":   "192.168.10.20",
    "target_port": 8000,
    "command_template": "/gma/cmd \"Go+ Cue {cue_name}\""
  },

  "artnet": {
    "bind_nic":   "192.168.10.5",
    "target_ip":  "192.168.10.30",
    "net":        0,
    "subnet":     0,
    "universe":   1,
    "start_channel": 1,
    "keepalive":  true
  }
}
```

> **Fields to fill before first run:** `ndi_source_name`, `osc.target_ip`, `osc.target_port`, `osc.command_template` (verify MA3 path), `artnet.bind_nic`, `artnet.target_ip`, `artnet.universe`, `artnet.start_channel`, and `palette[*].osc_cue` (match exact MA3 cue names).

### 6.4 Color Matching — Implementation Note

```
Per frame (at 5 fps):
  1. Receive NDI frame → downscale to 256×144 (= 36,864 pixels)
  2. For each pixel:
       compare R/G/B against each palette entry's min/max filter box
       first matching palette entry increments vote[i]
       no match = ignored pixel
  3. dominant = argmax(vote[])
  4. dominance_ratio = vote[dominant] / 36864
  5. if dominance_ratio < 0.30 → idle (hold last)
  6. pass dominant to StateMachine for hysteresis
```

---

## 7. Performance Notes

- **5 fps is light.** Bottleneck is NDI decode, not color math.
- **Request NDI preview stream** (low-bandwidth mode via `NDI_RECV_BANDWIDTH_LOWEST` flag) — mandatory because app shares CPU with Resolume on PC1.
- 256x144 = 36k pixels x 5 palette entries x simple RGB range checks = effectively free on modern CPU.
- ArtNet packet: ~530 bytes UDP. OSC packet: < 100 bytes. Both are negligible.
- WPF preview: decode NDI frame to `WriteableBitmap` on a background thread; marshal to UI thread via `Dispatcher.InvokeAsync`.

---

## 8. Risks / Gotchas

| Risk | Mitigation |
|---|---|
| NDI source name changes when Resolume project changes | Source is user-selectable dropdown, not hardcoded. Refresh button in GUI. |
| OSC command path differs across MA3 firmware versions | Make `command_template` a config string with `{cue_name}` placeholder. Document MA3 OSC path in README. |
| MA3 OSC must be enabled on the console | App cannot enable this. Document console-side setup steps in README. |
| Beyond ArtNet start channel or universe misconfigured | Editable in config.json + GUI settings panel. ArtNet monitor step in Phase 4. |
| ArtNet flicker without hysteresis | Mandatory 2-frame debounce already in StateMachine. |
| Idle frames causing false triggers | 30% dominance threshold + "hold last" prevents spurious changes. |
| Windows Firewall blocks inbound NDI (mDNS + TCP 5960) or outbound UDP | Installer adds firewall rules via `netsh advfirewall`. |
| CPU contention with Resolume on PC1 | NDI low-bandwidth stream + downscale + 5fps keeps CPU < 2%. |
| Amber or dark/black frames misclassified | Editable RGB bounding boxes keep unmatched pixels idle instead of forcing nearest-color votes. |

---

## 9. Build Phases

| Phase | Goal | Done when… |
|---|---|---|
| **1 — Spike** | NDI receive → display frame in WPF window | Can select Resolume Layer NDI source from dropdown, see live preview |
| **2 — Analysis** | Downscale + RGB bounding-box classify + majority vote | UI/log shows detected color at 5 fps |
| **3 — State** | Hysteresis + idle handling + `ColorChanged` event | No flicker on busy VJ frames; hold-last on black frames |
| **4 — Output** | OscSender + ArtNetSender | Verify OSC with Protokol/TouchOSC; verify ArtNet RGB with DMX Workshop — before touching consoles |
| **5 — Integration** | Test against real GrandMA 3 + Pangolin Beyond on show network | Both respond correctly to all 5 colors |
| **6 — GUI** | Full WPF UI: preview, color indicator, enable/disable, palette editor, logs | Operator can use without config file |
| **7 — Packaging** | Inno Setup installer, firewall rules, autostart option | Single `.exe` installer runs on a clean Windows machine |

---

## 9.1 Current Phase Audit - 2026-05-31

| Phase | Status | Evidence |
|---|---|---|
| 1 - Spike | Complete | NDI receiver, source dropdown, and WPF preview pipeline implemented. Startup survives missing NDI DLL and logs the issue. |
| 2 - Analysis | Complete | `ColorAnalyzer` uses 256x144 RGB bounding-box vote analysis at throttled frame rate. |
| 3 - State | Complete | `StateMachine` handles hysteresis and idle/hold-last behavior. |
| 4 - Output | Complete in code | `OscSender` and `ArtNetSender` send live packets; external hardware/tool verification still depends on show network. |
| 5 - Integration | Pending external test | Requires real GrandMA 3, Pangolin Beyond, and final network details. |
| 6 - GUI | Complete | WPF UI includes preview, color indicator, output toggle, logs, palette editor, MA3 cue editor, OSC settings, ArtNet settings, analysis settings, save button, and selected-color test output. |
| 7 - Packaging | In progress | Self-contained publish script, Inno Setup script, firewall rules, and autostart option added. Final installer compile requires Inno Setup 6 (`ISCC.exe`). |

## 10. Immediate Next Steps - Current

1. Install **Inno Setup 6** so `ISCC.exe` is available.
2. Run `.\installer\build-installer.ps1` from the repo root to build `artifacts\installer\NdiColorTriggerSetup.exe`.
3. Copy/install NDI runtime or `Processing.NDI.Lib.x64.dll` on the target PC, then test installer on a clean Windows machine.
4. Perform external Phase 5 verification with the real GrandMA 3 and Pangolin Beyond network.

---

## Appendix A — GrandMA 3 OSC Setup (console side — not handled by app)

> Fill in exact steps once MA3 OSC path is confirmed.

1. On MA3: Menu → Setup → Network → OSC → Enable OSC input on port `8000`.
2. Create one Cue per color named exactly as in `config.json` `osc_cue` fields.
3. Map OSC command to trigger those cues (via MA3 OSC remote plugin or command input).
4. Verify with a generic OSC sender tool before connecting the app.

---

## Appendix B — Pangolin Beyond ArtNet Setup (Beyond side — not handled by app)

> Fill in exact steps once Beyond universe/channel is confirmed.

1. In Beyond: Edit → Preferences → ArtNet → Enable ArtNet input.
2. Assign DMX channels at configured Universe / start channel:
   - ch+0 = Red intensity
   - ch+1 = Green intensity
   - ch+2 = Blue intensity
3. Map the RGB input to the color look / zone as needed.
4. Verify with DMX Workshop sending test values before connecting the app.
