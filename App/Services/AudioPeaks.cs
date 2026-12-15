using System.IO;
using System.Runtime.InteropServices;
using static VideoNR.Services.MediaFoundationInterop;

namespace VideoNR.Services;

internal static class AudioPeaks
{
    internal const int PerSecond = 50;
    internal static byte[] Read(string path, CancellationToken token)
    {
        CheckHr(MFStartup(MfApiVersion, MfStartupNoSocket), "MFStartup");
        IMFSourceReader? reader = null;
        IMFMediaType? type = null;
        try
        {
            CheckHr(MFCreateSourceReaderFromURL(path, null, out reader), "Abrir áudio");
            CheckHr(reader.SetStreamSelection(MfSourceReaderAllStreams, false), "Desmarcar faixas");
            if (reader.SetStreamSelection(MfSourceReaderFirstAudioStream, true) < 0) return [];
            CheckHr(MFCreateMediaType(out type), "PCM");
            CheckHr(type.SetGUID(in MfMtMajorType, in MfMediaTypeAudio), "Áudio");
            CheckHr(type.SetGUID(in MfMtSubtype, in MfAudioFormatPcm), "PCM");
            CheckHr(type.SetUINT32(in MfMtAudioSamplesPerSecond, 48000), "48 kHz");
            CheckHr(type.SetUINT32(in MfMtAudioBitsPerSample, 16), "16 bits");
            CheckHr(type.SetUINT32(in MfMtAudioNumChannels, 2), "Estéreo");
            CheckHr(reader.SetCurrentMediaType(MfSourceReaderFirstAudioStream, IntPtr.Zero, type), "Formato de áudio");
            var peaks = new List<byte>();
            int empty = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var hr = reader.ReadSample(MfSourceReaderFirstAudioStream, 0, out _, out var flags, out var pts, out var sample);
                try
                {
                    CheckHr(hr, "Leitura do áudio");
                    if ((flags & MfSourceReaderFlagError) != 0 || ++empty > 256) throw new IOException("Erro de leitura de áudio.");
                    if (sample != null)
                    {
                        empty = 0;
                        var frame = PcmTimeline.ToFrames(pts);
                        var pcm = MemoryMarshal.Cast<byte, short>(PcmTimeline.Read(sample).AsSpan());
                        for (int i = 0; i + 1 < pcm.Length; i += 2, frame++)
                        {
                            if (frame < 0) continue;
                            var bin = checked((int)(frame / (48000 / PerSecond)));
                            if (bin > 24 * 60 * 60 * PerSecond) return peaks.ToArray();
                            while (peaks.Count <= bin) peaks.Add(0);
                            int amplitude = Math.Max(Math.Abs((int)pcm[i]), Math.Abs((int)pcm[i+1]));
                            peaks[bin] = Math.Max(peaks[bin], (byte)Math.Min(255, amplitude >> 7));
                        }
                    }
                    if ((flags & MfSourceReaderFlagEndOfStream) != 0) break;
                }
                finally { ReleaseCom(sample); }
            }
            return peaks.ToArray();
        }
        finally { ReleaseCom(type); ReleaseCom(reader); _ = MFShutdown(); }
    }
}
