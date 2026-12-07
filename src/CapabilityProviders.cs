using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;

namespace xTaskForge;

#region Display Provider

public class DisplayProfile
{
    public string Name { get; set; } = "Default";
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public int RefreshRate { get; set; } = 60;
}

public static class DisplayProvider
{
    public static List<string> GetSupportedModes()
    {
        var modes = new List<string>();
        try
        {
            var dm = new NativeDisplayManager.DEVMODE();
            dm.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeDisplayManager.DEVMODE));
            int modeNum = 0;
            while (NativeDisplayManager.EnumDisplaySettings(null, modeNum, ref dm) != 0)
            {
                string modeStr = $"{dm.dmPelsWidth}x{dm.dmPelsHeight} @ {dm.dmDisplayFrequency}Hz ({dm.dmBitsPerPel}-bit)";
                if (!modes.Contains(modeStr))
                {
                    modes.Add(modeStr);
                }
                modeNum++;
            }
        }
        catch { }
        return modes;
    }

    public static (bool success, string message) ApplyResolution(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return (false, "Invalid resolution dimensions");

        bool ok = NativeDisplayManager.SetResolution(width, height);
        if (ok)
            return (true, $"Resolution changed to {width}x{height}");
        else
            return (false, $"Failed to change resolution to {width}x{height}");
    }

    public static (bool success, string message) ApplyProfile(DisplayProfile profile)
    {
        if (profile == null) return (false, "Null profile provided");
        return ApplyResolution(profile.Width, profile.Height);
    }
}

#endregion

#region HDR Provider

public static class HdrProvider
{
    public static (bool success, string message) ToggleHdr()
    {
        try
        {
            NativeDisplayManager.ToggleHdr();
            return (true, "HDR toggle key sequence triggered (Win+Alt+B)");
        }
        catch (Exception ex)
        {
            return (false, $"HDR toggle failed: {ex.Message}");
        }
    }
}

#endregion

#region Power Management Provider

public static class PowerProvider
{
    private static readonly HashSet<string> ActiveReasons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Lock = new();

    public static void PreventSleep(string reason)
    {
        lock (Lock)
        {
            if (string.IsNullOrWhiteSpace(reason)) reason = "General";
            ActiveReasons.Add(reason);
            PowerKeeper.KeepAwake();
        }
    }

    public static void ReleaseSleep(string reason)
    {
        lock (Lock)
        {
            if (string.IsNullOrWhiteSpace(reason)) reason = "General";
            ActiveReasons.Remove(reason);
            if (ActiveReasons.Count == 0)
            {
                PowerKeeper.RestoreSleep();
            }
        }
    }

    public static object GetStatus()
    {
        lock (Lock)
        {
            return new
            {
                isAwakeHeld = ActiveReasons.Count > 0,
                activeReasons = ActiveReasons.ToList()
            };
        }
    }
}

#endregion

#region Audio Provider

public static class AudioProvider
{
    public static List<AudioOutputDeviceInfo> ListDevices()
    {
        return NativeAudioDeviceManager.GetOutputDevices();
    }

    public static (bool success, string message) SetDefaultDevice(string deviceId)
    {
        var (success, error) = NativeAudioDeviceManager.SetDefaultAudioDevice(deviceId);
        if (success)
            return (true, $"Default audio device set to {deviceId}");
        return (false, error ?? "Failed to set default audio device");
    }

