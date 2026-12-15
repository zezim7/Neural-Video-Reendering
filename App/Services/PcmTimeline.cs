using System.IO;
using System.Runtime.InteropServices;
using static VideoNR.Services.MediaFoundationInterop;

namespace VideoNR.Services;

// Never send PCM beyond confirmed video. A final AAC block can span two edits.
// Cumulative rounding at cut boundaries avoids per-clip rounding drift.
internal sealed class PcmTimeline(long originHns, Action<long, byte[], int, int> write)
{
    private const int FrameBytes = 4; // 48 kHz, signed stereo, 16 bit
    private static readonly byte[] Silence = new byte[2400 * FrameBytes];
    private readonly Queue<(long Start, byte[] Data)> pending = new();
    private long cursor = ToFrames(originHns);
    private long buffered;

    internal static long ToFrames(long hns) => checked((long)Math.Round(hns * 0.0048));
    internal static long ToTime(long frames) => checked((long)Math.Round(frames * (10000000d / 48000)));

    internal void Enqueue(long startHns, byte[] data)
    {
        if (data.Length % FrameBytes != 0) throw new IOException("Bloco PCM incompleto.");
        buffered += data.Length;
        if (buffered > 32 * 1024 * 1024) throw new IOException("Áudio excessivamente adiantado em relação ao vídeo.");
        pending.Enqueue((ToFrames(startHns), data));
    }

    internal void Drain(long endHns, bool final, CancellationToken token)
    {
        long limit = ToFrames(endHns);
        while (pending.TryPeek(out var block) && cursor < limit)
        {
            token.ThrowIfCancellationRequested();
            if (block.Start >= limit) break;
            FillSilence(block.Start, token);
            long end = block.Start + block.Data.Length / FrameBytes;
            if (cursor < end)
            {
                var until = Math.Min(limit, end);
                write(cursor, block.Data, checked((int)(cursor - block.Start)), checked((int)(until - cursor)));
                cursor = until;
            }
            if (end > limit) break;
            pending.Dequeue();
            buffered -= block.Data.Length;
        }
        if (final) FillSilence(limit, token);
    }

    private void FillSilence(long until, CancellationToken token)
    {
        while (cursor < until)
        {
            token.ThrowIfCancellationRequested();
            int count = (int)Math.Min(until - cursor, Silence.Length / FrameBytes);
            write(cursor, Silence, 0, count);
            cursor += count;
        }
    }

    internal static byte[] Read(IMFSample sample)
    {
        CheckHr(sample.ConvertToContiguousBuffer(out var buffer), "PCM buffer");
        try
        {
            CheckHr(buffer.Lock(out var ptr, out _, out var length), "PCM lock");
            try
            {
                var bytes = new byte[checked((int)length)];
                Marshal.Copy(ptr, bytes, 0, bytes.Length);
                return bytes;
            }
            finally { buffer.Unlock(); }
        }
        finally { ReleaseCom(buffer); }
    }

    internal static void Write(IMFSinkWriter writer, uint index, long start, byte[] data, int offset, int count)
    {
        uint size = checked((uint)count * FrameBytes);
        CheckHr(MFCreateMemoryBuffer(size, out var buffer), "PCM output buffer");
        IMFSample? sample = null;
        try
        {
            CheckHr(buffer.Lock(out var ptr, out _, out _), "PCM output lock");
            try { Marshal.Copy(data, offset * FrameBytes, ptr, (int)size); }
            finally { buffer.Unlock(); }
            CheckHr(buffer.SetCurrentLength(size), "PCM length");
            CheckHr(MFCreateSample(out sample), "PCM output");
            CheckHr(sample.AddBuffer(buffer), "PCM attach");
            CheckHr(sample.SetSampleTime(ToTime(start)), "PCM timestamp");
            CheckHr(sample.SetSampleDuration(ToTime(start + count) - ToTime(start)), "PCM duration");
            CheckHr(writer.WriteSample(index, sample), "PCM write");
        }
        finally { ReleaseCom(sample); ReleaseCom(buffer); }
    }
}
