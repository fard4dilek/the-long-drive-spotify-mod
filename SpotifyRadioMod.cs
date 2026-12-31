// Made by fard4dilek
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(SpotifyRadioMod.SpotifyRadioMod), "Spotify Radio Mod", "2.2.0", "fard4dilek")]
[assembly: MelonGame(null, "TheLongDrive")]
[assembly: AssemblyTitle("Spotify Radio Mod - made by fard4dilek")]
[assembly: AssemblyDescription("Spotify on the car radio in The Long Drive. Made by fard4dilek.")]
[assembly: AssemblyCompany("fard4dilek")]
[assembly: AssemblyProduct("Spotify Radio Mod by fard4dilek")]
[assembly: AssemblyCopyright("Copyright (c) 2026 fard4dilek")]

namespace SpotifyRadioMod
{
    public class SpotifyRadioMod : MelonMod
    {
        internal const float TargetFreq = 100.0f;
        internal const float FreqTolerance = 0.2f; // 99.8 - 100.2
        internal const float ScanInterval = 0.5f;

        internal static SpotifyRadioMod Instance;

        private MelonPreferences_Entry<string> _processNameEntry;
        private MelonPreferences_Entry<bool> _autoPlayEntry;
        private MelonPreferences_Entry<bool> _injectAudioEntry;
        private MelonPreferences_Entry<bool> _syncVolumeEntry;
        private MelonPreferences_Entry<bool> _pauseOnRadioOffEntry;
        private MelonPreferences_Entry<bool> _pauseOnExitEntry;

        private SpotifyProcessLoopback _loopback;
        private AudioClip _streamClip;
        private float _nextScan;
        private bool _autoPlayCooldownUntilSet;
        private float _autoPlayCooldownUntil;
        private float _nextStartAttempt;
        private int _syncedPid;
        private float _syncedLevel = -1f;
        private bool _volumeWarningShown;
        private bool _spotifyEngaged;
        private bool _spotifyPausedByMod;

        private readonly List<radioscript> _radios = new List<radioscript>();
        private readonly HashSet<int> _overriddenRadioIds = new HashSet<int>();

        public override void OnInitializeMelon()
        {
            Instance = this;
            MelonLogger.Msg("Spotify Radio Mod v2.2.0 initializing... (made by fard4dilek)");

            try
            {
                MelonPreferences_Category category = MelonPreferences.CreateCategory("SpotifyRadioMod");
                _processNameEntry = category.CreateEntry("SpotifyProcessName", "Spotify");
                _autoPlayEntry = category.CreateEntry("AutoPlayOnTune", true);
                _injectAudioEntry = category.CreateEntry("InjectSpotifyAudio", false);
                _syncVolumeEntry = category.CreateEntry("SyncSpotifyVolume", true);
                _pauseOnRadioOffEntry = category.CreateEntry("PauseSpotifyWhenRadioOff", true);
                _pauseOnExitEntry = category.CreateEntry("PauseSpotifyOnExit", true);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Preferences setup failed, using defaults: " + ex.Message);
            }

            MelonLogger.Msg("Playback mode: " +
                (InjectAudio
                    ? "Inject (captured Spotify audio through the game radio; can echo if Spotify also plays to speakers)"
                    : "Direct (vanilla radio muted on 100.0 FM; Spotify plays normally with no double audio)"));

            SpotifyProcessLoopback.EnsureNativeLoaded();

            try
            {
                HarmonyInstance.Patch(
                    AccessTools.Method(typeof(radioscript), "SetRadio"),
                    prefix: new HarmonyMethod(typeof(SpotifyRadioModPatches), nameof(SpotifyRadioModPatches.SetRadioPrefix)));
                MelonLogger.Msg("Harmony patch applied to radioscript.SetRadio.");
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Failed to patch radioscript.SetRadio: " + ex);
            }
        }

        private string ProcessName
        {
            get { return _processNameEntry != null && !string.IsNullOrEmpty(_processNameEntry.Value) ? _processNameEntry.Value : "Spotify"; }
        }

        private bool AutoPlayOnTune
        {
            get { return _autoPlayEntry == null || _autoPlayEntry.Value; }
        }

        private bool InjectAudio
        {
            get { return _injectAudioEntry != null && _injectAudioEntry.Value; }
        }

        private bool SyncSpotifyVolume
        {
            get { return _syncVolumeEntry == null || _syncVolumeEntry.Value; }
        }

        private bool PauseSpotifyWhenRadioOff
        {
            get { return _pauseOnRadioOffEntry == null || _pauseOnRadioOffEntry.Value; }
        }

