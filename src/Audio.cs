using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MM
{
}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices
{
    void Skip();
    void Default(int flow, int role, out Device d);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device
{
    void Activate(ref Guid g, int ctx, IntPtr p, [MarshalAs(UnmanagedType.Interface)] out Client c);
}
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client
{
    void Init(int share, uint flags, long duration, long period, IntPtr format, IntPtr guid);
    void B();
    void C();
    void D();
    void E();
    void Mix(out IntPtr p);
    void G();
    void Start();
    void Stop();
    void J();
    void K();
    void Service(ref Guid id, [MarshalAs(UnmanagedType.Interface)] out Capture c);
}
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture
{
    void Buffer(out IntPtr p, out int frames, out uint flags, out ulong pos, out ulong time);
    void Release(int frames);
    void Next(out int frames);
}
// WASAPI supplies QPC timestamps in 100 ns units. Keep both sources on the video clock.
class SoundRing
{
    public static double Now
    {
        get {
            return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
        }
    }
    readonly bool mic;
    readonly int seconds;
    byte[] ring;
    int rate, channels;
    public volatile string Error;
    public volatile bool Ready, Quit;
    public long Samples;
    public SoundRing(bool microphone, int duration)
    {
        mic = microphone;
        seconds = duration + 4;
        new Thread(Run) { IsBackground = true }.Start();
    }
    static void Free(object obj)
    {
        if (obj != null)
            Marshal.ReleaseComObject(obj);
    }
    void Run()
    {
        Devices ds = null;
        Device d = null;
        Client c = null;
        Capture cap = null;
        IntPtr fmt = IntPtr.Zero;
        try
        {
            ds = (Devices) new MM();
            ds.Default(mic ? 1 : 0, 1, out d);
            Guid id = typeof(Client).GUID;
            d.Activate(ref id, 23, IntPtr.Zero, out c);
            c.Mix(out fmt);
            rate = Marshal.ReadInt32(fmt, 4);
            channels = mic ? 1 : 2;
            int input = Marshal.ReadInt16(fmt, 2), bits = Marshal.ReadInt16(fmt, 14),
                tag = (ushort)Marshal.ReadInt16(fmt);
            if (tag == 65534)
                tag = Marshal.ReadInt32(fmt, 24);
            bool fp = tag == 3 && bits == 32;
            if (!fp && !(tag == 1 && bits == 16))
                throw new Exception("Desteklenmeyen ses biçimi");
            ring = new byte[seconds * rate * channels * 2];
            c.Init(0, mic ? 0u : 0x20000u, 2000000, 0, fmt, IntPtr.Zero);
            id = typeof(Capture).GUID;
            c.Service(ref id, out cap);
            c.Start();
            Ready = true;
            float[] floats = fp ? new float[rate * input / 4] : null;
            short[] pcm = fp ? null : new short[rate * input / 4];
            long cursor = -1, cleared = 0;
            while (!Quit)
            {
                long future = (long)(Now * rate) + rate;
                if (future - cleared > rate / 10)
                {
                    if (cleared == 0)
                        cleared = future;
                    lock (ring)
                    {
                        int stride = channels * 2;
                        int from = (int)(cleared % (seconds * rate)) * stride;
                        int bytes = (int)Math.Min(ring.Length, (future - cleared) * stride);
                        int part = Math.Min(bytes, ring.Length - from);
                        Array.Clear(ring, from, part);
                        Array.Clear(ring, 0, bytes - part);
                    }
                    cleared = future;
                }
                int n;
                cap.Next(out n);
                if (n == 0)
                {
                    Thread.Sleep(32);
                    continue;
                }
                IntPtr data;
                uint flags;
                ulong pos, time;
                cap.Buffer(out data, out n, out flags, out pos, out time);
                try
                {
                    long at =
                        (long)Math.Round(((flags & 4) == 0 && time != 0 ? time / 1e7 : Now - (double)n / rate) * rate);
                    if (Math.Abs(at - cursor) < rate / 500)
                        at = cursor;
                    cursor = at + n;
                    if ((flags & 2) != 0)
                        continue;
                    if (fp)
                        Marshal.Copy(data, floats, 0, n * input);
                    else
                        Marshal.Copy(data, pcm, 0, n * input);
                    lock (ring)
                    {
                        int dst = (int)(at % (seconds * rate)) * channels * 2;
                        if (fp && channels == input && dst + n * channels * 2 <= ring.Length)
                        {
                            for (int k = 0; k < n * channels; k++)
                            {
                                float sample = floats[k];
                                int value = sample >= 1 ? 32767 : sample <= -1 ? -32768 : (int)(sample * 32767);
                                ring[dst++] = (byte)value;
                                ring[dst++] = (byte)(value >> 8);
                            }
                        }
                        else
                            for (int i = 0; i < n; i++)
                            {
                                for (int j = 0; j < channels; j++)
                                {
                                    int k = i * input + Math.Min(j, input - 1);
                                    int v = fp ? Math.Max(-32768, Math.Min(32767, (int)(floats[k] * 32767))) : pcm[k];
                                    ring[dst++] = (byte)v;
                                    ring[dst++] = (byte)(v >> 8);
                                }
                                if (dst == ring.Length)
                                    dst = 0;
                            }
                        Samples += n;
                    }
                }
                finally
                {
                    cap.Release(n);
                }
            }
            c.Stop();
        }
        catch (Exception e)
        {
            Error = (mic ? "Mikrofon" : "Sistem sesi") + " • " + e.Message;
        }
        finally
        {
            if (fmt != IntPtr.Zero)
                Marshal.FreeCoTaskMem(fmt);
            Free(cap);
            Free(c);
            Free(d);
            Free(ds);
        }
    }
    public string Export(string file, System.Collections.Generic.List<Tuple<double, double>> slices)
    {
        int stride = channels * 2;
        byte[] bytes = new byte[65536];
        using (var output = File.Create(file))
        foreach (var slice in slices)
        {
            double start = slice.Item1;
            int offset = (int)((long)(start * rate) % (rate * seconds)) * stride;
            int count = (int)(slice.Item2 * rate) * stride;
            while (count > 0)
            {
                int part = Math.Min(Math.Min(bytes.Length, count), ring.Length - offset);
                if (!Quit && Now - start >= seconds - 1) Array.Clear(bytes, 0, part);
                else lock (ring) Buffer.BlockCopy(ring, offset, bytes, 0, part);
                output.Write(bytes, 0, part);
                count -= part;
                offset = (offset + part) % ring.Length;
            }
        }
        return " -f s16le -ar " + rate + " -ac " + channels + " -i \"" + file + "\"";
    }
}