    public static (bool success, float volume, string? error) GetMasterVolume()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (dev != null)
            {
                float vol = dev.AudioEndpointVolume.MasterVolumeLevelScalar * 100f;
                return (true, vol, null);
            }
            return (false, 0f, "No default audio endpoint found");
        }
        catch (Exception ex)
        {
            return (false, 0f, ex.Message);
        }
    }

    public static (bool success, string message) SetMasterVolume(float levelPercent)
    {
        try
        {
            levelPercent = Math.Clamp(levelPercent, 0f, 100f);
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (dev != null)
            {
                dev.AudioEndpointVolume.MasterVolumeLevelScalar = levelPercent / 100f;
                return (true, $"Master volume set to {levelPercent:F0}%");
            }
            return (false, "No default audio endpoint found");
        }
        catch (Exception ex)
        {
            return (false, $"Failed to set master volume: {ex.Message}");
        }
    }

    public static (bool success, bool isMuted, string? error) GetMute()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (dev != null)
            {
                return (true, dev.AudioEndpointVolume.Mute, null);
            }
            return (false, false, "No default audio endpoint found");
        }
        catch (Exception ex)
        {
            return (false, false, ex.Message);
        }
    }

    public static (bool success, string message) SetMute(bool isMuted)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (dev != null)
            {
                dev.AudioEndpointVolume.Mute = isMuted;
                return (true, $"Audio mute state set to {isMuted}");
            }
            return (false, "No default audio endpoint found");
        }
        catch (Exception ex)
        {
            return (false, $"Failed to set mute: {ex.Message}");
        }
    }
}

#endregion

#region Picture-in-Picture Provider

