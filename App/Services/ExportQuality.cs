using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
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
    private const int DxgiErrorNotFound = unchecked((int)0x887A0002);
    private const uint DxgiAdapterFlagSoftware = 2;
    private static readonly Guid IidDxgiFactory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");
    private static readonly Regex BlackwellRtxRegex = new(@"\bRTX\s*50[5-9]0\b|\bRTX\b.*\bBLACKWELL\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AnyRtxRegex = new(@"\bRTX\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex RadeonRegex = new(@"\bRADEON\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint AdapterLuidLow;
        public int AdapterLuidHigh;
        public uint Flags;
    }

    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        void _SetPrivateData();
        void _SetPrivateDataInterface();
        void _GetPrivateData();
        void _GetParent();
        void _EnumAdapters();
        void _MakeWindowAssociation();
        void _GetWindowAssociation();
        void _CreateSwapChain();
        void _CreateSoftwareAdapter();
        [PreserveSig] int EnumAdapters1(uint adapter, out IDXGIAdapter1? ppAdapter);
        [PreserveSig] int IsCurrent();
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        void _SetPrivateData();
        void _SetPrivateDataInterface();
        void _GetPrivateData();
        void _GetParent();
        void _EnumOutputs();
        void _GetDesc();
        void _CheckInterfaceSupport();
        [PreserveSig] int GetDesc1(out AdapterDesc1 pDesc);
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid riid, [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1? factory);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? name, int index, ref Display device, int flags);

    internal static IEnumerable<string> Names()
    {
        if (!OperatingSystem.IsWindows()) return [];
        var dxgi = TryEnumerateDxgi();
        if (dxgi.Count > 0) return dxgi;
        var displays = new List<string>();
        var device = new Display { Size = Marshal.SizeOf<Display>() };
        for (var i = 0; EnumDisplayDevices(null, i, ref device, 0); ++i)
            if (!string.IsNullOrWhiteSpace(device.Description)) displays.Add(device.Description);
        return displays;
    }

    private static List<string> TryEnumerateDxgi()
    {
        var result = new List<string>();
        IDXGIFactory1? factory = null;
        try
        {
            if (CreateDXGIFactory1(in IidDxgiFactory1, out factory) < 0 || factory is null) return result;
            for (uint i = 0; ; ++i)
            {
                var hr = factory.EnumAdapters1(i, out var adapter);
                if (hr == DxgiErrorNotFound || hr < 0 || adapter is null) break;
                try
                {
                    if (adapter.GetDesc1(out var desc) >= 0
                        && (desc.Flags & DxgiAdapterFlagSoftware) == 0
                        && !string.IsNullOrWhiteSpace(desc.Description))
                    {
                        result.Add(desc.Description);
                    }
                }
                finally { MediaFoundationInterop.ReleaseCom(adapter); }
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or COMException)
        {
        }
        finally { MediaFoundationInterop.ReleaseCom(factory); }
        return result;
    }

    internal static int Recommend(IEnumerable<string> names, IEnumerable<string> available)
    {
        var cards = names.Where(n => !string.IsNullOrWhiteSpace(n)).ToArray();
        var vendors = available.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (vendors.Contains("NVIDIA") && cards.Any(c => BlackwellRtxRegex.IsMatch(c)))
            return NrLayer.InitialModelIndex("original", vendors);
        if (vendors.Contains("NVIDIA") && cards.Any(c => AnyRtxRegex.IsMatch(c)))
            return NrLayer.InitialModelIndex("sf-performance", vendors);
        if (vendors.Contains("AMD") && cards.Any(c => RadeonRegex.IsMatch(c)))
            return NrLayer.InitialModelIndex("amd-small", vendors);
        return vendors.Contains("NVIDIA")
            ? NrLayer.InitialModelIndex("sf-performance", vendors)
            : NrLayer.InitialModelIndex("", vendors);
    }
}