        private bool PauseSpotifyOnExit
        {
            get { return _pauseOnExitEntry == null || _pauseOnExitEntry.Value; }
        }

        public override void OnUpdate()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + ScanInterval;

            try
            {
                RefreshRadioList();

                bool anyActive = false;
                bool tunedToSpotifyFreq = false;
                float targetLevel = 0f;
                for (int i = 0; i < _radios.Count; i++)
                {
                    radioscript r = _radios[i];
                    if (r == null || !IsSpotifyFrequency(r)) continue;

                    tunedToSpotifyFreq = true;
                    if (IsFrequencyActive(r))
                    {
                        anyActive = true;
                        float level = Mathf.Clamp01(r.v) * Mathf.Clamp01(r.electronics.output);
                        if (level > targetLevel) targetLevel = level;
                    }
                }

                if (anyActive)
                {
                    _spotifyEngaged = true;

                    if (_spotifyPausedByMod)
                    {
                        // Radio was turned off and back on: resume playback right away.
                        ResumeSpotify();
                    }
                    else if (AutoPlayOnTune && (!_autoPlayCooldownUntilSet || Time.unscaledTime >= _autoPlayCooldownUntil))
                    {
                        _autoPlayCooldownUntil = Time.unscaledTime + 5f;
                        _autoPlayCooldownUntilSet = true;
                        SpotifyMediaControl.TryPlay(ProcessName);
                    }

                    if (targetLevel <= 0.001f)
                    {
                        PauseSpotify();
                    }
                    else if (InjectAudio)
                    {
                        EnsureLoopback();
                    }
                    else if (SyncSpotifyVolume)
                    {
                        UpdateVolumeSync(targetLevel);
                    }
                }
                else if (tunedToSpotifyFreq)
                {
                    // Still on 100.0 FM, but radio is off, volume is zero, or power is gone.
                    ReleaseSpotifyControl();
                    if (PauseSpotifyWhenRadioOff)
                    {
                        PauseSpotify();
                        // Make sure turning the radio back on resumes immediately.
                        _autoPlayCooldownUntilSet = false;
                    }
                }
                else
                {
                    // Tuned away: restore normal radio and Spotify volume, leave playback alone.
                    ReleaseSpotifyControl();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Update error: " + ex.Message);
            }
        }

        private void PauseSpotify()
        {
            if (!_spotifyEngaged || _spotifyPausedByMod) return;
            if (SpotifyMediaControl.TryPause(ProcessName))
            {
                _spotifyPausedByMod = true;
                MelonLogger.Msg("Spotify paused (radio off / game exit).");
            }
        }

        private void ResumeSpotify()
        {
            if (!_spotifyPausedByMod) return;
            if (SpotifyMediaControl.TryPlay(ProcessName))
            {
                _spotifyPausedByMod = false;
                MelonLogger.Msg("Spotify resumed (radio back on).");
            }
        }

        private void UpdateVolumeSync(float targetLevel)
        {
            Process[] processes = Process.GetProcessesByName(ProcessName);
            if (processes == null || processes.Length == 0)
            {
                ReleaseSpotifyControl();
                return;
            }

            int pid = _syncedPid;
            if (pid != 0)
            {
                bool stillPresent = false;
                for (int i = 0; i < processes.Length; i++)
                {
                    try { if (processes[i].Id == pid) { stillPresent = true; break; } } catch { }
                }
                if (!stillPresent)
                {
                    ReleaseSpotifyControl();
                    pid = 0;
                }
            }

            if (pid == 0)
            {
                // Spotify runs several processes; find the one that owns a real audio session.
                int hr = unchecked((int)0x80004005);
                for (int i = 0; i < processes.Length; i++)
                {
                    int candidate;
                    try { candidate = processes[i].Id; } catch { continue; }
                    if (candidate <= 0) continue;
                    hr = SpotifyProcessLoopback.SetProcessVolume(candidate, targetLevel);
                    if (hr >= 0)
                    {
                        _syncedPid = candidate;
                        _syncedLevel = targetLevel;
                        _volumeWarningShown = false;
                        return;
                    }
                }
                if (!_volumeWarningShown)
                {
                    _volumeWarningShown = true;
                    MelonLogger.Warning(string.Format(
                        "Could not sync {0} volume (HRESULT 0x{1:X8}); is it playing audio? You can disable SyncSpotifyVolume in the config.",
                        ProcessName, hr));
                }
                return;
            }

            if (Mathf.Abs(targetLevel - _syncedLevel) <= 0.01f) return;

            int setHr = SpotifyProcessLoopback.SetProcessVolume(pid, targetLevel);
            if (setHr >= 0)
            {
                _syncedLevel = targetLevel;
            }
            else if (!_volumeWarningShown)
            {
                _volumeWarningShown = true;
                MelonLogger.Warning(string.Format(
                    "Could not sync {0} volume (HRESULT 0x{1:X8}); is it playing audio? You can disable SyncSpotifyVolume in the config.",
                    ProcessName, setHr));
            }
        }

