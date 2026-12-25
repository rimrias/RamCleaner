using RamCleaner.Infrastructure;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class CliConfigurationTests
{
    [TestMethod]
    public void LoadConfiguration_UnknownArgumentReturnsFalse()
    {
        Assert.IsFalse(Program.LoadConfiguration(new string[1] { "--unknown" }).IsSuccess, "", "configuration.IsSuccess");
    }

    [TestMethod]
    public void LoadConfiguration_MissingConfigValueReturnsFalse()
    {
        Assert.IsFalse(Program.LoadConfiguration(new string[1] { "--config" }).IsSuccess, "", "configuration.IsSuccess");
    }

    [TestMethod]
    public void LoadConfiguration_InvalidConfigPathReturnsArgumentError()
    {
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", "invalid\0path" });
        Assert.IsFalse(configurationLoadResult.IsSuccess, "", "configuration.IsSuccess");
        Assert.AreEqual(2, configurationLoadResult.ExitCode, "", "2", "configuration.ExitCode");
        StringAssert.Contains(configurationLoadResult.ErrorMessage, "無効なパス");
    }

    [TestMethod]
    public void LoadConfiguration_ConfigLoadsRegionsAndThresholds()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nWorkingSet=yes\nStandbyList=1\nProcessWorkingSet=true\nUsagePercentThreshold=75\nUsedMemoryThreshold=4GB\nThresholdMode=OR\n[General]\nVerbose=yes\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsTrue(configurationLoadResult.IsSuccess, "", "configuration.IsSuccess");
        Assert.AreNotEqual(MemoryRegions.None, configurationLoadResult.Regions & MemoryRegions.WorkingSet, "", "MemoryRegions.None", "configuration.Regions & MemoryRegions.WorkingSet");
        Assert.AreNotEqual(MemoryRegions.None, configurationLoadResult.Regions & MemoryRegions.StandbyList, "", "MemoryRegions.None", "configuration.Regions & MemoryRegions.StandbyList");
        Assert.AreNotEqual(MemoryRegions.None, configurationLoadResult.Regions & MemoryRegions.ProcessWorkingSet, "", "MemoryRegions.None", "configuration.Regions & MemoryRegions.ProcessWorkingSet");
        Assert.IsTrue(configurationLoadResult.Verbose, "", "configuration.Verbose");
        Assert.AreEqual<string>(temporaryIni.Path, configurationLoadResult.ConfigPath, "", "ini.Path", "configuration.ConfigPath");
        Assert.AreEqual(75, configurationLoadResult.MemoryUsageThresholdPercent, "", "75", "configuration.MemoryUsageThresholdPercent");
        Assert.AreEqual(4294967296L, configurationLoadResult.UsedMemoryThresholdBytes, "", "4L * 1024 * 1024 * 1024", "configuration.UsedMemoryThresholdBytes");
        Assert.AreEqual(ThresholdMode.Or, configurationLoadResult.ThresholdMode, "", "ThresholdMode.Or", "configuration.ThresholdMode");
    }

    [TestMethod]
    public void LoadConfigRegions_MissingFileReturnsNoRegions()
    {
        MemoryRegions actual = CliConfigurationLoader.LoadRegions(new IniFileReader(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".ini")));
        Assert.AreEqual(MemoryRegions.None, actual, "", "MemoryRegions.None", "regions");
    }

    [TestMethod]
    public void LoadConfiguration_RelativeConfigPathBecomesAbsolute()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nWorkingSet=yes\n");
        string relativePath = Path.GetRelativePath(Environment.CurrentDirectory, temporaryIni.Path);
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", relativePath });
        Assert.IsTrue(configurationLoadResult.IsSuccess, "", "configuration.IsSuccess");
        Assert.AreEqual<string>(Path.GetFullPath(relativePath), configurationLoadResult.ConfigPath, "", "Path.GetFullPath(relativePath)", "configuration.ConfigPath");
    }

    [TestMethod]
    public void LoadConfigRegions_AllSupportedRegionsCanBeSelectedIndependently()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nWorkingSet=yes\nSystemFileCache=yes\nStandbyPriority0List=yes\nStandbyList=yes\nModifiedPageList=yes\nCombineMemoryLists=yes\nRegistryCache=yes\nModifiedFileCache=yes\nProcessWorkingSet=yes\n");
        MemoryRegions actual = CliConfigurationLoader.LoadRegions(new IniFileReader(temporaryIni.Path));
        Assert.AreEqual(MemoryRegions.All, actual, "", "MemoryRegions.All", "regions");
    }

    [TestMethod]
    public void LoadConfigRegions_UnselectedAndUnknownRegionsRemainExcluded()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nWorkingSet=no\nStandbyList=false\nUnknownRegion=yes\n");
        MemoryRegions actual = CliConfigurationLoader.LoadRegions(new IniFileReader(temporaryIni.Path));
        Assert.AreEqual(MemoryRegions.None, actual, "", "MemoryRegions.None", "regions");
    }

    [TestMethod]
    public void LoadConfiguration_UnknownKeyDoesNotPreventOtherValidSettingsFromLoading()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nTypoRegion=yes\nWorkingSet=yes\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsTrue(configurationLoadResult.IsSuccess, "", "configuration.IsSuccess");
        Assert.AreNotEqual(MemoryRegions.None, configurationLoadResult.Regions & MemoryRegions.WorkingSet, "", "MemoryRegions.None", "configuration.Regions & MemoryRegions.WorkingSet");
    }

    [TestMethod]
    public void LoadConfiguration_NoEnabledRegionReturnsOneWithExplicitError()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[Memory]\nWorkingSet=no\nProcessWorkingSet=no\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsFalse(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.AreEqual(1, configurationLoadResult.ExitCode, "", "1", "result.ExitCode");
        StringAssert.Contains(configurationLoadResult.ErrorMessage, "実行対象");
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsInvalidIniValue()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[General]\nStrict=yes\nVerbose=on\n[Memory]\nWorkingSet=yes\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsFalse(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.AreEqual(1, configurationLoadResult.ExitCode, "", "1", "result.ExitCode");
        Assert.IsTrue(configurationLoadResult.Warnings.Any((string warning) => warning.Contains("無効なINI値")), "", "result.Warnings.Any(warning => warning.Contains(\"無効なINI値\"))");
        StringAssert.Contains(configurationLoadResult.ErrorMessage, "厳格INIモード");
    }

    [TestMethod]
    public void LoadConfiguration_CompatibleModeKeepsFallbackBehavior()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[General]\nStrict=no\nVerbose=on\n[Memory]\nWorkingSet=yes\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsTrue(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.IsTrue(configurationLoadResult.Warnings.Any((string warning) => warning.Contains("無効なINI値")), "", "result.Warnings.Any(warning => warning.Contains(\"無効なINI値\"))");
    }

    [TestMethod]
    public void LoadConfiguration_CurrentMemoryThresholdPreventsLegacyKeyWarning()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[General]\nStrict=yes\nMemoryUsageThresholdPercent=invalid\n[Memory]\nWorkingSet=yes\nUsagePercentThreshold=75\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsTrue(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.AreEqual(75, configurationLoadResult.MemoryUsageThresholdPercent, "", "75", "result.MemoryUsageThresholdPercent");
        Assert.IsFalse(configurationLoadResult.Warnings.Any((string warning) => warning.Contains("General.MemoryUsageThresholdPercent")), "", "result.Warnings.Any(warning =>\r\n            warning.Contains(\"General.MemoryUsageThresholdPercent\"))");
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsUnknownKey()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[General]\nStrict=yes\n[Memory]\nWorkingSet=yes\nUnknownRegion=yes\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsFalse(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.AreEqual(1, configurationLoadResult.ExitCode, "", "1", "result.ExitCode");
        Assert.IsTrue(configurationLoadResult.Warnings.Any((string warning) => warning.Contains("未知のINIキー")), "", "result.Warnings.Any(warning =>\r\n            warning.Contains(\"未知のINIキー\"))");
    }

    [TestMethod]
    public void LoadConfiguration_StrictModeRejectsDuplicateKey()
    {
        using TemporaryIni temporaryIni = new TemporaryIni("[General]\nStrict=yes\n[Memory]\nWorkingSet=yes\nWorkingSet=no\n");
        ConfigurationLoadResult configurationLoadResult = Program.LoadConfiguration(new string[2] { "--config", temporaryIni.Path });
        Assert.IsFalse(configurationLoadResult.IsSuccess, "", "result.IsSuccess");
        Assert.IsTrue(configurationLoadResult.Warnings.Any((string warning) => warning.Contains("キーが重複")), "", "result.Warnings.Any(warning =>\r\n            warning.Contains(\"キーが重複\"))");
    }
}
