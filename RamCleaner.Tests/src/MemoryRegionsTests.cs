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

    [TestMethod]
    public void RegionConfigurationContainsOneEntryPerSupportedRegion()
    {
        var entries = MemoryRegionConfiguration.Entries;

        Assert.HasCount(9, entries);
        Assert.HasCount(entries.Count,
            entries.Select(entry => entry.Key).Distinct(
                StringComparer.OrdinalIgnoreCase));
        Assert.HasCount(entries.Count,
            entries.Select(entry => entry.Region).Distinct());
    }

    [TestMethod]
    public void RegionConfigurationMapsExpectedNamesToFlags()
    {
        (string Key, MemoryRegions Region)[] expected =
        [
            ("WorkingSet", MemoryRegions.WorkingSet),
            ("SystemFileCache", MemoryRegions.SystemFileCache),
            ("StandbyPriority0List", MemoryRegions.StandbyPriority0List),
            ("StandbyList", MemoryRegions.StandbyList),
            ("ModifiedPageList", MemoryRegions.ModifiedPageList),
            ("CombineMemoryLists", MemoryRegions.CombineMemoryLists),
            ("RegistryCache", MemoryRegions.RegistryCache),
            ("ModifiedFileCache", MemoryRegions.ModifiedFileCache),
            ("ProcessWorkingSet", MemoryRegions.ProcessWorkingSet)
        ];

        foreach (var pair in expected)
        {
            var entry = MemoryRegionConfiguration.Entries.Single(
                item => item.Key.Equals(
                    pair.Key,
                    StringComparison.OrdinalIgnoreCase));

            Assert.AreEqual(pair.Region, entry.Region);
        }
    }

}
