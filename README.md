# Sinden Aim & Optional Buttons for Operation Wolf Returns: First Mission

Direct absolute mouse aiming for a Sinden Lightgun in the **Windows Steam, non-VR** version of *Operation Wolf Returns: First Mission*. No DemulShooter is required.

**[Download the installer](https://github.com/davidptrssvea/Sinden-and-button-mod-for-Operation-Wolf-Returns-First-Mission/releases/latest)** · [Button guide](BUTTON-GUIDE.txt) · [Build instructions](source/BUILDING.txt) · [Verification](VERIFICATION.txt)

**Button mapping is optional and unchecked by default.** Install just the aim fix to keep your existing controls, or opt in to configure both Sinden Player A and the game's keyboard/mouse actions.

## Features

- **Direct Sinden raw input:** reads absolute `WM_INPUT` coordinates from the matching lightgun instead of relying on relative mouse movement during gameplay.
- **Stable screen aiming:** uses the last received position while waiting for new reports. Normal mouse input remains available in menus; the Windows pointer is a fallback until raw coordinates arrive.
- **One installer, offline:** the EXE includes the mod and its BepInEx dependencies. Start the game normally through Steam after installation.
- **Optional button profile:** pump/offscreen reload, grenade, medkit, cover, pause and direct weapon selection, applied in both Sinden and the game.
- **Automatic Steam folder detection**, with a manual Browse option.
- **Backup and restore:** keeps an installation journal, backs up replaced files and Sinden settings, and provides a Restore / uninstall button.
- **Preserves unrelated Sinden settings:** calibration, camera, recoil, white-border settings and Player B are left in place.
- **Compatibility checks:** checks the supported game assembly and, when mapping buttons, the exact supported Sinden executable before modifying files.
- **English interface and documentation**, with full source and third-party license notices included.

## Requirements and supported versions

| Component | Support |
| --- | --- |
| Game | Operation Wolf Returns: First Mission, Windows Steam build **12197373**, 64-bit, **non-VR** (`OperationWolf.exe`) |
| Players | **One lightgun / Player 1**; independent two-gun input is not supported |
| Windows | Windows 10/11 with .NET Framework 4.5 or later |
| Sinden | Installed separately and calibrated for your own display, with its white border enabled |
| Automatic Sinden button mapping | Either verified **Windows 2.08 or 2.08b** executable, file version **2.8.0.2**, checked by SHA-256 |
| Folder access | Your account needs write access to the game folder and, for button mapping, the Sinden folder |

The installer rejects an unknown game build. Other Sinden software versions can use the aim-only installation and the [manual button guide](BUTTON-GUIDE.txt); automatic mapping is restricted to the verified executable. A version label alone does not bypass the checksum check.

The installer does not include the game or the Sinden application. It does not request administrator privileges and is not digitally signed.

## Installation

1. Open [Releases](https://github.com/davidptrssvea/Sinden-and-button-mod-for-Operation-Wolf-Returns-First-Mission/releases/latest). Download **`OperationWolf-Sinden-Setup-1.2.2.exe`** for the standalone installer, or the named **`OperationWolf-Sinden-Setup-1.2.2.zip`** for the installer, guides, payload and source together. GitHub's automatic **Source code** archives do not include the compiled installer.
2. If you downloaded the ZIP, extract it. Close Operation Wolf.
3. Run **`OperationWolf-Sinden-Setup-1.2.2.exe`**. Check the detected game folder, or click **Browse...** and select `OperationWolf.exe`.
4. Choose your controls:
   - **Aim only:** leave **Also install button mapping in Sinden and the game (optional)** unchecked. Your current bindings are kept.
   - **Aim + buttons:** check that option, select your Sinden `Lightgun.exe`, and close Sinden before clicking Install.
5. Click **Install** and wait for the completion message.
6. Start Sinden again if you closed it. Enable its white border and make sure tracking works on your display.
7. Launch the **non-VR game through Steam**. No separate mod launcher is needed.

**F8** toggles the aim mod during play. Use your configured Sinden border shortcut to enable the white border; `Alt+B` was used with the tested setup, but this installer does not change that shortcut.

## Optional button layout

The supplied layout assumes Player A / Player 1, with your right hand on the trigger.

| Lightgun input | Sends | Game action |
| --- | --- | --- |
| Trigger aimed at the screen | Left mouse button | Fire / select in menus |
| Trigger aimed offscreen | Right mouse button | Reload |
| Pump | Right mouse button | Reload |
| Front left button | G | Grenade |
| Rear left button | Space | Cover / get up / skip cinematic |
| Front right button | H | Medkit |
| Rear right button | Escape | Pause |
| D-pad up | 1 | Uzi |
| D-pad right | 2 | M16 |
| D-pad down | 3 | Beretta |
| D-pad left | 4 | Shotgun |

All modifiers are **None**. Normal and offscreen bindings are identical except for the trigger. The [button guide](BUTTON-GUIDE.txt) includes the complete in-game mapping, including clearing the primary grenade binding to avoid a reload conflict.

### How automatic mapping works

The installer edits **40 Player A entries** in the `Lightgun.exe.Config` next to the executable you select: 20 button assignments and 20 modifiers. It makes a backup first and preserves other settings. Sinden reads the new bindings when restarted. **No computer-control software, menu automation or remote access is needed.**

A separate optional plugin, `OperationWolf.SindenButtons.dll`, applies matching keyboard/mouse bindings when the game loads its controls. It works on copies of the command lists and preserves gamepad assignments and menu commands. While installed, this profile can replace changes to those gameplay bindings made in the game's settings menu.

The Sinden Player A mapping also affects other games that use that same Sinden configuration. Calibration remains specific to each person's display; no personal calibration is shipped in this project. For a custom layout, install aim only and configure Sinden and the game's **Settings > Input** yourself.

## Restore, uninstall or change options

1. Close the game. Also close Sinden if its buttons were configured by this installer.
2. Run the installer and select the **same game folder**.
3. Click **Restore / uninstall**. Restart Sinden if its bindings were restored.
4. To change between aim-only and aim + buttons, install again with your preferred option after the restore finishes.

Keep `<game folder>\.operationwolf-sinden-setup` until you restore. It contains the journal and backups, and is tied to that installation path. Do not copy it to another computer as part of the mod.

Restore removes files added by the installer and restores files it replaced. Identical compatible mod/loader files that were already present are reused and remain after restore. A shared loader needed by other mods is retained. Configuration files changed later may be kept, with a message in the log. Later Sinden calibration changes are preserved when restoring the previous buttons.

If a program file or mapped Sinden button was changed after installation, restore reports the conflict and keeps the backup instead of silently overwriting the change. Resolve the reported conflict and run Restore again. Completed backups remain in a dated folder in the game directory.

If an installation is interrupted, use **Restore / uninstall** to finish recovery. Restore an existing journal-managed installation before installing this release. The installer does not read or write game saves, progress or Steam Cloud.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Unsupported game version | The package supports build 12197373. Do not bypass the check; a different build needs separate verification. |
| Unsupported Sinden version | Use aim only and map the buttons manually, or use a verified Windows 2.08 or 2.08b executable. |
| Sinden configuration is missing | Start Sinden normally to create/save its settings, close it, then select that installation's `Lightgun.exe`. |
| The installer asks you to close a program | Exit the game and, if buttons are selected, Sinden. The installer does not terminate either program for you. |
| A loader or mod file already differs | Restore the previous installation or merge it manually. The installer will not overwrite a different loader silently. |
| Aim is not active | Check `<game folder>\BepInEx\LogOutput.log` for `READY`. `RAW ACTIVE` confirms that absolute Sinden reports have arrived. Ensure the white border is enabled. |
| Buttons do not match | Restart Sinden and check for `BUTTONS READY` in the same log. Confirm that you installed the optional profile. |
| Aim stops when tracking is lost | The last position is held until new reports arrive. Check Sinden's own camera tracking, calibration and white border. |

Aim configuration: `BepInEx\config\local.operationwolf.absoluteaim.cfg`. Setup enables `Enabled` and `RawInput`, disables extra `Diagnostics`, and preserves an existing `DeviceFilter`. A new installation uses `VID_16C0&PID_0F38`.

## Source, verification and package contents

Installer **1.2.2** contains aim plugin **1.1.0**, optional button plugin **1.0.0**, and **BepInEx 5.4.23.6 x64** with its dependencies. The aim DLL is unchanged from the physically tested version.

- [`source/`](source/) — aim, raw-input reader, button plugin, installer and tests.
- [`payload/`](payload/) — aim plugin, minimal defaults and redistributable loader dependencies.
- [`optional/`](optional/) — button plugin, installed only when selected.
- [`licenses/`](licenses/) — third-party license notices.
- [`VERIFICATION.txt`](VERIFICATION.txt) — test coverage and remaining limits.
- [`CHANGELOG.md`](CHANGELOG.md) — release changes.

See [BUILDING.txt](source/BUILDING.txt) to build locally using your own compatible game installation. Tests use disposable directories; game assemblies are not distributed. No personal saves, Sinden application files, personal configurations, device serial numbers or local backups are included. The installer has no telemetry, downloads, scheduled tasks or startup entries.

## License and credits

Original mod and installer code are under the [MIT license](LICENSE.txt). Bundled dependencies retain their respective licenses in [`licenses/`](licenses/).

- [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)
- [BepInEx source at v5.4.23.6](https://github.com/BepInEx/BepInEx/tree/v5.4.23.6)
- [Unity Doorstop source at v4.6.0](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0)

This is an unofficial community mod, independent of the game's publisher and Sinden. Product names identify compatibility and do not imply endorsement.
