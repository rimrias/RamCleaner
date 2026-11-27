using RamCleaner.Infrastructure;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class ThresholdPolicyTests
{
    [TestMethod]
    public void ShouldExecute_NoThresholdsAlwaysRuns()
    {
        var snapshot = CreateSnapshot(10, 1);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(snapshot, 0, 0, ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_NoThresholdsAlwaysRunsInOrMode()
    {
        var snapshot = CreateSnapshot(10, 1);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            0,
            0,
            ThresholdMode.Or));
    }

    [TestMethod]
    public void ShouldExecute_AndAtExactBoundariesRuns()
    {
        var snapshot = CreateSnapshot(80, 8);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            8L * 1024 * 1024 * 1024,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_AndRequiresBothBoundaryMatches()
    {
        var snapshot = new MemorySnapshot(80, 16L * 1024 * 1024 * 1024, 8L * 1024 * 1024 * 1024);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            8L * 1024 * 1024 * 1024,
            ThresholdMode.And));

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            81,
            8L * 1024 * 1024 * 1024,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_OrRequiresOnlyOneMatch()
    {
        var snapshot = new MemorySnapshot(79, 16L * 1024 * 1024 * 1024, 8L * 1024 * 1024 * 1024);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            7L * 1024 * 1024 * 1024,
            ThresholdMode.Or));

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            9L * 1024 * 1024 * 1024,
            ThresholdMode.Or));
    }

    [TestMethod]
    public void ShouldExecute_RelativeThresholdOnlyUsesPercent()
    {
        var snapshot = CreateSnapshot(79, 1);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(snapshot, 80, 0, ThresholdMode.And));
        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(snapshot, 79, 0, ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_AbsoluteThresholdOnlyUsesUsedBytes()
    {
        var snapshot = CreateSnapshot(10, 8);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(snapshot, 0, 8L * 1024 * 1024 * 1024, ThresholdMode.And));
        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(snapshot, 0, 9L * 1024 * 1024 * 1024, ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_AndFailsWhenEitherSideIsBelowBoundary()
    {
        var snapshot = CreateSnapshot(79, 8);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            8L * 1024 * 1024 * 1024,
            ThresholdMode.And));

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            79,
            9L * 1024 * 1024 * 1024,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_OrFailsOnlyWhenBothSidesAreBelowBoundary()
    {
        var snapshot = CreateSnapshot(79, 7);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            7L * 1024 * 1024 * 1024,
            ThresholdMode.Or));

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            8L * 1024 * 1024 * 1024,
            ThresholdMode.Or));
    }

    [TestMethod]
    public void MemorySnapshot_UsedPhysicalBytesSubtractsAvailableFromTotal()
    {
        ulong gigabyte = 1024UL * 1024UL * 1024UL;
        var snapshot = new MemorySnapshot(
            75,
            16UL * gigabyte,
            4UL * gigabyte);

        Assert.AreEqual(12UL * gigabyte, snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    public void MemorySnapshot_AvailableGreaterThanTotalThrows()
    {
        var snapshot = new MemorySnapshot(
            75,
            8UL * 1024UL * 1024UL * 1024UL,
            16UL * 1024UL * 1024UL * 1024UL);

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, -1)]
    [DataRow(-1, -1)]
    public void ShouldExecute_NegativeThresholdsAreDisabled(
        int percentThreshold,
        int usedThresholdGigabytes)
    {
        var snapshot = CreateSnapshot(1, 1);
        long usedBytes = (long)usedThresholdGigabytes * 1024L * 1024L * 1024L;

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            percentThreshold,
            usedBytes,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_AndWithOneDisabledThresholdUsesOnlyEnabledCondition()
    {
        var snapshot = CreateSnapshot(79, 8);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            0,
            ThresholdMode.And));
        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            0,
            8L * 1024L * 1024L * 1024L,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_OrWithOneDisabledThresholdUsesOnlyEnabledCondition()
    {
        var snapshot = CreateSnapshot(79, 8);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            0,
            ThresholdMode.Or));
        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            0,
            7L * 1024L * 1024L * 1024L,
            ThresholdMode.Or));
    }

    private static MemorySnapshot CreateSnapshot(int percent, int usedGigabytes)
    {
        ulong usedBytes = (ulong)usedGigabytes * 1024 * 1024 * 1024;
        return new MemorySnapshot((uint)percent, usedBytes + 1024 * 1024 * 1024, 1024 * 1024 * 1024);
    }
}
