using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace DesktopIconToggle
{
    internal static class Program
    {
        private const string AppName = "DesktopIconToggle";
        private const string WindowClassName = "DesktopIconToggleHiddenWindow";
        private const string RippleClassName = "DesktopIconToggleRippleOverlay";
        private const string MutexName = @"Local\DesktopIconToggle_SingleInstance_v1";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsKeyPath = @"Software\DesktopIconToggle";

        // Window messages
        private const uint WM_NULL = 0x0000;
        private const uint WM_DESTROY = 0x0002;
        private const uint WM_CLOSE = 0x0010;
        private const uint WM_QUERYENDSESSION = 0x0011;
        private const uint WM_ENDSESSION = 0x0016;
        private const uint WM_NCHITTEST = 0x0084;
        private const uint WM_TIMER = 0x0113;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_APP = 0x8000;
        private const uint WM_TRAYICON = WM_APP + 1;
        private const uint WM_APP_LBUTTONDOWN = WM_APP + 2;
        private const uint WM_APP_LBUTTONUP = WM_APP + 3;

        private static readonly IntPtr HTTRANSPARENT = (IntPtr)(-1);

        // Timers (all stopped when idle -> 0% idle CPU)
        private static readonly IntPtr TIMER_CHECK_HIDE = (IntPtr)1;
        private static readonly IntPtr TIMER_TRIM_MEMORY = (IntPtr)2;
        private static readonly IntPtr TIMER_ANIM = (IntPtr)3;
        private static readonly IntPtr TIMER_INACTIVITY = (IntPtr)4;

        // Hooks & WinEvents
        private const int WH_MOUSE_LL = 14;
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        // ShowWindow & ListView
        private const int SW_HIDE = 0;
        private const int SW_SHOW = 5;
        private const uint LVM_GETSELECTEDCOUNT = 0x1032;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint GA_ROOT = 2;

        // Extended window styles & layering
        private const int GWL_EXSTYLE = -20;
        private const uint WS_POPUP = 0x80000000;
        private const uint WS_EX_TOPMOST = 0x00000008;
        private const uint WS_EX_TRANSPARENT = 0x00000020;
        private const uint WS_EX_TOOLWINDOW = 0x00000080;
        private const uint WS_EX_LAYERED = 0x00080000;
        private const uint WS_EX_NOACTIVATE = 0x08000000;
        private const uint LWA_ALPHA = 0x00000002;
        private const uint ULW_ALPHA = 0x00000002;
        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_TOPMOST = (IntPtr)(-1);

        // DWM, DPI & Fullscreen notification states
        private const uint DWMWA_CLOAKED = 14;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;
        private const int QUNS_BUSY = 2;
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        private const int QUNS_PRESENTATION_MODE = 4;

        // Tray icon
        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;
        private const uint TRAY_ICON_ID = 1;

        // Context menu flags & command IDs
        private const uint MF_STRING = 0x00000000;
        private const uint MF_POPUP = 0x00000010;
        private const uint MF_SEPARATOR = 0x00000800;
        private const uint MF_CHECKED = 0x00000008;
        private const uint MF_UNCHECKED = 0x00000000;
        private const uint TPM_LEFTALIGN = 0x0000;
        private const uint TPM_BOTTOMALIGN = 0x0020;
        private const uint TPM_RIGHTBUTTON = 0x0002;
        private const uint TPM_NONOTIFY = 0x0080;
        private const uint TPM_RETURNCMD = 0x0100;

        private const uint IDM_TOGGLE_ENABLED = 1001;
        private const uint IDM_TOGGLE_HIDE_ON_SWITCH = 1002;
        private const uint IDM_TOGGLE_ANIMATIONS = 1003;
        private const uint IDM_TOGGLE_RIPPLE_EVERYWHERE = 1004;
        private const uint IDM_TOGGLE_GAME_MODE = 1005;
        private const uint IDM_TOGGLE_NOW = 1006;
        private const uint IDM_TOGGLE_AUTOSTART = 1007;
        private const uint IDM_EXIT = 1008;

        private const uint IDM_THEME_LIQUID_GLASS = 1100;
        private const uint IDM_THEME_WIN_ACCENT = 1101;
        private const uint IDM_THEME_MINIMAL_DOT = 1102;

        private const uint IDM_IDLE_OFF = 1200;
        private const uint IDM_IDLE_5S = 1205;
        private const uint IDM_IDLE_10S = 1210;
        private const uint IDM_IDLE_15S = 1215;
        private const uint IDM_IDLE_30S = 1230;

        // Virtual keys
        private const int VK_LBUTTON = 0x01;
        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;

        // Drag threshold in physical pixels
        private const int DragThresholdPx = 8;

        // Icon loading
        private const uint IMAGE_ICON = 1;
        private const uint LR_DEFAULTCOLOR = 0x00000000;
        private const uint LR_SHARED = 0x00008000;
        private const int SM_CXSMICON = 49;
        private const int SM_CYSMICON = 50;

        // Animation timings & pool size
        private const int RipplePoolSize = 3;
        private const int RippleBaseDipSize = 116;
        private const double IconShowDurationSec = 0.23;
        private const double IconHideDurationSec = 0.16;
        private const double RipplePressDurationSec = 0.13;
        private const double RippleReleaseBloomSec = 0.39;
        private const double RippleReleaseTapSec = 0.31;
        private const double RippleCancelDurationSec = 0.14;

        private enum RippleStyle
        {
            Bloom, // Expanding Apple glass bloom (when revealing icons)
            Tap    // Crisp Apple glass tap pulse (desktop click / hide / global)
        }

        private enum RippleTheme
        {
            LiquidGlass = 0,
            WindowsAccent = 1,
            MinimalDot = 2
        }

        private enum RipplePhase
        {
            Idle = 0,
            PressHold = 1,
            Expanding = 2,
            Cancelling = 3
        }

        private sealed class RippleSlot
        {
            public IntPtr HWnd;
            public IntPtr MemDC;
            public IntPtr DibBitmap;
            public IntPtr DibOldBitmap;
            public IntPtr DibBitsPtr;
            public int DibSize;
            public int[] PixelBuf;

            public bool Visible;
            public RipplePhase Phase;
            public RippleStyle Style;
            public RippleTheme Theme;
            public double AccentR;
            public double AccentG;
            public double AccentB;

            public int CenterX;
            public int CenterY;
            public double DpiScale;
            public long PhaseStartTick;
            public long CreatedTick;
            public double Duration;
            public bool PressSettled;
            public double PressProgress; // 0..1 at moment of release/cancel
        }

        // Keep static references to delegates so GC never collects them
        private static WndProc _wndProcDelegate;
        private static WndProc _rippleWndProcDelegate;
        private static LowLevelMouseProc _mouseHookDelegate;
        private static WinEventDelegate _winEventDelegate;

        private static IntPtr _hWnd = IntPtr.Zero;
        private static IntPtr _hMouseHook = IntPtr.Zero;
        private static IntPtr _hWinEventHook = IntPtr.Zero;
        private static IntPtr _hTrayIconActive = IntPtr.Zero;
        private static IntPtr _hTrayIconPaused = IntPtr.Zero;
        private static bool _ownsActiveIcon = false;
        private static bool _ownsPausedIcon = false;
        private static bool _trayAdded = false;
        private static uint _wmTaskbarCreated = 0;
        private static uint _currentPid = 0;

        // Cached desktop handles (automatically refreshed if Explorer restarts)
        private static IntPtr _hProgman = IntPtr.Zero;
        private static IntPtr _hDesktopHost = IntPtr.Zero;
        private static IntPtr _hDefView = IntPtr.Zero;
        private static IntPtr _hListView = IntPtr.Zero;

        // Persistent feature settings
        private static bool _enabled = true;
        private static bool _hideOnWindowSwitch = true;
        private static bool _animationsEnabled = true;
        private static bool _rippleEverywhere = false;
        private static bool _gameModeAutoSuppress = true;
        private static RippleTheme _rippleTheme = RippleTheme.LiquidGlass;
        private static int _inactivityHideSeconds = 0;

        // Click tracking state
        private static bool _downOnDesktop = false;
        private static bool _ignoreNextUp = false;
        private static bool _suppressClickHide = false;
        private static int _downX = 0;
        private static int _downY = 0;
        private static int _activePressSlot = -1;

        // High-res animation loop state
        private static long _qpcFreq = 1;
        private static bool _animTimerRunning = false;
        private static bool _highResTimerActive = false;

        // Icon fade animation state
        private static bool _iconAnimActive = false;
        private static bool _targetIconsVisible = false;
        private static bool _listViewLayeredByUs = false;
        private static double _iconAlphaCurrent = 1.0;
        private static double _iconAlphaStart = 1.0;
        private static double _iconAlphaTarget = 1.0;
        private static long _iconAnimStartTick = 0;
        private static double _iconAnimDuration = IconShowDurationSec;

        // Concurrent ripple pool (3 overlapping click ripples)
        private static readonly RippleSlot[] _ripplePool = new RippleSlot[RipplePoolSize];

        // Reusable StringBuilder for class name lookups (zero allocations on clicks)
        private static readonly StringBuilder _classNameBuf = new StringBuilder(128);

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                    return;

                EnableDpiAwareness();
                _currentPid = GetCurrentProcessId();
                QueryPerformanceFrequency(out _qpcFreq);
                if (_qpcFreq <= 0) _qpcFreq = 1;

                LoadSettings();

                try
                {
                    if (!CreateHiddenWindow())
                        return;

                    CreateRipplePoolWindows();

                    _wmTaskbarCreated = RegisterWindowMessage("TaskbarCreated");

                    LoadTrayIcons();
                    AddOrUpdateTrayIcon(false);

                    // Install lightweight event-driven hooks
                    _mouseHookDelegate = MouseHookCallback;
                    _hMouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseHookDelegate, GetModuleHandle(null), 0);

                    _winEventDelegate = WinEventCallback;
                    _hWinEventHook = SetWinEventHook(
                        EVENT_SYSTEM_FOREGROUND,
                        EVENT_SYSTEM_FOREGROUND,
                        IntPtr.Zero,
                        _winEventDelegate,
                        0,
                        0,
                        WINEVENT_OUTOFCONTEXT);

                    // Apply startup visibility state
                    RefreshDesktopHandles();
                    if (_enabled)
                        SetDesktopIconsVisible(false, false);

                    // One-shot memory trim shortly after startup
                    SetTimer(_hWnd, TIMER_TRIM_MEMORY, 1000, IntPtr.Zero);

                    // Standard zero-CPU message loop
                    MSG msg;
                    while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                }
                finally
                {
                    Cleanup();
                }

                GC.KeepAlive(mutex);
            }
        }

        private static void EnableDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (IntPtr)(-4)
                if (!SetProcessDpiAwarenessContext((IntPtr)(-4)))
                    SetProcessDPIAware();
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        #region Persistent Settings (Registry HKCU\Software\DesktopIconToggle)

        private static void LoadSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
                {
                    if (key == null)
                        return;

                    _enabled = ReadBoolSetting(key, "Enabled", true);
                    _hideOnWindowSwitch = ReadBoolSetting(key, "HideOnWindowSwitch", true);
                    _animationsEnabled = ReadBoolSetting(key, "AnimationsEnabled", true);
                    _rippleEverywhere = ReadBoolSetting(key, "RippleEverywhere", false);
                    _gameModeAutoSuppress = ReadBoolSetting(key, "GameModeAutoSuppress", true);

                    int themeVal = ReadIntSetting(key, "RippleTheme", 0);
                    if (themeVal >= 0 && themeVal <= 2)
                        _rippleTheme = (RippleTheme)themeVal;

                    int idleVal = ReadIntSetting(key, "InactivityHideSeconds", 0);
                    if (idleVal == 0 || idleVal == 5 || idleVal == 10 || idleVal == 15 || idleVal == 30)
                        _inactivityHideSeconds = idleVal;
                }
            }
            catch
            {
            }
        }

        private static void SaveSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
                {
                    if (key == null)
                        return;

                    key.SetValue("Enabled", _enabled ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("HideOnWindowSwitch", _hideOnWindowSwitch ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("AnimationsEnabled", _animationsEnabled ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("RippleEverywhere", _rippleEverywhere ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("GameModeAutoSuppress", _gameModeAutoSuppress ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("RippleTheme", (int)_rippleTheme, RegistryValueKind.DWord);
                    key.SetValue("InactivityHideSeconds", _inactivityHideSeconds, RegistryValueKind.DWord);
                }
            }
            catch
            {
            }
        }

        private static bool ReadBoolSetting(RegistryKey key, string name, bool defaultVal)
        {
            object val = key.GetValue(name);
            if (val is int)
                return ((int)val) != 0;
            return defaultVal;
        }

        private static int ReadIntSetting(RegistryKey key, string name, int defaultVal)
        {
            object val = key.GetValue(name);
            if (val is int)
                return (int)val;
            return defaultVal;
        }

        #endregion

        #region Windows & Tray Icons

        private static bool CreateHiddenWindow()
        {
            _wndProcDelegate = WindowProc;
            IntPtr hInstance = GetModuleHandle(null);

            WNDCLASSEX wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX)),
                lpfnWndProc = _wndProcDelegate,
                hInstance = hInstance,
                lpszClassName = WindowClassName
            };

            if (RegisterClassEx(ref wc) == 0)
                return false;

            // Hidden top-level tool window (NOT HWND_MESSAGE) so we receive TaskbarCreated & WM_ENDSESSION
            _hWnd = CreateWindowEx(
                WS_EX_TOOLWINDOW,
                WindowClassName,
                AppName,
                0,
                0, 0, 0, 0,
                IntPtr.Zero,
                IntPtr.Zero,
                hInstance,
                IntPtr.Zero);

            return _hWnd != IntPtr.Zero;
        }

        private static void CreateRipplePoolWindows()
        {
            _rippleWndProcDelegate = RippleWindowProc;
            IntPtr hInstance = GetModuleHandle(null);

            WNDCLASSEX wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX)),
                lpfnWndProc = _rippleWndProcDelegate,
                hInstance = hInstance,
                lpszClassName = RippleClassName
            };

            if (RegisterClassEx(ref wc) == 0)
                return;

            for (int i = 0; i < RipplePoolSize; i++)
            {
                RippleSlot slot = new RippleSlot();
                slot.HWnd = CreateWindowEx(
                    WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
                    RippleClassName,
                    "",
                    WS_POPUP,
                    0, 0, 1, 1,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    hInstance,
                    IntPtr.Zero);
                _ripplePool[i] = slot;
            }
        }

        private static IntPtr RippleWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_NCHITTEST)
                return HTTRANSPARENT;

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private static void LoadTrayIcons()
        {
            IntPtr hInstance = GetModuleHandle(null);
            int cx = GetSystemMetrics(SM_CXSMICON);
            int cy = GetSystemMetrics(SM_CYSMICON);
            if (cx <= 0) cx = 16;
            if (cy <= 0) cy = 16;

            // Active icon embedded via /win32icon at resource ID 32512
            _hTrayIconActive = LoadImage(hInstance, (IntPtr)32512, IMAGE_ICON, cx, cy, LR_DEFAULTCOLOR);
            if (_hTrayIconActive != IntPtr.Zero)
            {
                _ownsActiveIcon = true;
            }
            else
            {
                _hTrayIconActive = LoadImage(IntPtr.Zero, (IntPtr)32512, IMAGE_ICON, cx, cy, LR_SHARED);
                _ownsActiveIcon = false;
            }

            // Paused icon embedded via /resource:app_paused.ico,paused.ico
            _hTrayIconPaused = LoadIconFromEmbeddedIco("paused.ico", cx, cy);
            if (_hTrayIconPaused != IntPtr.Zero)
            {
                _ownsPausedIcon = true;
            }
            else
            {
                _hTrayIconPaused = _hTrayIconActive;
                _ownsPausedIcon = false;
            }
        }

        private static IntPtr LoadIconFromEmbeddedIco(string resourceName, int desiredW, int desiredH)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null || stream.Length < 22)
                        return IntPtr.Zero;

                    byte[] data = new byte[stream.Length];
                    int read = 0;
                    while (read < data.Length)
                    {
                        int n = stream.Read(data, read, data.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }

                    int count = BitConverter.ToUInt16(data, 4);
                    if (count <= 0 || 6 + count * 16 > data.Length)
                        return IntPtr.Zero;

                    int bestOffset = -1;
                    int bestSize = 0;
                    int bestScore = int.MaxValue;

                    for (int i = 0; i < count; i++)
                    {
                        int entryPos = 6 + i * 16;
                        int w = data[entryPos];
                        if (w == 0) w = 256;
                        int bytesInRes = BitConverter.ToInt32(data, entryPos + 8);
                        int imageOffset = BitConverter.ToInt32(data, entryPos + 12);

                        if (imageOffset < 0 || bytesInRes <= 0 || imageOffset + bytesInRes > data.Length)
                            continue;

                        int diff = Math.Abs(w - desiredW);
                        // Prefer exact match or slightly larger downscaled over upscaled
                        int score = (w >= desiredW) ? diff : (diff + 100);
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestOffset = imageOffset;
                            bestSize = bytesInRes;
                        }
                    }

                    if (bestOffset < 0 || bestSize <= 0)
                        return IntPtr.Zero;

                    byte[] frame = new byte[bestSize];
                    Buffer.BlockCopy(data, bestOffset, frame, 0, bestSize);
                    return CreateIconFromResourceEx(frame, (uint)frame.Length, true, 0x00030000, desiredW, desiredH, LR_DEFAULTCOLOR);
                }
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        private static void AddOrUpdateTrayIcon(bool modifyOnly)
        {
            if (_hWnd == IntPtr.Zero)
                return;

            string tip = _enabled
                ? "Значки рабочего стола: автоскрытие вкл."
                : "Значки рабочего стола: ПАУЗА";

            NOTIFYICONDATA nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)),
                hWnd = _hWnd,
                uID = TRAY_ICON_ID,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_TRAYICON,
                hIcon = _enabled ? _hTrayIconActive : _hTrayIconPaused,
                szTip = tip
            };

            if (modifyOnly && _trayAdded)
            {
                Shell_NotifyIcon(NIM_MODIFY, ref nid);
            }
            else
            {
                _trayAdded = Shell_NotifyIcon(NIM_ADD, ref nid);
            }
        }

        private static void RemoveTrayIcon()
        {
            if (_trayAdded && _hWnd != IntPtr.Zero)
            {
                NOTIFYICONDATA nid = new NOTIFYICONDATA
                {
                    cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)),
                    hWnd = _hWnd,
                    uID = TRAY_ICON_ID
                };
                Shell_NotifyIcon(NIM_DELETE, ref nid);
                _trayAdded = false;
            }
        }

        private static void Cleanup()
        {
            StopAnimationLoop();
            if (_hWnd != IntPtr.Zero)
            {
                KillTimer(_hWnd, TIMER_INACTIVITY);
                KillTimer(_hWnd, TIMER_CHECK_HIDE);
            }

            if (_hMouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hMouseHook);
                _hMouseHook = IntPtr.Zero;
            }

            if (_hWinEventHook != IntPtr.Zero)
            {
                UnhookWinEvent(_hWinEventHook);
                _hWinEventHook = IntPtr.Zero;
            }

            // Always restore desktop icons cleanly on exit
            SetDesktopIconsVisible(true, false);

            for (int i = 0; i < RipplePoolSize; i++)
            {
                RippleSlot slot = _ripplePool[i];
                if (slot != null)
                {
                    FreeRippleSurface(slot);
                    if (slot.HWnd != IntPtr.Zero)
                    {
                        DestroyWindow(slot.HWnd);
                        slot.HWnd = IntPtr.Zero;
                    }
                    _ripplePool[i] = null;
                }
            }

            RemoveTrayIcon();

            if (_ownsPausedIcon && _hTrayIconPaused != IntPtr.Zero)
            {
                DestroyIcon(_hTrayIconPaused);
                _hTrayIconPaused = IntPtr.Zero;
                _ownsPausedIcon = false;
            }

            if (_ownsActiveIcon && _hTrayIconActive != IntPtr.Zero)
            {
                DestroyIcon(_hTrayIconActive);
                _hTrayIconActive = IntPtr.Zero;
                _ownsActiveIcon = false;
            }

            if (_hWnd != IntPtr.Zero)
            {
                DestroyWindow(_hWnd);
                _hWnd = IntPtr.Zero;
            }
        }

        #endregion

        #region Hooks & Window Procedure

        // Ultra-fast low-level mouse hook: ignores WM_MOUSEMOVE in a single integer check!
        private static IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (_enabled || (_animationsEnabled && _rippleEverywhere)))
            {
                uint msg = (uint)wParam;
                if (msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP)
                {
                    // Read only the first 8 bytes (POINT x, y) with zero heap allocation
                    int x = Marshal.ReadInt32(lParam, 0);
                    int y = Marshal.ReadInt32(lParam, 4);
                    PostMessage(
                        _hWnd,
                        msg == WM_LBUTTONDOWN ? WM_APP_LBUTTONDOWN : WM_APP_LBUTTONUP,
                        (IntPtr)x,
                        (IntPtr)y);
                }
            }

            return CallNextHookEx(_hMouseHook, nCode, wParam, lParam);
        }

        private static void WinEventCallback(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (!_enabled || !_hideOnWindowSwitch || hwnd == IntPtr.Zero)
                return;

            if (!EnsureDesktopHandles())
                return;

            if (!AreIconsEffectivelyVisible())
                return;

            // Do not hide while user is actively dragging with LMB
            if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0)
                return;

            // Ignore our own hidden window / tray menu / ripple overlays
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == _currentPid)
                return;

            // Do not hide if user is renaming a desktop icon
            if (IsRenamingDesktopIcon())
                return;

            // Ignore desktop windows, taskbar, and desktop context menus
            if (IsDesktopOrDesktopMenuWindow(hwnd))
                return;

            SetDesktopIconsVisible(false, _animationsEnabled);
        }

        private static IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
            {
                // Explorer restarted: re-add tray icon and re-discover desktop windows
                _trayAdded = false;
                _listViewLayeredByUs = false;
                _iconAnimActive = false;
                AddOrUpdateTrayIcon(false);
                RefreshDesktopHandles();
                if (_enabled)
                    SetDesktopIconsVisible(false, false);
                return IntPtr.Zero;
            }

            switch (msg)
            {
                case WM_APP_LBUTTONDOWN:
                    HandleLeftButtonDown(wParam.ToInt32(), lParam.ToInt32());
                    return IntPtr.Zero;

                case WM_APP_LBUTTONUP:
                    HandleLeftButtonUp(wParam.ToInt32(), lParam.ToInt32());
                    return IntPtr.Zero;

                case WM_TIMER:
                    if (wParam == TIMER_ANIM)
                    {
                        StepAnimations();
                    }
                    else if (wParam == TIMER_CHECK_HIDE)
                    {
                        KillTimer(hWnd, TIMER_CHECK_HIDE);
                        CheckAndHideIfEmptyDesktopClick();
                    }
                    else if (wParam == TIMER_INACTIVITY)
                    {
                        KillTimer(hWnd, TIMER_INACTIVITY);
                        HandleInactivityTimer();
                    }
                    else if (wParam == TIMER_TRIM_MEMORY)
                    {
                        KillTimer(hWnd, TIMER_TRIM_MEMORY);
                        TrimMemory();
                    }
                    return IntPtr.Zero;

                case WM_TRAYICON:
                    HandleTrayMessage((uint)lParam & 0xFFFF);
                    return IntPtr.Zero;

                case WM_CLOSE:
                    PostQuitMessage(0);
                    return IntPtr.Zero;

                case WM_QUERYENDSESSION:
                    return (IntPtr)1;

                case WM_ENDSESSION:
                    if (wParam != IntPtr.Zero)
                        SetDesktopIconsVisible(true, false);
                    return IntPtr.Zero;

                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private static void HandleLeftButtonDown(int x, int y)
        {
            _downOnDesktop = false;
            _ignoreNextUp = false;
            _suppressClickHide = false;

            // Release any stale held press slot defensively
            if (_activePressSlot >= 0)
            {
                ReleasePressRipple(_activePressSlot, true);
                _activePressSlot = -1;
            }

            POINT pt = new POINT { X = x, Y = y };
            bool desktopReady = EnsureDesktopHandles();
            bool onDesktop = desktopReady && IsPointOnDesktop(pt);

            // Cancel any pending hide check from an earlier click
            KillTimer(_hWnd, TIMER_CHECK_HIDE);

            if (!onDesktop)
            {
                if (_animationsEnabled && _rippleEverywhere && !IsFullscreenOrGameActive())
                    _activePressSlot = StartPressRipple(x, y, RippleStyle.Tap);
                return;
            }

            if (!_enabled)
            {
                if (_animationsEnabled && !IsFullscreenOrGameActive())
                    _activePressSlot = StartPressRipple(x, y, RippleStyle.Tap);
                return;
            }

            // Check if a context menu or inline icon rename is currently open before this click dismisses it
            bool menuOrRenameOpen = IsAnyContextMenuOpen() || IsRenamingDesktopIcon();
            bool iconsVisible = AreIconsEffectivelyVisible();

            if (!iconsVisible)
            {
                if (menuOrRenameOpen)
                    return;

                // Icons were hidden -> start Apple press bloom & fade icons in immediately!
                if (_animationsEnabled && !IsFullscreenOrGameActive())
                    _activePressSlot = StartPressRipple(x, y, RippleStyle.Bloom);

                SetDesktopIconsVisible(true, _animationsEnabled);
                _ignoreNextUp = true;
                return;
            }

            // Icons are already visible -> play Apple press-release tap feedback on desktop click
            if (_animationsEnabled && !menuOrRenameOpen && !IsFullscreenOrGameActive())
                _activePressSlot = StartPressRipple(x, y, RippleStyle.Tap);

            // Reset inactivity timer on active desktop interaction
            ScheduleInactivityTimer();

            _downOnDesktop = true;
            _downX = x;
            _downY = y;
            _suppressClickHide = menuOrRenameOpen;
        }

        private static void HandleLeftButtonUp(int x, int y)
        {
            // Transition active press-hold ripple into Apple release wave (or gentle cancel on drag)
            if (_activePressSlot >= 0)
            {
                RippleSlot slot = _ripplePool[_activePressSlot];
                bool dragged = slot != null &&
                    (Math.Abs(x - slot.CenterX) > DragThresholdPx || Math.Abs(y - slot.CenterY) > DragThresholdPx);
                ReleasePressRipple(_activePressSlot, dragged);
                _activePressSlot = -1;
            }

            if (_ignoreNextUp)
            {
                _ignoreNextUp = false;
                return;
            }

            if (!_enabled || !_downOnDesktop)
                return;

            _downOnDesktop = false;

            if (_suppressClickHide)
            {
                _suppressClickHide = false;
                return;
            }

            // Ignore drags (selection marquee or icon drag)
            if (Math.Abs(x - _downX) > DragThresholdPx || Math.Abs(y - _downY) > DragThresholdPx)
                return;

            // Ignore Ctrl/Shift multi-select clicks
            if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 ||
                (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0)
                return;

            // Wait 45ms so Explorer's SysListView32 updates its selection state first
            SetTimer(_hWnd, TIMER_CHECK_HIDE, 45, IntPtr.Zero);
        }

        private static void CheckAndHideIfEmptyDesktopClick()
        {
            if (!_enabled || !EnsureDesktopHandles())
                return;

            if (!AreIconsEffectivelyVisible())
                return;

            if (IsRenamingDesktopIcon() || IsAnyContextMenuOpen())
                return;

            // Zero-injection check: if the user clicked an icon, SysListView32 selects it (count >= 1).
            // If the user clicked empty desktop space, SysListView32 deselects all icons (count == 0).
            IntPtr selectedCount;
            IntPtr ok = SendMessageTimeout(
                _hListView,
                LVM_GETSELECTEDCOUNT,
                IntPtr.Zero,
                IntPtr.Zero,
                SMTO_ABORTIFHUNG,
                100,
                out selectedCount);

            if (ok != IntPtr.Zero && selectedCount == IntPtr.Zero)
            {
                SetDesktopIconsVisible(false, _animationsEnabled);
            }
            else
            {
                ScheduleInactivityTimer();
            }
        }

        private static void ScheduleInactivityTimer()
        {
            if (_hWnd == IntPtr.Zero)
                return;

            if (_enabled && _inactivityHideSeconds > 0 && AreIconsEffectivelyVisible())
            {
                SetTimer(_hWnd, TIMER_INACTIVITY, (uint)(_inactivityHideSeconds * 1000), IntPtr.Zero);
            }
            else
            {
                KillTimer(_hWnd, TIMER_INACTIVITY);
            }
        }

        private static void HandleInactivityTimer()
        {
            if (!_enabled || _inactivityHideSeconds <= 0 || !EnsureDesktopHandles())
                return;

            if (!AreIconsEffectivelyVisible())
                return;

            // Do not hide while dragging, renaming, or interacting with a context menu
            if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ||
                IsRenamingDesktopIcon() ||
                IsAnyContextMenuOpen())
            {
                SetTimer(_hWnd, TIMER_INACTIVITY, 1500, IntPtr.Zero);
                return;
            }

            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (GetLastInputInfo(ref lii))
            {
                uint nowTick = unchecked((uint)Environment.TickCount);
                uint idleMs = unchecked(nowTick - lii.dwTime);
                uint thresholdMs = (uint)(_inactivityHideSeconds * 1000);

                if (idleMs + 100 < thresholdMs)
                {
                    uint remaining = thresholdMs - idleMs;
                    if (remaining < 500) remaining = 500;
                    SetTimer(_hWnd, TIMER_INACTIVITY, remaining, IntPtr.Zero);
                    return;
                }
            }

            SetDesktopIconsVisible(false, _animationsEnabled);
        }

        private static bool IsFullscreenOrGameActive()
        {
            if (!_gameModeAutoSuppress)
                return false;

            try
            {
                int state;
                if (SHQueryUserNotificationState(out state) == 0)
                {
                    return state == QUNS_BUSY ||
                           state == QUNS_RUNNING_D3D_FULL_SCREEN ||
                           state == QUNS_PRESENTATION_MODE;
                }
            }
            catch
            {
            }

            return false;
        }

        #endregion

        #region Animations (Icon Smooth Fade + 3-Slot Apple Press-Release Ripple Pool)

        private static bool AreIconsEffectivelyVisible()
        {
            if (_iconAnimActive)
                return _targetIconsVisible;
            return _hListView != IntPtr.Zero && IsWindowVisible(_hListView);
        }

        private static void SetDesktopIconsVisible(bool visible, bool animate)
        {
            if (!EnsureDesktopHandles())
                return;

            if (!animate)
            {
                _iconAnimActive = false;
                _targetIconsVisible = visible;
                _iconAlphaCurrent = visible ? 1.0 : 0.0;

                if (visible)
                {
                    RemoveListViewLayeredStyle();
                    if (!IsWindowVisible(_hListView))
                        ShowWindow(_hListView, SW_SHOW);
                }
                else
                {
                    if (IsWindowVisible(_hListView))
                        ShowWindow(_hListView, SW_HIDE);
                    RemoveListViewLayeredStyle();
                }

                ScheduleInactivityTimer();
                CheckStopAnimationLoop();
                return;
            }

            // Already heading to or at target state
            if (_iconAnimActive && _targetIconsVisible == visible)
                return;

            bool currentlyVisible = IsWindowVisible(_hListView);
            if (!_iconAnimActive && currentlyVisible == visible)
            {
                ScheduleInactivityTimer();
                return;
            }

            // Prepare layered style on Explorer's SysListView32
            if (!EnsureListViewLayeredStyle())
            {
                SetDesktopIconsVisible(visible, false);
                return;
            }

            if (!_iconAnimActive)
                _iconAlphaCurrent = currentlyVisible ? 1.0 : 0.0;

            if (visible && !currentlyVisible)
            {
                // Set alpha=0 BEFORE showing so icons never flash at 100% on frame 0
                if (!SetLayeredWindowAttributes(_hListView, 0, 0, LWA_ALPHA))
                {
                    SetDesktopIconsVisible(true, false);
                    return;
                }
                ShowWindow(_hListView, SW_SHOW);
                _iconAlphaCurrent = 0.0;
            }
            else if (!visible && currentlyVisible && !_iconAnimActive)
            {
                if (!SetLayeredWindowAttributes(_hListView, 0, 255, LWA_ALPHA))
                {
                    SetDesktopIconsVisible(false, false);
                    return;
                }
                _iconAlphaCurrent = 1.0;
            }

            _targetIconsVisible = visible;
            _iconAlphaStart = _iconAlphaCurrent;
            _iconAlphaTarget = visible ? 1.0 : 0.0;
            _iconAnimDuration = visible ? IconShowDurationSec : IconHideDurationSec;
            QueryPerformanceCounter(out _iconAnimStartTick);
            _iconAnimActive = true;

            ScheduleInactivityTimer();
            EnsureAnimationLoopRunning();
        }

        private static bool EnsureListViewLayeredStyle()
        {
            if (_hListView == IntPtr.Zero || !IsWindow(_hListView))
                return false;

            long ex = GetWindowLongPtr(_hListView, GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_LAYERED) == 0)
            {
                SetWindowLongPtr(_hListView, GWL_EXSTYLE, (IntPtr)(ex | WS_EX_LAYERED));
                long verify = GetWindowLongPtr(_hListView, GWL_EXSTYLE).ToInt64();
                if ((verify & WS_EX_LAYERED) == 0)
                    return false;
            }

            _listViewLayeredByUs = true;
            return true;
        }

        private static void RemoveListViewLayeredStyle()
        {
            if (!_listViewLayeredByUs || _hListView == IntPtr.Zero || !IsWindow(_hListView))
            {
                _listViewLayeredByUs = false;
                return;
            }

            long ex = GetWindowLongPtr(_hListView, GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_LAYERED) != 0)
            {
                SetWindowLongPtr(_hListView, GWL_EXSTYLE, (IntPtr)(ex & ~WS_EX_LAYERED));
            }
            _listViewLayeredByUs = false;
        }

        private static int StartPressRipple(int screenX, int screenY, RippleStyle style)
        {
            int slotIndex = AcquireRippleSlot();
            if (slotIndex < 0)
                return -1;

            RippleSlot slot = _ripplePool[slotIndex];
            if (slot == null || slot.HWnd == IntPtr.Zero)
                return -1;

            double dpiScale = GetDpiScaleAtPoint(screenX, screenY);
            int pxSize = (int)Math.Ceiling(RippleBaseDipSize * dpiScale);
            if ((pxSize & 1) != 0) pxSize++;
            if (pxSize < 64) pxSize = 64;
            if (pxSize > 320) pxSize = 320;

            if (!EnsureRippleSurface(slot, pxSize))
                return -1;

            long now;
            QueryPerformanceCounter(out now);

            slot.CenterX = screenX;
            slot.CenterY = screenY;
            slot.DpiScale = dpiScale;
            slot.Style = style;
            slot.Theme = _rippleTheme;
            slot.Phase = RipplePhase.PressHold;
            slot.PhaseStartTick = now;
            slot.CreatedTick = now;
            slot.Duration = RipplePressDurationSec;
            slot.PressSettled = false;
            slot.PressProgress = 0.0;

            if (slot.Theme == RippleTheme.WindowsAccent)
            {
                GetWindowsAccentColor(out slot.AccentR, out slot.AccentG, out slot.AccentB);
            }

            // Render frame 0 immediately so click feedback has zero latency
            RenderRippleFrame(slot, 0.0);

            if (!slot.Visible)
            {
                SetWindowPos(
                    slot.HWnd,
                    HWND_TOPMOST,
                    0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                slot.Visible = true;
            }

            EnsureAnimationLoopRunning();
            return slotIndex;
        }

        private static void ReleasePressRipple(int slotIndex, bool cancelOnly)
        {
            if (slotIndex < 0 || slotIndex >= RipplePoolSize)
                return;

            RippleSlot slot = _ripplePool[slotIndex];
            if (slot == null || slot.Phase != RipplePhase.PressHold)
                return;

            long now;
            QueryPerformanceCounter(out now);

            double pressElapsed = (double)(now - slot.PhaseStartTick) / _qpcFreq;
            slot.PressProgress = Math.Max(0.0, Math.Min(1.0, pressElapsed / slot.Duration));
            slot.PhaseStartTick = now;
            slot.PressSettled = false;

            if (cancelOnly)
            {
                slot.Phase = RipplePhase.Cancelling;
                slot.Duration = RippleCancelDurationSec;
            }
            else
            {
                slot.Phase = RipplePhase.Expanding;
                slot.Duration = (slot.Style == RippleStyle.Bloom) ? RippleReleaseBloomSec : RippleReleaseTapSec;
            }

            EnsureAnimationLoopRunning();
        }

        private static int AcquireRippleSlot()
        {
            // First try to find an idle slot
            for (int i = 0; i < RipplePoolSize; i++)
            {
                if (_ripplePool[i] != null && _ripplePool[i].Phase == RipplePhase.Idle)
                    return i;
            }

            // Otherwise recycle the oldest active slot
            int oldestIdx = 0;
            long oldestTick = long.MaxValue;
            for (int i = 0; i < RipplePoolSize; i++)
            {
                if (_ripplePool[i] != null && _ripplePool[i].CreatedTick < oldestTick)
                {
                    oldestTick = _ripplePool[i].CreatedTick;
                    oldestIdx = i;
                }
            }
            return oldestIdx;
        }

        private static void HideAllRipples()
        {
            _activePressSlot = -1;
            for (int i = 0; i < RipplePoolSize; i++)
            {
                RippleSlot slot = _ripplePool[i];
                if (slot != null)
                {
                    slot.Phase = RipplePhase.Idle;
                    if (slot.Visible && slot.HWnd != IntPtr.Zero)
                    {
                        ShowWindow(slot.HWnd, SW_HIDE);
                        slot.Visible = false;
                    }
                }
            }
            CheckStopAnimationLoop();
        }

        private static bool EnsureRippleSurface(RippleSlot slot, int size)
        {
            if (slot.DibSize == size && slot.MemDC != IntPtr.Zero && slot.DibBitmap != IntPtr.Zero && slot.PixelBuf != null)
                return true;

            FreeRippleSurface(slot);

            IntPtr screenDC = GetDC(IntPtr.Zero);
            slot.MemDC = CreateCompatibleDC(screenDC);
            ReleaseDC(IntPtr.Zero, screenDC);
            if (slot.MemDC == IntPtr.Zero)
                return false;

            BITMAPINFO bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = size;
            bmi.bmiHeader.biHeight = -size; // top-down DIB
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0; // BI_RGB

            slot.DibBitmap = CreateDIBSection(slot.MemDC, ref bmi, 0, out slot.DibBitsPtr, IntPtr.Zero, 0);
            if (slot.DibBitmap == IntPtr.Zero || slot.DibBitsPtr == IntPtr.Zero)
            {
                FreeRippleSurface(slot);
                return false;
            }

            slot.DibOldBitmap = SelectObject(slot.MemDC, slot.DibBitmap);
            slot.DibSize = size;
            slot.PixelBuf = new int[size * size];
            return true;
        }

        private static void FreeRippleSurface(RippleSlot slot)
        {
            if (slot.MemDC != IntPtr.Zero)
            {
                if (slot.DibOldBitmap != IntPtr.Zero)
                {
                    SelectObject(slot.MemDC, slot.DibOldBitmap);
                    slot.DibOldBitmap = IntPtr.Zero;
                }
                if (slot.DibBitmap != IntPtr.Zero)
                {
                    DeleteObject(slot.DibBitmap);
                    slot.DibBitmap = IntPtr.Zero;
                }
                DeleteDC(slot.MemDC);
                slot.MemDC = IntPtr.Zero;
            }
            slot.DibBitsPtr = IntPtr.Zero;
            slot.DibSize = 0;
            slot.PixelBuf = null;
        }

        private static bool HasAnyActiveAnimation()
        {
            if (_iconAnimActive)
                return true;

            for (int i = 0; i < RipplePoolSize; i++)
            {
                RippleSlot slot = _ripplePool[i];
                if (slot != null && slot.Phase != RipplePhase.Idle)
                    return true;
            }
            return false;
        }

        private static void EnsureAnimationLoopRunning()
        {
            if (!_highResTimerActive)
            {
                try { timeBeginPeriod(1); _highResTimerActive = true; } catch { }
            }

            if (!_animTimerRunning)
            {
                // ~10ms interval -> silky 60-100 FPS while animating; stopped immediately when idle
                SetTimer(_hWnd, TIMER_ANIM, 10, IntPtr.Zero);
                _animTimerRunning = true;
            }
        }

        private static void CheckStopAnimationLoop()
        {
            if (!HasAnyActiveAnimation())
                StopAnimationLoop();
        }

        private static void StopAnimationLoop()
        {
            if (_animTimerRunning && _hWnd != IntPtr.Zero)
            {
                KillTimer(_hWnd, TIMER_ANIM);
                _animTimerRunning = false;
            }

            if (_highResTimerActive)
            {
                try { timeEndPeriod(1); } catch { }
                _highResTimerActive = false;
            }
        }

        private static void StepAnimations()
        {
            long now;
            QueryPerformanceCounter(out now);

            // 1. Step desktop icon fade animation
            if (_iconAnimActive)
            {
                double elapsed = (double)(now - _iconAnimStartTick) / _qpcFreq;
                double t = elapsed / _iconAnimDuration;
                if (t >= 1.0)
                {
                    _iconAlphaCurrent = _iconAlphaTarget;
                    _iconAnimActive = false;

                    if (_targetIconsVisible)
                    {
                        SetLayeredWindowAttributes(_hListView, 0, 255, LWA_ALPHA);
                        RemoveListViewLayeredStyle();
                    }
                    else
                    {
                        ShowWindow(_hListView, SW_HIDE);
                        RemoveListViewLayeredStyle();
                    }
                }
                else
                {
                    if (t < 0.0) t = 0.0;
                    double inv = 1.0 - t;
                    double eased = 1.0 - inv * inv * inv;
                    _iconAlphaCurrent = _iconAlphaStart + (_iconAlphaTarget - _iconAlphaStart) * eased;
                    byte alphaByte = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(_iconAlphaCurrent * 255.0)));
                    SetLayeredWindowAttributes(_hListView, 0, alphaByte, LWA_ALPHA);
                }
            }

            // 2. Step all active ripple slots in pool
            bool lmbCurrentlyDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;

            for (int i = 0; i < RipplePoolSize; i++)
            {
                RippleSlot slot = _ripplePool[i];
                if (slot == null || slot.Phase == RipplePhase.Idle)
                    continue;

                double elapsed = (double)(now - slot.PhaseStartTick) / _qpcFreq;
                double t = (slot.Duration > 0.001) ? (elapsed / slot.Duration) : 1.0;

                if (slot.Phase == RipplePhase.PressHold)
                {
                    // Guard against missed WM_LBUTTONUP (e.g. UAC / Win+L)
                    if (!lmbCurrentlyDown)
                    {
                        ReleasePressRipple(i, false);
                        if (_activePressSlot == i) _activePressSlot = -1;
                        RenderRippleFrame(slot, 0.0);
                        continue;
                    }

                    if (t >= 1.0)
                    {
                        if (!slot.PressSettled)
                        {
                            slot.PressProgress = 1.0;
                            slot.PressSettled = true;
                            RenderRippleFrame(slot, 1.0);
                        }
                    }
                    else
                    {
                        if (t < 0.0) t = 0.0;
                        slot.PressProgress = t;
                        RenderRippleFrame(slot, t);
                    }
                }
                else
                {
                    // Expanding or Cancelling
                    if (t >= 1.0)
                    {
                        slot.Phase = RipplePhase.Idle;
                        if (slot.Visible && slot.HWnd != IntPtr.Zero)
                        {
                            ShowWindow(slot.HWnd, SW_HIDE);
                            slot.Visible = false;
                        }
                    }
                    else
                    {
                        if (t < 0.0) t = 0.0;
                        RenderRippleFrame(slot, t);
                    }
                }
            }

            CheckStopAnimationLoop();
        }

        // Analytical SDF Apple renderer supporting Press+Release physics & 3 themes (zero per-frame heap allocs)
        private static void RenderRippleFrame(RippleSlot slot, double t)
        {
            int size = slot.DibSize;
            int[] pixels = slot.PixelBuf;
            if (size <= 0 || pixels == null || slot.DibBitsPtr == IntPtr.Zero)
                return;

            Array.Clear(pixels, 0, pixels.Length);

            double scale = slot.DpiScale;
            double half = (size - 1) * 0.5;
            bool isBloom = (slot.Style == RippleStyle.Bloom);
            bool isMinimal = (slot.Theme == RippleTheme.MinimalDot);
            bool isAccent = (slot.Theme == RippleTheme.WindowsAccent);

            // Base palette (pure glass white vs Windows Accent glass tint)
            double baseR = isAccent ? (0.35 + 0.65 * slot.AccentR) : 0.84;
            double baseG = isAccent ? (0.35 + 0.65 * slot.AccentG) : 0.92;
            double baseB = isAccent ? (0.35 + 0.65 * slot.AccentB) : 1.00;

            double glowR = isAccent ? (0.55 + 0.45 * slot.AccentR) : 0.96;
            double glowG = isAccent ? (0.55 + 0.45 * slot.AccentG) : 0.98;
            double glowB = isAccent ? (0.55 + 0.45 * slot.AccentB) : 1.00;

            double r1 = 0.0, w1 = 0.0, a1Peak = 0.0;
            double haloWidth = 2.4 * scale, haloPeak = 0.0;
            double rGlow = 0.0, aGlowPeak = 0.0;
            bool hasEcho = false;
            double r2 = 0.0, w2 = 0.0, a2Peak = 0.0;
            bool solidOrb = false;
            double orbR = 0.0, orbAlpha = 0.0;

            if (slot.Phase == RipplePhase.PressHold || slot.Phase == RipplePhase.Cancelling)
            {
                double pressT = (slot.Phase == RipplePhase.PressHold) ? t : slot.PressProgress;
                double invP = 1.0 - pressT;
                double easeP = 1.0 - invP * invP * invP;
                double cancelFade = (slot.Phase == RipplePhase.Cancelling) ? (1.0 - t) * (1.0 - t) : SmoothStep(0.0, 0.25, pressT);

                if (isMinimal)
                {
                    // Tactile Apple pointer dot compression on hold
                    solidOrb = true;
                    orbR = (10.5 - 2.6 * easeP) * scale;
                    orbAlpha = 0.34 * cancelFade;
                    r1 = orbR;
                    w1 = 1.10 * scale;
                    a1Peak = 0.62 * cancelFade;
                    haloPeak = 0.16 * a1Peak;
                }
                else
                {
                    // Soft Apple press compression glow + delicate inner glass ring
                    rGlow = ((isBloom ? 14.0 : 12.5) - 3.0 * easeP) * scale;
                    aGlowPeak = (isBloom ? 0.30 : 0.25) * cancelFade;

                    r1 = ((isBloom ? 10.5 : 9.5) - 2.4 * easeP) * scale;
                    w1 = 1.35 * scale;
                    a1Peak = (isBloom ? 0.68 : 0.58) * cancelFade;
                    haloPeak = 0.20 * a1Peak;
                }
            }
            else
            {
                // Release / Expanding phase
                double inv1 = 1.0 - t;
                double ease4 = 1.0 - inv1 * inv1 * inv1 * inv1;
                double ease3 = 1.0 - inv1 * inv1 * inv1;
                double startDip = (isMinimal ? 8.0 : (isBloom ? 8.2 : 7.2));

                if (isMinimal)
                {
                    // Minimalist Apple dot smoothly blooms & dissolves
                    solidOrb = true;
                    orbR = (startDip + (isBloom ? 10.5 : 7.0) * ease3) * scale;
                    orbAlpha = 0.34 * Math.Pow(inv1, 1.75);

                    r1 = (startDip + (isBloom ? 18.0 : 12.5) * ease4) * scale;
                    w1 = (1.15 - 0.65 * t) * scale;
                    a1Peak = 0.72 * Math.Pow(inv1, 1.85);
                    haloPeak = 0.16 * a1Peak;
                }
                else
                {
                    // Full Apple Liquid Glass / Accent release bloom
                    double r1Dip = startDip + (isBloom ? 36.0 : 25.0) * ease4;
                    r1 = r1Dip * scale;
                    w1 = ((isBloom ? 1.85 : 1.55) - 0.90 * t) * scale;
                    double fadeOut1 = Math.Pow(inv1, 1.80);
                    a1Peak = (isBloom ? 0.90 : 0.78) * fadeOut1;
                    haloPeak = 0.22 * a1Peak;

                    // Soft core release flash
                    double uGlow = Math.Min(1.0, t / 0.50);
                    double invG = 1.0 - uGlow;
                    rGlow = ((isBloom ? 10.5 : 9.0) + (isBloom ? 16.0 : 11.0) * (1.0 - invG * invG * invG)) * scale;
                    aGlowPeak = (isBloom ? 0.28 : 0.22) * Math.Pow(invG, 1.60);

                    // Secondary delicate echo ring on Bloom
                    if (isBloom && t > 0.08)
                    {
                        hasEcho = true;
                        double u2 = (t - 0.08) / 0.92;
                        double inv2 = 1.0 - u2;
                        double ease2 = 1.0 - inv2 * inv2 * inv2;
                        r2 = (5.0 + 25.0 * ease2) * scale;
                        w2 = (1.10 - 0.55 * u2) * scale;
                        a2Peak = 0.44 * SmoothStep(0.0, 0.14, u2) * inv2 * inv2;
                    }
                }
            }

            // Compute tight pixel bounding box
            double maxRadius = Math.Max(r1 + w1 + haloWidth + 2.0, Math.Max(rGlow + 2.0, orbR + 2.0));
            int minX = Math.Max(0, (int)Math.Floor(half - maxRadius));
            int maxX = Math.Min(size - 1, (int)Math.Ceiling(half + maxRadius));
            int minY = Math.Max(0, (int)Math.Floor(half - maxRadius));
            int maxY = Math.Min(size - 1, (int)Math.Ceiling(half + maxRadius));

            double aa = 0.85 * Math.Max(1.0, scale * 0.85);
            double invRGlow = (rGlow > 0.001) ? (1.0 / rGlow) : 0.0;

            for (int y = minY; y <= maxY; y++)
            {
                double dy = y - half;
                double dy2 = dy * dy;
                int rowOffset = y * size;

                for (int x = minX; x <= maxX; x++)
                {
                    double dx = x - half;
                    double d2 = dx * dx + dy2;
                    if (d2 > maxRadius * maxRadius)
                        continue;

                    double d = Math.Sqrt(d2);
                    double outR = 0.0, outG = 0.0, outB = 0.0, outA = 0.0;

                    // Layer 1: Subtle dark shadow halo behind primary ring
                    double dist1 = Math.Abs(d - r1);
                    if (haloPeak > 0.002 && dist1 < w1 + haloWidth)
                    {
                        double hNorm = dist1 / (w1 + haloWidth);
                        double hFalloff = 1.0 - hNorm * hNorm;
                        double ha = haloPeak * hFalloff * hFalloff;
                        if (ha > 0.001)
                        {
                            double invA = 1.0 - ha;
                            outR = 0.06 * ha + outR * invA;
                            outG = 0.09 * ha + outG * invA;
                            outB = 0.16 * ha + outB * invA;
                            outA = ha + outA * invA;
                        }
                    }

                    // Layer 2a: Soft frosted orb (MinimalDot theme)
                    if (solidOrb && orbAlpha > 0.002 && d < orbR + aa)
                    {
                        double orbCov = SmoothStep(orbR + aa, Math.Max(0.0, orbR - aa), d);
                        double oa = orbAlpha * orbCov;
                        if (oa > 0.001)
                        {
                            double invA = 1.0 - oa;
                            outR = 0.96 * oa + outR * invA;
                            outG = 0.98 * oa + outG * invA;
                            outB = 1.00 * oa + outB * invA;
                            outA = oa + outA * invA;
                        }
                    }

                    // Layer 2b: Soft frosted radial core glow (LiquidGlass & WindowsAccent)
                    if (aGlowPeak > 0.002 && d < rGlow)
                    {
                        double gNorm = d * invRGlow;
                        double gFalloff = 1.0 - gNorm * gNorm;
                        double ga = aGlowPeak * gFalloff * gFalloff;
                        if (ga > 0.001)
                        {
                            double invA = 1.0 - ga;
                            outR = glowR * ga + outR * invA;
                            outG = glowG * ga + outG * invA;
                            outB = glowB * ga + outB * invA;
                            outA = ga + outA * invA;
                        }
                    }

                    // Layer 3: Secondary delicate echo glass ring
                    if (hasEcho && a2Peak > 0.002)
                    {
                        double dist2 = Math.Abs(d - r2);
                        if (dist2 < w2 + aa)
                        {
                            double cov2 = SmoothStep(w2 + aa, Math.Max(0.0, w2 - aa), dist2);
                            double a2 = a2Peak * cov2;
                            if (a2 > 0.001)
                            {
                                double invA = 1.0 - a2;
                                outR = baseR * a2 + outR * invA;
                                outG = baseG * a2 + outG * invA;
                                outB = baseB * a2 + outB * invA;
                                outA = a2 + outA * invA;
                            }
                        }
                    }

                    // Layer 4: Primary Apple glass ring with top-left directional specular sheen
                    if (a1Peak > 0.002 && dist1 < w1 + aa)
                    {
                        double cov1 = SmoothStep(w1 + aa, Math.Max(0.0, w1 - aa), dist1);
                        double a1 = a1Peak * cov1;
                        if (a1 > 0.001)
                        {
                            double spec = (d > 0.001) ? ((-dx - dy) / (1.41421356 * d)) : 0.0;
                            double hi = 0.5 + 0.5 * spec; // 0..1
                            double cr = baseR + (1.0 - baseR) * hi;
                            double cg = baseG + (1.0 - baseG) * hi;
                            double cb = baseB + (1.0 - baseB) * hi;
                            double boostedA = Math.Min(1.0, a1 * (0.88 + 0.16 * hi));

                            double invA = 1.0 - boostedA;
                            outR = cr * boostedA + outR * invA;
                            outG = cg * boostedA + outG * invA;
                            outB = cb * boostedA + outB * invA;
                            outA = boostedA + outA * invA;
                        }
                    }

                    if (outA > 0.002)
                    {
                        int a = (int)(outA * 255.0 + 0.5);
                        if (a > 255) a = 255;
                        int r = (int)(outR * 255.0 + 0.5);
                        if (r > a) r = a;
                        int g = (int)(outG * 255.0 + 0.5);
                        if (g > a) g = a;
                        int b = (int)(outB * 255.0 + 0.5);
                        if (b > a) b = a;

                        pixels[rowOffset + x] = (a << 24) | (r << 16) | (g << 8) | b;
                    }
                }
            }

            Marshal.Copy(pixels, 0, slot.DibBitsPtr, pixels.Length);

            POINT dstPt = new POINT
            {
                X = slot.CenterX - (size / 2),
                Y = slot.CenterY - (size / 2)
            };
            SIZE winSize = new SIZE { cx = size, cy = size };
            POINT srcPt = new POINT { X = 0, Y = 0 };
            BLENDFUNCTION blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AC_SRC_ALPHA
            };

            UpdateLayeredWindow(
                slot.HWnd,
                IntPtr.Zero,
                ref dstPt,
                ref winSize,
                slot.MemDC,
                ref srcPt,
                0,
                ref blend,
                ULW_ALPHA);
        }

        private static void GetWindowsAccentColor(out double r, out double g, out double b)
        {
            // Default Apple cool blue fallback
            r = 0.30;
            g = 0.65;
            b = 1.00;

            try
            {
                uint argb;
                bool opaque;
                if (DwmGetColorizationColor(out argb, out opaque) == 0)
                {
                    r = ((argb >> 16) & 0xFF) / 255.0;
                    g = ((argb >> 8) & 0xFF) / 255.0;
                    b = (argb & 0xFF) / 255.0;

                    // Lift very dark accent colors slightly so they still look luminous like frosted glass
                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    if (lum < 0.35)
                    {
                        double lift = (0.35 - lum) * 0.85;
                        r = Math.Min(1.0, r + lift);
                        g = Math.Min(1.0, g + lift);
                        b = Math.Min(1.0, b + lift);
                    }
                }
            }
            catch
            {
            }
        }

        private static double SmoothStep(double edge0, double edge1, double x)
        {
            if (Math.Abs(edge1 - edge0) < 1e-6)
                return x < edge0 ? 0.0 : 1.0;
            double u = (x - edge0) / (edge1 - edge0);
            if (u <= 0.0) return 0.0;
            if (u >= 1.0) return 1.0;
            return u * u * (3.0 - 2.0 * u);
        }

        private static double GetDpiScaleAtPoint(int x, int y)
        {
            try
            {
                POINT pt = new POINT { X = x, Y = y };
                IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    uint dpiX, dpiY;
                    if (GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 && dpiX >= 96)
                        return dpiX / 96.0;
                }
            }
            catch
            {
            }
            return 1.0;
        }

        #endregion

        #region Tray Menu

        private static void HandleTrayMessage(uint mouseMsg)
        {
            if (mouseMsg == WM_LBUTTONUP)
            {
                // Left-click tray icon: quick toggle desktop icons visibility
                if (EnsureDesktopHandles())
                {
                    bool currentlyVisible = AreIconsEffectivelyVisible();
                    if (currentlyVisible)
                    {
                        SetDesktopIconsVisible(false, _animationsEnabled);
                    }
                    else
                    {
                        if (_hDesktopHost != IntPtr.Zero)
                            SetForegroundWindow(_hDesktopHost);
                        SetDesktopIconsVisible(true, _animationsEnabled);
                    }
                }
            }
            else if (mouseMsg == WM_RBUTTONUP)
            {
                ShowTrayMenu();
            }
        }

        private static void ShowTrayMenu()
        {
            IntPtr hMenu = CreatePopupMenu();
            if (hMenu == IntPtr.Zero)
                return;

            try
            {
                bool iconsVisible = EnsureDesktopHandles() && AreIconsEffectivelyVisible();
                bool autostart = IsAutostartEnabled();

                AppendMenu(hMenu, MF_STRING | (_enabled ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_ENABLED, "Автоскрытие значков");
                AppendMenu(hMenu, MF_STRING | (_hideOnWindowSwitch ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_HIDE_ON_SWITCH, "Скрывать при переключении окна");

                // Submenu: Inactivity auto-hide timer
                IntPtr hIdleMenu = CreatePopupMenu();
                if (hIdleMenu != IntPtr.Zero)
                {
                    AppendMenu(hIdleMenu, MF_STRING | (_inactivityHideSeconds == 0 ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_IDLE_OFF, "Выкл.");
                    AppendMenu(hIdleMenu, MF_STRING | (_inactivityHideSeconds == 5 ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_IDLE_5S, "Через 5 секунд");
                    AppendMenu(hIdleMenu, MF_STRING | (_inactivityHideSeconds == 10 ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_IDLE_10S, "Через 10 секунд");
                    AppendMenu(hIdleMenu, MF_STRING | (_inactivityHideSeconds == 15 ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_IDLE_15S, "Через 15 секунд");
                    AppendMenu(hIdleMenu, MF_STRING | (_inactivityHideSeconds == 30 ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_IDLE_30S, "Через 30 секунд");
                    AppendMenu(hMenu, MF_POPUP, (UIntPtr)(ulong)hIdleMenu.ToInt64(), "Скрывать при бездействии");
                }

                AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenu(hMenu, MF_STRING | (_animationsEnabled ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_ANIMATIONS, "Анимации (стиль Apple)");

                // Submenu: Click animation style
                IntPtr hThemeMenu = CreatePopupMenu();
                if (hThemeMenu != IntPtr.Zero)
                {
                    AppendMenu(hThemeMenu, MF_STRING | (_rippleTheme == RippleTheme.LiquidGlass ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_THEME_LIQUID_GLASS, "Apple Liquid Glass (белое стекло)");
                    AppendMenu(hThemeMenu, MF_STRING | (_rippleTheme == RippleTheme.WindowsAccent ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_THEME_WIN_ACCENT, "Акцентный цвет Windows");
                    AppendMenu(hThemeMenu, MF_STRING | (_rippleTheme == RippleTheme.MinimalDot ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_THEME_MINIMAL_DOT, "Минималистичная точка");
                    AppendMenu(hMenu, MF_POPUP, (UIntPtr)(ulong)hThemeMenu.ToInt64(), "Стиль анимации клика");
                }

                AppendMenu(hMenu, MF_STRING | (_rippleEverywhere ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_RIPPLE_EVERYWHERE, "Анимация ЛКМ во всех окнах");
                AppendMenu(hMenu, MF_STRING | (_gameModeAutoSuppress ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_GAME_MODE, "Отключать анимацию в играх / на весь экран");
                AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenu(hMenu, MF_STRING, (UIntPtr)IDM_TOGGLE_NOW, iconsVisible ? "Скрыть значки сейчас" : "Показать значки сейчас");
                AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenu(hMenu, MF_STRING | (autostart ? MF_CHECKED : MF_UNCHECKED), (UIntPtr)IDM_TOGGLE_AUTOSTART, "Автозапуск с Windows");
                AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenu(hMenu, MF_STRING, (UIntPtr)IDM_EXIT, "Выход");

                POINT pt;
                GetCursorPos(out pt);

                SetForegroundWindow(_hWnd);
                uint cmd = TrackPopupMenu(
                    hMenu,
                    TPM_LEFTALIGN | TPM_BOTTOMALIGN | TPM_RIGHTBUTTON | TPM_NONOTIFY | TPM_RETURNCMD,
                    pt.X,
                    pt.Y,
                    0,
                    _hWnd,
                    IntPtr.Zero);
                PostMessage(_hWnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);

                bool settingsChanged = false;

                switch (cmd)
                {
                    case IDM_TOGGLE_ENABLED:
                        _enabled = !_enabled;
                        settingsChanged = true;
                        AddOrUpdateTrayIcon(true);
                        SetDesktopIconsVisible(!_enabled, _animationsEnabled);
                        break;

                    case IDM_TOGGLE_HIDE_ON_SWITCH:
                        _hideOnWindowSwitch = !_hideOnWindowSwitch;
                        settingsChanged = true;
                        break;

                    case IDM_TOGGLE_ANIMATIONS:
                        _animationsEnabled = !_animationsEnabled;
                        settingsChanged = true;
                        if (!_animationsEnabled)
                            HideAllRipples();
                        break;

                    case IDM_TOGGLE_RIPPLE_EVERYWHERE:
                        _rippleEverywhere = !_rippleEverywhere;
                        settingsChanged = true;
                        break;

                    case IDM_TOGGLE_GAME_MODE:
                        _gameModeAutoSuppress = !_gameModeAutoSuppress;
                        settingsChanged = true;
                        break;

                    case IDM_THEME_LIQUID_GLASS:
                        _rippleTheme = RippleTheme.LiquidGlass;
                        settingsChanged = true;
                        break;

                    case IDM_THEME_WIN_ACCENT:
                        _rippleTheme = RippleTheme.WindowsAccent;
                        settingsChanged = true;
                        break;

                    case IDM_THEME_MINIMAL_DOT:
                        _rippleTheme = RippleTheme.MinimalDot;
                        settingsChanged = true;
                        break;

                    case IDM_IDLE_OFF:
                        _inactivityHideSeconds = 0;
                        settingsChanged = true;
                        ScheduleInactivityTimer();
                        break;

                    case IDM_IDLE_5S:
                        _inactivityHideSeconds = 5;
                        settingsChanged = true;
                        ScheduleInactivityTimer();
                        break;

                    case IDM_IDLE_10S:
                        _inactivityHideSeconds = 10;
                        settingsChanged = true;
                        ScheduleInactivityTimer();
                        break;

                    case IDM_IDLE_15S:
                        _inactivityHideSeconds = 15;
                        settingsChanged = true;
                        ScheduleInactivityTimer();
                        break;

                    case IDM_IDLE_30S:
                        _inactivityHideSeconds = 30;
                        settingsChanged = true;
                        ScheduleInactivityTimer();
                        break;

                    case IDM_TOGGLE_NOW:
                        if (EnsureDesktopHandles())
                        {
                            bool vis = AreIconsEffectivelyVisible();
                            if (vis)
                            {
                                SetDesktopIconsVisible(false, _animationsEnabled);
                            }
                            else
                            {
                                if (_hDesktopHost != IntPtr.Zero)
                                    SetForegroundWindow(_hDesktopHost);
                                SetDesktopIconsVisible(true, _animationsEnabled);
                            }
                        }
                        break;

                    case IDM_TOGGLE_AUTOSTART:
                        SetAutostartEnabled(!autostart);
                        break;

                    case IDM_EXIT:
                        PostQuitMessage(0);
                        break;
                }

                if (settingsChanged)
                    SaveSettings();
            }
            finally
            {
                DestroyMenu(hMenu);
            }
        }

        #endregion

        #region Desktop Window Helpers

        private static bool EnsureDesktopHandles()
        {
            if (_hListView != IntPtr.Zero && IsWindow(_hListView) &&
                _hDefView != IntPtr.Zero && IsWindow(_hDefView))
            {
                return true;
            }

            return RefreshDesktopHandles();
        }

        private static bool RefreshDesktopHandles()
        {
            _hProgman = FindWindow("Progman", null);
            _hDefView = IntPtr.Zero;
            _hDesktopHost = IntPtr.Zero;
            _hListView = IntPtr.Zero;

            if (_hProgman != IntPtr.Zero)
            {
                IntPtr def = FindWindowEx(_hProgman, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (def != IntPtr.Zero)
                {
                    _hDefView = def;
                    _hDesktopHost = _hProgman;
                }
            }

            if (_hDefView == IntPtr.Zero)
            {
                EnumWindows((hwnd, lParam) =>
                {
                    IntPtr def = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (def != IntPtr.Zero)
                    {
                        _hDefView = def;
                        _hDesktopHost = hwnd;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }

            if (_hDefView != IntPtr.Zero)
            {
                _hListView = FindWindowEx(_hDefView, IntPtr.Zero, "SysListView32", null);
            }

            return _hListView != IntPtr.Zero;
        }

        private static bool IsOurRippleWindow(IntPtr hwnd)
        {
            for (int i = 0; i < RipplePoolSize; i++)
            {
                if (_ripplePool[i] != null && _ripplePool[i].HWnd == hwnd)
                    return true;
            }
            return false;
        }

        private static bool IsPointOnDesktop(POINT pt)
        {
            IntPtr hwnd = WindowFromPoint(pt);
            if (hwnd == IntPtr.Zero)
                return false;

            // If a rapid click landed inside one of our active ripple overlays, find the real window beneath it
            if (IsOurRippleWindow(hwnd))
            {
                hwnd = FindTopWindowBeneathRipple(pt);
                if (hwnd == IntPtr.Zero)
                    return false;
            }

            if (hwnd == _hListView || hwnd == _hDefView || hwnd == _hDesktopHost || hwnd == _hProgman)
                return true;

            string cls = GetWindowClassName(hwnd);
            if (cls == "WorkerW" || cls == "Progman")
                return true;

            if (cls == "Edit")
                return false;

            IntPtr root = GetAncestor(hwnd, GA_ROOT);
            if (root == _hDesktopHost || root == _hProgman)
                return true;

            return false;
        }

        private static IntPtr FindTopWindowBeneathRipple(POINT pt)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((w, lParam) =>
            {
                if (w == _hWnd || IsOurRippleWindow(w))
                    return true;
                if (!IsWindowVisible(w))
                    return true;

                int cloaked = 0;
                if (DwmGetWindowAttribute(w, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;

                long ex = GetWindowLongPtr(w, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_TRANSPARENT) != 0 && (ex & WS_EX_LAYERED) != 0)
                    return true;

                RECT rc;
                if (GetWindowRect(w, out rc) &&
                    pt.X >= rc.Left && pt.X < rc.Right &&
                    pt.Y >= rc.Top && pt.Y < rc.Bottom)
                {
                    found = w;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static bool IsDesktopOrDesktopMenuWindow(IntPtr hwnd)
        {
            if (hwnd == _hListView || hwnd == _hDefView || hwnd == _hDesktopHost || hwnd == _hProgman)
                return true;

            string cls = GetWindowClassName(hwnd);
            if (cls == "Progman" ||
                cls == "WorkerW" ||
                cls == "SHELLDLL_DefView" ||
                cls == "#32768" ||
                cls == "XamlExplorerHostIslandWindow" ||
                cls == "PopupHost" ||
                cls == "Shell_TrayWnd" ||
                cls == "Shell_SecondaryTrayWnd" ||
                cls == "NotifyIconOverflowWindow" ||
                cls == "TopLevelWindowForOverflowXamlIsland")
            {
                return true;
            }

            return false;
        }

        private static bool IsRenamingDesktopIcon()
        {
            if (_hListView == IntPtr.Zero)
                return false;
            return FindWindowEx(_hListView, IntPtr.Zero, "Edit", null) != IntPtr.Zero;
        }

        private static bool IsAnyContextMenuOpen()
        {
            IntPtr classicMenu = FindWindow("#32768", null);
            if (classicMenu != IntPtr.Zero && IsWindowVisible(classicMenu))
                return true;

            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                string fgCls = GetWindowClassName(fg);
                if (fgCls == "XamlExplorerHostIslandWindow" || fgCls == "PopupHost")
                    return true;
            }

            return false;
        }

        private static string GetWindowClassName(IntPtr hwnd)
        {
            _classNameBuf.Length = 0;
            int len = GetClassName(hwnd, _classNameBuf, _classNameBuf.Capacity);
            return len > 0 ? _classNameBuf.ToString(0, len) : string.Empty;
        }

        private static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                        return false;
                    return key.GetValue(AppName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void SetAutostartEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null)
                        return;

                    if (enable)
                    {
                        StringBuilder sb = new StringBuilder(1024);
                        uint len = GetModuleFileName(IntPtr.Zero, sb, (uint)sb.Capacity);
                        if (len > 0)
                        {
                            key.SetValue(AppName, "\"" + sb.ToString(0, (int)len) + "\"");
                        }
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch
            {
            }
        }

        private static void TrimMemory()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch
            {
            }
        }

        #endregion

        #region Win32 Interop

        private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        private delegate void WinEventDelegate(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public WndProc lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetModuleFileName(IntPtr hModule, StringBuilder lpFilename, uint nSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceCounter(out long lpPerformanceCount);

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceFrequency(out long lpFrequency);

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetColorizationColor(out uint pcrColorization, out bool pfOpaqueBlend);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

        [DllImport("user32.dll")]
        private static extern bool KillTimer(IntPtr hWnd, IntPtr uIDEvent);

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin,
            uint eventMax,
            IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc,
            uint idProcess,
            uint idThread,
            uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            uint crKey,
            ref BLENDFUNCTION pblend,
            uint dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT pt);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

        [DllImport("user32.dll")]
        private static extern uint TrackPopupMenu(
            IntPtr hMenu,
            uint uFlags,
            int x,
            int y,
            int nReserved,
            IntPtr hWnd,
            IntPtr prcRect);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr hMenu);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadImage(IntPtr hInst, IntPtr lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr CreateIconFromResourceEx(
            byte[] pbIconBits,
            uint cbIconBits,
            bool fIcon,
            uint dwVersion,
            int cxDesired,
            int cyDesired,
            uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(
            IntPtr hdc,
            ref BITMAPINFO pbmi,
            uint iUsage,
            out IntPtr ppvBits,
            IntPtr hSection,
            uint dwOffset);

        #endregion
    }
}