        private void ReleaseSpotifyControl()
        {
            if (_syncedPid != 0)
            {
                SpotifyProcessLoopback.RestoreProcessVolume(_syncedPid);
                _syncedPid = 0;
                _syncedLevel = -1f;
            }
            if (_loopback != null && _loopback.IsRunning)
            {
                _loopback.Stop();
            }
        }

        private void RefreshRadioList()
        {
            _radios.RemoveAll(r => r == null);
            radioscript[] found = UnityEngine.Object.FindObjectsOfType<radioscript>();
            if (found == null) return;
            for (int i = 0; i < found.Length; i++)
            {
                radioscript r = found[i];
                if (r != null && !_radios.Contains(r))
                {
                    _radios.Add(r);
                }
            }
        }

        private void EnsureLoopback()
        {
            try
            {
                EnsureStreamClip();
                if (_streamClip == null) return;

                int pid = FindProcessId(ProcessName);
                if (pid <= 0)
                {
                    if (_loopback != null && _loopback.IsRunning)
                    {
                        _loopback.Stop();
                        MelonLogger.Warning(ProcessName + " is no longer running; stopped loopback capture.");
                    }
                    return;
                }

                if (_loopback != null && _loopback.IsRunning && _loopback.TargetProcessId == pid)
                {
                    return;
                }

                if (Time.unscaledTime < _nextStartAttempt) return;
                _nextStartAttempt = Time.unscaledTime + 3f;

                if (_loopback == null)
                {
                    _loopback = new SpotifyProcessLoopback();
                }
                _loopback.Start(pid);
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Failed to start Spotify process loopback: " + ex.Message);
            }
        }

        private static int FindProcessId(string processName)
        {
            Process[] processes = Process.GetProcessesByName(processName);
            if (processes == null || processes.Length == 0) return 0;
            for (int i = 0; i < processes.Length; i++)
            {
                try
                {
                    if (processes[i].Id > 0) return processes[i].Id;
                }
                catch { }
            }
            return 0;
        }

        private void EnsureStreamClip()
        {
            if (_streamClip != null) return;
            _streamClip = AudioClip.Create(
                "SpotifyRadioStream",
                SpotifyProcessLoopback.CaptureSampleRate * 2,
                1,
                SpotifyProcessLoopback.CaptureSampleRate,
                true,
                OnStreamPcmRead);
            MelonLogger.Msg("Created streaming AudioClip for Spotify radio audio (44.1 kHz mono).");
        }

        private void OnStreamPcmRead(float[] data)
        {
            if (data == null) return;
            int written = 0;
            if (_loopback != null)
            {
                written = _loopback.Read(data, 0, data.Length);
            }
            for (int i = written; i < data.Length; i++)
            {
                data[i] = 0f;
            }
        }

        public override void OnLateUpdate()
        {
            if (_radios.Count == 0) return;

            bool injectActive = InjectAudio && _streamClip != null && _loopback != null && _loopback.IsRunning;

            for (int i = _radios.Count - 1; i >= 0; i--)
            {
                radioscript radio = _radios[i];
                if (radio == null)
                {
                    _radios.RemoveAt(i);
                    continue;
                }

                int id = radio.GetInstanceID();
                if (IsFrequencyActive(radio))
                {
                    if (injectActive)
                    {
                        ApplySpotifyStream(radio);
                    }
                    else
                    {
                        MuteVanillaRadio(radio);
                    }
                    _overriddenRadioIds.Add(id);
                }
                else if (_overriddenRadioIds.Contains(id))
                {
                    RestoreRadio(radio);
                }
            }
        }

        internal static bool IsSpotifyFrequency(radioscript radio)
        {
            if (radio == null) return false;
            // amfm == true means AM mode; Spotify lives on FM 100.0.
            bool isFm = !radio.amfm;
            bool inRange = radio.FR >= (TargetFreq - FreqTolerance) && radio.FR <= (TargetFreq + FreqTolerance);
            return isFm && inRange;
        }

        internal static bool IsFrequencyActive(radioscript radio)
        {
            if (!IsSpotifyFrequency(radio)) return false;
            return radio.ON && radio.electronics != null && radio.electronics.output > mainscript.lightTurnOffValue;
        }

