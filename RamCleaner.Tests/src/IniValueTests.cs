using RamCleaner.Infrastructure;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class IniValueTests
{







    [TestMethod]
    public void DefaultIni_AllCleaningRegionsAndThresholdsAreDisabled()
    {
        string iniPath = Path.Combine(
            TemporaryIni.FindRepositoryRoot(),
            "RamCleaner",
            "RamCleaner.ini");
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
    public void ReadValues_MissingSectionAndKeyUseDefaults()
    {
        using var ini = new TemporaryIni("[Other]\nVerbose=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("General", "Verbose", true));
        Assert.AreEqual(55, reader.ReadPercent("Memory", "UsagePercentThreshold", 55));
        Assert.AreEqual(1234L, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 1234));
    }

    [TestMethod]
    [DataRow("true", true)]
    [DataRow("false", false)]
    [DataRow("yes", true)]
    [DataRow("no", false)]
    [DataRow("1", true)]
    [DataRow("0", false)]
    [DataRow("on", false)]
    public void Reader_RecognizesSupportedBooleanAliases(
        string configuredValue,
        bool expected)
    {
        using var ini = new TemporaryIni(
            $"[General]\nVerbose={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(
            expected,
            reader.ReadBoolean("General", "Verbose", false));
        Assert.HasCount(
            configuredValue == "on" ? 1 : 0,
            reader.Warnings);
    }

    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("50", 50)]
    [DataRow("100", 100)]
    [DataRow("-1", 80)]
    [DataRow("101", 80)]
    [DataRow("invalid", 80)]
    public void Reader_ValidatesPercentRange(
        string configuredValue,
        int expected)
    {
        using var ini = new TemporaryIni(
            $"[Memory]\nUsagePercentThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(
            expected,
            reader.ReadPercent(
                "Memory",
                "UsagePercentThreshold",
                80));
        Assert.HasCount(
            configuredValue is "0" or "50" or "100" ? 0 : 1,
            reader.Warnings);
    }

    [TestMethod]
    [DataRow("0", 0L)]
    [DataRow("1", 1L)]
    [DataRow("9223372036854775807", long.MaxValue)]
    [DataRow("-1", -1L)]
    [DataRow("", -1L)]
    [DataRow("+1GB", -1L)]
    [DataRow("1.0GB", -1L)]
    [DataRow("1 GiB", -1L)]
    [DataRow("1 GB", 1073741824L)]
    [DataRow("1B", 1L)]
    [DataRow("1K", 1024L)]
    [DataRow("1KB", 1024L)]
    [DataRow("1M", 1048576L)]
    [DataRow("1MB", 1048576L)]
    [DataRow("1G", 1073741824L)]
    [DataRow("1GB", 1073741824L)]
    [DataRow("1T", 1099511627776L)]
    [DataRow("1TB", 1099511627776L)]
    [DataRow("9223372036854775808", -1L)]
    [DataRow("999999999999999999GB", -1L)]
    public void Reader_ValidatesMemorySizeSyntaxAndOverflow(
        string configuredValue,
        long expected)
    {
        using var ini = new TemporaryIni(
            $"[Memory]\nUsedMemoryThreshold={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(
            expected,
            reader.ReadMemorySize(
                "Memory",
                "UsedMemoryThreshold",
                -1L));
        Assert.HasCount(
            expected == -1L ? 1 : 0,
            reader.Warnings);
    }

    [TestMethod]
    [DataRow("AND", 0)]
    [DataRow("and", 0)]
    [DataRow("OR", 1)]
    [DataRow("or", 1)]
    [DataRow("true", 0)]
    [DataRow("false", 1)]
    [DataRow("invalid", 0)]
    public void Reader_RecognizesThresholdModeAliases(
        string configuredValue,
        int expectedValue)
    {
        using var ini = new TemporaryIni(
            $"[Memory]\nThresholdMode={configuredValue}\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(
            (ThresholdMode)expectedValue,
            reader.ReadThresholdMode(
                "Memory",
                "ThresholdMode",
                ThresholdMode.And));
        Assert.HasCount(
            configuredValue == "invalid" ? 1 : 0,
            reader.Warnings);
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
    public void ReadThresholdMode_MissingValueUsesRequestedDefault()
    {
        using var ini = new TemporaryIni("[Memory]\nWorkingSet=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(
            ThresholdMode.Or,
            reader.ReadThresholdMode(
                "Memory",
                "ThresholdMode",
                ThresholdMode.Or));
    }



    [TestMethod]
    public void Reader_LastDuplicateKeyValueWins()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nVerbose=no\nWorkingSet=yes\nWorkingSet=no\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsFalse(reader.ReadBoolean("Memory", "WorkingSet", true));
        Assert.IsTrue(reader.Warnings.Any(
            warning => warning.Contains("キーが重複")));
    }





    [TestMethod]
    public void Reader_Utf8BomDoesNotBecomePartOfSectionName()
    {
        using var ini = new TemporaryIni(
            "\uFEFF[Memory]\nWorkingSet=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("Memory", "WorkingSet", false));
    }


    [TestMethod]
    public void Reader_DuplicateSectionNamesAreCaseInsensitive()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n" +
            "[memory]\nWorkingSet=no\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsFalse(reader.ReadBoolean("Memory", "WorkingSet", true));
        Assert.IsTrue(reader.Warnings.Any(
            warning => warning.Contains("セクションが重複")));
    }





    [TestMethod]
    public void Reader_MissingFileStatusIsMissing()
    {
        string missingPath = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid() + ".ini");
        var reader = new IniFileReader(missingPath);

        Assert.AreEqual(
            IniFileReader.LoadStatus.Missing,
            reader.Status);
    }

    [TestMethod]
    public void Reader_DifferentSectionsCanReuseTheSameKey()
    {
        using var ini = new TemporaryIni(
            "[General]\nVerbose=yes\n" +
            "[Memory]\nVerbose=no\nWorkingSet=yes\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("General", "Verbose", false));
        Assert.IsFalse(reader.ReadBoolean("Memory", "Verbose", true));
        Assert.IsTrue(reader.Warnings.Any(
            warning => warning.Contains("未知のINIキー")));
    }



}
