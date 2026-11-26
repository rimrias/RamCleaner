using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class MemoryRegionsTests
{
    [TestMethod]
    public void FlagsRemainIndependent()
    {
        var regions = MemoryRegions.WorkingSet | MemoryRegions.ProcessWorkingSet;

        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.WorkingSet);
        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.ProcessWorkingSet);
        Assert.AreEqual(MemoryRegions.None, regions & MemoryRegions.StandbyList);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(8)]
    [DataRow(16)]
    [DataRow(32)]
    [DataRow(64)]
    [DataRow(128)]
    [DataRow(256)]
    public void EachCleaningRegionIsAUniqueFlag(int regionValue)
    {
        var region = (MemoryRegions)regionValue;
        Assert.AreNotEqual(MemoryRegions.None, region);
        Assert.AreEqual(0, regionValue & (regionValue - 1));
    }

    [TestMethod]
    public void AllRegionMaskContainsEverySupportedRegion()
    {
        MemoryRegions[] regions =
        {
            MemoryRegions.WorkingSet,
            MemoryRegions.SystemFileCache,
            MemoryRegions.StandbyPriority0List,
            MemoryRegions.StandbyList,
            MemoryRegions.ModifiedPageList,
            MemoryRegions.CombineMemoryLists,
            MemoryRegions.RegistryCache,
            MemoryRegions.ModifiedFileCache,
            MemoryRegions.ProcessWorkingSet
        };

        foreach (var region in regions)
            Assert.AreNotEqual(MemoryRegions.None, MemoryRegions.All & region);
    }

    [TestMethod]
    public void RemovingProcessRegionKeepsOtherRegions()
    {
        var regions = MemoryRegions.All & ~MemoryRegions.ProcessWorkingSet;

        Assert.AreEqual(MemoryRegions.None, regions & MemoryRegions.ProcessWorkingSet);
        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.WorkingSet);
        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.ModifiedFileCache);
    }

    [TestMethod]
    public void UnknownRegionMaskIsExcluded()
    {
        var unknown = (MemoryRegions)(1 << 30);

        Assert.AreEqual(MemoryRegions.None, unknown & MemoryRegions.All);
    }
}
