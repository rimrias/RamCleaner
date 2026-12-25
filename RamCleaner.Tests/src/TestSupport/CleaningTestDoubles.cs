using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using RamCleaner.Core;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

internal sealed class FakeCacheOperations : FileSystemCacheCleaner.ICacheOperations
{
    internal IReadOnlyList<FileSystemCacheCleaner.FixedDrive> Drives { get; set; } =
        Array.Empty<FileSystemCacheCleaner.FixedDrive>();
    internal int MemoryListCalls { get; private set; }
    internal int FileCacheCalls { get; private set; }
    internal int RegistryCalls { get; private set; }
    internal int CombineCalls { get; private set; }
    internal int FlushCalls { get; private set; }

    public bool Is64BitProcess => true;
    public bool IsRegistryCacheSupported() => true;
    public bool IsCombineMemoryListsSupported() => true;
    public IReadOnlyList<FileSystemCacheCleaner.FixedDrive> GetFixedDrives() => Drives;

    public bool FlushFixedDrive(FileSystemCacheCleaner.FixedDrive drive)
    {
        FlushCalls++;
        return true;
    }

    public void SetSystemMemoryList(MemoryClearType type)
    {
        MemoryListCalls++;
    }

    public void SetFileSystemCache()
    {
        FileCacheCalls++;
    }

    public void ReconcileRegistryCache()
    {
        RegistryCalls++;
    }

    public void CombinePhysicalMemory()
    {
        CombineCalls++;
    }
}

internal sealed class FakeProcessOperations : ProcessWorkingSetCleaner.IProcessOperations
{
    internal ProcessWorkingSetCleaner.ProcessClearResult Result { get; set; } =
        ProcessWorkingSetCleaner.ProcessClearResult.Succeeded;
    internal int CandidatesRead { get; private set; }
    internal int ClearCalls { get; private set; }

    public IReadOnlyList<ProcessWorkingSetCleaner.ProcessCandidate> GetCandidates()
    {
        CandidatesRead++;
        return
        [
            new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a")
        ];
    }

    public ProcessWorkingSetCleaner.ProcessClearResult TryClear(
        ProcessWorkingSetCleaner.ProcessCandidate candidate)
    {
        ClearCalls++;
        return Result;
    }
}

internal sealed class RecordingCacheOperations : FileSystemCacheCleaner.ICacheOperations
{
    internal IReadOnlyList<FileSystemCacheCleaner.FixedDrive> Drives { get; set; } =
        Array.Empty<FileSystemCacheCleaner.FixedDrive>();
    internal bool FailSystemFileCache { get; set; }
    internal bool FailFlush { get; set; }
    internal bool RegistrySupported { get; set; } = true;
    internal bool CombineSupported { get; set; } = true;
    internal int FileCacheCalls { get; private set; }
    internal int RegistryCalls { get; private set; }
    internal int CombineCalls { get; private set; }
    internal int FlushCalls { get; private set; }
    internal List<MemoryClearType> MemoryListTypes { get; } = [];

    public bool Is64BitProcess => true;
    public bool IsRegistryCacheSupported() => RegistrySupported;
    public bool IsCombineMemoryListsSupported() => CombineSupported;
    public IReadOnlyList<FileSystemCacheCleaner.FixedDrive> GetFixedDrives() => Drives;

    public bool FlushFixedDrive(FileSystemCacheCleaner.FixedDrive drive)
    {
        FlushCalls++;
        if (FailFlush)
            return false;
        return true;
    }

    public void SetSystemMemoryList(MemoryClearType type)
    {
        MemoryListTypes.Add(type);
    }

    public void SetFileSystemCache()
    {
        FileCacheCalls++;
        if (FailSystemFileCache)
            throw new InvalidOperationException("file cache failure");
    }

    public void ReconcileRegistryCache()
    {
        RegistryCalls++;
    }

    public void CombinePhysicalMemory()
    {
        CombineCalls++;
    }
}

internal sealed class FakeNativeMemoryProvider : INativeMemoryProvider
{
    internal int NtSetSystemInformationCalls { get; private set; }

    public bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status) => true;

    public uint NtSetSystemInformation(
        int informationClass,
        IntPtr information,
        int length)
    {
        NtSetSystemInformationCalls++;
        return 0;
    }

    public bool EmptyWorkingSet(IntPtr processHandle) => true;
}

internal sealed class FakeFileBufferNativeProvider : IFileBufferNativeProvider
{
    internal bool FlushWasCalled { get; private set; }

    public SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile) =>
        new(new IntPtr(1), false);

    public bool FlushFileBuffers(SafeHandle fileHandle)
    {
        FlushWasCalled = true;
        return true;
    }
}