public static class PipProvider
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TOPMOST = 0x8;
    private const uint LWA_ALPHA = 0x2;

    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int VK_LBUTTON = 0x01;

    private enum PipWindowState
    {
        Unknown,
        OpaqueNormal,
        HoverHidden
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private static readonly Dictionary<IntPtr, PipWindowState> _windowStates = new Dictionary<IntPtr, PipWindowState>();
    private static readonly Dictionary<IntPtr, bool> _originallyLayered = new Dictionary<IntPtr, bool>();
    private static readonly Dictionary<IntPtr, RECT> _lockedBounds = new Dictionary<IntPtr, RECT>();
    private static readonly Dictionary<IntPtr, DateTime> _lastUserInteractionUtc = new Dictionary<IntPtr, DateTime>();
    private static readonly TimeSpan UserResizeGracePeriod = TimeSpan.FromMilliseconds(750);
    private static readonly TimeSpan ReopenBoundsMemory = TimeSpan.FromSeconds(30);
    private static RECT? _lastLockedBounds;
    private static DateTime _lastLockedAtUtc = DateTime.MinValue;
    private static DateTime _lastEnumTime = DateTime.MinValue;
    private static List<IntPtr> _cachedPiPWindows = new List<IntPtr>();
    private static readonly string _pipEventLogPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "xTaskForge", "pip_events.log");

    private static void LogPipEvent(string msg)
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(_pipEventLogPath);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            if (System.IO.File.Exists(_pipEventLogPath) && new System.IO.FileInfo(_pipEventLogPath).Length > 262144)
            {
                System.IO.File.WriteAllText(_pipEventLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] [Log rotated]\r\n");
            }
            System.IO.File.AppendAllText(_pipEventLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}\r\n");
        }
        catch { }
    }

    private static string FormatRect(RECT r) => $"{r.Right - r.Left}x{r.Bottom - r.Top}@({r.Left},{r.Top})";

    public static bool IsTrackingActive => _hoverTrackingActive;

    public static List<IntPtr> GetOrRefreshPiPWindows()
    {
        double refreshIntervalMs = _cachedPiPWindows.Count == 0 ? 250 : 1000;
        if ((DateTime.UtcNow - _lastEnumTime).TotalMilliseconds > refreshIntervalMs)
        {
            _cachedPiPWindows = FindPiPWindows();
            _lastEnumTime = DateTime.UtcNow;
        }
        else
        {
            _cachedPiPWindows.RemoveAll(hWnd => !IsWindow(hWnd) || !IsWindowVisible(hWnd));
        }
        return _cachedPiPWindows;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    private static bool IsSmallTopmostWindow(IntPtr hWnd)
    {
        // A real PiP window is a small always-on-top popup. Never match full browser windows.
        if (!GetWindowRect(hWnd, out RECT r)) return false;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w <= 0 || h <= 0) return false;
        if ((GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0) return false;

        IntPtr hMon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
        if (hMon == IntPtr.Zero) return false;
        var mi = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(hMon, ref mi)) return false;

        int monW = mi.rcMonitor.Right - mi.rcMonitor.Left;
        int monH = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
        if (monW <= 0 || monH <= 0) return false;
        return w <= monW * 0.6 && h <= monH * 0.6;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static bool IsShellForeground()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var sb = new System.Text.StringBuilder(256);
        GetClassName(fg, sb, 256);
        string c = sb.ToString();
        return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "Windows.UI.Core.CoreWindow" ||
               c == "XamlExplorerHostIslandWindow" || c == "TopLevelWindowForOverflowXamlIsland" ||
               c == "NotifyIconOverflowWindow" || c == "Progman" || c == "WorkerW";
    }

    public static List<IntPtr> FindPiPWindows()
    {
        var found = new List<IntPtr>();
        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd)) return true;

            var titleSb = new System.Text.StringBuilder(256);
            GetWindowText(hWnd, titleSb, 256);
            string title = titleSb.ToString();

            var classSb = new System.Text.StringBuilder(256);
            GetClassName(hWnd, classSb, 256);
            string className = classSb.ToString();

            if (className.Equals("Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase) &&
                title.Equals("Picture in Picture", StringComparison.OrdinalIgnoreCase) &&
                (IsSmallTopmostWindow(hWnd) ||
                 (_lockedBounds.ContainsKey(hWnd) && (GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0)))
            {
                found.Add(hWnd);
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool IsWindowOpen(string titleQuery)
    {
        if (string.IsNullOrWhiteSpace(titleQuery)) return false;
        bool found = false;
        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            var sb = new System.Text.StringBuilder(256);
            GetWindowText(hWnd, sb, 256);
            string title = sb.ToString();
            if (!string.IsNullOrWhiteSpace(title) && title.Contains(titleQuery, StringComparison.OrdinalIgnoreCase))
            {
                found = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static System.Threading.Timer? _hoverTimer;
    private static bool _hoverTrackingActive = false;
    private static DateTime _pausedUntil = DateTime.MinValue;
    private static readonly object _lock = new object();

    public static bool IsPaused => DateTime.UtcNow < _pausedUntil;

    private static void ApplyHoverHidden(IntPtr hWnd, int hoverAlpha)
    {
        if (!IsWindow(hWnd)) return;

        int currentStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
        if (!_originallyLayered.ContainsKey(hWnd))
        {
            _originallyLayered[hWnd] = (currentStyle & WS_EX_LAYERED) != 0;
        }

        int newStyle = currentStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED;
        if (newStyle != currentStyle)
        {
            SetWindowLong(hWnd, GWL_EXSTYLE, newStyle);
        }

        byte targetAlpha = (byte)Math.Clamp(hoverAlpha, 0, 255);
        SetLayeredWindowAttributes(hWnd, 0, targetAlpha, LWA_ALPHA);
        _windowStates[hWnd] = PipWindowState.HoverHidden;
    }

    private static void RestoreWindowToNormal(IntPtr hWnd)
    {
        if (!IsWindow(hWnd))
        {
            _windowStates.Remove(hWnd);
            _originallyLayered.Remove(hWnd);
            _lockedBounds.Remove(hWnd);
            _lastUserInteractionUtc.Remove(hWnd);
            return;
        }

        bool wasOriginallyLayered = _originallyLayered.TryGetValue(hWnd, out bool orig) && orig;
        int currentStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
        bool isCurrentlyLayered = (currentStyle & WS_EX_LAYERED) != 0;
        int newStyle = currentStyle & ~WS_EX_TRANSPARENT;

        if (!wasOriginallyLayered)
        {
            if (isCurrentlyLayered)
            {
                SetLayeredWindowAttributes(hWnd, 0, 255, LWA_ALPHA);
            }
            newStyle &= ~WS_EX_LAYERED;
        }
        else if (isCurrentlyLayered)
        {
            SetLayeredWindowAttributes(hWnd, 0, 255, LWA_ALPHA);
        }

        if (newStyle != currentStyle)
        {
            SetWindowLong(hWnd, GWL_EXSTYLE, newStyle);
            // Notify DWM/Chromium that extended frame styles changed so DirectComposition
            // rendering and non-client resize borders are cleanly restored.
            SetWindowPos(hWnd, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
    }

    private static bool RectsEqual(RECT a, RECT b) =>
        a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    private static void EnforceOrUpdateLockedBounds(IntPtr hWnd, ref RECT rect, bool allowUserUpdate, DateTime nowUtc)
    {
        if (!_lockedBounds.TryGetValue(hWnd, out RECT locked))
        {
            // If a PiP window disappeared briefly (e.g. Chrome hid/recreated it on connection drop)
            // within ReopenBoundsMemory, restore the previously locked bounds instead of accepting a grown size.
            if (_lastLockedBounds.HasValue && (nowUtc - _lastLockedAtUtc) <= ReopenBoundsMemory)
            {
                locked = _lastLockedBounds.Value;
                _lockedBounds[hWnd] = locked;
                LogPipEvent($"REOPEN_LOCK hWnd=0x{hWnd.ToInt64():X} cur={FormatRect(rect)} -> restored={FormatRect(locked)}");
            }
            else
            {
                _lockedBounds[hWnd] = rect;
                _lastLockedBounds = rect;
                _lastLockedAtUtc = nowUtc;
                LogPipEvent($"LOCK_INIT hWnd=0x{hWnd.ToInt64():X} bounds={FormatRect(rect)}");
                return;
            }
        }

        if (allowUserUpdate)
        {
            if (!RectsEqual(rect, locked))
            {
                LogPipEvent($"USER_UPDATE hWnd=0x{hWnd.ToInt64():X} {FormatRect(locked)} -> {FormatRect(rect)}");
            }
            _lockedBounds[hWnd] = rect;
            _lastLockedBounds = rect;
            _lastLockedAtUtc = nowUtc;
            _lastUserInteractionUtc[hWnd] = nowUtc;
            return;
        }

        if (_lastUserInteractionUtc.TryGetValue(hWnd, out var lastInteraction) &&
            (nowUtc - lastInteraction) <= UserResizeGracePeriod)
        {
            _lockedBounds[hWnd] = rect;
            _lastLockedBounds = rect;
            _lastLockedAtUtc = nowUtc;
            return;
        }

        _lastLockedBounds = locked;
        _lastLockedAtUtc = nowUtc;

        if (!RectsEqual(rect, locked))
        {
            int lockedW = locked.Right - locked.Left;
            int lockedH = locked.Bottom - locked.Top;
            if (lockedW > 0 && lockedH > 0)
            {
                RECT before = rect;
                bool ok = SetWindowPos(hWnd, IntPtr.Zero, locked.Left, locked.Top, lockedW, lockedH,
                    SWP_NOZORDER | SWP_NOACTIVATE);
                int err = ok ? 0 : System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                RECT refreshed = rect;
                if (GetWindowRect(hWnd, out RECT rAfter))
                {
                    refreshed = rAfter;
                    rect = rAfter;
                }
                LogPipEvent($"ENFORCE hWnd=0x{hWnd.ToInt64():X} drifted={FormatRect(before)} target={FormatRect(locked)} after={FormatRect(refreshed)} ok={ok} err={err}");
            }
        }
    }

    private static HashSet<IntPtr> CollectAllKnownPiPWindows()
    {
        var all = new HashSet<IntPtr>();
        try
        {
            foreach (var hWnd in FindPiPWindows())
                all.Add(hWnd);
        }
        catch { }

        foreach (var hWnd in _originallyLayered.Keys)
            all.Add(hWnd);
        foreach (var hWnd in _windowStates.Keys)
            all.Add(hWnd);

        return all;
    }

    public static (bool success, string message) ToggleClickThrough(int hoverAlpha = 0)
    {
        lock (_lock)
        {
            _hoverTrackingActive = !_hoverTrackingActive;
            _pausedUntil = DateTime.MinValue;

            if (_hoverTrackingActive)
            {
                _windowStates.Clear();
                _lockedBounds.Clear();
                _lastUserInteractionUtc.Clear();
                _lastLockedBounds = null;
                _lastLockedAtUtc = DateTime.MinValue;
                _cachedPiPWindows.Clear();
                _lastEnumTime = DateTime.MinValue;
                LogPipEvent("TRACKING_STARTED (Startup)");
                _hoverTimer ??= new System.Threading.Timer(_ => CheckHoverState(hoverAlpha), null, 0, 50);
                return (true, "PiP Cursor Tracking started: Hover -> Hide & Pass Clicks, Off-Hover -> Show Video.");
            }
            else
            {
                RestoreAllWindowsAndShutdown();
                return (true, "PiP Cursor Tracking stopped (Restored fully opaque).");
            }
        }
    }

    public static (bool success, string message) PauseClickThrough(int seconds = 10)
    {
        if (seconds <= 0) seconds = 10;
        lock (_lock)
        {
            _pausedUntil = DateTime.UtcNow.AddSeconds(seconds);
            _cachedPiPWindows.Clear();
            _lastEnumTime = DateTime.MinValue;

            try
            {
                foreach (var hWnd in CollectAllKnownPiPWindows())
                {
                    RestoreWindowToNormal(hWnd);
                    if (IsWindow(hWnd))
                        _windowStates[hWnd] = PipWindowState.OpaqueNormal;
                }
            }
            catch { }
        }
        return (true, $"PiP Click-Through paused for {seconds} seconds.");
    }

    public static (bool success, string message) ResumeClickThrough()
    {
        lock (_lock)
        {
            _pausedUntil = DateTime.MinValue;
        }
        return (true, "PiP Click-Through resumed.");
    }

    public static bool HasActivePiPWindow() => FindPiPWindows().Count > 0;

    public static void StartHoverTracking(int hoverAlpha = 0)
    {
        lock (_lock)
        {
            if (!_hoverTrackingActive)
            {
                _hoverTrackingActive = true;
                _windowStates.Clear();
                _lockedBounds.Clear();
                _lastUserInteractionUtc.Clear();
                _lastLockedBounds = null;
                _lastLockedAtUtc = DateTime.MinValue;
                _cachedPiPWindows.Clear();
                _lastEnumTime = DateTime.MinValue;
                LogPipEvent("TRACKING_STARTED (Startup)");
                _hoverTimer ??= new System.Threading.Timer(_ => CheckHoverState(hoverAlpha), null, 0, 50);
            }
        }
    }

    public static void RestoreAllWindowsAndShutdown()
    {
        lock (_lock)
        {
            _hoverTrackingActive = false;
            _pausedUntil = DateTime.MinValue;
            _hoverTimer?.Dispose();
            _hoverTimer = null;
            _cachedPiPWindows.Clear();

            try
            {
                foreach (var hWnd in CollectAllKnownPiPWindows())
                {
                    RestoreWindowToNormal(hWnd);
                }
            }
            catch { }

            _windowStates.Clear();
            _originallyLayered.Clear();
            _lockedBounds.Clear();
            _lastUserInteractionUtc.Clear();
            _lastLockedBounds = null;
            _lastLockedAtUtc = DateTime.MinValue;
            LogPipEvent("TRACKING_STOPPED");
        }
    }

    private static void CheckHoverState(int hoverAlpha)
    {
        if (!System.Threading.Monitor.TryEnter(_lock))
            return;

        try
        {
            if (!_hoverTrackingActive) return;

            var windows = GetOrRefreshPiPWindows();
            var activeSet = new HashSet<IntPtr>(windows);

            // Restore any previously modified window that is no longer in the active PiP list
            // (e.g., if Chrome closed it) so it never gets orphaned.
            if (_originallyLayered.Count > 0 || _lockedBounds.Count > 0)
            {
                var orphaned = new HashSet<IntPtr>();
                foreach (var hWnd in _originallyLayered.Keys)
                {
                    if (!activeSet.Contains(hWnd))
                        orphaned.Add(hWnd);
                }
                foreach (var hWnd in _lockedBounds.Keys)
                {
                    if (!activeSet.Contains(hWnd))
                        orphaned.Add(hWnd);
                }
                foreach (var hWnd in orphaned)
                {
                    LogPipEvent($"ORPHANED hWnd=0x{hWnd.ToInt64():X} isWin={IsWindow(hWnd)} vis={IsWindowVisible(hWnd)}");
                    RestoreWindowToNormal(hWnd);
                    _windowStates.Remove(hWnd);
                    _originallyLayered.Remove(hWnd);
                    _lockedBounds.Remove(hWnd);
                    _lastUserInteractionUtc.Remove(hWnd);
                }
            }

            if (windows.Count == 0) return;

            DateTime nowUtc = DateTime.UtcNow;
            bool paused = IsPaused;
            bool shellForeground = IsShellForeground();

            if (paused || shellForeground)
            {
                foreach (var hWnd in windows)
                {
                    if (!IsWindow(hWnd)) continue;
                    if (GetWindowRect(hWnd, out RECT rect))
                    {
                        // While paused, allow the user to freely resize/move the PiP window and save the new bounds.
                        // When only the taskbar/desktop is foreground, still protect against involuntary Chrome growth.
                        EnforceOrUpdateLockedBounds(hWnd, ref rect, allowUserUpdate: paused, nowUtc);
                    }
                    if (_windowStates.TryGetValue(hWnd, out var state) && state == PipWindowState.HoverHidden)
                    {
                        RestoreWindowToNormal(hWnd);
                        _windowStates[hWnd] = PipWindowState.OpaqueNormal;
                    }
                }
                return;
            }

            IntPtr fgWindow = GetForegroundWindow();
            bool leftMouseDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
            bool hasCursor = GetCursorPos(out POINT pt);

            foreach (var hWnd in windows)
            {
                if (!IsWindow(hWnd) || !GetWindowRect(hWnd, out RECT rect)) continue;

                // Always enforce locked bounds first — even if GetCursorPos fails (e.g. locked screen / UAC),
                // Chrome must not be allowed to grow the PiP window on reconnects or resolution changes.
                bool userActivelyResizing = fgWindow == hWnd && leftMouseDown;
                EnforceOrUpdateLockedBounds(hWnd, ref rect, allowUserUpdate: userActivelyResizing, nowUtc);

                if (!hasCursor) continue;

                bool isMouseOver = pt.X >= rect.Left && pt.X <= rect.Right &&
                                   pt.Y >= rect.Top && pt.Y <= rect.Bottom;

                PipWindowState targetState = isMouseOver ? PipWindowState.HoverHidden : PipWindowState.OpaqueNormal;

                if (_windowStates.TryGetValue(hWnd, out var currentState))
                {
                    if (currentState == targetState) continue;
                }
                else if (targetState == PipWindowState.OpaqueNormal)
                {
                    // Newly seen PiP window with cursor outside it: leave native Win32 styles completely untouched.
                    _windowStates[hWnd] = PipWindowState.OpaqueNormal;
                    continue;
                }

                switch (targetState)
                {
                    case PipWindowState.HoverHidden:
                        // Do not hide the PiP window while the user is actively dragging/resizing it.
                        if (fgWindow == hWnd && leftMouseDown)
                            continue;
                        ApplyHoverHidden(hWnd, hoverAlpha);
                        break;

                    case PipWindowState.OpaqueNormal:
                        RestoreWindowToNormal(hWnd);
                        _windowStates[hWnd] = PipWindowState.OpaqueNormal;
                        if (GetWindowRect(hWnd, out RECT postRestoreRect))
                        {
                            EnforceOrUpdateLockedBounds(hWnd, ref postRestoreRect, allowUserUpdate: false, nowUtc);
                        }
                        break;
                }
            }
        }
        catch { }
        finally
        {
            System.Threading.Monitor.Exit(_lock);
        }
    }
}

#endregion

