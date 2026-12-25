using RamCleaner.Core;
using RamCleaner.Infrastructure;

namespace RamCleaner
{
    internal static class Program
    {
        /// <summary>
        /// アプリケーションのメインメソッド。
        /// </summary>
        /// <param name="args">コマンドライン引数。</param>
        static int Main(string[] args)
        {
            return Run(args);
        }

        internal static int Run(string[] args)
        {
            return Run(args, Console.Out, Console.Error);
        }

        internal static int Run(
            string[] args,
            TextWriter output,
            TextWriter error)
        {
            if (args.Length == 1 && args[0] is "--help" or "-h")
            {
                PrintHelp(output);
                return 0;
            }

            var configuration = LoadConfiguration(args);
            foreach (string warning in configuration.Warnings)
                error.WriteLine(warning);

            if (!configuration.IsSuccess)
            {
                if (!string.IsNullOrEmpty(configuration.ErrorMessage))
                    error.WriteLine(configuration.ErrorMessage);

                if (configuration.ExitCode == 2)
                    PrintHelp(output);

                return configuration.ExitCode;
            }

            if (args.Contains("--dry-run", StringComparer.Ordinal))
            {
                output.WriteLine("[DRY-RUN] No memory cleaning or privilege changes will be performed.");
                return 0;
            }

            return ExecuteMemoryCleaning(
                configuration.Regions,
                configuration.Verbose,
                configuration.MemoryUsageThresholdPercent,
                configuration.UsedMemoryThresholdBytes,
                configuration.ThresholdMode,
                new MemoryCleaningDependencies(
                    Output: output,
                    Error: error,
                    EnablePrivileges: PrivilegeManager.EnableMemoryCleanPrivileges));
        }

        internal static ConfigurationLoadResult LoadConfiguration(string[] args)
        {
            return CliConfigurationLoader.Load(args);
        }

        /// <summary>
        /// メモリクリーニング処理を実行します。
        /// </summary>
        internal static int ExecuteMemoryCleaning(
            MemoryRegions regions,
            bool verbose,
            int memoryUsageThresholdPercent,
            long usedMemoryThresholdBytes,
            ThresholdMode thresholdMode,
            Func<int, long, ThresholdMode, bool>? shouldExecute = null,
            Func<bool, bool>? clearProcesses = null,
            Func<MemoryRegions, bool, bool>? clearOtherRegions = null,
            TextWriter? output = null,
            TextWriter? error = null,
            Action? enablePrivileges = null)
        {
            return ExecuteMemoryCleaning(
                regions,
                verbose,
                memoryUsageThresholdPercent,
                usedMemoryThresholdBytes,
                thresholdMode,
                new MemoryCleaningDependencies(
                    shouldExecute,
                    clearProcesses,
                    clearOtherRegions,
                    output,
                    error,
                    enablePrivileges));
        }

        internal static int ExecuteMemoryCleaning(
            MemoryRegions regions,
            bool verbose,
            int memoryUsageThresholdPercent,
            long usedMemoryThresholdBytes,
            ThresholdMode thresholdMode,
            MemoryCleaningDependencies dependencies)
        {
            TextWriter output = dependencies.Output ?? Console.Out;
            TextWriter error = dependencies.Error ?? Console.Error;

            try
            {
                bool execute = dependencies.ShouldExecute?.Invoke(
                    memoryUsageThresholdPercent,
                    usedMemoryThresholdBytes,
                    thresholdMode)
                    ?? SystemMemoryHelper.ShouldExecute(
                        memoryUsageThresholdPercent,
                        usedMemoryThresholdBytes,
                        thresholdMode);

                if (!execute)
                {
                    if (verbose)
                        output.WriteLine($"[SKIP] Memory thresholds not met (UsagePercentThreshold={memoryUsageThresholdPercent}%, UsedMemoryThreshold={usedMemoryThresholdBytes} bytes, Mode={thresholdMode})");
                    return 0;
                }

                try
                {
                    dependencies.EnablePrivilegesOrDefault();
                }
                catch (Exception ex)
                {
                    WriteLineSafely(
                        error,
                        $"[RamCleaner] [ERROR] operation=Privileges exception={ex.GetType().Name} message={ex.Message}");
                    return 1;
                }

                bool succeeded = true;
                if ((regions & MemoryRegions.ProcessWorkingSet) != 0)
                    succeeded &= dependencies.ClearProcesses?.Invoke(verbose)
                        ?? ProcessWorkingSetCleaner.ClearAllProcesses(verbose, output, error);

                var otherRegions = regions & ~MemoryRegions.ProcessWorkingSet;
                if (otherRegions != MemoryRegions.None)
                    succeeded &= dependencies.ClearOtherRegions?.Invoke(otherRegions, verbose)
                        ?? FileSystemCacheCleaner.Clear(otherRegions, verbose, output, error);

                return succeeded ? 0 : 1;
            }
            catch (Exception ex)
            {
                WriteLineSafely(
                    error,
                    $"[RamCleaner] [ERROR] operation=ClearCache exception={ex.GetType().Name} message={ex.Message}");
                return 1;
            }
        }

        private static void WriteLineSafely(TextWriter writer, string line)
        {
            try
            {
                writer.WriteLine(line);
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private static void PrintHelp(TextWriter output)
        {
            output.WriteLine("RamCleaner.exe [オプション]");
            output.WriteLine();
            output.WriteLine("既定のINI: 実行ファイルと同じフォルダーの RamCleaner.ini");
            output.WriteLine("  --config <path>  使用するINIファイルを指定");
            output.WriteLine("  --dry-run        メモリクリーニングと特権変更を行わずに設定を検証");
            output.WriteLine();
            output.WriteLine("  --help, -h");
        }
    }
}
