using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class App
{
    // F12 is reserved by Windows for debuggers. Observe only its rising edge
    // while replay is active. Always pass the event on to the foreground program.
    delegate IntPtr KeyProc(int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int id, KeyProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
    [DllImport("kernel32.dll")]
    static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    KeyProc handler;
    IntPtr hook;
    bool held;
    double f12Time;
    const int ClipMessage = 0x8000 + 17;
    static bool Down(Keys key)
    {
        return GetAsyncKeyState((int)key) < 0;
    }
    IntPtr HandleF12(int code, IntPtr msg, IntPtr data)
    {
        if (code == 0 && Marshal.ReadInt32(data) == (int)Keys.F12)
        {
            int m = (int)msg;
            if (m == 0x101 || m == 0x105)
                held = false;
            if (!held && (m == 0x100 || m == 0x104))
            {
                held = true;
                if (Down(Keys.ControlKey) == shortcut.HasFlag(Keys.Control) &&
                    Down(Keys.Menu) == shortcut.HasFlag(Keys.Alt) &&
                    Down(Keys.ShiftKey) == shortcut.HasFlag(Keys.Shift) && !Down(Keys.LWin) && !Down(Keys.RWin))
                {
                    f12Time = SoundRing.Now;
                    PostMessage(Handle, ClipMessage, IntPtr.Zero, IntPtr.Zero);
                }
            }
        }
        return CallNextHookEx(hook, code, msg, data);
    }
    bool Bind(uint mods)
    {
        if ((shortcut & Keys.KeyCode) != Keys.F12)
            return RegisterHotKey(Handle, 1, mods, (uint)(shortcut & Keys.KeyCode));
        held = Down(Keys.F12);
        handler = HandleF12;
        hook = SetWindowsHookEx(13, handler, GetModuleHandle(null), 0);
        return hook != IntPtr.Zero;
    }
    void Unbind()
    {
        if (hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }
        else
            UnregisterHotKey(Handle, 1);
    }
}
