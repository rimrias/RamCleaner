using System.Globalization;
using System.Text;
using RamCleaner.Core;

namespace RamCleaner.Infrastructure
{
    internal sealed class IniFileReader
    {
        private static readonly HashSet<string> MemoryKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "UsagePercentThreshold",
            "UsedMemoryThreshold",
            "ThresholdMode"
        };

        private static readonly HashSet<string> GeneralKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "Verbose",
            "MemoryUsageThresholdPercent",
            "Strict"
        };

        private readonly Dictionary<string, Dictionary<string, string>> sections =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> seenSections =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> warnings = [];

        internal enum LoadStatus
        {
            Success,
            Missing,
            ReadError
        }

        internal LoadStatus Status { get; private set; } = LoadStatus.Success;
        internal string? LoadErrorMessage { get; private set; }
        internal IReadOnlyList<string> Warnings => warnings;

        internal IniFileReader(string path)
        {
            if (!File.Exists(path))
            {
                Status = LoadStatus.Missing;
                return;
            }

            try
            {
                string? currentSection = null;
                foreach (string rawLine in File.ReadLines(path, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
                        continue;

                    if (line.StartsWith('[') && line.EndsWith(']'))
                    {
                        currentSection = line[1..^1].Trim();
                        if (!seenSections.Add(currentSection))
                        {
                            AddWarning($"[RamCleaner] INIセクションが重複しています: [{currentSection}]");
                        }
                        if (!sections.ContainsKey(currentSection))
                            sections[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        continue;
                    }

                    if (currentSection is null)
                    {
                        AddWarning($"[RamCleaner] INI値はセクション外にあるため無視されます: {line}");
                        continue;
                    }

                    int separator = line.IndexOf('=');
                    if (separator < 0)
                    {
                        AddWarning($"[RamCleaner] INI行の形式が不正です: {line}");
                        continue;
                    }

                    string key = line[..separator].Trim();
                    if (key.Length == 0)
                    {
                        AddWarning($"[RamCleaner] INIキーが空です: {line}");
                        continue;
                    }

                    if (!IsKnownKey(currentSection, key))
                    {
                        AddWarning($"[RamCleaner] 未知のINIキーです: {currentSection}.{key}");
                    }

                    if (sections[currentSection].ContainsKey(key))
                    {
                        AddWarning($"[RamCleaner] INIキーが重複しています: {currentSection}.{key}");
                    }

                    sections[currentSection][key] = line[(separator + 1)..].Trim();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Status = LoadStatus.ReadError;
                LoadErrorMessage = ex.Message;
            }
        }

        private static bool IsKnownKey(string section, string key)
        {
            if (section.Equals("Memory", StringComparison.OrdinalIgnoreCase))
                return MemoryKeys.Contains(key) ||
                    MemoryRegionConfiguration.Entries.Any(entry =>
                        entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (section.Equals("General", StringComparison.OrdinalIgnoreCase))
                return GeneralKeys.Contains(key);

            return false;
        }

        internal bool ReadBoolean(string section, string key, bool defaultValue)
        {
            if (!TryGetValue(section, key, out string value))
                return defaultValue;

            if (bool.TryParse(value, out bool parsed))
                return parsed;
            if (string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(value, "no", StringComparison.OrdinalIgnoreCase))
                return false;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric))
            {
                if (numeric == 1)
                    return true;
                if (numeric == 0)
                    return false;
            }

            WriteInvalidValue(section, key, value, defaultValue);
            return defaultValue;
        }

        internal int ReadPercent(string section, string key, int defaultValue)
        {
            if (!TryGetValue(section, key, out string value))
                return defaultValue;

            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) &&
                parsed is >= 0 and <= 100)
                return parsed;

            WriteInvalidValue(section, key, value, defaultValue);
            return defaultValue;
        }

        internal long ReadMemorySize(string section, string key, long defaultValue)
        {
            if (!TryGetValue(section, key, out string value))
                return defaultValue;

            if (TryParseMemorySize(value, out long parsed))
                return parsed;

            WriteInvalidValue(section, key, value, defaultValue);
            return defaultValue;
        }

        internal ThresholdMode ReadThresholdMode(string section, string key, ThresholdMode defaultValue)
        {
            if (!TryGetValue(section, key, out string value))
                return defaultValue;

            if (string.Equals(value, "AND", StringComparison.OrdinalIgnoreCase))
                return ThresholdMode.And;
            if (string.Equals(value, "OR", StringComparison.OrdinalIgnoreCase))
                return ThresholdMode.Or;
            if (bool.TryParse(value, out bool parsed))
                return parsed ? ThresholdMode.And : ThresholdMode.Or;

            WriteInvalidValue(section, key, value, defaultValue);
            return defaultValue;
        }

        internal bool TryGetValue(string section, string key, out string value)
        {
            value = string.Empty;
            if (!sections.TryGetValue(section, out var keys))
                return false;
            if (!keys.TryGetValue(key, out string? found))
                return false;

            value = found;
            return true;
        }

        private static bool TryParseMemorySize(string value, out long bytes)
        {
            bytes = 0;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            value = value.Trim();
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long directBytes))
            {
                if (directBytes < 0)
                    return false;
                bytes = directBytes;
                return true;
            }

            int index = 0;
            while (index < value.Length && char.IsDigit(value[index]))
                index++;

            if (index == 0 ||
                !long.TryParse(value[..index], NumberStyles.Integer, CultureInfo.InvariantCulture, out long numericValue) ||
                numericValue < 0)
                return false;

            string suffix = value[index..].Trim();
            long multiplier = suffix.ToUpperInvariant() switch
            {
                "B" => 1L,
                "K" or "KB" => 1024L,
                "M" or "MB" => 1024L * 1024L,
                "G" or "GB" => 1024L * 1024L * 1024L,
                "T" or "TB" => 1024L * 1024L * 1024L * 1024L,
                _ => 0L
            };

            if (multiplier == 0)
                return false;

            try
            {
                bytes = checked(numericValue * multiplier);
                return true;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private void WriteInvalidValue<T>(string section, string key, string value, T defaultValue)
        {
            AddWarning(
                $"[RamCleaner] 無効なINI値です: {section}.{key}={value}（既定値: {defaultValue} を使用）");
        }

        private void AddWarning(string warning)
        {
            warnings.Add(warning);
        }
    }
}
