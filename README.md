# Spotify Radio Mod for The Long Drive

A MelonLoader (v0.7.5) mod for **The Long Drive** that plays your own Spotify playlist through the in-game car radio when you tune to **100.0 FM** — with **no VB-Cable, no virtual audio device, and no Windows output switching**.

Spotify keeps playing normally to your headphones/speakers the entire time. The mod takes a **read-only WASAPI process-specific loopback tap** of `Spotify.exe`, so closing the game (or tuning away from 100.0 FM) never changes or breaks Spotify.

## How it works
- Uses Windows **WASAPI process-specific loopback** (`VAD\Process_Loopback` + `ActivateAudioInterfaceAsync`) to capture **only** the audio rendered by `Spotify.exe` (or any process named in the config). Other apps' audio is ignored.
- A small bundled native C++ helper (embedded in the mod DLL and extracted automatically on first launch) supplies the free-threaded COM activation handler required by Windows, drains the capture buffer, and exposes mono 44.1 kHz float PCM through a ring buffer.
- The mod feeds that PCM into a streaming Unity `AudioClip` (`AudioClip.Create(..., stream: true, PCMReaderCallback)`).
- Every 0.5 seconds it scans the scene for `radioscript` radio instances.
- When a radio is powered on, set to **FM**, and tuned to **100.0 FM** (99.8–100.2), the mod:
  - mutes the game's original radio audio sources (`SS`, `SC2`),
  - assigns the live Spotify stream `AudioClip` to the radio's main `AudioSource` (`SC`),
  - sets `loop = true` and plays it,
  - keeps the radio's own volume knob (`v`) and electrical power (`electronics.output`) behavior.
- When you tune away from 100.0 FM, turn the radio off, or close Spotify, the override is removed and the vanilla in-game radio logic resumes normally.
- A Harmony prefix patch on `radioscript.SetRadio()` skips the game's original station-update logic only while the custom Spotify frequency is active, preventing the game from overwriting the injected stream.
- On first entry to 100.0 FM, the mod optionally sends a single `WM_APPCOMMAND` / `APPCOMMAND_MEDIA_PLAY` message to Spotify to resume your last played playlist (never pauses if already playing).

## Requirements
- **The Long Drive** (Windows)
- **Windows 11** or **Windows 10 build 20348+** (process-specific loopback is not available on older builds)
- **MelonLoader v0.7.5** installed in the game
- **Spotify desktop app** (Windows)
- .NET Framework 4.7.2 runtime (targeted by the mod)

VB-CABLE is **no longer required**.

## Required download (included in this repo)
The MelonLoader installer is bundled in [`installer/`](./installer/) so you don't have to find it yourself:

- [`installer/MelonLoader.Installer.v0.7.5.exe`](./installer/MelonLoader.Installer.v0.7.5.exe) — MelonLoader v0.7.5 installer (official: [LavaGang/MelonLoader v0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5))

> This is a third-party tool, not created by this project. See [`installer/README.md`](./installer/README.md) for details and the official link. The old `VBCABLE_Driver_Pack45.zip` is kept for the v1 release only and is **not needed** for v2.

## Installation
1. **Install MelonLoader v0.7.5** into your The Long Drive folder.
   - Run `installer/MelonLoader.Installer.v0.7.5.exe` (or the official installer linked above).
   - Point it at your The Long Drive game executable/folder and install.
   - After installation, your game folder should contain `MelonLoader/` and `Mods/`.
2. **Install the mod DLL:**
   - Download `SpotifyRadioMod.dll` from Releases (or build from source).
   - Copy it to: `<The Long Drive install folder>\Mods\SpotifyRadioMod.dll`
   - On first launch the mod extracts its embedded `SpotifyLoopbackNative.dll` next to itself in `Mods\`. No second download is needed.
3. **Launch Spotify** and play your playlist as usual (your normal output device, no extra routing).
4. **Launch the game** with MelonLoader.
   - Check `MelonLoader/Latest.log` for `WASAPI process loopback active (PID ...)` when you tune the radio to 100.0 FM.

## Usage
1. Open Spotify and start any playlist (or leave it paused — see auto-play below).
2. In-game, turn a car radio on and switch it to **FM**.
3. Tune to **100.0 FM**.
4. The radio plays Spotify live. Use the radio's volume knob to control volume.
5. Tune away from 100.0 FM to return to normal in-game stations.
6. Close the game whenever you like — Spotify is untouched and keeps playing to your speakers/headphones.

## Configuration
Settings are created automatically in `MelonLoader\UserData\MelonPreferences.cfg` under `[SpotifyRadioMod]`:

| Key | Default | Meaning |
| --- | --- | --- |
| `SpotifyProcessName` | `"Spotify"` | Process name (without `.exe`) whose audio is captured. |
| `AutoPlayOnTune` | `true` | Send a one-shot media **Play** command to Spotify when the radio first enters 100.0 FM, resuming the last played playlist. Set to `false` if you prefer to start playback manually. |

## Troubleshooting
- **No sound on 100.0 FM / `WASAPI process-loopback activation failed (HRESULT 0x...)`**: Your Windows build must be 10 build 20348+ or Windows 11. Make sure Spotify is actually running (`Spotify.exe`) and playing audio.
- **Radio silent with `WASAPI process loopback active`**: Confirm Spotify is not muted or paused, and that its output device is a working speaker/headphone (loopback taps the process's rendered audio; if the process renders nothing, there is nothing to capture).
- **Auto-play doesn't resume Spotify**: Set `AutoPlayOnTune = false` and start playback manually, or check that the Spotify window is running normally. The media command is best-effort and never pauses Spotify.
- **Capturing a different app**: Change `SpotifyProcessName` in `MelonPreferences.cfg` (for example `"chrome"`).

## Build from source
**Prerequisites:** .NET SDK, .NET Framework 4.7.2 targeting pack, Visual Studio C++ toolchain (to rebuild the native helper only if you edit it), and a local The Long Drive install (for reference DLLs).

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

The prebuilt `native/SpotifyLoopbackNative.dll` is embedded as a resource; you only need to recompile it (see the build command at the top of `native/SpotifyLoopbackNative.cpp`) if you modify the C++ source, then rebuild the C# project so the updated resource is embedded.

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
- Process loopback based on Microsoft's [Application Loopback Audio Sample](https://github.com/microsoft/Windows-classic-samples/tree/main/Samples/ApplicationLoopback)

## Disclaimer
This is an unofficial fan-made mod. It is not affiliated with or endorsed by the developers of The Long Drive, Spotify, or MelonLoader. Third-party installers bundled in `installer/` remain the property of their respective owners.
