# Downloads / Installers (third-party)

This folder contains the **third-party installer files** you need on your PC to use this mod (so you don't have to hunt for them).

> These files are **not made by this project**. They belong to their respective authors and are redistributed here for convenience only.

## Files

### 1) `MelonLoader.Installer.v0.7.5.exe`
- **What it is:** MelonLoader installer (v0.7.5) for Windows.
- **Used for:** Installing MelonLoader into *The Long Drive* so the mod can load.
- **Official project:** https://github.com/LavaGang/MelonLoader
- **Official release (source of this file):** https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5

**How to use (Windows):**
1. Run `MelonLoader.Installer.v0.7.5.exe`.
2. Select your *The Long Drive* game executable/folder.
3. Install MelonLoader v0.7.5 (Automated is fine).
4. Launch the game once so MelonLoader creates the `Mods/` folder.

### 2) `VBCABLE_Driver_Pack45.zip`
- **What it is:** VB-Audio Virtual Cable driver package (VB-CABLE).
- **Used for:** Routing desktop audio (e.g., Spotify) into a virtual microphone device (`CABLE Output`) that the mod reads.
- **Official website:** https://vb-audio.com/Cable/
- **Official download:** https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack45.zip

**How to use (Windows):**
1. Extract `VBCABLE_Driver_Pack45.zip`.
2. Right-click `VBCABLE_Setup_x64.exe` (or `VBCABLE_Setup.exe` on 32-bit) → **Run as administrator**.
3. Click **Install Driver** and approve any Windows driver prompts.
4. Reboot if prompted.
5. Confirm in Windows Sound settings:
   - **Playback:** `CABLE Input (VB-Audio Virtual Cable)`
   - **Recording:** `CABLE Output (VB-Audio Virtual Cable)` (this is the device the mod listens to)

## After installing these
1. Copy `SpotifyRadioMod.dll` to `<The Long Drive>\Mods\`.
2. Route Spotify (or any app) output to `CABLE Input`.
3. In-game, turn the radio on, switch to **FM**, and tune to **100.0 FM**.

See the main project `README.md` for full setup and troubleshooting.
