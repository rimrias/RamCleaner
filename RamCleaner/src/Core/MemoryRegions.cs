namespace RamCleaner.Core
{
    [Flags]
    internal enum MemoryRegions
    {
        None = 0,
        WorkingSet = 1 << 0,
        SystemFileCache = 1 << 1,
        StandbyPriority0List = 1 << 2,
        StandbyList = 1 << 3,
        ModifiedPageList = 1 << 4,
        CombineMemoryLists = 1 << 5,
        RegistryCache = 1 << 6,
        ModifiedFileCache = 1 << 7,
        ProcessWorkingSet = 1 << 8,
        All = WorkingSet | SystemFileCache | StandbyPriority0List | StandbyList |
              ModifiedPageList | CombineMemoryLists | RegistryCache | ModifiedFileCache | ProcessWorkingSet,
    }
}
