# Spotify Radio Mod for The Long Drive

A MelonLoader (v0.7.5) mod for **The Long Drive** that turns your in-game car radio into a live Spotify (or any desktop audio) player. It captures system audio routed through VB-Cable and injects it into the in-game radio when you tune to **100.0 FM**.

## How it works
- On initialization, the mod scans `Microphone.devices` for a device containing `CABLE Output` (VB-Audio Virtual Cable) and starts a looping capture with `Microphone.Start(device, true, 1, 44100)`.
- Every 0.5 seconds it scans the scene for `radioscript` radio instances (throttled for performance).
- When a radio is powered on, set to **FM**, and tuned to **100.0 FM** (99.8–100.2), the mod:
  - mutes the game's original radio audio sources (`SS`, `SC2`),
  - assigns the live VB-Cable `AudioClip` to the radio's main `AudioSource` (`SC`),
  - sets `loop = true` and plays it,
  - keeps the radio's own volume knob (`v`) and electrical power (`electronics.output`) behavior.
- When you tune away from 100.0 FM or turn the radio off/power it down, the override is removed and the vanilla in-game radio logic resumes normally.
- A Harmony prefix patch on `radioscript.SetRadio()` skips the game's original station-update logic only while the custom Spotify frequency is active, preventing the game from overwriting the injected stream.

## Requirements
- **The Long Drive** (Windows)
- **MelonLoader v0.7.5** installed in the game
- **VB-CABLE Virtual Audio Device**: https://vb-audio.com/Cable/
- .NET Framework 4.7.2 runtime (targeted by the mod)

## Required downloads (included in this repo)
The third-party installers you need are bundled in the [`installer/`](./installer/) folder so you don't have to find them yourself:

