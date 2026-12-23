OPERATION WOLF SINDEN SETUP 1.2.2
Aim plugin 1.1.0 + optional button plugin 1.0.0

QUICK START
1. Run OperationWolf-Sinden-Setup-1.2.2.exe.
2. Check the game folder. Setup normally detects the Steam installation.
   Otherwise, use Browse... to select OperationWolf.exe.
3. Leave the optional button checkbox OFF to install only the aim fix.
   To include buttons, check it and select your Sinden Lightgun.exe.
4. Close Operation Wolf. Also close Sinden if you selected button mapping.
5. Click Install. Wait for the completion message.
6. Start Sinden, enable its white border, and launch the non-VR game in Steam.

The standalone EXE contains everything it needs to install offline.
No DemulShooter, downloads or separate mod launcher are required.
Sinden must already be installed and calibrated for your own display.

BUTTON MAPPING IS OPTIONAL
The checkbox is unchecked by default. Aim only keeps your current bindings.
The option installs the supplied layout in Sinden Player A and a separate
game plugin. That plugin applies the bindings whenever game controls load.
While installed, it can replace edits to those actions in the game's menus.
For the full layout and manual setup, see BUTTON-GUIDE.txt.

Setup edits Lightgun.exe.Config directly, after making a backup. It does not
use computer control or navigate the Sinden interface. Restart Sinden after
installation so it reads the updated file. Only Player A's 20 button entries
and 20 modifiers are changed. Camera, calibration, recoil, white border and
Player B settings are preserved. The new Player A bindings also affect other
games that use that same Sinden configuration.

The game plugin works on copies of the command lists. The installer does not
read or write game saves, progress or Steam Cloud.

RESTORE / UNINSTALL
Close the game, and Sinden if its buttons need restoring. Run the same EXE,
select the same game folder and click Restore / uninstall.
Keep the journal and backup directory until you restore:
  <game folder>\.operationwolf-sinden-setup
It is tied to that installation path. Do not move it to another game folder.

New files are removed and replaced files are restored. Compatible identical
mod/loader files that already existed are reused and remain after restore.
Shared loaders needed by other mods are retained. Configuration files edited
later may be kept; the log explains this. Changed program files or Sinden
bindings are not silently overwritten: the backup and journal are retained
so you can resolve the conflict and retry. Later Sinden calibration changes
are preserved when restoring previous buttons.

After a successful restore, backups remain in a dated folder in the game
directory. Install again to change between aim only and optional buttons.
Use Restore / uninstall to recover an interrupted installation. Restore an
existing journal-managed installation before installing this release.

SUPPORTED CONFIGURATION
- Windows 10/11, 64-bit Operation Wolf Returns: First Mission on Steam,
  build 12197373, non-VR (OperationWolf.exe).
- The affected game assembly is checked by SHA-256. Unknown builds are
  rejected before any installation changes.
- Automatic Sinden mapping requires a verified Windows 2.08 or 2.08b executable,
  file version 2.8.0.2, checked by SHA-256. For other versions, use aim only
  and map controls manually using BUTTON-GUIDE.txt.
- One lightgun / Player 1. Independent two-gun input is not supported.
- .NET Framework 4.5 or later is required for the installer.
- Setup does not request administrator privileges. You need write access to
  the game folder and, for optional buttons, the Sinden folder.
- The installer is not digitally signed.

AIM AND DIAGNOSTICS
The aim DLL 1.1.0 is unchanged from the physically tested version. It reads
absolute WM_INPUT coordinates matching VID_16C0&PID_0F38. The Windows pointer
is a fallback until raw data arrives. Menus use normal mouse input. The last
position is held while waiting for new reports. F8 toggles the aim mod.

Enable Sinden's white border using your configured shortcut. Alt+B was used
with the tested setup; setup does not change the border shortcut.

Check BepInEx\LogOutput.log for READY (aim), RAW ACTIVE (received Sinden
coordinates), and BUTTONS READY (if the optional profile was installed).
Aim settings: BepInEx\config\local.operationwolf.absoluteaim.cfg.
Setup enables Enabled and RawInput and disables extra Diagnostics. Existing
DeviceFilter values are preserved; new installs use VID_16C0&PID_0F38.

If another loader/version uses the same files, installation stops before
changes. Restore the earlier installation or merge it manually.

SHARING AND SOURCE
The named release ZIP includes the EXE, guides, source and license notices.
It contains no game assemblies, Sinden application files, personal saves,
personal configurations, device serial numbers or local backups.
Recipients need their own game and Sinden installations.

See README.md for features, installation and troubleshooting, VERIFICATION.txt
for test coverage, and source/BUILDING.txt to rebuild and run tests.
Original code is MIT licensed; dependency licenses are in licenses/.
BepInEx 5.4.23.6 x64 and its Harmony/MonoMod dependencies are included.
This unofficial mod is independent of the game's publisher and Sinden.

Project and downloads:
https://github.com/davidptrssvea/Sinden-and-button-mod-for-Operation-Wolf-Returns-First-Mission
