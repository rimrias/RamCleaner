using RamCleaner.Infrastructure;

namespace RamCleaner.Core
{
    internal readonly record struct MemoryCleaningDependencies(
        Func<int, long, ThresholdMode, bool>? ShouldExecute = null,
        Func<bool, bool>? ClearProcesses = null,
        Func<MemoryRegions, bool, bool>? ClearOtherRegions = null,
        TextWriter? Output = null,
        TextWriter? Error = null,
        Action? EnablePrivileges = null)
    {
        internal Action EnablePrivilegesOrDefault =>
            EnablePrivileges ?? PrivilegeManager.EnableMemoryCleanPrivileges;
    }
}
