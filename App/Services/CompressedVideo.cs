using System.IO;
using static VideoNR.Services.MediaFoundationInterop;

namespace VideoNR.Services;

// Copy compressed pictures only when the decoder configuration is identical.
// Reordered frames or uncertain boundaries use the normal encoder path.
internal static class CompressedVideo
{
    private static readonly Guid KeyFrame = new("9cdf01d8-a0f0-43ba-b077-eaa06cbd728a");
    private static readonly Guid DecodeTime = new("73a954d4-09e2-4861-befc-94bd97c08e6e");
    private static readonly Guid SequenceHeader = new("3c036de7-3ad0-4c9e-9216-ee6d6ac21cb3");

    internal static IMFMediaType OpenType(string input, bool hevc)
    {
        CheckHr(MFCreateSourceReaderFromURL(input, null, out var reader), "Open video");
        try
        {
            CheckHr(reader.GetNativeMediaType(MfSourceReaderFirstVideoStream, 0, out var type), "Native video");
            if (type.GetGUID(in MfMtSubtype, out var codec) == 0 &&
                codec == (hevc ? MfVideoFormatHevc : MfVideoFormatH264) &&
                type.GetBlobSize(in SequenceHeader, out var size) == 0 && size > 0)
                return type;
            ReleaseCom(type);
            throw new InvalidDataException("Configuração de vídeo incompatível.");
        }
        finally { ReleaseCom(reader); }
    }

    internal static uint Configure(IMFSinkWriter writer, IMFMediaType type)
    {
        CheckHr(writer.AddStream(type, out var index), "Compressed output");
        CheckHr(writer.SetInputMediaType(index, type, null), "Compressed input");
        return index;
    }

    internal static void CheckType(IMFMediaType native, IMFMediaType expected)
    {
        // Check major type, format type and format data, then compare decoder parameters.
        if (native.IsEqual(expected, out var equal) < 0 || (equal & 7) != 7 ||
            !SamePair(native, expected, MfMtFrameSize) || !SamePair(native, expected, MfMtFrameRate))
            throw new InvalidDataException($"Os trechos exigem conversão (formato {equal}).");
        if (!SameHeader(native, expected)) throw new InvalidDataException("Parâmetros do codec incompatíveis.");
    }

    private static bool SamePair(IMFMediaType a, IMFMediaType b, Guid key) =>
        a.GetUINT64(in key, out var left) == 0 && b.GetUINT64(in key, out var right) == 0 && left == right;

    private static bool SameHeader(IMFMediaType a, IMFMediaType b)
    {
        if (a.GetBlobSize(in SequenceHeader, out uint length) != 0 || length == 0 || length > 1024 * 1024 ||
            b.GetBlobSize(in SequenceHeader, out uint other) != 0 || other != length) return false;
        var ptr = System.Runtime.InteropServices.Marshal.AllocHGlobal((int)length);
        try
        {
            byte[] Header(IMFMediaType t)
            {
                CheckHr(t.GetBlob(in SequenceHeader, ptr, length, out var written), "Codec header");
                if (written != length) throw new InvalidDataException("Cabeçalho inválido.");
                var bytes = new byte[length];
                System.Runtime.InteropServices.Marshal.Copy(ptr, bytes, 0, bytes.Length);
                return bytes;
            }
            return Header(a).SequenceEqual(Header(b));
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr); }
    }

    internal static void Copy(IMFSinkWriter writer, uint index, IMFSample sample, long ts, long output,
        bool first, long previous)
    {
        if (output <= previous || (first && (sample.GetUINT32(in KeyFrame, out var key) != 0 || key == 0)))
            throw new InvalidDataException("O corte requer recodificação.");
        if (sample.GetUINT64(in DecodeTime, out var dts) == 0)
        {
            if ((long)dts != ts) throw new InvalidDataException("Quadros fora da ordem de apresentação.");
            CheckHr(sample.SetUINT64(in DecodeTime, (ulong)output), "Decode time");
        }
        CheckHr(sample.SetSampleTime(output), "Compressed time");
        CheckHr(writer.WriteSample(index, sample), "Compressed video");
    }
}
