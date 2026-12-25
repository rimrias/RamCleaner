namespace RamCleaner.Tests;

[TestClass]
public sealed class CliRunTests
{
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
    public void Run_DryRunWithUnknownArgumentReturnsTwo()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--dry-run", "--unknown" },
            output,
            error);

        Assert.AreEqual(2, exitCode);
        StringAssert.Contains(output.ToString(), "RamCleaner.exe [オプション]");
        Assert.IsFalse(output.ToString().Contains("[DRY-RUN]",
            StringComparison.Ordinal));
        StringAssert.Contains(error.ToString(), "不明な引数");
    }

    [TestMethod]
    public void Run_DryRunMissingConfigReturnsOneWithoutDryRun()
    {
        string missingPath = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid() + ".ini");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", missingPath, "--dry-run" },
            output,
            error);

        Assert.AreEqual(1, exitCode);
        Assert.IsFalse(output.ToString().Contains("[DRY-RUN]",
            StringComparison.Ordinal));
        StringAssert.Contains(error.ToString(), "INI設定ファイルが見つかりません");
    }

    [TestMethod]
    public void Run_ConfigArgumentLastValueMissingReportsLastPath()
    {
        using var existing = new TemporaryIni("[Memory]\nWorkingSet=yes\n");
        string missingPath = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid() + ".ini");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", existing.Path, "--config", missingPath },
            output,
            error);

        Assert.AreEqual(1, exitCode);
        StringAssert.Contains(error.ToString(), missingPath);
    }

    [TestMethod]
    public void Run_HelpOverridesConfigAndMissingFileChecks()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--help", "--config", @"C:\missing\RamCleaner.ini" },
            output,
            error);

        Assert.AreEqual(2, exitCode);
        StringAssert.Contains(output.ToString(), "RamCleaner.exe [オプション]");
        StringAssert.Contains(error.ToString(), "不明な引数");
    }

    [TestMethod]
    public void Run_DryRunValidConfigDoesNotEnablePrivileges()
    {
        using var ini = new TemporaryIni("[Memory]\nWorkingSet=yes\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", ini.Path, "--dry-run" },
            output,
            error);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, error.ToString());
        StringAssert.Contains(output.ToString(), "[DRY-RUN]");
    }




    [TestMethod]
    public void Run_CompatibleIniWritesWarningOnlyOnce()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=no\nVerbose=on\n" +
            "[Memory]\nWorkingSet=yes\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", ini.Path, "--dry-run" },
            output,
            error);

        Assert.AreEqual(0, exitCode);
        int count = error.ToString()
            .Split("無効なINI値", StringSplitOptions.None)
            .Length - 1;
        Assert.AreEqual(1, count);
    }






    [TestMethod]
    public void Run_StrictWarningAndDryRunWritesNoDryRunSuccessOutput()
    {
        using var ini = new TemporaryIni(
            "[General]\nStrict=yes\nVerbose=on\n" +
            "[Memory]\nWorkingSet=yes\n");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.Run(
            new[] { "--config", ini.Path, "--dry-run" },
            output,
            error);

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual(string.Empty, output.ToString());
        StringAssert.Contains(error.ToString(), "厳格INIモード");
    }

}
