using RamCleaner.Infrastructure;
using RamCleaner.Interop;
using System.Runtime.InteropServices;

namespace RamCleaner.Core
{
    [Flags]
    internal enum MemoryRegions
    {
        None                  = 0,
        WorkingSet            = 1 << 0,
        SystemFileCache       = 1 << 1,
        StandbyPriority0List  = 1 << 2,
        StandbyList           = 1 << 3,
        ModifiedPageList      = 1 << 4,
        CombineMemoryLists    = 1 << 5,
        RegistryCache         = 1 << 6,
        ModifiedFileCache     = 1 << 7,
        ProcessWorkingSet     = 1 << 8,
        All = WorkingSet | SystemFileCache | StandbyPriority0List | StandbyList |
              ModifiedPageList | CombineMemoryLists | RegistryCache | ModifiedFileCache | ProcessWorkingSet,
    }

    /// <summary>
    /// ファイルシステムキャッシュとメモリリストのクリーン処理を管理します。
    /// </summary>
    internal static class FileSystemCacheCleaner
    {
        /// <summary>
        /// 指定されたメモリ領域をクリーンします。
        /// </summary>
        internal static bool Clear(MemoryRegions regions, bool verbose)
        {
            PrivilegeManager.EnableMemoryCleanPrivileges();
            bool succeeded = true;

            if ((regions & MemoryRegions.WorkingSet) != 0)
                succeeded &= Run("WorkingSet", () => ClearMemoryList(MemoryClearType.MemoryEmptyWorkingSets), verbose);

            if ((regions & MemoryRegions.SystemFileCache) != 0)
                succeeded &= Run("SystemFileCache", ClearFileSystemCache, verbose);

            if ((regions & MemoryRegions.ModifiedFileCache) != 0)
                succeeded &= Run("ModifiedFileCache", ClearModifiedFileCache, verbose);

            if ((regions & MemoryRegions.ModifiedPageList) != 0)
                succeeded &= Run("ModifiedPageList", () => ClearMemoryList(MemoryClearType.MemoryFlushModifiedList), verbose);

            if ((regions & MemoryRegions.StandbyList) != 0)
                succeeded &= Run("StandbyList", () => ClearMemoryList(MemoryClearType.MemoryPurgeStandbyList), verbose);

            if ((regions & MemoryRegions.StandbyPriority0List) != 0)
                succeeded &= Run("StandbyPriority0List", () => ClearMemoryList(MemoryClearType.MemoryPurgeLowPriorityStandbyList), verbose);

            if ((regions & MemoryRegions.RegistryCache) != 0)
            {
                if (OperatingSystem.IsWindowsVersionAtLeast(6, 3))
                    succeeded &= Run("RegistryCache", SystemMemoryHelper.ReconcileRegistryCache, verbose);
                else
                    WriteSkipped("RegistryCache", "Windows 8.1以降が必要です");
            }

            if ((regions & MemoryRegions.CombineMemoryLists) != 0)
            {
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0))
                    succeeded &= Run("CombineMemoryLists", SystemMemoryHelper.CombinePhysicalMemory, verbose);
                else
                    WriteSkipped("CombineMemoryLists", "Windows 10以降が必要です");
            }

            return succeeded;
        }

        /// <summary>
        /// ファイルシステムキャッシュをクリーンします。
        /// </summary>
        private static void ClearFileSystemCache()
        {
            if (Environment.Is64BitProcess)
            {
                SystemMemoryHelper.SetFileSystemCacheInformation(new SYSTEM_CACHE_INFORMATION_64_BIT
                {
                    MinimumWorkingSet = -1L,
                    MaximumWorkingSet = -1L
                });
            }
            else
            {
                SystemMemoryHelper.SetFileSystemCacheInformation(new SYSTEM_CACHE_INFORMATION
                {
                    MinimumWorkingSet = uint.MaxValue,
                    MaximumWorkingSet = uint.MaxValue
                });
            }
        }

        /// <summary>
        /// システムメモリリストコマンドを実行します。
        /// </summary>
        private static void ClearMemoryList(MemoryClearType type)
        {
            SystemMemoryHelper.SetSystemMemoryListInformation(type);
        }

        /// <summary>
        /// 接続済みの固定ドライブバッファをフラッシュします。
        /// </summary>
        private static void ClearModifiedFileCache()
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                    continue;

                string volumeName = @"\\.\" + drive.Name[..1] + ":";
                using SafeHandle handle = NativeMethods.CreateFile(
                    volumeName,
                    0x40000000,
                    0x00000003,
                    IntPtr.Zero,
                    3,
                    0,
                    IntPtr.Zero);

                if (handle.IsInvalid)
                {
                    int error = Marshal.GetLastPInvokeError();
                    throw new InvalidOperationException(
                        $"ボリューム {volumeName} を開けませんでした。{NativeErrorFormatter.Format("CreateFile", error)}");
                }

                if (!NativeMethods.FlushFileBuffers(handle))
                {
                    int error = Marshal.GetLastPInvokeError();
                    throw new InvalidOperationException(
                        $"ボリューム {volumeName} のフラッシュに失敗しました。{NativeErrorFormatter.Format("FlushFileBuffers", error)}");
                }
            }
        }

        private static bool Run(string name, Action action, bool verbose)
        {
            try
            {
                action();
                if (verbose)
                    Console.WriteLine($"[OK] {name}");
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ERROR] operation={name} exception={ex.GetType().Name} message={ex.Message}");
                return false;
            }
        }

        private static void WriteSkipped(string name, string reason)
        {
            Console.Error.WriteLine($"[SKIP] {name}: {reason}");
        }
    }
}
