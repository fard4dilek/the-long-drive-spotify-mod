using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(SpotifyRadioMod.SpotifyRadioMod), "Spotify Radio Mod", "2.0.0", "fard4dilek")]
[assembly: MelonGame(null, "TheLongDrive")]

namespace SpotifyRadioMod
{
    public class SpotifyRadioMod : MelonMod
    {
        internal const float TargetFreq = 100.0f;
        internal const float FreqTolerance = 0.2f; // 99.8 - 100.2
        internal const float ScanInterval = 0.5f;
        private const float StopCaptureAfterInactiveSeconds = 10f;

        internal static SpotifyRadioMod Instance;

        private MelonPreferences_Entry<string> _processNameEntry;
        private MelonPreferences_Entry<bool> _autoPlayEntry;

        private SpotifyProcessLoopback _loopback;
        private AudioClip _streamClip;
        private float _nextScan;
        private float _lastActiveTime;
        private bool _wasAnyActive;
        private bool _autoPlayCooldownUntilSet;
        private float _autoPlayCooldownUntil;
        private float _nextStartAttempt;

        private readonly List<radioscript> _radios = new List<radioscript>();
        private readonly HashSet<int> _overriddenRadioIds = new HashSet<int>();

        public override void OnInitializeMelon()
        {
            Instance = this;
            MelonLogger.Msg("Spotify Radio Mod v2.0.0 initializing (direct WASAPI process loopback, no VB-Cable required)...");

            try
            {
                MelonPreferences_Category category = MelonPreferences.CreateCategory("SpotifyRadioMod");
                _processNameEntry = category.CreateEntry("SpotifyProcessName", "Spotify");
                _autoPlayEntry = category.CreateEntry("AutoPlayOnTune", true);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Preferences setup failed, using defaults: " + ex.Message);
            }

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

        public override void OnUpdate()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + ScanInterval;

            try
            {
                RefreshRadioList();

                bool anyActive = false;
                for (int i = 0; i < _radios.Count; i++)
                {
                    radioscript r = _radios[i];
                    if (r != null && IsFrequencyActive(r))
                    {
                        anyActive = true;
                        break;
                    }
                }

                if (anyActive)
                {
                    _lastActiveTime = Time.unscaledTime;
                    if (!_wasAnyActive)
                    {
                        _wasAnyActive = true;
                        if (AutoPlayOnTune && (!_autoPlayCooldownUntilSet || Time.unscaledTime >= _autoPlayCooldownUntil))
                        {
                            _autoPlayCooldownUntil = Time.unscaledTime + 5f;
                            _autoPlayCooldownUntilSet = true;
                            SpotifyMediaControl.TryPlay(ProcessName);
                        }
                    }
                    EnsureLoopback();
                }
                else
                {
                    _wasAnyActive = false;
                    if (_loopback != null && _loopback.IsRunning &&
                        Time.unscaledTime - _lastActiveTime > StopCaptureAfterInactiveSeconds)
                    {
                        _loopback.Stop();
                        MelonLogger.Msg("WASAPI process loopback paused (no radio on " + TargetFreq.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " FM).");
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Update error: " + ex.Message);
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
            if (_streamClip == null) return;

            if (_loopback == null || !_loopback.IsRunning)
            {
                // No Spotify audio available: give every overridden radio back to the game.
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
                _overriddenRadioIds.Clear();
                return;
            }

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
                    ApplySpotify(radio);
                    _overriddenRadioIds.Add(id);
                }
                else if (_overriddenRadioIds.Contains(id))
                {
                    RestoreRadio(radio);
                    _overriddenRadioIds.Remove(id);
                }
            }
        }

        internal static bool IsFrequencyActive(radioscript radio)
        {
            if (radio == null) return false;
            // amfm == true means AM mode; Spotify lives on FM 100.0.
            bool isFm = !radio.amfm;
            bool inRange = radio.FR >= (TargetFreq - FreqTolerance) && radio.FR <= (TargetFreq + FreqTolerance);
            bool powered = radio.ON && radio.electronics != null && radio.electronics.output > mainscript.lightTurnOffValue;
            return isFm && inRange && powered;
        }

        internal static bool ShouldOverride(radioscript radio)
        {
            SpotifyRadioMod inst = Instance;
            if (inst == null || inst._streamClip == null || inst._loopback == null || !inst._loopback.IsRunning)
            {
                return false;
            }
            if (IsFrequencyActive(radio))
            {
                inst._overriddenRadioIds.Add(radio.GetInstanceID());
                return true;
            }
            return false;
        }

        private void ApplySpotify(radioscript radio)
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
                AudioSource main = radio.SC;
                if (main != null && main.clip == _streamClip)
                {
                    main.Stop();
                    main.clip = null;
                    main.loop = false;
                    main.time = 0f;
                }

                if (radio.SS != null && radio.ON && !radio.SS.isPlaying)
                {
                    radio.SS.Play();
                }
                if (radio.SC != null && radio.ON && !radio.SC.isPlaying)
                {
                    radio.SC.Play();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Error restoring radio: " + ex.Message);
            }
        }

        public override void OnDeinitializeMelon()
        {
            try
            {
                for (int i = 0; i < _radios.Count; i++)
                {
                    if (_radios[i] != null)
                    {
                        RestoreRadio(_radios[i]);
                    }
                }
            }
            catch { }

            if (_loopback != null)
            {
                _loopback.Dispose();
                _loopback = null;
            }

            _streamClip = null;
            _radios.Clear();
            _overriddenRadioIds.Clear();
            _wasAnyActive = false;
            Instance = null;
        }
    }

    internal static class SpotifyRadioModPatches
    {
        // Skip vanilla SetRadio() only while the Spotify stream is actively injected.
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
