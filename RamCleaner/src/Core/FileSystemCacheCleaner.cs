using RamCleaner.Infrastructure;
using RamCleaner.Interop;
using System.Runtime.InteropServices;

namespace RamCleaner.Core
{
    /// <summary>
    /// ファイルシステムキャッシュとメモリリストのクリーン処理を管理します。
    /// </summary>
    internal static class FileSystemCacheCleaner
    {
        private const uint GenericWriteAccess = 0x40000000;
        private const uint ShareReadWrite = 0x00000003;
        private const uint OpenExisting = 3;

        internal readonly record struct FixedDrive(string VolumeName);

        internal readonly record struct BatchResult(int Succeeded, int Failed)
        {
            internal bool IsSuccess => Failed == 0;
        }

        internal interface ICacheOperations
        {
            bool Is64BitProcess { get; }
            bool IsRegistryCacheSupported();
            bool IsCombineMemoryListsSupported();
            IReadOnlyList<FixedDrive> GetFixedDrives();
            bool FlushFixedDrive(FixedDrive drive);
            void SetSystemMemoryList(MemoryClearType type);
            void SetFileSystemCache();
            void ReconcileRegistryCache();
            void CombinePhysicalMemory();
        }

        internal sealed class WindowsCacheOperations : ICacheOperations
        {
            private readonly IFileBufferNativeProvider fileBufferProvider;
            private readonly INativeMemoryProvider memoryProvider;

            public WindowsCacheOperations(
                IFileBufferNativeProvider? fileBufferProvider = null,
                INativeMemoryProvider? memoryProvider = null)
            {
                this.fileBufferProvider = fileBufferProvider ?? new WindowsNativeProvider();
                this.memoryProvider = memoryProvider ?? new WindowsNativeProvider();
            }

            public bool Is64BitProcess => Environment.Is64BitProcess;

            public bool IsRegistryCacheSupported() =>
                OperatingSystem.IsWindowsVersionAtLeast(6, 3);

            public bool IsCombineMemoryListsSupported() =>
                OperatingSystem.IsWindowsVersionAtLeast(10, 0);

            public IReadOnlyList<FixedDrive> GetFixedDrives()
            {
                var drives = new List<FixedDrive>();
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                        continue;

                    drives.Add(new FixedDrive(@"\\.\" + drive.Name[..1] + ":"));
                }
                return drives;
            }

            public bool FlushFixedDrive(FixedDrive drive) =>
                FileSystemCacheCleaner.FlushFixedDrive(
                    drive,
                    fileBufferProvider);

            public void SetSystemMemoryList(MemoryClearType type) =>
                SystemMemoryHelper.SetSystemMemoryListInformation(type, memoryProvider);

            public void SetFileSystemCache() =>
                FileSystemCacheCleaner.ClearFileSystemCache(Is64BitProcess, memoryProvider);

            public void ReconcileRegistryCache() =>
                SystemMemoryHelper.ReconcileRegistryCache(memoryProvider);

            public void CombinePhysicalMemory() =>
                SystemMemoryHelper.CombinePhysicalMemory(memoryProvider);
        }

        /// <summary>
        /// 指定されたメモリ領域をクリーンします。
        /// </summary>
        internal static bool Clear(MemoryRegions regions, bool verbose)
        {
            return Clear(
                regions,
                verbose,
                PrivilegeManager.EnableMemoryCleanPrivileges,
                new WindowsCacheOperations(),
                Console.Out,
                Console.Error);
        }

        internal static bool Clear(
            MemoryRegions regions,
            bool verbose,
            Action enablePrivileges)
        {
            return Clear(
                regions,
                verbose,
                enablePrivileges,
                new WindowsCacheOperations(),
                Console.Out,
                Console.Error);
        }

        internal static bool Clear(
            MemoryRegions regions,
            bool verbose,
            Action enablePrivileges,
            TextWriter output,
            TextWriter error)
        {
            return Clear(
                regions,
                verbose,
                enablePrivileges,
                new WindowsCacheOperations(),
                output,
                error);
        }

