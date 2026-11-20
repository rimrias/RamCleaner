using RamCleaner.Core;
using RamCleaner.Infrastructure;

namespace RamCleaner
{
    /// <summary>
    /// RAMクリーニングアプリケーションのエントリーポイント。
    /// </summary>
    internal enum ThresholdMode
    {
        And,
        Or
    }

    internal static class Program
    {
        /// <summary>
        /// アプリケーションのメインメソッド。
        /// </summary>
        /// <param name="args">コマンドライン引数。</param>
        static int Main(string[] args)
        {
            if (args.Any(arg => arg is "--help" or "-h"))
            {
                PrintHelp();
                return 0;
            }

            if (!TryParseArgs(args, out var regions, out var verbose, out var configPath, out var memoryUsageThresholdPercent, out var usedMemoryThresholdBytes, out var thresholdMode))
            {
                PrintHelp();
                return 2;
            }

            return ExecuteMemoryCleaning(regions, verbose, memoryUsageThresholdPercent, usedMemoryThresholdBytes, thresholdMode);
        }

        /// <summary>
        /// コマンドライン引数を解析します。
        /// </summary>
        private static bool TryParseArgs(
            string[] args,
            out MemoryRegions regions,
            out bool verbose,
            out string configPath,
            out int memoryUsageThresholdPercent,
            out long usedMemoryThresholdBytes,
            out ThresholdMode thresholdMode)
        {
            regions = MemoryRegions.None;
            configPath = Path.Combine(AppContext.BaseDirectory, "RamCleaner.ini");
            verbose = false;
            memoryUsageThresholdPercent = 0;
            usedMemoryThresholdBytes = 0;
            thresholdMode = ThresholdMode.And;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--config":
                        if (i + 1 >= args.Length)
                            return false;

                        configPath = args[++i];
                        if (!Path.IsPathFullyQualified(configPath))
                            configPath = Path.GetFullPath(configPath);
                        break;
                    case "--help":
                    case "-h":
                        break;
                    default:
                        Console.Error.WriteLine($"[RamCleaner] 不明な引数: {args[i]}");
                        return false;
                }
            }

            var ini = new IniFileReader(configPath);
            verbose = ini.ReadBoolean("General", "Verbose", false);
            memoryUsageThresholdPercent = ini.ReadPercent("Memory", "UsagePercentThreshold",
                ini.ReadPercent("General", "MemoryUsageThresholdPercent", 0));
            usedMemoryThresholdBytes = ini.ReadMemorySize("Memory", "UsedMemoryThreshold", 0);
            thresholdMode = ini.ReadThresholdMode("Memory", "ThresholdMode", ThresholdMode.And);
            regions = LoadConfigRegions(configPath, ini);

            return true;
        }

        private static MemoryRegions LoadConfigRegions(string configPath, IniFileReader ini)
        {
            if (!File.Exists(configPath))
            {
                Console.Error.WriteLine($"[RamCleaner] INI設定ファイルが見つかりません: {configPath}");
                return MemoryRegions.None;
            }

            var regions = MemoryRegions.None;
            if (ini.ReadBoolean("Memory", "WorkingSet", false)) regions |= MemoryRegions.WorkingSet;
            if (ini.ReadBoolean("Memory", "SystemFileCache", false)) regions |= MemoryRegions.SystemFileCache;
            if (ini.ReadBoolean("Memory", "StandbyPriority0List", false)) regions |= MemoryRegions.StandbyPriority0List;
            if (ini.ReadBoolean("Memory", "StandbyList", false)) regions |= MemoryRegions.StandbyList;
            if (ini.ReadBoolean("Memory", "ModifiedPageList", false)) regions |= MemoryRegions.ModifiedPageList;
            if (ini.ReadBoolean("Memory", "CombineMemoryLists", false)) regions |= MemoryRegions.CombineMemoryLists;
            if (ini.ReadBoolean("Memory", "RegistryCache", false)) regions |= MemoryRegions.RegistryCache;
            if (ini.ReadBoolean("Memory", "ModifiedFileCache", false)) regions |= MemoryRegions.ModifiedFileCache;
            if (ini.ReadBoolean("Memory", "ProcessWorkingSet", false)) regions |= MemoryRegions.ProcessWorkingSet;

            if (regions == MemoryRegions.None)
                Console.Error.WriteLine($"[RamCleaner] 実行対象がINI設定で有効になっていません: {configPath}");

            return regions;
        }

        /// <summary>
        /// メモリクリーニング処理を実行します。
        /// </summary>
        private static int ExecuteMemoryCleaning(MemoryRegions regions, bool verbose, int memoryUsageThresholdPercent, long usedMemoryThresholdBytes, ThresholdMode thresholdMode)
        {
            try
            {
                if (!SystemMemoryHelper.ShouldExecute(memoryUsageThresholdPercent, usedMemoryThresholdBytes, thresholdMode))
                {
                    if (verbose)
                        Console.WriteLine($"[SKIP] Memory thresholds not met (UsagePercentThreshold={memoryUsageThresholdPercent}%, UsedMemoryThreshold={usedMemoryThresholdBytes} bytes, Mode={thresholdMode})");
                    return 0;
                }

                bool succeeded = true;
                if ((regions & MemoryRegions.ProcessWorkingSet) != 0)
                    succeeded &= ProcessWorkingSetCleaner.ClearAllProcesses(verbose);

                var otherRegions = regions & ~MemoryRegions.ProcessWorkingSet;
                if (otherRegions != MemoryRegions.None)
                    succeeded &= FileSystemCacheCleaner.Clear(otherRegions, verbose);

                return succeeded ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[RamCleaner] [ERROR] operation=ClearCache exception={ex.GetType().Name} message={ex.Message}");
                return 1;
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("RamCleaner.exe [オプション]");
            Console.WriteLine();
            Console.WriteLine("既定のINI: 実行ファイルと同じフォルダーの RamCleaner.ini");
            Console.WriteLine("  --config <path>  使用するINIファイルを指定");
            Console.WriteLine();
            Console.WriteLine("  --help, -h");
        }
    }
}