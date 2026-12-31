// Made by fard4dilek
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MelonLoader;

namespace SpotifyRadioMod
{
    /// <summary>
    /// Sends a non-toggling "Play" media command directly to the Spotify window when the
    /// in-game radio is tuned to the Spotify frequency. Does not modify Spotify settings
    /// or Windows audio devices; if Spotify is already playing it simply continues.
    /// </summary>
    internal static class SpotifyMediaControl
    {
        private const uint WmAppCommand = 0x0319;
        private const int AppCommandMediaPlay = 46; // 0x002E (play only, never pauses)

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public static bool TryPlay(string processName)
        {
            IntPtr hwnd = FindSpotifyWindow(processName);
            if (hwnd == IntPtr.Zero)
            {
                MelonLogger.Warning("No Spotify window found; start Spotify to auto-resume the last playlist.");
                return false;
            }

            IntPtr lParam = (IntPtr)(AppCommandMediaPlay << 16);
            bool ok = PostMessage(hwnd, WmAppCommand, IntPtr.Zero, lParam);
            if (ok)
            {
                MelonLogger.Msg("Sent APPCOMMAND_MEDIA_PLAY to Spotify (will resume the last played playlist).");
            }
            return ok;
        }

        private static IntPtr FindSpotifyWindow(string processName)
        {
            Process[] processes = Process.GetProcessesByName(processName);
            if (processes == null || processes.Length == 0) return IntPtr.Zero;

            var pids = new System.Collections.Generic.HashSet<uint>();
            for (int i = 0; i < processes.Length; i++)
            {
                try { pids.Add((uint)processes[i].Id); } catch { }
            }
            if (pids.Count == 0) return IntPtr.Zero;

            IntPtr result = IntPtr.Zero;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pids.Contains(pid) && IsWindowVisible(hWnd))
                {
                    result = hWnd;
                    return false; // stop enumerating
                }
                return true;
            }, IntPtr.Zero);

            return result;
        }
    }
}
