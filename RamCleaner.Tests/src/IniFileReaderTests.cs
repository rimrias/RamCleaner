using RamCleaner.Infrastructure;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class IniFileReaderTests
{
    [TestMethod]
    [DataRow("8GB", 8L * 1024 * 1024 * 1024)]
    [DataRow("4096MB", 4L * 1024 * 1024 * 1024)]
    [DataRow("1073741824", 1073741824L)]
    [DataRow("512K", 512L * 1024)]
    [DataRow("2TB", 2L * 1024 * 1024 * 1024 * 1024)]
    public void ReadMemorySize_ParsesSupportedFormats(string configuredValue, long expectedBytes)
    {
        using var ini = new TemporaryIni($"[Memory]\nUsedMemoryThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(expectedBytes, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 0));
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("not-a-size")]
    [DataRow("999999999999999999GB")]
    public void ReadMemorySize_InvalidValueUsesDefault(string configuredValue)
    {
        using var ini = new TemporaryIni($"[Memory]\nUsedMemoryThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(1234L, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 1234));
    }

    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("50", 50)]
    [DataRow("100", 100)]
    public void ReadPercent_AcceptsSupportedRange(string configuredValue, int expected)
    {
        using var ini = new TemporaryIni($"[Memory]\nUsagePercentThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(expected, reader.ReadPercent("Memory", "UsagePercentThreshold", 80));
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("101")]
    [DataRow("invalid")]
    public void ReadPercent_OutOfRangeUsesDefault(string configuredValue)
    {
        using var ini = new TemporaryIni($"[Memory]\nUsagePercentThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(80, reader.ReadPercent("Memory", "UsagePercentThreshold", 80));
    }

    [TestMethod]
    [DataRow("true", true)]
    [DataRow("yes", true)]
    [DataRow("1", true)]
    [DataRow("false", false)]
    [DataRow("no", false)]
    [DataRow("0", false)]
    public void ReadBoolean_AcceptsSupportedFormats(string configuredValue, bool expected)
    {
        using var ini = new TemporaryIni($"[General]\nVerbose={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(expected, reader.ReadBoolean("General", "Verbose", !expected));
    }

    [TestMethod]
    [DataRow("and", "And")]
    [DataRow("AND", "And")]
    [DataRow("or", "Or")]
    [DataRow("OR", "Or")]
    [DataRow("true", "And")]
    [DataRow("false", "Or")]
    public void ReadThresholdMode_ParsesSupportedFormats(string configuredValue, string expectedName)
    {
        using var ini = new TemporaryIni($"[Memory]\nThresholdMode={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);
        var expected = expectedName == "And" ? ThresholdMode.And : ThresholdMode.Or;

        Assert.AreEqual(expected, reader.ReadThresholdMode("Memory", "ThresholdMode", ThresholdMode.And));
    }

    [TestMethod]
    public void DefaultIni_AllCleaningRegionsAndThresholdsAreDisabled()
    {
        string iniPath = GetRepositoryIniPath();
        var reader = new IniFileReader(iniPath);

        CollectionAssert.AreEquivalent(
            new[] { "WorkingSet", "SystemFileCache", "StandbyPriority0List", "StandbyList",
                "ModifiedPageList", "CombineMemoryLists", "RegistryCache", "ModifiedFileCache",
                "ProcessWorkingSet" }.Where(key => reader.ReadBoolean("Memory", key, false)).ToArray(),
            Array.Empty<string>());
        Assert.AreEqual(0, reader.ReadPercent("Memory", "UsagePercentThreshold", -1));
        Assert.AreEqual(0L, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", -1));
    }

    [TestMethod]
    [DataRow("on")]
    [DataRow("enabled")]
    [DataRow("")]
    public void ReadBoolean_InvalidValueUsesDefault(string configuredValue)
    {
        using var ini = new TemporaryIni($"[General]\nVerbose={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsFalse(reader.ReadBoolean("General", "Verbose", false));
    }

    [TestMethod]
    [DataRow("maybe")]
    [DataRow("x")]
    [DataRow("")]
    public void ReadThresholdMode_InvalidValueUsesDefault(string configuredValue)
    {
        using var ini = new TemporaryIni($"[Memory]\nThresholdMode={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(ThresholdMode.And, reader.ReadThresholdMode(
            "Memory",
            "ThresholdMode",
            ThresholdMode.And));
    }

    [TestMethod]
    public void ReadValues_MissingSectionAndKeyUseDefaults()
    {
        using var ini = new TemporaryIni("[Other]\nVerbose=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("General", "Verbose", true));
        Assert.AreEqual(55, reader.ReadPercent("Memory", "UsagePercentThreshold", 55));
        Assert.AreEqual(1234L, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 1234));
    }

    [TestMethod]
    public void Reader_UnknownInvalidAndMalformedValuesProduceWarnings()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "Unknown=yes\n" +
            "UsagePercentThreshold=invalid\n" +
            "MalformedLine\n");
        var reader = new IniFileReader(ini.Path);

        reader.ReadPercent("Memory", "UsagePercentThreshold", 50);

        Assert.IsTrue(reader.Warnings.Any(warning => warning.Contains("未知のINIキー")));
        Assert.IsTrue(reader.Warnings.Any(warning => warning.Contains("無効なINI値")));
        Assert.IsTrue(reader.Warnings.Any(warning => warning.Contains("形式が不正")));
    }

    [TestMethod]
    public void Reader_DuplicateSectionProducesWarning()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n" +
            "[Memory]\nProcessWorkingSet=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.Warnings.Any(warning => warning.Contains("セクションが重複")));
    }

    [TestMethod]
    public void Reader_DuplicateKeyProducesWarning()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\nWorkingSet=no\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.Warnings.Any(warning => warning.Contains("キーが重複")));
        Assert.IsFalse(reader.ReadBoolean("Memory", "WorkingSet", true));
    }

    [TestMethod]
    public void Reader_ValueOutsideSectionProducesWarning()
    {
        using var ini = new TemporaryIni("Verbose=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.Warnings.Any(warning =>
            warning.Contains("セクション外")));
    }

    [TestMethod]
    public void Reader_EmptyKeyProducesWarning()
    {
        using var ini = new TemporaryIni("[Memory]\n=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.Warnings.Any(warning =>
            warning.Contains("キーが空")));
    }

    [TestMethod]
    [DataRow("1MB", 1024L * 1024L)]
    [DataRow("1M", 1024L * 1024L)]
    [DataRow("1KB", 1024L)]
    [DataRow("1K", 1024L)]
    [DataRow("1B", 1L)]
    public void ReadMemorySize_AliasSuffixesAreSupported(
        string configuredValue,
        long expectedBytes)
    {
        using var ini = new TemporaryIni(
            $"[Memory]\nUsedMemoryThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(expectedBytes, reader.ReadMemorySize(
            "Memory",
            "UsedMemoryThreshold",
            0));
    }

    [TestMethod]
    public void Reader_DuplicateSectionDoesNotLoseLaterValues()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n" +
            "[Memory]\nProcessWorkingSet=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("Memory", "WorkingSet", false));
        Assert.IsTrue(reader.ReadBoolean("Memory", "ProcessWorkingSet", false));
    }

    [TestMethod]
    public void Reader_ExclusivelyLockedFileReportsReadError()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n");
        using var lockStream = new FileStream(
            ini.Path,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(IniFileReader.LoadStatus.ReadError, reader.Status);
        Assert.IsFalse(string.IsNullOrEmpty(reader.LoadErrorMessage));
    }

    [TestMethod]
    public void Reader_IgnoresCommentsAndWhitespace()
    {
        using var ini = new TemporaryIni(
            "  ; comment\n" +
            " # comment\n" +
            "[ Memory ]\n" +
            "  WorkingSet = yes  \n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("Memory", "WorkingSet", false));
        Assert.IsEmpty(reader.Warnings);
    }

    [TestMethod]
    public void Reader_CommentLinesDoNotProduceMalformedWarnings()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "; disabled\n" +
            "# disabled too\n" +
            "WorkingSet=no\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsFalse(reader.ReadBoolean("Memory", "WorkingSet", true));
        Assert.IsEmpty(reader.Warnings);
    }

    [TestMethod]
    [DataRow("0GB", 0L)]
    [DataRow("0MB", 0L)]
    [DataRow("  2 MB  ", 2L * 1024L * 1024L)]
    public void ReadMemorySize_WhitespaceAndZeroAreHandled(
        string configuredValue,
        long expectedBytes)
    {
        using var ini = new TemporaryIni(
            $"[Memory]\nUsedMemoryThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(expectedBytes, reader.ReadMemorySize(
            "Memory",
            "UsedMemoryThreshold",
            1234L));
    }

    private static string GetRepositoryIniPath()
    {
        return Path.Combine(
            TemporaryIni.FindRepositoryRoot(),
            "RamCleaner",
            "RamCleaner.ini");
    }
}
