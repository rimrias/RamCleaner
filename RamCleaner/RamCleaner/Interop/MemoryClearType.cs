namespace RamCleaner.Interop
{
    /// <summary>
    /// SystemMemoryListInformation に渡すネイティブコマンドです。
    /// </summary>
    internal enum MemoryClearType
    {
        MemoryCaptureAccessedBits             = 0,
        MemoryCaptureAndResetAccessedBits     = 1,
        MemoryEmptyWorkingSets                = 2,
        MemoryFlushModifiedList               = 3,
        MemoryPurgeStandbyList                = 4,
        MemoryPurgeLowPriorityStandbyList     = 5,
        MemoryCommandMax                      = 6,
    }
}
