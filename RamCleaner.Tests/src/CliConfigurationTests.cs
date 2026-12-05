using RamCleaner.Infrastructure;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class CliConfigurationTests
{
    [TestMethod]
    public void LoadConfiguration_UnknownArgumentReturnsFalse()
    {
        var configuration = Program.LoadConfiguration(new[] { "--unknown" });

        Assert.IsFalse(configuration.IsSuccess);
    }

    [TestMethod]
    public void LoadConfiguration_MissingConfigValueReturnsFalse()
    {
        var configuration = Program.LoadConfiguration(new[] { "--config" });

        Assert.IsFalse(configuration.IsSuccess);
    }

    [TestMethod]
    public void LoadConfiguration_InvalidConfigPathReturnsArgumentError()
    {
        var configuration = Program.LoadConfiguration(
            new[] { "--config", "invalid\0path" });

        Assert.IsFalse(configuration.IsSuccess);
        Assert.AreEqual(2, configuration.ExitCode);
        StringAssert.Contains(configuration.ErrorMessage, "無効なパス");
    }

    [TestMethod]
    public void LoadConfiguration_ConfigLoadsRegionsAndThresholds()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "WorkingSet=yes\n" +
            "StandbyList=1\n" +
            "ProcessWorkingSet=true\n" +
            "UsagePercentThreshold=75\n" +
            "UsedMemoryThreshold=4GB\n" +
            "ThresholdMode=OR\n" +
            "[General]\n" +
            "Verbose=yes\n");

        var configuration = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsTrue(configuration.IsSuccess);
        Assert.AreNotEqual(MemoryRegions.None, configuration.Regions & MemoryRegions.WorkingSet);
        Assert.AreNotEqual(MemoryRegions.None, configuration.Regions & MemoryRegions.StandbyList);
        Assert.AreNotEqual(MemoryRegions.None, configuration.Regions & MemoryRegions.ProcessWorkingSet);
        Assert.IsTrue(configuration.Verbose);
        Assert.AreEqual(ini.Path, configuration.ConfigPath);
        Assert.AreEqual(75, configuration.MemoryUsageThresholdPercent);
        Assert.AreEqual(4L * 1024 * 1024 * 1024, configuration.UsedMemoryThresholdBytes);
        Assert.AreEqual(ThresholdMode.Or, configuration.ThresholdMode);
    }

    [TestMethod]
    public void LoadConfigRegions_MissingFileReturnsNoRegions()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini");
        var reader = new IniFileReader(missingPath);

        var regions = CliConfigurationLoader.LoadRegions(reader);

        Assert.AreEqual(MemoryRegions.None, regions);
    }

    [TestMethod]
    public void LoadConfiguration_RelativeConfigPathBecomesAbsolute()
    {
        using var ini = new TemporaryIni("[Memory]\nWorkingSet=yes\n");
        string relativePath = Path.GetRelativePath(
            Environment.CurrentDirectory,
            ini.Path);

        var configuration = Program.LoadConfiguration(
            new[] { "--config", relativePath });

        Assert.IsTrue(configuration.IsSuccess);
        Assert.AreEqual(Path.GetFullPath(relativePath), configuration.ConfigPath);
    }

    [TestMethod]
    public void LoadConfigRegions_AllSupportedRegionsCanBeSelectedIndependently()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "WorkingSet=yes\n" +
            "SystemFileCache=yes\n" +
            "StandbyPriority0List=yes\n" +
            "StandbyList=yes\n" +
            "ModifiedPageList=yes\n" +
            "CombineMemoryLists=yes\n" +
            "RegistryCache=yes\n" +
            "ModifiedFileCache=yes\n" +
            "ProcessWorkingSet=yes\n");

        var reader = new IniFileReader(ini.Path);
        var regions = CliConfigurationLoader.LoadRegions(reader);

        Assert.AreEqual(MemoryRegions.All, regions);
    }

    [TestMethod]
    public void LoadConfigRegions_UnselectedAndUnknownRegionsRemainExcluded()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "WorkingSet=no\n" +
            "StandbyList=false\n" +
            "UnknownRegion=yes\n");

        var reader = new IniFileReader(ini.Path);
        var regions = CliConfigurationLoader.LoadRegions(reader);

        Assert.AreEqual(MemoryRegions.None, regions);
    }

    [TestMethod]
    public void LoadConfiguration_UnknownKeyDoesNotPreventOtherValidSettingsFromLoading()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "TypoRegion=yes\n" +
            "WorkingSet=yes\n");

        var configuration = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsTrue(configuration.IsSuccess);
        Assert.AreNotEqual(MemoryRegions.None, configuration.Regions & MemoryRegions.WorkingSet);
    }

    [TestMethod]
    public void Run_MissingConfigReturnsOne()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini");

        int exitCode = Program.Run(new[] { "--config", missingPath });

        Assert.AreEqual(1, exitCode);
    }

    [TestMethod]
    public void Run_UnknownArgumentReturnsTwo()
    {
        int exitCode = Program.Run(new[] { "--unknown" });

        Assert.AreEqual(2, exitCode);
    }

    [TestMethod]
    public void Run_MissingConfigValueReturnsTwo()
    {
        int exitCode = Program.Run(new[] { "--config" });

        Assert.AreEqual(2, exitCode);
    }

    [TestMethod]
    public void LoadConfiguration_NoEnabledRegionReturnsOneWithExplicitError()
    {
        using var ini = new TemporaryIni(
            "[Memory]\n" +
            "WorkingSet=no\n" +
            "ProcessWorkingSet=no\n");

        var result = Program.LoadConfiguration(new[] { "--config", ini.Path });

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "実行対象");
    }

    [TestMethod]
    [DataRow("--unknown", "--help")]
    [DataRow("--config", "--help")]
    public void Run_HelpMixedWithOtherArgumentsReturnsTwo(string first, string second)
    {
        int exitCode = Program.Run(new[] { first, second });

        Assert.AreEqual(2, exitCode);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ThresholdSkipDoesNotInvokeCleaners()
    {
        bool processInvoked = false;
        bool regionInvoked = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.All,
            false,
            80,
            4L * 1024 * 1024 * 1024,
            ThresholdMode.And,
            (_, _, _) => false,
            _ =>
            {
                processInvoked = true;
                return true;
            },
            (_, _) =>
            {
                regionInvoked = true;
                return true;
            });

        Assert.AreEqual(0, exitCode);
        Assert.IsFalse(processInvoked);
        Assert.IsFalse(regionInvoked);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_PartialFailureReturnsOne()
    {
        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet | MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ => false,
            (_, _) => true);

        Assert.AreEqual(1, exitCode);
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsInvalidIniValue()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=yes\nVerbose=on\n" +
            "[Memory]\nWorkingSet=yes\n");

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.ExitCode);
        Assert.IsTrue(result.Warnings.Any(warning => warning.Contains("無効なINI値")));
        StringAssert.Contains(result.ErrorMessage, "厳格INIモード");
    }

    [TestMethod]
    public void LoadConfiguration_CompatibleModeKeepsFallbackBehavior()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=no\nVerbose=on\n" +
            "[Memory]\nWorkingSet=yes\n");

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(result.Warnings.Any(warning => warning.Contains("無効なINI値")));
    }

    [TestMethod]
    public void LoadConfiguration_CurrentMemoryThresholdPreventsLegacyKeyWarning()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=yes\nMemoryUsageThresholdPercent=invalid\n" +
            "[Memory]\nWorkingSet=yes\nUsagePercentThreshold=75\n");

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(75, result.MemoryUsageThresholdPercent);
        Assert.IsFalse(result.Warnings.Any(warning =>
            warning.Contains("General.MemoryUsageThresholdPercent")));
    }

    [TestMethod]
    public void Run_NoEnabledRegionWritesOneConfigurationError()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=no\n[General]\nStrict=true\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(new[] { "--config", ini.Path }, output, error);

        Assert.AreEqual(1, exitCode);
        int occurrences = error.ToString()
            .Split("実行対象がINI設定で有効になっていません", StringSplitOptions.None)
            .Length - 1;
        Assert.AreEqual(1, occurrences);
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsUnknownKey()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=yes\n" +
            "[Memory]\nWorkingSet=yes\nUnknownRegion=yes\n");

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.ExitCode);
        Assert.IsTrue(result.Warnings.Any(warning =>
            warning.Contains("未知のINIキー")));
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsDuplicateKey()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=yes\n" +
            "[Memory]\nWorkingSet=yes\nWorkingSet=no\n");

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.Warnings.Any(warning =>
            warning.Contains("キーが重複")));
    }

    [TestMethod]
    public void Run_UnknownArgumentDoesNotRequireConfigFile()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--unknown" },
            output,
            error);

        Assert.AreEqual(2, exitCode);
        StringAssert.Contains(output.ToString(), "RamCleaner.exe [オプション]");
        StringAssert.Contains(error.ToString(), "不明な引数");
    }

    [TestMethod]
    [DataRow("--help")]
    [DataRow("-h")]
    public void Run_HelpWritesToInjectedOutput(string argument)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(new[] { argument }, output, error);

        Assert.AreEqual(0, exitCode);
        StringAssert.Contains(output.ToString(), "RamCleaner.exe [オプション]");
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    public void Run_HelpMixedWithUnknownArgumentWritesErrorAndHelp()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(new[] { "--unknown", "--help" }, output, error);

        Assert.AreEqual(2, exitCode);
        StringAssert.Contains(error.ToString(), "不明な引数");
        StringAssert.Contains(output.ToString(), "RamCleaner.exe [オプション]");
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_VerboseSkipWritesStatus()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.WorkingSet,
            true,
            80,
            4L * 1024 * 1024 * 1024,
            ThresholdMode.And,
            (_, _, _) => false,
            null,
            null,
            output,
            error);

        Assert.AreEqual(0, exitCode);
        StringAssert.Contains(output.ToString(), "[SKIP]");
        StringAssert.Contains(output.ToString(), "UsagePercentThreshold=80%");
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ExceptionWritesErrorAndReturnsOne()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.WorkingSet,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => throw new InvalidOperationException("threshold failure"),
            null,
            null,
            output,
            error);

        Assert.AreEqual(1, exitCode);
        StringAssert.Contains(error.ToString(), "operation=ClearCache");
        StringAssert.Contains(error.ToString(), "InvalidOperationException");
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ProcessAndOtherRegionsBothRun()
    {
        bool processRun = false;
        bool otherRun = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet | MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ =>
            {
                processRun = true;
                return true;
            },
            (_, _) =>
            {
                otherRun = true;
                return true;
            });

        Assert.AreEqual(0, exitCode);
        Assert.IsTrue(processRun);
        Assert.IsTrue(otherRun);
    }

    [TestMethod]
    public void Run_DryRunDoesNotInvokeMemoryCleaning()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", ini.Path, "--dry-run" },
            output,
            error);

        Assert.AreEqual(0, exitCode);
        StringAssert.Contains(output.ToString(), "[DRY-RUN]");
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    public void Run_CompatibleWarningIsWrittenToErrorDuringDryRun()
    {
        using var ini = new TemporaryIni(
            "[General]\nVerbose=on\n" +
            "[Memory]\nWorkingSet=yes\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", ini.Path, "--dry-run" },
            output,
            error);

        Assert.AreEqual(0, exitCode);
        StringAssert.Contains(output.ToString(), "[DRY-RUN]");
        StringAssert.Contains(error.ToString(), "無効なINI値");
    }

    [TestMethod]
    public void LoadConfiguration_ExclusivelyLockedFileReturnsReadError()
    {
        using var ini = new TemporaryIni(
            "[Memory]\nWorkingSet=yes\n");
        using var lockStream = new FileStream(
            ini.Path,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        var result = Program.LoadConfiguration(
            new[] { "--config", ini.Path });

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "読み込めませんでした");
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ProcessFailureStillRunsOtherRegions()
    {
        bool otherRun = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet | MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ => false,
            (_, _) =>
            {
                otherRun = true;
                return true;
            });

        Assert.AreEqual(1, exitCode);
        Assert.IsTrue(otherRun);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_EnablesPrivilegesBeforeAllCleaners()
    {
        var calls = new List<string>();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet | MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ =>
            {
                calls.Add("process");
                return true;
            },
            (_, _) =>
            {
                calls.Add("other");
                return true;
            },
            enablePrivileges: () => calls.Add("privileges"));

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(
            new[] { "privileges", "process", "other" },
            calls);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_PrivilegeFailureSkipsAllCleaners()
    {
        bool cleanerCalled = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.All,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ =>
            {
                cleanerCalled = true;
                return true;
            },
            (_, _) =>
            {
                cleanerCalled = true;
                return true;
            },
            enablePrivileges: () =>
                throw new InvalidOperationException("privilege failure"));

        Assert.AreEqual(1, exitCode);
        Assert.IsFalse(cleanerCalled);
    }
}
