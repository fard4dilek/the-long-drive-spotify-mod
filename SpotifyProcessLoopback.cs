// Made by fard4dilek
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using MelonLoader;

namespace SpotifyRadioMod
{
    /// <summary>
    /// Managed wrapper for the bundled native WASAPI process-specific loopback helper.
    /// The native library implements an FTM-aggregating IActivateAudioInterfaceCompletionHandler
    /// (required by Windows) and captures only the target process's audio to a ring buffer.
    /// Capture is read-only: Spotify continues playing normally to the user's speakers.
    /// </summary>
    internal sealed class SpotifyProcessLoopback : IDisposable
    {
        internal const string NativeFileName = "SpotifyLoopbackNative.dll";
        private const string ResourceName = "SpotifyRadioMod.SpotifyLoopbackNative.dll";
        internal const int CaptureSampleRate = 44100;

        private static bool _nativeLoaded;
        private static readonly object LoadLock = new object();

        private bool _running;
        private int _targetPid;

        public bool IsRunning
        {
            get { return _running; }
        }

        public int TargetProcessId
        {
            get { return _targetPid; }
        }

        public int SampleRate
        {
            get { return CaptureSampleRate; }
        }

        public static bool EnsureNativeLoaded()
        {
            lock (LoadLock)
            {
                if (_nativeLoaded) return true;
                try
                {
                    string assemblyPath = typeof(SpotifyProcessLoopback).Assembly.Location;
                    string nativePath = Path.Combine(Path.GetDirectoryName(assemblyPath), NativeFileName);

                    using (Stream resource = typeof(SpotifyProcessLoopback).Assembly.GetManifestResourceStream(ResourceName))
                    {
                        if (resource == null)
                        {
                            MelonLogger.Error("Embedded native loopback library not found: " + ResourceName);
                            return false;
                        }

                        byte[] bytes = new byte[resource.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = resource.Read(bytes, read, bytes.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        if (read != bytes.Length || !File.Exists(nativePath) ||
                            new FileInfo(nativePath).Length != bytes.Length)
                        {
                            File.WriteAllBytes(nativePath, bytes);
                        }
                    }

                    IntPtr module = NativeMethods.LoadLibrary(nativePath);
                    if (module == IntPtr.Zero)
                    {
                        MelonLogger.Error("Failed to load " + nativePath + " (Win32 error " + Marshal.GetLastWin32Error() + ").");
                        return false;
                    }

                    _nativeLoaded = true;
                    MelonLogger.Msg("Loaded WASAPI native loopback helper (" + NativeFileName + ").");
                    return true;
                }
                catch (Exception ex)
                {
                    MelonLogger.Error("Failed to initialize native loopback helper: " + ex);
                    return false;
                }
            }
        }

        public bool Start(int processId)
        {
            Stop();
            if (!EnsureNativeLoaded()) return false;

            try
            {
                int hr = NativeMethods.SRL_Start((uint)processId, CaptureSampleRate);
                if (hr < 0)
                {
                    MelonLogger.Error(string.Format(
                        "WASAPI process-loopback activation failed (HRESULT 0x{0:X8}). Requires Windows 10 build 20348+ / Windows 11.",
                        hr));
                    return false;
                }

                _running = true;
                _targetPid = processId;
                MelonLogger.Msg("WASAPI process loopback active (PID " + processId + ", 44.1 kHz stereo -> mono).");
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error("Spotify process loopback setup failed: " + ex);
                Stop();
                return false;
            }
        }

        /// <summary>Consumes mono float samples from the native ring buffer; returns samples written.</summary>
        public int Read(float[] destination, int offset, int count)
        {
            if (!_running || destination == null || count <= 0) return 0;
            if (offset == 0)
            {
                return NativeMethods.SRL_Read(destination, count);
            }
            float[] temp = new float[count];
            int n = NativeMethods.SRL_Read(temp, count);
            if (n > 0) Array.Copy(temp, 0, destination, offset, n);
            return n;
        }

        public void Stop()
        {
            if (!_nativeLoaded) return;
            try
            {
                NativeMethods.SRL_Stop();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Error stopping WASAPI loopback: " + ex.Message);
            }
            _running = false;
            _targetPid = 0;
        }

        public static int SetProcessVolume(int processId, float level)
        {
            if (!EnsureNativeLoaded()) return unchecked((int)0x80004005);
            return NativeMethods.SRL_SetProcessVolume((uint)processId, level);
        }

        public static void RestoreProcessVolume(int processId)
        {
            if (!_nativeLoaded) return;
            NativeMethods.SRL_RestoreProcessVolume((uint)processId);
        }

        public static void RestoreAllVolumes()
        {
            if (!_nativeLoaded) return;
            NativeMethods.SRL_RestoreAllVolumes();
        }

        public void Dispose()
        {
            Stop();
        }

        private static class NativeMethods
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern IntPtr LoadLibrary(string lpFileName);

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int SRL_Start(uint targetPid, int sampleRate);

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern void SRL_Stop();

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int SRL_Read([Out] float[] destination, int count);

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int SRL_SetProcessVolume(uint targetPid, float level);

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern void SRL_RestoreProcessVolume(uint targetPid);

            [DllImport("SpotifyLoopbackNative.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern void SRL_RestoreAllVolumes();
        }
    }
}
