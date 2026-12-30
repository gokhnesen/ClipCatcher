using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Text;

class Replay : IDisposable
{
    public static ProcessStartInfo Info(string args)
    {
        return new ProcessStartInfo(EncoderSetup.Executable, "-hide_banner -loglevel error -nostdin " + args) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        };
    }
    readonly int duration, fps, limit;
    readonly VideoMode encoder;
    public string Folder;
    readonly List<SoundRing> tracks = new List<SoundRing>();
    readonly History data;
    Process proc;
    Thread reader;
    readonly string capture;
    readonly Queue<Tuple<long, double>> audioOrigins = new Queue<Tuple<long, double>>();
    bool newSegment;
    readonly object gate = new object();
    readonly Queue<Tuple<long, long>> keys = new Queue<Tuple<long, long>>();
    struct Mark
    {
        public long End, Count;
        public double Time;
    }
    readonly Queue<Mark> recent = new Queue<Mark>();
    long written, frames, boundary, boundaryCount;
    double last;
    volatile bool stopped, frozen;
    readonly bool systemAudio;
    public volatile bool Busy;
    volatile string failure;
    internal static bool DisplayInterrupted(string message)
    {
        if (string.IsNullOrEmpty(message)) return false;
        return message.IndexOf("AcquireNextFrame failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
               message.IndexOf("887a0026", StringComparison.OrdinalIgnoreCase) >= 0 ||
               message.IndexOf("DXGI_ERROR_ACCESS_LOST", StringComparison.OrdinalIgnoreCase) >= 0 ||
               message.IndexOf("DuplicateOutput", StringComparison.OrdinalIgnoreCase) >= 0 ||
               message.IndexOf("ddagrab", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public bool VideoFailed
    {
        get {
            return failure != null || (!stopped && SoundRing.Now - last > 8);
        }
    }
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
            lock (gate) return Math.Min(duration, (double)boundaryCount / fps);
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
    public Replay(int sec, int hz, int quality, bool system, bool mic, string output, int screen = 0, bool demo = false,
                  VideoMode mode = VideoMode.Nvidia)
    {
        systemAudio = system;
        duration = sec;
        fps = hz;
        Folder = output;
        limit = quality == 2 ? 0 : quality == 0 ? 20 : 10;
        int kbps = limit == 0 ? 12000 : (int)(limit * 7200.0 / sec) - (system && mic ? 272 : system || mic ? 128 : 0);
        data = new History((long)(kbps * 125L * (sec + 4) * 1.24));
        encoder = mode;
        capture = VideoEncoder.Capture(mode, screen, hz, kbps, demo);
        StartCapture();
        if (system) tracks.Add(new SoundRing(false, sec));
        if (mic) tracks.Add(new SoundRing(true, sec));
    }

    void StartCapture()
    {
        string offset = (frames / (double)fps).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        proc = new Process();
        var active = proc;
        proc.StartInfo = Info(capture.Replace(" -f mpegts", " -output_ts_offset " + offset + " -mpegts_flags +initial_discontinuity -f mpegts"));
        newSegment = true;
        failure = null;
        proc.StartInfo.RedirectStandardOutput = true;
        proc.ErrorDataReceived += (s, e) =>
        {
            if (proc == active && !stopped && e.Data != null && failure == null)
                failure = e.Data;
        };
        proc.Start();
        proc.BeginErrorReadLine();
        last = SoundRing.Now;
        reader = new Thread(() => Read(active)) { IsBackground = true };
        reader.Start();
    }
    // Each MPEG-TS PAT starts an independently decodable GOP. Exclude the frame still being written.
    void Read(Process active)
    {
        try
        {
            Stream input = active.StandardOutput.BaseStream;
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
                                boundaryCount = frames - 1;
                                last = SoundRing.Now;
                                if (newSegment)
                                {
                                    audioOrigins.Enqueue(Tuple.Create(frames - 1, last));
                                    newSegment = false;
                                }
                                recent.Enqueue(new Mark { End = boundary, Count = frames - 1, Time = last });
                                while (recent.Count > fps * 2)
                                    recent.Dequeue();
                                while (keys.Count > 0 && frames - 1 - keys.Peek().Item2 > (duration + 2) * fps)
                                    keys.Dequeue();
                            }
                        }
                        written += 188;
                    }
                    data.Append(b, i);
                    while (keys.Count > 0 && keys.Peek().Item1 < data.First)
                        keys.Dequeue();
                    if (keys.Count > 0)
                    {
                        long firstFrame = keys.Peek().Item2;
                        data.Trim(keys.Peek().Item1);
                        while (audioOrigins.Count > 1)
                        {
                            var origins = audioOrigins.ToArray();
                            if (origins[1].Item1 > firstFrame) break;
                            audioOrigins.Dequeue();
                        }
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
            failure = "Video kodlayıcısı durdu. Ekranı ve sürücüyü kontrol et.";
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
                if (!frozen && Seconds < 1 && Error != null)
                    throw new Exception(Error);
                Action<Stream> snapshot;
                double span;
                var slices = new List<Tuple<double, double>>();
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
                    var origins = audioOrigins.ToArray();
                    for (int i = 0; i < origins.Length; i++)
                    {
                        long from = Math.Max(key.Item2, origins[i].Item1);
                        long until = i + 1 < origins.Length ? Math.Min(end.Count, origins[i + 1].Item1) : end.Count;
                        if (until > from)
                            slices.Add(Tuple.Create(origins[i].Item2 + (from - origins[i].Item1) / (double)fps,
                                                    (until - from) / (double)fps));
                    }
                    if (span <= 0 || span > duration)
                        throw new Exception("Klip aralığı alınamadı.");
                    snapshot = data.Snapshot(key.Item1, end.End);
                }
                Directory.CreateDirectory(dir);
                Directory.CreateDirectory(folder);
                string src = Path.Combine(dir, "video.ts");
                string args = "-y -i \"" + src + "\"";
                // Give the last WASAPI packet time to arrive before freezing the audio window.
                if (tracks.Count > 0)
                    Thread.Sleep(45);
                int index = 0;
                foreach (var track in tracks)
                {
                    if (!track.Ready)
                        throw new Exception("Ses aygıtı hazır değil.");
                    args += track.Export(Path.Combine(dir, (++index) + ".pcm"), slices);
                }
                using (var file = File.Create(src)) snapshot(file);
                args += " -map 0:v:0";
                if (index == 2)
                    args +=
                        " -filter_complex \"[1:a][2:a]amix=inputs=2:normalize=0,alimiter=limit=0.95:latency=1[a]\" -map \"[a]\" -map 1:a -map 2:a -disposition:a:0 default -disposition:a:1 0 -disposition:a:2 0 -metadata:s:a:0 handler_name=Mix -metadata:s:a:1 handler_name=System -metadata:s:a:2 handler_name=Microphone";
                if (index == 1)
                    args += " -map 1:a -metadata:s:a:0 handler_name=" + (systemAudio ? "System" : "Microphone");
                if (index > 0)
                    args += " -c:a aac -b:a 128k" + (index == 2 ? " -b:a:1 80k -b:a:2 64k" : "");
                string dest = Path.Combine(folder, "Clip-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".mp4");
                partial = dest + ".part";
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    int kb = (int)(limit * (attempt == 1 ? 6600 : 5500) / span) - 140;
                    string codec = attempt == 0 ? "copy" : VideoEncoder.Codec(encoder, kb, fps);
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
                lock (gate) data.Release();
                Busy = false;
                done(result, error);
            }
        });
    }
    public bool Reconnect()
    {
        if (Busy || stopped) return false;
        StopCapture();
        lock (gate)
        {
            data.Truncate(boundary);
            written = boundary;
            frames = boundaryCount;
            var keep = keys.ToArray();
            keys.Clear();
            foreach (var key in keep)
                if (key.Item1 < boundary) keys.Enqueue(key);
        }
        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i].Error == null) continue;
            tracks[i].Quit = true;
            tracks[i] = new SoundRing(!systemAudio || i > 0, duration);
        }
        StartCapture();
        return true;
    }

    void StopCapture()
    {
        if (proc == null) return;
        var old = proc;
        proc = null;
        try
        {
            if (!old.HasExited) old.Kill();
            old.WaitForExit();
        }
        catch (InvalidOperationException) { }
        if (reader != null) reader.Join();
        reader = null;
        old.Dispose();
    }

    public void Freeze()
    {
        if (stopped)
            return;
        frozen = true;
        stopped = true;
        foreach (var a in tracks)
            a.Quit = true;
        StopCapture();
    }
    public void Dispose()
    {
        Freeze();
    }
}