        internal static bool Clear(
            MemoryRegions regions,
            bool verbose,
            Action enablePrivileges,
            ICacheOperations operations,
            TextWriter? output = null,
            TextWriter? error = null)
        {
            output ??= Console.Out;
            error ??= Console.Error;
            try
            {
                enablePrivileges();
            }
            catch (Exception ex)
            {
                error.WriteLine(
                    $"[ERROR] operation=Privileges exception={ex.GetType().Name} message={ex.Message}");
                return false;
            }

            bool succeeded = true;

            if ((regions & MemoryRegions.WorkingSet) != 0)
                succeeded &= Run("WorkingSet", () => operations.SetSystemMemoryList(MemoryClearType.MemoryEmptyWorkingSets), verbose, output, error);

            if ((regions & MemoryRegions.SystemFileCache) != 0)
                succeeded &= Run("SystemFileCache", operations.SetFileSystemCache, verbose, output, error);

            if ((regions & MemoryRegions.ModifiedFileCache) != 0)
                succeeded &= Run("ModifiedFileCache", () => ClearModifiedFileCache(operations, error), verbose, output, error);

            if ((regions & MemoryRegions.ModifiedPageList) != 0)
                succeeded &= Run("ModifiedPageList", () => operations.SetSystemMemoryList(MemoryClearType.MemoryFlushModifiedList), verbose, output, error);

            if ((regions & MemoryRegions.StandbyList) != 0)
                succeeded &= Run("StandbyList", () => operations.SetSystemMemoryList(MemoryClearType.MemoryPurgeStandbyList), verbose, output, error);

            if ((regions & MemoryRegions.StandbyPriority0List) != 0)
                succeeded &= Run("StandbyPriority0List", () => operations.SetSystemMemoryList(MemoryClearType.MemoryPurgeLowPriorityStandbyList), verbose, output, error);

            if ((regions & MemoryRegions.RegistryCache) != 0)
            {
                succeeded &= RunOptionalRegion(
                    "RegistryCache",
                    operations.IsRegistryCacheSupported(),
                    "Windows 8.1以降が必要です",
                    operations.ReconcileRegistryCache,
                    verbose,
                    output,
                    error);
            }

            if ((regions & MemoryRegions.CombineMemoryLists) != 0)
            {
                succeeded &= RunOptionalRegion(
                    "CombineMemoryLists",
                    operations.IsCombineMemoryListsSupported(),
                    "Windows 10以降が必要です",
                    operations.CombinePhysicalMemory,
                    verbose,
                    output,
                    error);
            }

            return succeeded;
        }

        internal static bool RunOptionalRegion(
            string name,
            bool isSupported,
            string unsupportedReason,
            Action action,
            bool verbose,
            TextWriter? output = null,
            TextWriter? error = null)
        {
            output ??= Console.Out;
            error ??= Console.Error;
            if (!isSupported)
            {
                WriteSkipped(name, unsupportedReason, error);
                return true;
            }

            return Run(name, action, verbose, output, error);
        }

        /// <summary>
        /// ファイルシステムキャッシュをクリーンします。
        /// </summary>
        internal static void ClearFileSystemCache(
            bool is64BitProcess,
            INativeMemoryProvider provider)
        {
            if (is64BitProcess)
            {
                SystemMemoryHelper.SetFileSystemCacheInformation(new SYSTEM_CACHE_INFORMATION_64_BIT
                {
                    MinimumWorkingSet = -1L,
                    MaximumWorkingSet = -1L
                }, provider);
            }
            else
            {
                SystemMemoryHelper.SetFileSystemCacheInformation(new SYSTEM_CACHE_INFORMATION
                {
                    MinimumWorkingSet = uint.MaxValue,
                    MaximumWorkingSet = uint.MaxValue
                }, provider);
            }
        }

        /// <summary>
        /// 接続済みの固定ドライブバッファをフラッシュします。
        /// </summary>
        private static void ClearModifiedFileCache(
            ICacheOperations operations,
            TextWriter error)
        {
            var result = RunFixedDriveBatch(
                operations.GetFixedDrives(),
                operations.FlushFixedDrive,
                error);
            if (!result.IsSuccess)
                throw new InvalidOperationException(
                    $"Modified file cache のドライブ処理に失敗しました: 成功={result.Succeeded}, 失敗={result.Failed}");
        }

        internal static BatchResult RunFixedDriveBatch(
            IEnumerable<FixedDrive> drives,
            Func<FixedDrive, bool> flush,
            TextWriter? error = null)
        {
            error ??= Console.Error;
            int succeeded = 0;
            int failed = 0;

            foreach (var drive in drives)
            {
                try
                {
                    if (flush(drive))
                        succeeded++;
                    else
                        failed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    error.WriteLine(
                        $"[ERROR] operation=ModifiedFileCache volume={drive.VolumeName} exception={ex.GetType().Name} message={ex.Message}");
                }
            }

            return new BatchResult(succeeded, failed);
        }

        internal static bool FlushFixedDrive(
            FixedDrive drive,
            IFileBufferNativeProvider provider)
        {
            using SafeHandle handle = provider.CreateFile(
                drive.VolumeName,
                GenericWriteAccess,
                ShareReadWrite,
                IntPtr.Zero,
                OpenExisting,
                0,
                IntPtr.Zero);

            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastPInvokeError();
                throw new InvalidOperationException(
                    $"ボリューム {drive.VolumeName} を開けませんでした。{NativeErrorFormatter.Format("CreateFile", error)}");
            }

            if (!provider.FlushFileBuffers(handle))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new InvalidOperationException(
                    $"ボリューム {drive.VolumeName} のフラッシュに失敗しました。{NativeErrorFormatter.Format("FlushFileBuffers", error)}");
            }

            return true;
        }

        private static bool Run(
            string name,
            Action action,
            bool verbose,
            TextWriter output,
            TextWriter error)
        {
            try
            {
                action();
                if (verbose)
                    output.WriteLine($"[OK] {name}");
                return true;
            }
            catch (Exception ex)
            {
                error.WriteLine($"[ERROR] operation={name} exception={ex.GetType().Name} message={ex.Message}");
                return false;
            }
        }

        private static void WriteSkipped(string name, string reason, TextWriter error)
        {
            error.WriteLine($"[SKIP] {name}: {reason}");
        }
    }
}
