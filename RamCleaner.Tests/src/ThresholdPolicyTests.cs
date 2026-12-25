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

    [TestMethod]
    public void ShouldExecute_AndAtHundredPercentAndMaximumBytesRuns()
    {
        var snapshot = CreateSnapshot(100, 16);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            100,
            16L * 1024L * 1024L * 1024L,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_AndOnePercentAboveSnapshotFails()
    {
        var snapshot = CreateSnapshot(99, 16);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            100,
            16L * 1024L * 1024L * 1024L,
            ThresholdMode.And));
    }

    [TestMethod]
    public void ShouldExecute_OrOneAbsoluteMatchRuns()
    {
        var snapshot = CreateSnapshot(10, 16);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            16L * 1024L * 1024L * 1024L,
            ThresholdMode.Or));
    }

    [TestMethod]
    public void ShouldExecute_OrOnePercentMatchRuns()
    {
        var snapshot = CreateSnapshot(80, 1);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            80,
            16L * 1024L * 1024L * 1024L,
            ThresholdMode.Or));
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(50, 8)]
    [DataRow(100, 16)]
    public void ShouldExecute_AndBoundaryCombinationsAtExactValuesRun(
        int percent,
        int gigabytes)
    {
        var snapshot = CreateSnapshot(percent, gigabytes);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            percent,
            (long)gigabytes * 1024L * 1024L * 1024L,
            ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(-100, -1)]
    [DataRow(0, 1)]
    [DataRow(1, 0)]
    public void ShouldExecute_DisabledNegativeAndZeroThresholdCombinations(
        int percentThreshold,
        int gigabyteThreshold)
    {
        var snapshot = CreateSnapshot(50, 8);
        long byteThreshold = (long)gigabyteThreshold * 1024L * 1024L * 1024L;

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            percentThreshold,
            byteThreshold,
            ThresholdMode.And));
    }

    [TestMethod]
    public void MemorySnapshot_EqualTotalAndAvailableReturnsZeroUsed()
    {
        var snapshot = new MemorySnapshot(100, 1024, 1024);

        Assert.AreEqual(0UL, snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    public void MemorySnapshot_EqualAvailableAndTotalAtZeroReturnsZeroUsed()
    {
        var snapshot = new MemorySnapshot(0, 0, 0);

        Assert.AreEqual(0UL, snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    public void ShouldExecute_OrNegativePercentWithAbsoluteMatchRuns()
    {
        var snapshot = CreateSnapshot(1, 8);

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            -1,
            8L * 1024L * 1024L * 1024L,
            ThresholdMode.Or));
    }

    [TestMethod]
    public void ShouldExecute_AndNegativePercentUsesAbsoluteOnly()
    {
        var snapshot = CreateSnapshot(1, 7);

        Assert.IsFalse(SystemMemoryHelper.ShouldExecute(
            snapshot,
            -1,
            8L * 1024L * 1024L * 1024L,
            ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(0, 0, true)]
    [DataRow(-1, 0, true)]
    [DataRow(0, -1, true)]
    [DataRow(-1, -1, true)]
    [DataRow(101, 0, false)]
    public void ShouldExecute_DisabledAndOutOfRangeCombinations(
        int percent,
        int gigabytes,
        bool expected)
    {
        var snapshot = CreateSnapshot(50, 8);
        long bytes = (long)gigabytes * 1024L * 1024L * 1024L;

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                percent,
                bytes,
                ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(50, 8, true)]
    [DataRow(51, 8, false)]
    [DataRow(50, 9, false)]
    [DataRow(49, 7, true)]
    public void ShouldExecute_AndCombinationsAroundBoundaries(
        int percent,
        int gigabytes,
        bool expected)
    {
        var snapshot = CreateSnapshot(50, 8);
        long bytes = (long)gigabytes * 1024L * 1024L * 1024L;

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                percent,
                bytes,
                ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(50, 8, true)]
    [DataRow(51, 8, true)]
    [DataRow(50, 9, true)]
    [DataRow(49, 7, true)]
    public void ShouldExecute_OrCombinationsAroundBoundaries(
        int percent,
        int gigabytes,
        bool expected)
    {
        var snapshot = CreateSnapshot(50, 8);
        long bytes = (long)gigabytes * 1024L * 1024L * 1024L;

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                percent,
                bytes,
                ThresholdMode.Or));
    }

    [TestMethod]
    [DataRow(0, 8)]
    [DataRow(50, 0)]
    [DataRow(0, 0)]
    public void ShouldExecute_OneDisabledThresholdUsesEnabledSide(
        int percent,
        int gigabytes)
    {
        var snapshot = CreateSnapshot(50, 8);
        long bytes = (long)gigabytes * 1024L * 1024L * 1024L;

        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            snapshot,
            percent,
            bytes,
            ThresholdMode.Or));
    }

    [TestMethod]
    [DataRow(0, 0, true)]
    [DataRow(1, 1, true)]
    [DataRow(49, 49, true)]
    [DataRow(50, 50, true)]
    [DataRow(51, 51, true)]
    [DataRow(79, 79, true)]
    [DataRow(80, 80, true)]
    [DataRow(99, 99, true)]
    [DataRow(100, 100, true)]
    [DataRow(101, 101, true)]
    public void ShouldExecute_PercentBoundaryMatrix(
        int snapshotPercent,
        int thresholdPercent,
        bool expected)
    {
        var snapshot = new MemorySnapshot(
            (uint)snapshotPercent,
            16UL * 1024 * 1024 * 1024,
            8UL * 1024 * 1024 * 1024);

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                thresholdPercent,
                0,
                ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(0, 0, true)]
    [DataRow(1, 1, true)]
    [DataRow(2, 1, true)]
    [DataRow(7, 7, true)]
    [DataRow(8, 8, true)]
    [DataRow(9, 8, true)]
    [DataRow(15, 16, false)]
    [DataRow(16, 15, true)]
    [DataRow(16, 16, true)]
    [DataRow(17, 16, true)]
    public void ShouldExecute_AbsoluteBoundaryMatrix(
        int usedGigabytes,
        int thresholdGigabytes,
        bool expected)
    {
        var snapshot = CreateSnapshot(50, usedGigabytes);
        long threshold = (long)thresholdGigabytes * 1024L * 1024L * 1024L;

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                0,
                threshold,
                ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(0UL, 0UL, 0UL)]
    [DataRow(1UL, 1UL, 0UL)]
    [DataRow(16UL, 16UL, 0UL)]
    [DataRow(16UL, 15UL, 1UL)]
    [DataRow(16UL, 8UL, 8UL)]
    [DataRow(16UL, 1UL, 15UL)]
    [DataRow(100UL, 50UL, 50UL)]
    [DataRow(1024UL, 1024UL, 0UL)]
    [DataRow(1024UL, 512UL, 512UL)]
    [DataRow(4096UL, 1UL, 4095UL)]
    public void MemorySnapshot_UsedBytesMatrix(
        ulong total,
        ulong available,
        ulong expected)
    {
        var snapshot = new MemorySnapshot(50, total, available);

        Assert.AreEqual(expected, snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    [DataRow(0u, 0u, 0u)]
    [DataRow(0u, 1024u, 1024u)]
    [DataRow(100u, 1024u, 0u)]
    [DataRow(101u, 1024u, 0u)]
    [DataRow(uint.MaxValue, 1024u, 0u)]
    public void MemorySnapshot_UnusualNativeValuesRemainDeterministic(
        uint percent,
        ulong total,
        ulong available)
    {
        var snapshot = new MemorySnapshot(percent, total, available);

        Assert.AreEqual(
            available > total ? 0UL : total - available,
            available > total
                ? 0UL
                : snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    [DataRow(0L, true)]
    [DataRow(-1L, true)]
    [DataRow(long.MinValue, true)]
    [DataRow(long.MaxValue, false)]
    public void ShouldExecute_ExtremeAbsoluteThresholdValues(
        long bytes,
        bool expected)
    {
        var snapshot = CreateSnapshot(50, 8);

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                0,
                bytes,
                ThresholdMode.And));
    }

    [TestMethod]
    [DataRow(0, 0, true)]
    [DataRow(1, 0, true)]
    [DataRow(50, 49, true)]
    [DataRow(50, 50, true)]
    [DataRow(50, 51, false)]
    [DataRow(99, 99, true)]
    [DataRow(100, 99, true)]
    [DataRow(100, 100, true)]
    [DataRow(100, 101, false)]
    [DataRow(-1, 0, true)]
    public void ThresholdPercentAdditionalMatrix(
        int snapshotPercent,
        int thresholdPercent,
        bool expected)
    {
        var snapshot = new MemorySnapshot(
            (uint)snapshotPercent,
            16UL * 1024 * 1024 * 1024,
            8UL * 1024 * 1024 * 1024);

        Assert.AreEqual(
            expected,
            SystemMemoryHelper.ShouldExecute(
                snapshot,
                thresholdPercent,
                0,
                ThresholdMode.And));
    }
}
