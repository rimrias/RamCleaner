using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class MemoryExecutionTests
{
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

    [TestMethod]
    public void ExecuteMemoryCleaning_ProcessOnlyDoesNotInvokeOtherRegions()
    {
        bool otherInvoked = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ => true,
            (_, _) =>
            {
                otherInvoked = true;
                return true;
            });

        Assert.AreEqual(0, exitCode);
        Assert.IsFalse(otherInvoked);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_OtherRegionsOnlyDoesNotInvokeProcessCleaner()
    {
        bool processInvoked = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ =>
            {
                processInvoked = true;
                return true;
            },
            (_, _) => true);

        Assert.AreEqual(0, exitCode);
        Assert.IsFalse(processInvoked);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_ForwardsThresholdPolicyArguments()
    {
        int receivedPercent = -1;
        long receivedBytes = -1;
        ThresholdMode receivedMode = ThresholdMode.Or;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.None,
            false,
            73,
            5L * 1024L * 1024L * 1024L,
            ThresholdMode.Or,
            (percent, bytes, mode) =>
            {
                receivedPercent = percent;
                receivedBytes = bytes;
                receivedMode = mode;
                return false;
            });

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(73, receivedPercent);
        Assert.AreEqual(
            5L * 1024L * 1024L * 1024L,
            receivedBytes);
        Assert.AreEqual(ThresholdMode.Or, receivedMode);
    }

    [TestMethod]
    public void ExecuteMemoryCleaning_RegionsAndProcessesFailureStillCallBothSides()
    {
        bool processCalled = false;
        bool regionsCalled = false;

        int exitCode = Program.ExecuteMemoryCleaning(
            MemoryRegions.ProcessWorkingSet | MemoryRegions.StandbyList,
            false,
            0,
            0,
            ThresholdMode.And,
            (_, _, _) => true,
            _ =>
            {
                processCalled = true;
                return false;
            },
            (_, _) =>
            {
                regionsCalled = true;
                return false;
            });

        Assert.AreEqual(1, exitCode);
        Assert.IsTrue(processCalled);
        Assert.IsTrue(regionsCalled);
    }





















}
