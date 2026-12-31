<p align="center"><img src="docs/icon.svg" width="140" alt="Smiling Neo X icon"> <img src="docs/icon-gtneo.svg" width="140" alt="Smiling GT Neo icon"></p>

# Neo SimHub Bridge

SimHub plugin that drives the LEDs of the **Simagic Neo X** and **GT Neo** through the **Alpha EVO wheelbase**, so the wheel needs no USB cable.

Out of the box, SimHub 9.13.8 controls the Neo X over USB only. It uses the route through the base for the Zeus and a few other wheels. The Neo X understands the same commands, so this plugin registers it as a separate device and uses the base driver that already ships with SimHub.

## Installation

**Easy way:** close SimHub, download and extract the ZIP (step 1 below), then double-click `install.cmd` and confirm the administrator prompt. It finds your SimHub folder (or asks for it), tells you if SimHub is still running, then builds and installs the plugin. If Windows shows "Windows protected your PC", click **More info** > **Run anyway**. Then continue with step 7.

### What `install.cmd` does

It shows this list first and waits for a key press, so you can still cancel.

1. Asks for administrator rights (needed to write into Program Files).
2. Finds your SimHub folder: running SimHub, the Windows list of installed programs, the default folders. Otherwise it asks you.
3. Waits until SimHub is closed. It is only forced to close if you type `F`.
4. Builds `bin\NeoXOverBase.dll` from the source code in `src`, using the compiler that comes with Windows.
5. Copies into the SimHub folder:
   - `NeoXOverBase.dll`
   - the LED profiles to `DevicesBuiltInProfiles` (existing files with the same name are replaced)
   - the device pictures to `DevicesLogos`, only if there is none yet
6. Asks whether to start SimHub.

It downloads nothing and changes no Windows settings. `ExecutionPolicy Bypass` applies only to the script run it starts. The files involved are `install.cmd`, `setup.ps1`, `build.ps1` and `install.ps1`, all readable in any text editor.

**Manual way:** you don't need to know PowerShell. Copy the commands one line at a time, paste them with a right-click and press Enter.

**1. Download and unzip**

On the GitHub page click **Code** > **Download ZIP**. Then right-click the ZIP file and choose **Extract All**.

**2. Copy the folder path**

Open the extracted folder until you see `install.ps1` and `build.ps1` (there may be a second `neo-simhub-bridge-main` folder inside the first one). Click the address bar at the top of the Explorer window and copy the path.

**3. Close SimHub, then open PowerShell as administrator**

Press the Windows key, type `powershell`, right-click **Windows PowerShell** and choose **Run as administrator**.

**4. Go to the folder**

Type `cd`, a space and a quotation mark, paste your path and add a closing quotation mark. Example (yours will be different):

```powershell
cd "C:\Users\YourName\Downloads\neo-simhub-bridge-main"
```

Check that you are in the right place. This must print `True`:

```powershell
Test-Path .\install.ps1
```

**5. Allow the scripts for this window**

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

If it asks for confirmation, type `Y` (German Windows: `J`). This only lasts until you close the window.

**6. Build and install**

You need both commands, `build.ps1` first:

```powershell
.\build.ps1
.\install.ps1
```

The first one ends with `OK: ...`, the second one with `Installed.`

**7. Set up SimHub**

Start SimHub and add the device **Simagic Neo X (via base)** or **Simagic GT Neo (via base)** under *Devices*. Disable the regular USB device of your wheel.

### SimHub installed somewhere else?

You only need this if SimHub is **not** in `C:\Program Files (x86)\SimHub`. To find it, right-click your SimHub shortcut and choose **Open file location**, then copy the path from the address bar. Use it in place of the commands in step 6:

```powershell
.\build.ps1 -SimHub "D:\SimHub"
.\install.ps1 -SimHub "D:\SimHub"
```

### Troubleshooting

| Message | Fix |
|---|---|
| `... is not recognized` / `does not exist` | You are in the wrong folder. Repeat step 4. |
| `running scripts is disabled on this system` | Run the command from step 5. |
| `SimHub not found in ...` | Add your SimHub path, see above. |
| `Please close SimHub first.` | Exit SimHub completely, also from the tray next to the clock. |
| `Access to the path ... is denied` | Open PowerShell as administrator (step 3). |
| `Cannot find path ... NeoXOverBase.dll` | Run `.\build.ps1` first and check that it ends with `OK`. |

### Uninstall

Close SimHub and delete `NeoXOverBase.dll` as well as the folders `6F0E2B1C-…`, `B3D94A77-…` and `D0AE0CD0-…` in `DevicesBuiltInProfiles`. The device pictures are `6F0E2B1C-….png` and `B3D94A77-….png` in `DevicesLogos`; keep `D0AE0CD0-….png`, it belongs to SimHub.

A SimPro wheel profile without effects is recommended.

## LED profiles

Ten themes, each with a button profile and a matching strip profile. The names are marked `[static]` (fixed button colours) or `[dynamic]` (animated). In the device's effects section choose *Built in profiles* and pick the same number twice. The files can also be imported by hand from `profiles/neo-x` and `profiles/gt-neo` (`S1` = buttons, `S2` = strip).

