using System;

enum VideoMode
{
    Nvidia,
    Amd,
    Intel,
    NvidiaCopy,
    AmdCopy,
    Cpu
}

static class VideoEncoder
{
    public static readonly string[] Labels = { "Otomatik", "NVIDIA NVENC", "AMD AMF", "Intel Quick Sync",
                                               "İşlemci • x264" };
    public static VideoMode[] Candidates(int choice)
    {
        switch (choice)
        {
        case 1:
            return new[] { VideoMode.Nvidia, VideoMode.NvidiaCopy };
        case 2:
            return new[] { VideoMode.Amd, VideoMode.AmdCopy };
        case 3:
            return new[] { VideoMode.Intel };
        case 4:
            return new[] { VideoMode.Cpu };
        default:
            return new[] { VideoMode.Nvidia,     VideoMode.Amd,     VideoMode.Intel,
                           VideoMode.NvidiaCopy, VideoMode.AmdCopy, VideoMode.Cpu };
        }
    }
    public static string Name(VideoMode mode)
    {
        switch (mode)
        {
        case VideoMode.Nvidia:
        case VideoMode.NvidiaCopy:
            return Labels[1];
        case VideoMode.Amd:
        case VideoMode.AmdCopy:
            return Labels[2];
        case VideoMode.Intel:
            return Labels[3];
        default:
            return Labels[4];
        }
    }
    public static string Source(VideoMode mode, int screen, int hz, bool demo)
    {
        if (demo)
            return "-re -f lavfi -i testsrc2=s=1280x720:r=" + hz;
        // D3D11 textures go directly to NVENC and AMF. Host NV12 also works across adapters.
        string filter = mode == VideoMode.Nvidia || mode == VideoMode.Amd
                            ? ""
                            : ",hwdownload,format=bgra,format=" + (mode == VideoMode.Cpu ? "yuv420p" : "nv12");
        return "-filter_complex_threads 1 -filter_complex \"ddagrab=output_idx=" + screen + ":framerate=" + hz +
               ":draw_mouse=1" + filter + "\"";
    }
    public static string Codec(VideoMode mode, int kbps, int hz)
    {
        string opt;
        switch (mode)
        {
        case VideoMode.Nvidia:
        case VideoMode.NvidiaCopy:
            opt =
                "h264_nvenc -surfaces 4 -threads 1 -preset p3 -tune ll -rc cbr -delay 0 -zerolatency 1 -no-scenecut 1";
            break;
        case VideoMode.Amd:
        case VideoMode.AmdCopy:
            opt = "h264_amf -usage lowlatency -quality speed -rc cbr -forced_idr 1 -header_spacing " + (hz / 2);
            break;
        case VideoMode.Intel:
            opt = "h264_qsv -preset veryfast -async_depth 1 -forced_idr 1 -idr_interval 0 -pix_fmt nv12";
            break;
        default:
            opt = "libx264 -threads 2 -preset ultrafast -tune zerolatency -pix_fmt yuv420p -sc_threshold 0";
            break;
        }
        return opt + " -b:v " + kbps + "k -maxrate " + kbps + "k -bufsize " + (kbps / 2) + "k -g " + (hz / 2) +
               " -bf 0";
    }
    public static string Capture(VideoMode mode, int screen, int hz, int kbps, bool demo)
    {
        return Source(mode, screen, hz, demo) + " -an -c:v " + Codec(mode, kbps, hz) + " -r " + hz +
               " -fps_mode cfr -f mpegts -muxdelay 0 -pat_period 1000 -flush_packets 1 pipe:1";
    }
}
