using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayAppContext());
    }
}

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly MouseHook _mouseHook;

    public TrayAppContext()
    {
        EnsureAutoStart();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Esci", null, (sender, args) => ExitThread());

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "CtrlWinSkuk - Ctrl+Win+Click sx/dx",
            Visible = true,
            ContextMenuStrip = menu
        };

        _mouseHook = new MouseHook(OnGlobalMouseClick);
    }

    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;

    private static void OnGlobalMouseClick(int buttonMessage)
    {
        if (buttonMessage != WmLButtonDown && buttonMessage != WmRButtonDown)
        {
            return;
        }

        if (!KeyboardState.IsCtrlDown() || !KeyboardState.IsWinDown())
        {
            return;
        }

        if (buttonMessage == WmLButtonDown)
        {
            DesktopSwitcher.SwitchToPreviousDesktop();
        }
        else
        {
            DesktopSwitcher.SwitchToNextDesktop();
        }
    }

    private static void EnsureAutoStart()
    {
        try
        {
            using (var runKey = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                writable: true))
            {
                if (runKey == null)
                {
                    return;
                }

                var mainModule = Process.GetCurrentProcess().MainModule;
                var exePath = mainModule != null ? mainModule.FileName : null;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return;
                }

                var quotedExePath = "\"" + exePath + "\"";
                var currentValue = runKey.GetValue("CtrlWinSkuk") as string;
                if (!string.Equals(currentValue, quotedExePath, StringComparison.OrdinalIgnoreCase))
                {
                    runKey.SetValue("CtrlWinSkuk", quotedExePath);
                }
            }
        }
        catch
        {
            // Autostart opzionale: l'app funziona anche senza.
        }
    }

    protected override void ExitThreadCore()
    {
        _mouseHook.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        base.ExitThreadCore();
    }
}

internal static class KeyboardState
{
    private const int VkControl = 0x11;
    private const int VkLControl = 0xA2;
    private const int VkRControl = 0xA3;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const short KeyDownMask = unchecked((short)0x8000);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] lpKeyState);

    private static bool IsKeyDownAsync(int vKey)
    {
        return (GetAsyncKeyState(vKey) & KeyDownMask) != 0;
    }

    private static bool IsKeyDownState(int vKey)
    {
        var state = new byte[256];
        if (!GetKeyboardState(state))
        {
            return false;
        }

        return (state[vKey] & 0x80) != 0;
    }

    private static bool IsKeyDown(int vKey)
    {
        return IsKeyDownAsync(vKey) || IsKeyDownState(vKey);
    }

    public static bool IsCtrlDown()
    {
        return IsKeyDown(VkControl) || IsKeyDown(VkLControl) || IsKeyDown(VkRControl);
    }

    public static bool IsWinDown()
    {
        return IsKeyDown(VkLWin) || IsKeyDown(VkRWin);
    }
}

internal static class DesktopSwitcher
{
    private const int InputKeyboard = 1;
    private const uint KeyEventFKeyUp = 0x0002;
    private const uint KeyEventFExtendedKey = 0x0001;
    private const ushort VkLeft = 0x25;
    private const ushort VkRight = 0x27;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    internal struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)]
        public MOUSEINPUT mi;

        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    public static void SwitchToNextDesktop()
    {
        PulseArrow(VkRight);
    }

    public static void SwitchToPreviousDesktop()
    {
        PulseArrow(VkLeft);
    }

    private static void PulseArrow(ushort arrowKey)
    {
        System.Threading.Thread.Sleep(10);

        var inputs = new[]
        {
            KeyDown(arrowKey, extended: true),
            KeyUp(arrowKey, extended: true)
        };

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
    }

    private static INPUT KeyDown(ushort keyCode, bool extended)
    {
        return new INPUT
        {
            type = InputKeyboard,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = keyCode,
                    dwFlags = extended ? KeyEventFExtendedKey : 0
                }
            }
        };
    }

    private static INPUT KeyUp(ushort keyCode, bool extended)
    {
        var flags = KeyEventFKeyUp;
        if (extended)
        {
            flags |= KeyEventFExtendedKey;
        }

        return new INPUT
        {
            type = InputKeyboard,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = keyCode,
                    dwFlags = flags
                }
            }
        };
    }
}

internal sealed class MouseHook : IDisposable
{
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;

    private readonly NativeMethods.LowLevelMouseProc _proc;
    private readonly Action<int> _onClick;
    private IntPtr _hookHandle;

    public MouseHook(Action<int> onClick)
    {
        _onClick = onClick;
        _proc = HookCallback;
        _hookHandle = NativeMethods.SetHook(_proc);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var message = wParam.ToInt32();
            if (message == WmLButtonDown || message == WmRButtonDown)
            {
                _onClick(message);
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }
}

internal static class NativeMethods
{
    private const int WhMouseLl = 14;

    internal delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    internal static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    internal static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    internal static IntPtr SetHook(LowLevelMouseProc proc)
    {
        using (var currentProcess = Process.GetCurrentProcess())
        {
            var currentModule = currentProcess.MainModule;
            var moduleName = currentModule != null ? currentModule.ModuleName : null;
            return SetWindowsHookEx(WhMouseLl, proc, GetModuleHandle(moduleName), 0);
        }
    }
}
