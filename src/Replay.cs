using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Text;

class Replay : IDisposable
{
    public static string FF
    {
        get {
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(local))
                return local;
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                       @"Microsoft\WinGet\Packages");
            if (Directory.Exists(path))
                foreach (string dir in Directory.GetDirectories(path, "Gyan.FFmpeg*"))
                    foreach (string item in Directory.GetFiles(dir, "ffmpeg.exe", SearchOption.AllDirectories))
                        return item;
            return "ffmpeg.exe";
        }
    }
    public static ProcessStartInfo Info(string args)
    {
        return new ProcessStartInfo(FF, "-hide_banner -loglevel error -nostdin " + args) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        };
    }
    readonly int duration, fps, limit;
    public string Folder;
    readonly List<SoundRing> tracks = new List<SoundRing>();
    readonly byte[] data;
    readonly Process proc = new Process();
    readonly object gate = new object();
    readonly Queue<Tuple<long, long>> keys = new Queue<Tuple<long, long>>();
    struct Mark
    {
        public long End, Count;
        public double Time;
    }
    readonly Queue<Mark> recent = new Queue<Mark>();
    long written, frames, boundary;
    double last;
    volatile bool stopped;
    public volatile bool Busy;
    volatile string failure;
    public string Error
    {
        get {
            foreach (var a in tracks)
                if (a.Error != null)
                    return a.Error;
            if (!stopped && SoundRing.Now - last > 8)
                return failure ?? "Görüntü alınamıyor. Ekranı kontrol et.";
            return failure;
        }
    }
    public double Seconds
    {
        get {
            lock (gate) return Math.Min(duration, (double)Math.Max(0, frames - 1) / fps);
        }
    }
    public int MemoryMB
    {
        get {
            return (int)(proc.WorkingSet64 / 1048576);
        }
    }
    public long SampleCount
    {
        get {
            return tracks.Count > 0? tracks[0].Samples : 0;
        }
    }
    public Replay(int sec, int hz, int quality, bool system, bool mic, string output, int screen = 0, bool demo = false)
    {
        duration = sec;
        fps = hz;
        Folder = output;
        limit = quality == 2 ? 0 : quality == 0 ? 20 : 10;
        int kbps = limit == 0 ? 12000 : (int)(limit * 7200.0 / sec) - (system || mic ? 128 : 0);
        data = new byte[(int)(kbps * 125L * (sec + 4) * 1.24)];
        string source = demo
                            ? "-re -f lavfi -i testsrc2=s=1280x720:r=" + hz
                            : "-filter_complex \"ddagrab=output_idx=" + screen + ":framerate=" + hz + ":draw_mouse=1\"";
        proc.StartInfo = Info(source + " -an -c:v h264_nvenc -preset p3 -tune ll -rc cbr -b:v " + kbps + "k -bufsize " +
                              (kbps / 2) + "k -g " + (hz / 2) + " -bf 0 -delay 0 -zerolatency 1 -no-scenecut 1 -r " +
                              hz + " -fps_mode cfr -f mpegts -muxdelay 0 -pat_period 1000 -flush_packets 1 pipe:1");
        proc.StartInfo.RedirectStandardOutput = true;
        proc.ErrorDataReceived += (s, e) =>
        {
            if (!stopped && e.Data != null && failure == null)
                failure = e.Data;
        };
        proc.Start();
        proc.BeginErrorReadLine();
        last = SoundRing.Now;
        if (system)
            tracks.Add(new SoundRing(false, sec));
        if (mic)
            tracks.Add(new SoundRing(true, sec));
        new Thread(Read) { IsBackground = true }.Start();
    }
    // Each MPEG-TS PAT starts an independently decodable GOP. Exclude the frame still being written.
    void Read()
    {
        try
        {
            Stream input = proc.StandardOutput.BaseStream;
            byte[] b = new byte[188 * 256];
            int have = 0;
            while (!stopped)
            {
                int n = input.Read(b, have, b.Length - have);
                if (n == 0)
                    break;
                have += n;
                int i = 0;
                lock (gate)
                {
                    for (; i + 188 <= have; i += 188)
                    {
                        if (b[i] != 71)
                            throw new Exception("Video akışı bozuldu.");
                        if ((b[i + 1] & 64) != 0)
                        {
                            int pid = (b[i + 1] & 31) * 256 + b[i + 2];
                            if (pid == 0)
                                keys.Enqueue(Tuple.Create(written, frames));
                            if (pid == 256)
                            {
                                boundary = written;
                                frames++;
                                last = SoundRing.Now;
                                recent.Enqueue(new Mark { End = boundary, Count = frames - 1, Time = last });
                                while (recent.Count > fps * 2)
                                    recent.Dequeue();
                                while (keys.Count > 0 && frames - 1 - keys.Peek().Item2 > (duration + 2) * fps)
                                    keys.Dequeue();
                            }
                        }
                        int at = (int)(written % data.Length), part = Math.Min(188, data.Length - at);
                        Buffer.BlockCopy(b, i, data, at, part);
                        if (part < 188)
                            Buffer.BlockCopy(b, i + part, data, 0, 188 - part);
                        written += 188;
                        while (keys.Count > 0 && written - keys.Peek().Item1 > data.Length)
                            keys.Dequeue();
                    }
                }
                have -= i;
                if (have > 0)
                    Buffer.BlockCopy(b, i, b, 0, have);
            }
        }
        catch (Exception e)
        {
            if (!stopped)
                failure = e.Message;
        }
        if (!stopped && failure == null)
            failure = "NVENC durdu. Ekranı ve sürücüyü kontrol et.";
    }
    public void Save(Action<string, string> done, double cutoff = 0)
    {
        string folder = Folder;
        if (cutoff <= 0)
            cutoff = SoundRing.Now;
        if (Busy)
            return;
        Busy = true;
        ThreadPool.QueueUserWorkItem(delegate {
            string dir = Path.Combine(Path.GetTempPath(), "Clip-" + Guid.NewGuid().ToString("N"));
            string result = null, error = null, partial = null;
            try
            {
                if (Error != null)
                    throw new Exception(Error);
                byte[] snapshot;
                double span, start;
                lock (gate)
                {
                    if (keys.Count == 0 || frames < fps + 1)
                        throw new Exception("İlk saniyenin dolmasını bekle.");
                    Mark end = new Mark();
                    foreach (var item in recent)
                    {
                        if (item.Time > cutoff)
                            break;
                        end = item;
                    }
                    if (end.Count < fps)
                        throw new Exception("Henüz yeterli görüntü yok. Tekrar dene.");
                    var key = keys.Peek();
                    foreach (var item in keys)
                    {
                        if (end.Count - item.Item2 <= duration * fps)
                        {
                            key = item;
                            break;
                        }
                    }
                    span = (double)(end.Count - key.Item2) / fps;
                    start = end.Time - span;
                    if (span <= 0 || span > duration)
                        throw new Exception("Klip aralığı alınamadı.");
                    int at = (int)(key.Item1 % data.Length);
                    snapshot = new byte[(int)(end.End - key.Item1)];
                    int part = Math.Min(snapshot.Length, data.Length - at);
                    Buffer.BlockCopy(data, at, snapshot, 0, part);
                    Buffer.BlockCopy(data, 0, snapshot, part, snapshot.Length - part);
                }
                Directory.CreateDirectory(dir);
                Directory.CreateDirectory(folder);
                string src = Path.Combine(dir, "video.ts");
                string args = "-y -i \"" + src + "\"";
                int index = 0;
                foreach (var track in tracks)
                {
                    if (!track.Ready)
                        throw new Exception("Ses aygıtı hazır değil.");
                    args += track.Export(Path.Combine(dir, (++index) + ".pcm"), start, span);
                }
                File.WriteAllBytes(src, snapshot);
                args += " -map 0:v:0";
                if (index == 2)
                    args +=
                        " -filter_complex \"[1:a][2:a]amix=inputs=2:normalize=0,alimiter=limit=0.95:latency=1[a]\" -map \"[a]\"";
                if (index == 1)
                    args += " -map 1:a";
                if (index > 0)
                    args += " -c:a aac -b:a 128k";
                string dest = Path.Combine(folder, "Clip-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".mp4");
                partial = dest + ".part";
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    int kb = (int)(limit * (attempt == 1 ? 6600 : 5500) / span) - 140;
                    string codec =
                        attempt == 0 ? "copy" : "h264_nvenc -preset p3 -rc cbr -b:v " + kb + "k -bufsize " + kb + "k";
                    using (var p = Process.Start(
                               Info(args + " -c:v " + codec + " -movflags +faststart -f mp4 \"" + partial + "\"")))
                    {
                        string msg = p.StandardError.ReadToEnd();
                        p.WaitForExit();
                        if (p.ExitCode != 0 || new FileInfo(partial).Length < 500)
                            throw new Exception("MP4 oluşturulamadı. " + msg);
                    }
                    if (limit == 0 || new FileInfo(partial).Length < limit * 1000000L)
                    {
                        File.Move(partial, dest);
                        result = dest;
                        break;
                    }
                }
                if (result == null)
                    throw new Exception("Dosya boyutu sınırı aşıldı.");
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            finally
            {
                try
                {
                    if (partial != null)
                        File.Delete(partial);
                    if (Directory.Exists(dir))
                        Directory.Delete(dir, true);
                }
                catch
                {
                }
                Busy = false;
                done(result, error);
            }
        });
    }
    public void Dispose()
    {
        stopped = true;
        foreach (var a in tracks)
            a.Quit = true;
        try
        {
            if (!proc.HasExited)
                proc.Kill();
            proc.WaitForExit(1000);
        }
        catch
        {
        }
        proc.Dispose();
    }
}
