using System;
using System.Runtime.InteropServices;

namespace LarpLauncher
{
    internal static class GraphicsMemory
    {
        private const uint SoftwareAdapter = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId, DeviceId, SubSystemId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public uint LuidLowPart;
            public int LuidHighPart;
            public uint Flags;
        }

        [DllImport("dxgi.dll", ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumAdapters1(IntPtr factory, uint index, out IntPtr adapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDesc1(IntPtr adapter, out AdapterDescription description);

        public static int ReadDedicatedGiB(uint vendorId)
        {
            var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory;
            if (CreateDXGIFactory1(ref iid, out factory) < 0 || factory == IntPtr.Zero) return 0;
            try
            {
                // Slots declared by IDXGIFactory1::EnumAdapters1 and IDXGIAdapter1::GetDesc1.
                var enumerate = (EnumAdapters1)Marshal.GetDelegateForFunctionPointer(Slot(factory, 12), typeof(EnumAdapters1));
                ulong largest = 0;
                for (uint i = 0; ; i++)
                {
                    IntPtr adapter;
                    if (enumerate(factory, i, out adapter) < 0 || adapter == IntPtr.Zero) break;
                    try
                    {
                        var describe = (GetDesc1)Marshal.GetDelegateForFunctionPointer(Slot(adapter, 10), typeof(GetDesc1));
                        AdapterDescription description;
                        if (describe(adapter, out description) >= 0 && description.VendorId == vendorId &&
                            (description.Flags & SoftwareAdapter) == 0)
                            largest = Math.Max(largest, description.DedicatedVideoMemory.ToUInt64());
                    }
                    finally { Marshal.Release(adapter); }
                }
                return (int)Math.Round(largest / 1073741824.0);
            }
            finally { Marshal.Release(factory); }
        }

        public static string RecommendedSeries(int dedicatedGiB)
        {
            return dedicatedGiB > 0 && dedicatedGiB < 16 ? "series-s" : "series-x";
        }

        public static string ProfileHint(int dedicatedGiB)
        {
            if (dedicatedGiB == 0) return LauncherText.Get("VRAM unknown. Try Series S for 8-12 GB or Series X for 16 GB and up.", "显存未知。8–12 GB 可选 Series S，16 GB 或以上可选 Series X。");
            string series = RecommendedSeries(dedicatedGiB) == "series-s" ? "Series S" : "Series X";
            return LauncherText.Get("Detected ", "检测到 ") + dedicatedGiB + LauncherText.Get(" GB of VRAM. Suggested preset: Xbox ", " GB 显存。建议选择 Xbox ") + series;
        }

        private static IntPtr Slot(IntPtr instance, int slot)
        {
            return Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size);
        }
    }
}
