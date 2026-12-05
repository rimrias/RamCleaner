using RamCleaner.Infrastructure;

namespace RamCleaner.Core
{
    internal readonly record struct ConfigurationLoadResult(
        bool IsSuccess,
        int ExitCode,
        string? ErrorMessage,
        MemoryRegions Regions,
        bool Verbose,
        int MemoryUsageThresholdPercent,
        long UsedMemoryThresholdBytes,
        ThresholdMode ThresholdMode,
        string ConfigPath,
        IReadOnlyList<string> Warnings);

    internal static class CliConfigurationLoader
    {
        internal static ConfigurationLoadResult Load(string[] args)
        {
            string configPath = Path.Combine(AppContext.BaseDirectory, "RamCleaner.ini");
            if (args.Length != 1 &&
                args.Any(arg => arg is "--help" or "-h"))
            {
                string helpArgument = args.First(arg => arg is "--help" or "-h");
                return Failure(
                    2,
                    $"[RamCleaner] 不明な引数: {helpArgument}",
                    configPath,
                    []);
            }

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--config":
                        if (i + 1 >= args.Length)
                        {
                            return Failure(
                                2,
                                "[RamCleaner] [ERROR] --config にパスが指定されていません。",
                                configPath,
                                []);
                        }

                        configPath = args[++i];
                        try
                        {
                            if (!Path.IsPathFullyQualified(configPath))
                                configPath = Path.GetFullPath(configPath);
                        }
                        catch (Exception ex) when (
                            ex is ArgumentException or
                            NotSupportedException or
                            PathTooLongException or
                            System.Security.SecurityException)
                        {
                            return Failure(
                                2,
                                $"[RamCleaner] [ERROR] --config に無効なパスが指定されています: {ex.Message}",
                                configPath,
                                []);
                        }
                        break;
                    case "--dry-run":
                        break;
                    case "--help":
                    case "-h":
                        if (args.Length != 1)
                        {
                            return Failure(
                                2,
                                $"[RamCleaner] 不明な引数: {args[i]}",
                                configPath,
                                []);
                        }
                        break;
                    default:
                        return Failure(
                            2,
                            $"[RamCleaner] 不明な引数: {args[i]}",
                            configPath,
                            []);
                }
            }

            var ini = new IniFileReader(configPath);
            if (ini.Status == IniFileReader.LoadStatus.Missing)
            {
                return Failure(
                    1,
                    $"[RamCleaner] INI設定ファイルが見つかりません: {configPath}",
                    configPath,
                    ini.Warnings);
            }

            if (ini.Status == IniFileReader.LoadStatus.ReadError)
            {
                return Failure(
                    1,
                    $"[RamCleaner] INI設定ファイルを読み込めませんでした: {configPath} ({ini.LoadErrorMessage})",
                    configPath,
                    ini.Warnings);
            }

            bool verbose = ini.ReadBoolean("General", "Verbose", false);
            bool strict = ini.ReadBoolean("General", "Strict", false);
            int percent = ini.TryGetValue("Memory", "UsagePercentThreshold", out _)
                ? ini.ReadPercent("Memory", "UsagePercentThreshold", 0)
                : ini.ReadPercent("General", "MemoryUsageThresholdPercent", 0);
            long usedBytes = ini.ReadMemorySize("Memory", "UsedMemoryThreshold", 0);
            var thresholdMode = ini.ReadThresholdMode("Memory", "ThresholdMode", ThresholdMode.And);
            var regions = LoadRegions(ini);

            if (strict && ini.Warnings.Count > 0)
            {
                return Failure(
                    1,
                    $"[RamCleaner] 厳格INIモードで設定エラーがあります: {configPath}",
                    configPath,
                    ini.Warnings);
            }

            if (regions == MemoryRegions.None)
            {
                return Failure(
                    1,
                    $"[RamCleaner] 実行対象がINI設定で有効になっていません: {configPath}",
                    configPath,
                    ini.Warnings);
            }

            return new ConfigurationLoadResult(
                true,
                0,
                null,
                regions,
                verbose,
                percent,
                usedBytes,
                thresholdMode,
                configPath,
                ini.Warnings);
        }

        internal static MemoryRegions LoadRegions(IniFileReader ini)
        {
            var regions = MemoryRegions.None;
            foreach (var entry in MemoryRegionConfiguration.Entries)
            {
                if (ini.ReadBoolean("Memory", entry.Key, false))
                    regions |= entry.Region;
            }
            return regions;
        }

        private static ConfigurationLoadResult Failure(
            int exitCode,
            string errorMessage,
            string configPath,
            IReadOnlyList<string> warnings)
        {
            return new ConfigurationLoadResult(
                false,
                exitCode,
                errorMessage,
                MemoryRegions.None,
                false,
                0,
                0,
                ThresholdMode.And,
                configPath,
                warnings);
        }
    }
}
