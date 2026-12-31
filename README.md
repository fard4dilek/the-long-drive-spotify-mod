# Spotify Radio Mod for The Long Drive

**Made by fard4dilek**

A MelonLoader v0.7.5 mod for **The Long Drive**. Tune the in-game car radio to **100.0 FM** and your Spotify playlist plays.

- No VB-Cable, no audio routing, no Windows output changes.
- Spotify plays to your headphones/speakers, not through Windows output switching.
- On 100.0 FM the game's own radio sound is muted so you don't get double audio/echo.
- The radio volume knob controls Spotify's app volume proportionally; turning the radio off or leaving the game pauses Spotify (and restores its original volume).

## Install (easy)

1. Download this repo: **Code > Download ZIP** (or clone it), then extract.
2. Double-click **`Install.bat`**.
3. The installer finds your The Long Drive folder, runs the bundled MelonLoader installer if needed, and copies `SpotifyRadioMod.dll` into `Mods\`.

### Manual install
- Install [MelonLoader v0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5) for The Long Drive (installer is also in `installer/`).
- Copy `SpotifyRadioMod.dll` into `<The Long Drive>\Mods\`.

## Use

1. Open Spotify and play your playlist.
2. Start the game, turn the car radio on, switch to **FM**, and tune to **100.0 FM**.
3. Your Spotify music plays. Use the radio volume knob to control Spotify's volume proportionally.
4. Turn the radio off (volume to zero / power off) to pause Spotify; turn it back on to resume.
5. Tune away from 100.0 FM to go back to normal in-game radio. Leaving the game also pauses Spotify if you used the Spotify station.

## Notes

- Needs Windows 11 / Windows 10 build 20348+ and the Spotify desktop app.
- Optional settings (auto-created): `UserData\MelonPreferences.cfg` -> `[SpotifyRadioMod]`
  - `AutoPlayOnTune` (default `true`): auto-resume Spotify when you tune to 100.0 FM.
  - `SyncSpotifyVolume` (default `true`): radio knob controls Spotify's app volume and restores it when you tune away/close the game.
  - `PauseSpotifyWhenRadioOff` (default `true`): pause Spotify when the radio is turned off or volume reaches zero on 100.0 FM.
  - `PauseSpotifyOnExit` (default `true`): pause Spotify when leaving the game (only if the Spotify station was used).
  - `InjectSpotifyAudio` (default `false`): advanced; keep `false` to avoid double audio.

## One-Click Installer (`Install.bat`)

`Install.bat` is included in the repo root. It installs everything for you with one click - you do not need to copy DLLs manually.

**How to use it:**
1. Click **Code > Download ZIP** and **extract the whole ZIP** to a folder.
   - Do **not** run `Install.bat` directly from inside WinRAR/ZIP preview; that fails because `Install.ps1` is not extracted yet.
2. Double-click **`Install.bat`** in the extracted folder.
3. The installer automatically finds your *The Long Drive* folder (or asks you to type the path if it cannot find it). Confirm with `Y`.
4. If **MelonLoader v0.7.5** is not installed, the bundled `installer\MelonLoader.Installer.v0.7.5.exe` opens automatically:
   - Select your *The Long Drive* game folder and install MelonLoader v0.7.5.
   - When the MelonLoader installer finishes, come back to the installer window and press **Enter**.
5. The installer copies `SpotifyRadioMod.dll` into `<The Long Drive>\Mods\` (and cleans up any old helper DLL). If the game is running, close it when prompted.
6. Press any key to finish. Now open Spotify, start the game, and tune the car radio to **FM 100.0**.

## Credits / Disclaimer

- Made by fard4dilek - built with [MelonLoader](https://melonwiki.xyz/) and [Harmony](https://harmony.pardeike.net/).
- Unofficial fan-made mod, not affiliated with The Long Drive, Spotify, or MelonLoader. Third-party installers in `installer/` belong to their owners.
