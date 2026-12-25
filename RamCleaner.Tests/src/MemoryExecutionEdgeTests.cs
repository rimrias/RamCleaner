using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class MemoryExecutionEdgeTests
{
    [TestMethod]
    public void ExecuteMemoryCleaning_NoRegionsStillEnablesPrivileges()
    {
        bool privilegesEnabled = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.None,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            enablePrivileges: () => privilegesEnabled = true);

        Assert.AreEqual(0, exitCode);
        Assert.IsTrue(privilegesEnabled);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ThresholdSkipDoesNotEnablePrivileges()
    {
        bool privilegesEnabled = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.All,
            true,
            80,
            0,
            ThresholdMode.And,
            (_, _, _) => false,
            enablePrivileges: () => privilegesEnabled = true);

        Assert.AreEqual(0, exitCode);
        Assert.IsFalse(privilegesEnabled);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ProcessDelegateExceptionReturnsOne()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ => throw new InvalidOperationException("process delegate failed"),
            null,
            output,
            error);

        Assert.AreEqual(1, exitCode);
        StringAssert.Contains(error.ToString(), "operation=ClearCache");
        StringAssert.Contains(error.ToString(), "process delegate failed");
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_OtherRegionDelegateExceptionReturnsOne()
    {
        using var error = new StringWriter();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            null,
            (_, _) => throw new InvalidOperationException("region delegate failed"),
            new StringWriter(),
            error);

        Assert.AreEqual(1, exitCode);
        StringAssert.Contains(error.ToString(), "region delegate failed");
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ThresholdSkipWritesNoError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.All,
            false,
            100,
            0,
            ThresholdMode.Or,
            (_, _, _) => false,
            null,
            null,
            output,
            error);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_EmptyRegionsStillReturnsSuccess()
    {
        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.None,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            enablePrivileges: () => { });

        Assert.AreEqual(0, exitCode);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_CombinedCleanersFollowShortCircuitSuccess()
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
                calls.Add("regions");
                return true;
            },
            enablePrivileges: () => calls.Add("privileges"));

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(
            new[] { "privileges", "process", "regions" },
            calls);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_OtherRegionFailureStillReturnsOne()
    {
        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            null,
            (_, _) => false);

        Assert.AreEqual(1, exitCode);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ThrowingOutputWriterReturnsOne()
    {
        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.None,
            true,
            80,
            0,
            ThresholdMode.And,
            (_, _, _) => false,
            output: new ThrowingTextWriter(),
            error: new StringWriter());

        Assert.AreEqual(1, exitCode);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ThrowingErrorWriterDoesNotEscapePrivilegeFailure()
    {
        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.All,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            enablePrivileges: () =>
                throw new InvalidOperationException("privilege failure"),
            output: new StringWriter(),
            error: new ThrowingTextWriter());

        Assert.AreEqual(1, exitCode);
    }
}