- [`installer/MelonLoader.Installer.v0.7.5.exe`](./installer/MelonLoader.Installer.v0.7.5.exe) — MelonLoader v0.7.5 installer (official: [LavaGang/MelonLoader v0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5))
- [`installer/VBCABLE_Driver_Pack45.zip`](./installer/VBCABLE_Driver_Pack45.zip) — VB-CABLE driver pack (official: [vb-audio.com/Cable](https://vb-audio.com/Cable/))

> These are third-party tools, not created by this project. See [`installer/README.md`](./installer/README.md) for details and official links.

## Installation
1. **Install MelonLoader v0.7.5** into your The Long Drive folder.
   - Run `installer/MelonLoader.Installer.v0.7.5.exe` (or download from the official release linked above).
   - Point it at your The Long Drive game executable/folder and install.
   - After installation, your game folder should contain `MelonLoader/` and `Mods/`.
2. **Install VB-CABLE** (reboot if requested).
   - Extract `installer/VBCABLE_Driver_Pack45.zip`.
   - Right-click `VBCABLE_Setup_x64.exe` → **Run as administrator** → **Install Driver**.
   - Confirm in Windows Sound settings:
     - **Playback:** `CABLE Input (VB-Audio Virtual Cable)` is present
     - **Recording:** `CABLE Output (VB-Audio Virtual Cable)` is present (this is the device the mod captures)
   - If `CABLE Output` is hidden: Recording tab → right-click → enable “Show Disabled Devices”.
3. **Route audio to VB-Cable** (choose one):
   - **Option A (simple):** Set Windows default output device to `CABLE Input (VB-Audio Virtual Cable)`. All system audio (including Spotify) will go to the cable. *Note: you will not hear audio from your speakers unless you also monitor the cable (see Option B).*
   - **Option B (recommended, play your own Spotify playlist):** Keep your normal speakers/headphones as the default output, then route only Spotify to `CABLE Input` using Windows **Settings > System > Sound > Volume mixer / App volume and device preferences** (or EarTrumpet). Play your playlist in Spotify as normal. To hear the music yourself too, enable monitoring: Control Panel → Sound → Recording → `CABLE Output` → Properties → Listen → check **"Listen to this device"** and select your headphones/speakers.
4. **Install the mod DLL:**
   - Download `SpotifyRadioMod.dll` from Releases (or build from source).
   - Copy it to: `<The Long Drive install folder>\Mods\SpotifyRadioMod.dll`
5. **Launch the game** with MelonLoader.
   - Check `MelonLoader/Latest.log` to confirm the mod loaded and detected the `CABLE Output` device.

## Usage
1. Start Spotify (or any desktop audio source) and make sure its output goes to **CABLE Input**.
2. In-game, turn a car radio on and switch it to **FM**.
3. Tune to **100.0 FM**.
4. The radio will play the live audio coming through VB-Cable. Use the radio's volume knob to control volume.
5. Tune away from 100.0 FM to return to normal in-game stations.

## How to play your own Spotify playlist
The mod does **not** control Spotify directly — it simply plays whatever audio is routed through VB-CABLE. To hear your own playlist:
1. Open Spotify and play your playlist.
2. Route Spotify's output to `CABLE Input (VB-Audio Virtual Cable)` (Windows Volume mixer / App volume and device preferences).
3. Tune the in-game radio to **FM 100.0**. Whatever Spotify is playing (your playlist, shuffle, repeat, etc.) will come through the radio.

## Build from source
**Prerequisites:** .NET SDK, .NET Framework 4.7.2 targeting pack, and a local The Long Drive install (for reference DLLs).

1. Clone the repo.
2. Verify the `<HintPath>` entries in `SpotifyRadioMod.csproj` match your game install:
   - `MelonLoader/net35/MelonLoader.dll`
   - `MelonLoader/net35/0Harmony.dll`
   - `TheLongDrive_Data/Managed/Assembly-CSharp.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.CoreModule.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.AudioModule.dll`
3. Build:
   ```bash
   dotnet build -c Release
   ```
4. Copy `bin/Release/SpotifyRadioMod.dll` to `<The Long Drive>/Mods/`.

## Troubleshooting
- **"Could not find a microphone device containing 'CABLE Output'"**: VB-CABLE is not installed/enabled. Install it from `installer/VBCABLE_Driver_Pack45.zip`, reboot if needed, then confirm `CABLE Output` appears under Windows Recording devices. The mod logs detected microphone devices at startup in `MelonLoader/Latest.log`.
- **No sound on 100.0 FM**: Make sure the radio is on **FM** (not AM), powered on, tuned to 100.0, and that audio is actually playing to `CABLE Input`.
- **Can't hear Spotify outside the game**: Enable "Listen to this device" on `CABLE Output` (Installation Option B).
- **Microphone permission issues**: Allow desktop apps to access the microphone in Windows privacy settings.

## Technical details (verified for this game build)
Verified against the game's `Assembly-CSharp.dll`:
- Radio controller: `radioscript`
  - Fields: `FR` (frequency), `ON`, `amfm` (true = AM, false = FM), `v` (volume), `SS/SC/SC2` (`AudioSource`), `electronics` (`electronicsscript.output`), `Cturned`
  - Methods: `Start()`, `Update()`, `SetRadio()`, `TurnRadio(bool)`, `UpdValues(bool)`
- Globals: `mainscript.M` (static instance), `mainscript.lightTurnOffValue` (0.2f), `mainscript.radioChs` / `radioChsAM`
- Mod hooks: `OnInitializeMelon`, `OnUpdate` (0.5s radio scan), `OnLateUpdate` (audio injection), `OnDeinitializeMelon`
- Harmony: prefix on `radioscript.SetRadio()` to skip vanilla station logic while the custom frequency is active.

## Credits
- Mod by fard4dilek
- Built with [MelonLoader](https://melonwiki.xyz/) and [Harmony](https://harmony.pardeike.net/)
- Audio routing via [VB-CABLE](https://vb-audio.com/Cable/)

## Disclaimer
This is an unofficial fan-made mod. It is not affiliated with or endorsed by the developers of The Long Drive, Spotify, VB-Audio, or MelonLoader. Third-party installers bundled in `installer/` remain the property of their respective owners.
