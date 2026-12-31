# Downloads / Installers (third-party)

Spotify Radio Mod - made by fard4dilek.

This folder contains the **third-party installer files** you need on your PC to use this mod (so you don't have to hunt for them).

> These files are **not made by this project**. They belong to their respective authors and are redistributed here for convenience only.

## Files

### 1) `MelonLoader.Installer.v0.7.5.exe` - required
- **What it is:** MelonLoader installer (v0.7.5) for Windows.
- **Used for:** Installing MelonLoader into *The Long Drive* so the mod can load.
- **Official project:** https://github.com/LavaGang/MelonLoader
- **Official release (source of this file):** https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5

**How to use (Windows):**
1. Run `MelonLoader.Installer.v0.7.5.exe`.
2. Select your *The Long Drive* game executable/folder.
3. Install MelonLoader v0.7.5 (Automated is fine).
4. Launch the game once so MelonLoader creates the `Mods/` folder.

### 2) `VBCABLE_Driver_Pack45.zip` - NOT needed for v2
- **What it is:** VB-Audio Virtual Cable driver package (VB-CABLE).
- **Official website:** https://vb-audio.com/Cable/
- **Status:** Kept only for the older v1 release. **v2 captures `Spotify.exe` directly via WASAPI process loopback**, so you do **not** need to install VB-CABLE or change your Windows output device.

## After installing MelonLoader (v2)
1. Copy `SpotifyRadioMod.dll` to `<The Long Drive>\Mods\`.
2. Start Spotify normally and play your playlist (no audio routing or output switching).
3. In-game, turn the radio on, switch to **FM**, and tune to **100.0 FM**.

See the main project `README.md` for full setup and troubleshooting.
