using System.Runtime.InteropServices;

namespace RamCleaner.Interop
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct SYSTEM_CACHE_INFORMATION
    {
        public readonly uint CurrentSize;
        public readonly uint PeakSize;
        public readonly uint PageFaultCount;
        public uint MinimumWorkingSet;
        public uint MaximumWorkingSet;
        public readonly uint Unused1;
        public readonly uint Unused2;
        public readonly uint Unused3;
        public readonly uint Unused4;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct SYSTEM_CACHE_INFORMATION_64_BIT
    {
        public readonly long CurrentSize;
        public readonly long PeakSize;
        public readonly long PageFaultCount;
        public long MinimumWorkingSet;
        public long MaximumWorkingSet;
        public readonly long Unused1;
        public readonly long Unused2;
        public readonly long Unused3;
        public readonly long Unused4;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct TokPriv1Luid
    {
        public int Count;
        public LUID Luid;
        public int Attr;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MEMORY_COMBINE_INFORMATION_EX_32
    {
        public IntPtr Handle;
        public uint PagesCombined;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MEMORY_COMBINE_INFORMATION_EX_64
    {
        public IntPtr Handle;
        public ulong PagesCombined;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }
}