        internal static bool ShouldOverride(radioscript radio)
        {
            SpotifyRadioMod inst = Instance;
            if (inst == null || !IsFrequencyActive(radio)) return false;
            bool overrideReady = inst.InjectAudio
                ? (inst._streamClip != null && inst._loopback != null && inst._loopback.IsRunning)
                : true;
            if (overrideReady)
            {
                inst._overriddenRadioIds.Add(radio.GetInstanceID());
                return true;
            }
            return false;
        }

        private void MuteVanillaRadio(radioscript radio)
        {
            // Direct mode: Spotify is already audible through the user's speakers.
            // Silence the game's own radio sources so the two never mix/echo.
            try
            {
                if (radio.SS != null)
                {
                    radio.SS.volume = 0f;
                    if (radio.SS.isPlaying) radio.SS.Pause();
                }
                if (radio.SC2 != null)
                {
                    radio.SC2.volume = 0f;
                    if (radio.SC2.isPlaying) radio.SC2.Pause();
                }
                AudioSource main = radio.SC;
                if (main != null)
                {
                    if (main.clip == _streamClip)
                    {
                        main.Stop();
                        main.clip = null;
                        main.loop = false;
                    }
                    main.volume = 0f;
                    if (main.isPlaying) main.Pause();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Error muting vanilla radio: " + ex.Message);
            }
        }

        private void ApplySpotifyStream(radioscript radio)
        {
            try
            {
                if (radio.SS != null)
                {
                    radio.SS.volume = 0f;
                    if (radio.SS.isPlaying) radio.SS.Pause();
                }
                if (radio.SC2 != null)
                {
                    radio.SC2.volume = 0f;
                    radio.SC2.clip = null;
                    if (radio.SC2.isPlaying) radio.SC2.Stop();
                }

                AudioSource main = radio.SC;
                if (main == null) return;

                if (main.clip != _streamClip)
                {
                    main.clip = _streamClip;
                    main.loop = true;
                }

                float vol = Mathf.Clamp01(radio.v) * Mathf.Clamp01(radio.electronics.output);
                main.volume = vol;
                main.mute = false;

                if (!main.isPlaying)
                {
                    main.Play();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Error applying Spotify audio to radio: " + ex.Message);
            }
        }

        private void RestoreRadio(radioscript radio)
        {
            try
            {
                int id = radio.GetInstanceID();
                _overriddenRadioIds.Remove(id);

                AudioSource main = radio.SC;
                if (main != null && main.clip == _streamClip)
                {
                    main.Stop();
                    main.clip = null;
                    main.loop = false;
                    main.time = 0f;
                }

                // Vanilla SetRadio() now runs again and restores clips, volumes and playback.
                if (radio.ON && radio.electronics != null && radio.electronics.output > mainscript.lightTurnOffValue)
                {
                    MethodInfo setRadio = AccessTools.Method(typeof(radioscript), "SetRadio");
                    if (setRadio != null) setRadio.Invoke(radio, null);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Error restoring radio: " + ex.Message);
            }
        }

        public override void OnApplicationQuit()
        {
            if (PauseSpotifyOnExit)
            {
                PauseSpotify();
            }
            ReleaseSpotifyControl();
        }

        public override void OnDeinitializeMelon()
        {
            try
            {
                foreach (int id in _overriddenRadioIds)
                {
                    for (int i = 0; i < _radios.Count; i++)
                    {
                        radioscript radio = _radios[i];
                        if (radio != null && radio.GetInstanceID() == id)
                        {
                            RestoreRadio(radio);
                            break;
                        }
                    }
                }
            }
            catch { }

            if (PauseSpotifyOnExit)
            {
                PauseSpotify();
            }

            ReleaseSpotifyControl();
            SpotifyProcessLoopback.RestoreAllVolumes();

            if (_loopback != null)
            {
                _loopback.Dispose();
                _loopback = null;
            }

            _streamClip = null;
            _radios.Clear();
            _overriddenRadioIds.Clear();
            _spotifyEngaged = false;
            _spotifyPausedByMod = false;
            Instance = null;
        }
    }

    internal static class SpotifyRadioModPatches
    {
        // Skip vanilla SetRadio() only while the Spotify frequency is active and controlled.
        public static bool SetRadioPrefix(radioscript __instance)
        {
            try
            {
                if (SpotifyRadioMod.ShouldOverride(__instance))
                {
                    return false;
                }
            }
            catch
            {
                // Fall back to vanilla game behavior on any unexpected error.
            }
            return true;
        }
    }
}
