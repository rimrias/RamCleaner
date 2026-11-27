using System.Runtime.InteropServices;
using RamCleaner.Core;
using RamCleaner.Interop;

namespace RamCleaner.Infrastructure
{
    internal readonly record struct MemorySnapshot(uint PercentUsed, ulong TotalPhysicalBytes, ulong AvailablePhysicalBytes)
    {
        internal ulong UsedPhysicalBytes =>
            AvailablePhysicalBytes > TotalPhysicalBytes
                ? throw new InvalidOperationException(
                    $"Invalid memory snapshot: available physical bytes ({AvailablePhysicalBytes}) exceeds total physical bytes ({TotalPhysicalBytes}).")
                : TotalPhysicalBytes - AvailablePhysicalBytes;
    }

    internal static class SystemMemoryHelper
    {
        private const int SystemFileCacheInformation = 0x0015;
        private const int SystemMemoryListInformation = 0x0050;
        private const int SystemRegistryReconciliationInformation = 0x009B;
        private const int SystemCombinePhysicalMemoryInformation = 0x0082;

        internal static MemorySnapshot GetMemorySnapshot()
        {
            return GetMemorySnapshot(new WindowsNativeProvider());
        }

        internal static MemorySnapshot GetMemorySnapshot(INativeMemoryProvider provider)
        {
            var status = new MEMORYSTATUSEX
            {
                dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
            };

            if (!provider.GlobalMemoryStatusEx(ref status))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new InvalidOperationException(NativeErrorFormatter.Format("GlobalMemoryStatusEx", error));
            }

            return new MemorySnapshot(status.dwMemoryLoad, status.ullTotalPhys, status.ullAvailPhys);
        }

        internal static bool ShouldExecute(int relativePercentThreshold, long absoluteUsedMemoryThresholdBytes, ThresholdMode thresholdMode)
        {
            if (relativePercentThreshold <= 0 && absoluteUsedMemoryThresholdBytes <= 0)
                return true;

            MemorySnapshot snapshot = GetMemorySnapshot();
            return ShouldExecute(
                snapshot,
                relativePercentThreshold,
                absoluteUsedMemoryThresholdBytes,
                thresholdMode);
        }

        internal static bool ShouldExecute(
            MemorySnapshot snapshot,
            int relativePercentThreshold,
            long absoluteUsedMemoryThresholdBytes,
            ThresholdMode thresholdMode)
        {
            bool percentEnabled = relativePercentThreshold > 0;
            bool absoluteEnabled = absoluteUsedMemoryThresholdBytes > 0;
            if (!percentEnabled && !absoluteEnabled)
                return true;

            bool percentSatisfied = percentEnabled &&
                snapshot.PercentUsed >= (uint)relativePercentThreshold;
            bool absoluteSatisfied = absoluteEnabled &&
                snapshot.UsedPhysicalBytes >= (ulong)absoluteUsedMemoryThresholdBytes;

            if (thresholdMode == ThresholdMode.And)
                return (!percentEnabled || percentSatisfied) &&
                    (!absoluteEnabled || absoluteSatisfied);

            return (percentEnabled && percentSatisfied) ||
                (absoluteEnabled && absoluteSatisfied);
        }

        internal static void SetSystemMemoryListInformation(MemoryClearType type)
        {
            SetSystemMemoryListInformation(type, new WindowsNativeProvider());
        }

        internal static void SetSystemMemoryListInformation(
            MemoryClearType type,
            INativeMemoryProvider provider)
        {
            int value = (int)type;
            unsafe
            {
                uint result = provider.NtSetSystemInformation(
                    SystemMemoryListInformation,
                    (IntPtr)(&value),
                    sizeof(int));
                if (result != 0)
                    throw new InvalidOperationException($"NtSetSystemInformation({type}) failed with NTSTATUS 0x{result:X8}.");
            }
        }

        internal static void SetFileSystemCacheInformation<T>(T cacheInfo) where T : unmanaged
        {
            SetFileSystemCacheInformation(cacheInfo, new WindowsNativeProvider());
        }

        internal static void SetFileSystemCacheInformation<T>(
            T cacheInfo,
            INativeMemoryProvider provider) where T : unmanaged
        {
            unsafe
            {
                uint result = provider.NtSetSystemInformation(
                    SystemFileCacheInformation,
                    (IntPtr)(&cacheInfo),
                    sizeof(T));
                if (result != 0)
                    throw new InvalidOperationException($"NtSetSystemInformation(SystemFileCacheInformation) failed with NTSTATUS 0x{result:X8}.");
            }
        }
        internal static void ReconcileRegistryCache()
        {
            ReconcileRegistryCache(new WindowsNativeProvider());
        }

        internal static void ReconcileRegistryCache(INativeMemoryProvider provider)
        {
            uint result = provider.NtSetSystemInformation(
                SystemRegistryReconciliationInformation,
                IntPtr.Zero,
                0);

            if (result != 0)
                throw new InvalidOperationException($"NtSetSystemInformation(SystemRegistryReconciliationInformation) failed with NTSTATUS 0x{result:X8}.");
        }

        internal static void CombinePhysicalMemory()
        {
            CombinePhysicalMemory(new WindowsNativeProvider());
        }

        internal static void CombinePhysicalMemory(INativeMemoryProvider provider)
        {
            if (Environment.Is64BitProcess)
            {
                var info = new MEMORY_COMBINE_INFORMATION_EX_64();
                unsafe
                {
                    uint result = provider.NtSetSystemInformation(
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
                    uint result = provider.NtSetSystemInformation(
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
