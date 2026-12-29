using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class App
{
    // Windows reserves F12 for debuggers. Use normal WM_INPUT messages for that key.
    // We never block input, install hooks or retain any other key data.
    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public IntPtr Target;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardPacket
    {
        public uint Type, Size;
        public IntPtr Device, Param;
        public ushort Scan, Flags, Reserved, VirtualKey;
        public uint Message, Extra;
    }
    [DllImport("user32.dll")]
    static extern bool RegisterRawInputDevices([In] RawDevice[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr input, uint command, out KeyboardPacket packet, ref uint bytes,
                                       uint header);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    static bool Down(Keys key)
    {
        return GetAsyncKeyState((int)key) < 0;
    }
    bool raw, held;
    bool Keyboard(bool enable)
    {
        var d = new RawDevice { UsagePage = 1, Usage = 6, Flags = enable ? 0x100u : 1u,
                                Target = enable ? Handle : IntPtr.Zero };
        return RegisterRawInputDevices(new[] { d }, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
    }
    bool Bind(uint mods)
    {
        if ((shortcut & Keys.KeyCode) != Keys.F12)
            return RegisterHotKey(Handle, 1, mods, (uint)(shortcut & Keys.KeyCode));
        held = Down(Keys.F12);
        raw = Keyboard(true);
        return raw;
    }
    void Unbind()
    {
        if (raw)
        {
            Keyboard(false);
            raw = false;
            held = false;
        }
        else
            UnregisterHotKey(Handle, 1);
    }
    static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(KeyboardPacket));
    void CheckF12(IntPtr input)
    {
        if (!raw || !bound || listening)
            return;
        KeyboardPacket packet;
        uint size = PacketSize;
        if (GetRawInputData(input, 0x10000003, out packet, ref size, (uint)(8 + 2 * IntPtr.Size)) != PacketSize ||
            packet.Type != 1 || packet.VirtualKey != (ushort)Keys.F12)
            return;
        if ((packet.Flags & 1) != 0)
        {
            held = false;
            return;
        }
        if (held)
            return;
        held = true;
        if (Down(Keys.ControlKey) == shortcut.HasFlag(Keys.Control) && Down(Keys.Menu) == shortcut.HasFlag(Keys.Alt) &&
            Down(Keys.ShiftKey) == shortcut.HasFlag(Keys.Shift) && !Down(Keys.LWin) && !Down(Keys.RWin))
            SaveUntil(SoundRing.Now);
    }
}
