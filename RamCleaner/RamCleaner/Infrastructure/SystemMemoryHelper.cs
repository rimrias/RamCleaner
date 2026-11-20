using System.ComponentModel;
using System.Runtime.InteropServices;
using RamCleaner.Interop;

namespace RamCleaner.Infrastructure
{
    internal readonly record struct MemorySnapshot(uint PercentUsed, ulong TotalPhysicalBytes, ulong AvailablePhysicalBytes)
    {
        internal ulong UsedPhysicalBytes => TotalPhysicalBytes - AvailablePhysicalBytes;
    }

    internal static class SystemMemoryHelper
    {
        private const int SystemFileCacheInformation  = 0x0015;
        private const int SystemMemoryListInformation = 0x0050;
        private const int SystemRegistryReconciliationInformation = 0x009B;
        private const int SystemCombinePhysicalMemoryInformation = 0x0082;

        internal static MemorySnapshot GetMemorySnapshot()
        {
            var status = new MEMORYSTATUSEX
            {
                dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
            };

            if (!NativeMethods.GlobalMemoryStatusEx(ref status))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new InvalidOperationException(NativeErrorFormatter.Format("GlobalMemoryStatusEx", error));
            }

            return new MemorySnapshot(status.dwMemoryLoad, status.ullTotalPhys, status.ullAvailPhys);
        }

        internal static bool IsMemoryUsageAtLeast(int percent)
        {
            if (percent <= 0)
                return true;

            if (percent > 100)
                throw new ArgumentOutOfRangeException(nameof(percent), "percent must be between 1 and 100.");

            return GetMemorySnapshot().PercentUsed >= percent;
        }

        internal static bool IsUsedMemoryAtLeast(long bytesThreshold)
        {
            if (bytesThreshold <= 0)
                return true;

            return GetMemorySnapshot().UsedPhysicalBytes >= (ulong)bytesThreshold;
        }

        internal static bool ShouldExecute(int relativePercentThreshold, long absoluteUsedMemoryThresholdBytes, ThresholdMode thresholdMode)
        {
            if (relativePercentThreshold <= 0 && absoluteUsedMemoryThresholdBytes <= 0)
                return true;

            MemorySnapshot snapshot = GetMemorySnapshot();
            bool percentSatisfied = relativePercentThreshold <= 0 || snapshot.PercentUsed >= relativePercentThreshold;
            bool absoluteSatisfied = absoluteUsedMemoryThresholdBytes <= 0 || snapshot.UsedPhysicalBytes >= (ulong)absoluteUsedMemoryThresholdBytes;

            if (thresholdMode == ThresholdMode.And)
                return percentSatisfied && absoluteSatisfied;

            return percentSatisfied || absoluteSatisfied;
        }

        internal static void SetSystemMemoryListInformation(MemoryClearType type)
        {
            int value = (int)type;
            unsafe
            {
                uint result = NativeMethods.NtSetSystemInformation(SystemMemoryListInformation, (IntPtr)(&value), sizeof(int));
                if (result != 0)
                    throw new InvalidOperationException($"NtSetSystemInformation({type}) failed with NTSTATUS 0x{result:X8}.");
            }
        }

        internal static void SetFileSystemCacheInformation<T>(T cacheInfo) where T : unmanaged
        {
            unsafe
            {
                uint result = NativeMethods.NtSetSystemInformation(SystemFileCacheInformation, (IntPtr)(&cacheInfo), sizeof(T));
                if (result != 0)
                    throw new InvalidOperationException($"NtSetSystemInformation(SystemFileCacheInformation) failed with NTSTATUS 0x{result:X8}.");
            }
        }
        internal static void ReconcileRegistryCache()
        {
            uint result = NativeMethods.NtSetSystemInformation(
                SystemRegistryReconciliationInformation,
                IntPtr.Zero,
                0);

            if (result != 0)
                throw new InvalidOperationException($"NtSetSystemInformation(SystemRegistryReconciliationInformation) failed with NTSTATUS 0x{result:X8}.");
        }

        internal static void CombinePhysicalMemory()
        {
            if (Environment.Is64BitProcess)
            {
                var info = new MEMORY_COMBINE_INFORMATION_EX_64();
                unsafe
                {
                    uint result = NativeMethods.NtSetSystemInformation(
                        SystemCombinePhysicalMemoryInformation,
                        (IntPtr)(&info),
                        sizeof(MEMORY_COMBINE_INFORMATION_EX_64));

                    if (result != 0)
                        throw new InvalidOperationException($"NtSetSystemInformation(SystemCombinePhysicalMemoryInformation) failed with NTSTATUS 0x{result:X8}.");
                }
            }
            else
            {
                var info = new MEMORY_COMBINE_INFORMATION_EX_32();
                unsafe
                {
                    uint result = NativeMethods.NtSetSystemInformation(
                        SystemCombinePhysicalMemoryInformation,
                        (IntPtr)(&info),
                        sizeof(MEMORY_COMBINE_INFORMATION_EX_32));

                    if (result != 0)
                        throw new InvalidOperationException($"NtSetSystemInformation(SystemCombinePhysicalMemoryInformation) failed with NTSTATUS 0x{result:X8}.");
                }
            }
        }
    }
}
