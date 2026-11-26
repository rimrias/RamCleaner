namespace RamCleaner.Core
{
    internal sealed record MemoryRegionConfigurationEntry(
        string Key,
        MemoryRegions Region);

    internal static class MemoryRegionConfiguration
    {
        internal static IReadOnlyList<MemoryRegionConfigurationEntry> Entries { get; } =
        [
            new("WorkingSet", MemoryRegions.WorkingSet),
            new("SystemFileCache", MemoryRegions.SystemFileCache),
            new("StandbyPriority0List", MemoryRegions.StandbyPriority0List),
            new("StandbyList", MemoryRegions.StandbyList),
            new("ModifiedPageList", MemoryRegions.ModifiedPageList),
            new("CombineMemoryLists", MemoryRegions.CombineMemoryLists),
            new("RegistryCache", MemoryRegions.RegistryCache),
            new("ModifiedFileCache", MemoryRegions.ModifiedFileCache),
            new("ProcessWorkingSet", MemoryRegions.ProcessWorkingSet)
        ];
    }
}