| Theme | Look |
|---|---|
| 01 Orange & Purple, 02 Ice, 03 Racing Red, 04 Mint | static colours |
| 05 Vice Sunset | moving Miami sunset inspired by GTA VI: orange, pink and magenta with teal accents |
| 06 Synthwave | breathing neon, scanner on the strip |
| 07 Lava | flickering embers |
| 08 Aurora | slow northern lights |
| 09 Rainbow | mirrored colour flow |
| 10 Heat | buttons change colour with the engine speed |

**Neo X**

![Preview of all themes on the Neo X](docs/themes.png)

**GT Neo**

![Preview of all themes on the GT Neo](docs/themes-gtneo.png)

All themes share the same signals:

| Event | Top strip | Buttons |
|---|---|---|
| RPM | fills from both ends to the centre from 75% of the shift RPM, then flashes | – |
| Flags | the outer LEDs (2 per side, GT Neo 3) blink in the flag colour (black flag = pink) | Neo X: top inner pair, GT Neo: third pair from the top blinks |
| Pit limiter | two theme colours alternating | top outer pair blinks |

### Alpha EVO base ring

The same ten themes exist for the 50-LED ring of the base (`profiles/evo-base`). SimHub supports the ring by itself, so only the profiles are needed: device *Simagic Alpha EVO Base*, *Built in profiles*.

| Event | Ring |
|---|---|
| RPM | rises on both sides from the bottom to the top, then flashes |
| Flags | the whole ring blinks in the flag colour |
| Pit limiter | two theme colours rotating |
| Car alongside | that side blinks red |

To check the alignment, select `00 Orientation test`: the orange LED must be exactly at 12 o'clock. If not, change `top` in `profiles/make.py`.

![Preview of all themes on the base](docs/themes-base.png)

### Adding a theme

Copy a file in `profiles/themes`, edit it and run `python profiles/make.py` (Python 3.9 or newer). The `.ledsprofile` files are generated, so never edit them by hand. The first line of a theme is its name. `theme(f)` returns these values, all colours as `[r, g, b]`:

| Key | Meaning |
|---|---|
| `color(x, y, ring)` | button, encoder ring or base ring colour. `x`: 0 = centre line, 1 = outside. `y`: 0 = top, 1 = bottom. `ring`: true for encoder rings |
| `dot` | selected encoder position |
| `limiter` | two pit limiter colours |
| `rev` | five rev light colours, first to last |
| `shift` | flash colour at the shift RPM |
| `idle(i, x)` | optional, strip and base ring colour while no game runs. `i`: LED index. `x`: strip 0 = centre, 1 = ends; base ring 0 = bottom, 1 = top |

`f` contains the time `f.t` in seconds, `f.ratio` (RPM / shift RPM) and the helpers `mix`, `pal`, `wave` and `dim` from `profiles/effect.js`.

`node --test profiles/profiles.test.mjs` (Node 20 or newer) runs every generated profile without SimHub and checks the signals described above.

## Neo X LEDs

| Index | LEDs |
|---|---|
| 0–7 | buttons |
| 8–16 | top strip (9 LEDs) |
| 17–28 | encoder ring, SimHub button 10 |
| 29–40 | encoder ring, SimHub button 9 |

SimHub buttons 11 and 12 set the colour of the selected encoder position.

## GT Neo

The plugin also registers **Simagic GT Neo (via base)**: 73 LEDs (10 buttons, 4 encoder rings, 15-LED strip), mapping taken from SimHub.

| Index | LEDs |
|---|---|
| 0–4 | left buttons, top to bottom |
| 5–9 | right buttons, bottom to top |
| 10–21, 22–33 | upper left and upper right encoder ring (SimHub buttons 11, 12) |
| 34–45, 46–57 | lower left and lower right encoder ring (SimHub buttons 13, 14) |
| 58–72 | top strip (15 LEDs) |

SimHub buttons 15 to 18 set the colour of the selected encoder position.

## P700 pedal haptics (experimental)

The plugin also registers **Simagic P700 haptics (via base)** for P700 pedals with haptic reactors that are connected to the base instead of USB. It works like SimHub's own haptic pedals device: add it under *Devices*, then set up the effects per pedal. Use SimHub's regular device if the pedals are connected by USB.

- Tested with a P700 behind an Alpha EVO: SimHub's test button on all pedals, and effects during a 14 minute session in F1 25, without SimPro running.
- SimPro does not have to run. After the base is switched on, the pedals only vibrate once a program has given them a session. The plugin does that itself after about 3 seconds, unless SimPro was faster.
- SimPro can run at the same time (tested with the test button). The pedals pause for about 2 seconds when SimPro starts. Turn off its pedal vibration effects, otherwise both programs control the reactors.
- A vibration ends by itself after one second if SimHub stops responding.

`.\test.ps1` checks the messages without SimHub or pedals.

The protocol is described in [docs/PROTOCOL.md](docs/PROTOCOL.md).

## Notes

- Tested with an Alpha EVO (PID 0x0500), SimHub 9.13.8 and SimPro 3.2.5.
- Unofficial project, not affiliated with Simagic or SimHub. Use at your own risk.
- A SimHub update can break the plugin, because it relies on SimHub's internal classes.

## License

Copyright (c) 2026 proelio57. Licensed under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/), full text in [LICENSE](LICENSE).

- **Attribution:** name proelio57, link to this repository and mark your changes.
- **NonCommercial:** no selling and no other commercial use.
- **ShareAlike:** if you share a modified version, it must use the same license.

The license covers only the files in this repository, not SimHub or any Simagic product.
