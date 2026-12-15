using System.Runtime.InteropServices;
using VideoNR.Models;

namespace VideoNR.Services;

internal static class ExportQuality
{
    internal static readonly int[] Choices = [0, 6, 10, 16, 24, 40, 60, 100, 150, 200];

    internal static List<CompositionSlice> Plan(IEnumerable<CompositionSlice> source, SegmentNrProfile global)
    {
        string[] Layers(TimelineSegment s) => (s.UseCustomNr ? s.CustomNr ?? global : global).EncodeActiveLayers();
        var result = new List<CompositionSlice>();
        foreach (var slice in source)
        {
            if (result.Count > 0 && result[^1] is var prior &&
                string.Equals(prior.Segment.SourcePath, slice.Segment.SourcePath, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(prior.SourceEnd - slice.SourceStart) <= 1e-7 &&
                Math.Abs(prior.TimelineEnd - slice.TimelineStart) <= 1e-7 &&
                Layers(prior.Segment).SequenceEqual(Layers(slice.Segment)))
            {
                result[^1] = prior with { SourceEnd = slice.SourceEnd, TimelineEnd = slice.TimelineEnd };
            }
            else result.Add(slice);
        }
        return result;
    }
}

internal static class GraphicsAdapter
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Display
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? name, int index, ref Display device, int flags);

    internal static IEnumerable<string> Names()
    {
        if (!OperatingSystem.IsWindows()) yield break;
        var device = new Display { Size = Marshal.SizeOf<Display>() };
        for (var i = 0; EnumDisplayDevices(null, i, ref device, 0); ++i)
            if (!string.IsNullOrWhiteSpace(device.Description)) yield return device.Description;
    }

    internal static int Recommend(IEnumerable<string> names, IEnumerable<string> available)
    {
        var cards = string.Join(" ", names).ToUpperInvariant();
        var vendors = available.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (vendors.Contains("NVIDIA") && cards.Contains("RTX 50")) return 0;
        if (vendors.Contains("NVIDIA") && cards.Contains("RTX")) return 1;
        if (vendors.Contains("AMD") && cards.Contains("RADEON")) return 3;
        return vendors.Contains("NVIDIA") ? 1 : NrLayer.InitialModelIndex("", vendors);
    }
}
