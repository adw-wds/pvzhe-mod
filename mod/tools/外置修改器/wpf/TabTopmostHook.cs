using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;

namespace PvzheRemote;

/// <summary>
/// 全局 Tab：当游戏在前台时按 Tab，把修改器提到最顶层并激活。
/// 只在游戏进程前台时拦截，其他程序里的 Tab 不受影响。
/// </summary>
internal static class TabTopmostHook
{
    const int WH_KEYBOARD_LL = 13;
    const int WM_KEYDOWN = 0x0100;
    const int VK_TAB = 0x09;

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    static extern IntPtr GetModuleHandle(string? lpModuleName);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    static readonly HookProc _proc = Callback;   // 必须保持强引用，否则 GC 后 hook 崩溃
    static IntPtr _hook = IntPtr.Zero;
    static Window? _win;

    public static void Install(Window w)
    {
        _win = w;
        if (_hook != IntPtr.Zero) return;
        try { _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0); }
        catch { _hook = IntPtr.Zero; }
    }

    public static void Uninstall()
    {
        if (_hook == IntPtr.Zero) return;
        try { UnhookWindowsHookEx(_hook); } catch { }
        _hook = IntPtr.Zero;
        _win = null;
    }

    static IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN)
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (k.vkCode == VK_TAB && IsGameForeground())
                {
                    var w = _win;
                    if (w != null)
                    {
                        w.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                w.Topmost = true;
                                w.Show();
                                if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                                w.Activate();
                            }
                            catch { }
                        }));
                        return (IntPtr)1;   // 吞掉 Tab，避免游戏里切到别的控件
                    }
                }
            }
        }
        catch { }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    static bool IsGameForeground()
    {
        try
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == 0) return false;
            using var p = Process.GetProcessById((int)pid);
            string n = p.ProcessName;
            return n.Contains("植物大战僵尸", StringComparison.Ordinal) ||
                   n.Contains("PlantsVsZombies", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
