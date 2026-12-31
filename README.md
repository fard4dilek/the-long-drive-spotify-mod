# Spotify Radio Mod for The Long Drive

A MelonLoader (v0.7.5) mod for **The Long Drive** that turns your in-game car radio into a live Spotify (or any desktop audio) player by routing system audio through VB-Cable and injecting it into the radio when tuned to **100.0 FM**.

## How it works
- On load, the mod looks for a microphone input device containing `CABLE Output` (provided by VB-Audio Virtual Cable) and starts a looping microphone capture.
- When an in-game radio is powered on, set to **FM**, and tuned to **100.0 FM** (99.8–100.2), the mod:
  - mutes the game's original radio channels,
  - replaces the radio's main `AudioSource` clip with the live VB-Cable microphone stream,
  - keeps the radio's volume knob and power state working.
- When you tune away from 100.0 FM (or turn the radio off), the original in-game radio behavior is restored.
- A Harmony prefix patch on `radioscript.SetRadio()` prevents the game from overriding the injected audio while the custom station is active.

## Requirements
- **The Long Drive** (tested against the game build that ships `MelonLoader/net35` / .NET Framework runtime)
- **MelonLoader v0.7.5** installed in the game
- **VB-CABLE Virtual Audio Device** (VB-Audio): https://vb-audio.com/Cable/
- Windows (VB-Cable is a Windows virtual audio driver)

## Installation
1. **Install MelonLoader v0.7.5** into your The Long Drive game folder (if you haven't already).
   - After installation your game folder should contain a `MelonLoader/` folder and a `Mods/` folder.
2. **Install VB-CABLE** from https://vb-audio.com/Cable/ and reboot if prompted.
3. **Route audio to VB-Cable** (pick one):
   - **Option A (simple):** Set Windows default output device to `CABLE Input (VB-Audio Virtual Cable)`. All system audio (including Spotify) will go to the cable. *Note: you won't hear audio from your speakers unless you also monitor the cable (see below).*
   - **Option B (recommended):** In Windows Sound settings, keep your speakers/headphones as the default output, and use an app like **EarTrumpet** / Windows "App volume and device preferences" to route only Spotify to `CABLE Input (VB-Audio Virtual Cable)`. Then, to hear it yourself, open Windows Sound Control Panel → Recording → `CABLE Output` → Properties → Listen → check "Listen to this device" and select your headphones/speakers.
4. **Install the mod:**
   - Download `SpotifyRadioMod.dll` from the Releases page (or build it yourself, see below).
   - Copy `SpotifyRadioMod.dll` into your game folder:  
     `<The Long Drive>\Mods\SpotifyRadioMod.dll`
5. **Launch the game** via MelonLoader. Check `MelonLoader/Latest.log` to confirm the mod loaded and detected the `CABLE Output` device.

## Usage
1. Start Spotify (or any audio) and make sure its output is going to **CABLE Input**.
2. In-game, turn on a car radio and switch it to **FM**.
3. Tune the radio to **100.0 FM**.
4. The radio will play whatever is coming through VB-Cable. Use the radio's volume knob to adjust volume.
5. Tune away from 100.0 FM to return to normal in-game radio stations.

## Build from source
### Prerequisites
- .NET SDK (6+; used only for building, the mod targets .NET Framework 4.7.2)
- .NET Framework 4.7.2 targeting pack
- The Long Drive installed (for reference assemblies)

### Steps
1. Clone this repository.
2. Open `SpotifyRadioMod.csproj` and make sure the `<HintPath>` entries point to your game install:
   - `MelonLoader/net35/MelonLoader.dll`
   - `MelonLoader/net35/0Harmony.dll`
   - `TheLongDrive_Data/Managed/Assembly-CSharp.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.CoreModule.dll`
   - `TheLongDrive_Data/Managed/UnityEngine.AudioModule.dll`
3. Build in Release:
   ```bash
   dotnet build -c Release
   ```
4. Copy `bin/Release/SpotifyRadioMod.dll` to `<The Long Drive>/Mods/`.

## Notes / Troubleshooting
- **"Could not find a microphone device containing 'CABLE Output'"**: Make sure VB-CABLE is installed and enabled. The mod logs all detected microphone devices on startup — check `MelonLoader/Latest.log`.
- **No sound at 100.0 FM**: Confirm Spotify (or your audio source) is actually playing to `CABLE Input`, and that the radio is on **FM** (not AM), powered, and tuned to 100.0.
- **I can't hear Spotify outside the game**: This is expected if you set CABLE Input as the only output. Use the "Listen to this device" option on `CABLE Output` (see Installation option B) or an audio routing/mixing tool.
- **Microphone privacy**: Windows microphone permissions may need to allow desktop apps to access the microphone for Unity/Mono to read the capture device.

## Technical details (for this game build)
Verified against the game's `Assembly-CSharp.dll`:
- Radio controller: `radioscript`
  - Fields used: `FR` (frequency), `ON`, `amfm` (true = AM, false = FM), `v` (volume), `SS/SC/SC2` (`AudioSource`s), `electronics` (`electronicsscript.output`), `Cturned`
  - Methods: `Start()`, `Update()`, `SetRadio()`, `TurnRadio(bool)`, `UpdValues(bool)`
- Globals: `mainscript.M` (static instance), `mainscript.lightTurnOffValue` (0.2f), `mainscript.radioChs` / `radioChsAM`
- Mod hooks: `OnInitializeMelon`, `OnUpdate` (0.5s radio scan), `OnLateUpdate` (audio injection), `OnDeinitializeMelon`
- Harmony: prefix on `radioscript.SetRadio()` to skip vanilla station logic while the custom frequency is active.

## Credits
- Mod by fard4dilek
- Built with [MelonLoader](https://melonwiki.xyz/) and [Harmony](https://harmony.pardeike.net/)
- Audio routing via [VB-CABLE](https://vb-audio.com/Cable/)

## Disclaimer
This is an unofficial fan-made mod. It is not affiliated with or endorsed by the developers of The Long Drive, Spotify, or VB-Audio. Use at your own risk.
