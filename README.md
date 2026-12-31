# Spotify Radio Mod for The Long Drive

A MelonLoader v0.7.5 mod for **The Long Drive**. Tune the in-game car radio to **100.0 FM** and your Spotify playlist plays.

- No VB-Cable, no audio routing, no Windows output changes.
- Spotify keeps playing normally to your headphones/speakers (even after closing the game).
- On 100.0 FM the game's own radio sound is muted so you don't get double audio/echo.

## Install

1. **Install MelonLoader v0.7.5** for *The Long Drive*.
   - Run `installer/MelonLoader.Installer.v0.7.5.exe` (also included in this repo) or get it from the official [MelonLoader v0.7.5 release](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5).
2. **Install the mod.**
   - Put `SpotifyRadioMod.dll` into `<The Long Drive>\Mods\`.

## Use

1. Open Spotify and play your playlist.
2. Start the game, turn the car radio on, switch to **FM**, and tune to **100.0 FM**.
3. Your Spotify music plays. Use the radio volume knob to control it.
4. Tune away from 100.0 FM to go back to normal in-game radio.

## Notes

- Needs Windows 11 / Windows 10 build 20348+ and the Spotify desktop app.
- Optional settings (auto-created): `UserData\MelonPreferences.cfg` → `[SpotifyRadioMod]`
  - `AutoPlayOnTune` (default `true`): auto-resume Spotify when you tune to 100.0 FM.
  - `SyncSpotifyVolume` (default `true`): radio knob controls Spotify's app volume and restores it when you tune away/close the game.
  - `InjectSpotifyAudio` (default `false`): advanced; keep `false` to avoid double audio.

## Credits / Disclaimer

- by fard4dilek — built with [MelonLoader](https://melonwiki.xyz/) and [Harmony](https://harmony.pardeike.net/).
- Unofficial fan-made mod, not affiliated with The Long Drive, Spotify, or MelonLoader. Third-party installers in `installer/` belong to their owners.
