using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(SpotifyRadioMod.SpotifyRadioMod), "Spotify Radio Mod", "1.0.0", "fard4dilek")]
[assembly: MelonGame(null, "TheLongDrive")]

namespace SpotifyRadioMod
{
    public class SpotifyRadioMod : MelonMod
    {
        internal const string TargetDeviceName = "CABLE Output";
        internal const float TargetFreq = 100.0f;
        internal const float FreqTolerance = 0.2f; // 99.8 - 100.2
        internal const float ScanInterval = 0.5f;
        internal const int SampleRate = 44100;
        internal const int MicLengthSec = 1; // as requested; looping capture buffer

        internal static SpotifyRadioMod Instance;

        internal AudioClip MicClip;
        internal string MicDevice;
        internal bool MicStarted;
        internal float NextScan;
        internal readonly List<radioscript> Radios = new List<radioscript>();
        internal readonly HashSet<int> OverriddenRadioIds = new HashSet<int>();

        public override void OnInitializeMelon()
        {
            Instance = this;
            MelonLogger.Msg("Spotify Radio Mod initializing...");
            TryStartMicrophone();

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

        internal void TryStartMicrophone()
        {
            try
            {
                string[] devices = Microphone.devices;
                if (devices == null || devices.Length == 0)
                {
                    MelonLogger.Warning("No microphone devices found. VB-Cable may not be installed.");
                    return;
                }

                MelonLogger.Msg("Microphone devices (" + devices.Length + "):");
                for (int i = 0; i < devices.Length; i++)
                {
                    MelonLogger.Msg("  [" + i + "] " + devices[i]);
                }

                MicDevice = null;
                for (int i = 0; i < devices.Length; i++)
                {
                    if (devices[i] != null && devices[i].IndexOf(TargetDeviceName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        MicDevice = devices[i];
                        break;
                    }
                }

                if (MicDevice == null)
                {
                    MelonLogger.Warning("Could not find a microphone device containing '" + TargetDeviceName + "'. Will retry.");
                    return;
                }

                MicClip = Microphone.Start(MicDevice, true, MicLengthSec, SampleRate);
                MicStarted = MicClip != null;
                if (MicStarted)
                {
                    MelonLogger.Msg("Microphone capture started on '" + MicDevice + "' (" + SampleRate + " Hz, loop).");
                }
                else
                {
                    MelonLogger.Error("Microphone.Start returned null for '" + MicDevice + "'.");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Failed to start microphone capture: " + ex);
            }
        }

        public override void OnUpdate()
        {
            if (!MicStarted)
            {
                if (Time.unscaledTime >= NextScan)
                {
                    NextScan = Time.unscaledTime + 5f;
                    TryStartMicrophone();
                }
                return;
            }

            if (Time.unscaledTime < NextScan) return;
            NextScan = Time.unscaledTime + ScanInterval;
            RefreshRadioList();
        }

        internal void RefreshRadioList()
        {
            try
            {
                Radios.RemoveAll(r => r == null);

                radioscript[] found = UnityEngine.Object.FindObjectsOfType<radioscript>();
                if (found == null) return;
                for (int i = 0; i < found.Length; i++)
                {
                    radioscript r = found[i];
                    if (r != null && !Radios.Contains(r))
                    {
                        Radios.Add(r);
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Error scanning for radios: " + ex.Message);
            }
        }

        public override void OnLateUpdate()
        {
            if (!MicStarted || MicClip == null) return;

            int micPos = 0;
            try
            {
                micPos = Microphone.GetPosition(MicDevice);
            }
            catch
            {
                return;
            }
            if (micPos <= 0) return;

            for (int i = Radios.Count - 1; i >= 0; i--)
            {
                radioscript radio = Radios[i];
                if (radio == null)
                {
                    Radios.RemoveAt(i);
                    continue;
                }

                int id = radio.GetInstanceID();
                bool inSpotifyRange = radio.FR >= (TargetFreq - FreqTolerance) && radio.FR <= (TargetFreq + FreqTolerance);
                bool radioPoweredOn = radio.ON && radio.electronics != null && radio.electronics.output > mainscript.lightTurnOffValue;

                if (inSpotifyRange && radioPoweredOn)
                {
                    ApplySpotify(radio);
                    OverriddenRadioIds.Add(id);
                }
                else if (OverriddenRadioIds.Contains(id))
                {
                    RestoreRadio(radio);
                    OverriddenRadioIds.Remove(id);
                }
            }
        }

        internal void ApplySpotify(radioscript radio)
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

                if (main.clip != MicClip)
                {
                    main.clip = MicClip;
                    main.loop = true;
                }

                float vol = Mathf.Clamp01(radio.v);
                if (radio.electronics != null)
                {
                    vol *= Mathf.Clamp01(radio.electronics.output);
                }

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

        internal void RestoreRadio(radioscript radio)
        {
            try
            {
                AudioSource main = radio.SC;
                if (main != null && main.clip == MicClip)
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
                if (radio.SC2 != null && radio.ON && !radio.SC2.isPlaying)
                {
                    // SC2 will be managed by SetRadio; leave it alone.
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
                if (!string.IsNullOrEmpty(MicDevice))
                {
                    Microphone.End(MicDevice);
                }
            }
            catch { }

            try
            {
                for (int i = 0; i < Radios.Count; i++)
                {
                    if (Radios[i] != null)
                    {
                        RestoreRadio(Radios[i]);
                    }
                }
            }
            catch { }

            MicClip = null;
            MicStarted = false;
            Radios.Clear();
            OverriddenRadioIds.Clear();
            Instance = null;
        }

        internal static bool IsOverridden(radioscript radio)
        {
            if (radio == null) return false;
            SpotifyRadioMod inst = Instance;
            if (inst == null) return false;
            return inst.OverriddenRadioIds.Contains(radio.GetInstanceID());
        }

        internal static bool ShouldOverride(radioscript radio)
        {
            if (radio == null) return false;
            SpotifyRadioMod inst = Instance;
            if (inst == null || !inst.MicStarted || inst.MicClip == null) return false;
            // Only on FM 100.0 (99.8 - 100.2). amfm == true means AM mode in this game.
            bool isFm = !radio.amfm;
            bool inRange = radio.FR >= (TargetFreq - FreqTolerance) && radio.FR <= (TargetFreq + FreqTolerance);
            bool powered = radio.ON && radio.electronics != null && radio.electronics.output > mainscript.lightTurnOffValue;
            return isFm && inRange && powered;
        }
    }

    internal static class SpotifyRadioModPatches
    {
        // Skip the game's SetRadio() while we are overriding this radio.
        // This prevents the game from resetting SC.clip/time/volume back to the in-game station.
        public static bool SetRadioPrefix(radioscript __instance)
        {
            try
            {
                if (SpotifyRadioMod.ShouldOverride(__instance))
                {
                    // Mark as overridden so OnLateUpdate knows to manage it.
                    SpotifyRadioMod inst = SpotifyRadioMod.Instance;
                    if (inst != null)
                    {
                        inst.OverriddenRadioIds.Add(__instance.GetInstanceID());
                    }
                    return false; // skip original SetRadio
                }
            }
            catch
            {
                // If anything goes wrong, fall back to vanilla behavior.
            }
            return true;
        }
    }
}

