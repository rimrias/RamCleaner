using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

internal sealed class FakePrivilegeProvider : IPrivilegeNativeProvider
{
    public bool LookupSucceeds { get; set; } = true;
    public bool AdjustSucceeds { get; set; } = true;
    public int LookupError { get; set; }
    public int AdjustError { get; set; }
    public bool AdjustWasCalled { get; private set; }
    public int AdjustCalls { get; private set; }
    public List<string> LookupNames { get; } = [];

    public bool LookupPrivilegeValue(
        string? host,
        string name,
        ref LUID luid)
    {
        if (!LookupSucceeds)
        {
            Marshal.SetLastPInvokeError(LookupError);
            return false;
        }
        LookupNames.Add(name);
        luid = new LUID { LowPart = 1 };
        return true;
    }

    public bool AdjustTokenPrivileges(
        IntPtr token,
        bool disableAllPrivileges,
        ref TokPriv1Luid privileges,
        int bufferLength,
        IntPtr previousState,
        IntPtr returnLength)
    {
        AdjustWasCalled = true;
        AdjustCalls++;
        Marshal.SetLastPInvokeError(AdjustError);
        return AdjustSucceeds;
    }
}

internal sealed class FakeMemoryProvider : INativeMemoryProvider
{
    public bool MemoryStatusSucceeds { get; set; } = true;
    public MEMORYSTATUSEX MemoryStatus { get; set; }
    public uint NtStatus { get; set; }
    public bool EmptyWorkingSetSucceeds { get; set; } = true;
    public bool ThrowOnEmptyWorkingSet { get; set; }
    public int EmptyWorkingSetCalls { get; private set; }
    public int NtSetSystemInformationCalls { get; private set; }
    public int LastInformationClass { get; private set; }
    public int LastInformationLength { get; private set; }
    public IntPtr LastInformation { get; private set; }

    public bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status)
    {
        if (!MemoryStatusSucceeds)
        {
            Marshal.SetLastPInvokeError(5);
            return false;
        }
        status = MemoryStatus;
        return true;
    }

    public uint NtSetSystemInformation(
        int informationClass,
        IntPtr information,
        int length)
    {
        NtSetSystemInformationCalls++;
        LastInformationClass = informationClass;
        LastInformationLength = length;
        LastInformation = information;
        return NtStatus;
    }

    public bool EmptyWorkingSet(IntPtr processHandle)
    {
        EmptyWorkingSetCalls++;
        if (ThrowOnEmptyWorkingSet)
            throw new InvalidOperationException("empty working set failed");

        return EmptyWorkingSetSucceeds;
    }
}

internal sealed class FakeFileBufferProvider : IFileBufferNativeProvider
{
    public bool FlushSucceeds { get; set; } = true;
    public bool CreateHandleIsInvalid { get; set; }
    public string? LastFileName { get; private set; }
    public uint LastDesiredAccess { get; private set; }
    public uint LastShareMode { get; private set; }
    public uint LastCreationDisposition { get; private set; }
    public bool FlushWasCalled { get; private set; }

    public SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile)
    {
        LastFileName = fileName;
        LastDesiredAccess = desiredAccess;
        LastShareMode = shareMode;
        LastCreationDisposition = creationDisposition;
        if (CreateHandleIsInvalid)
        {
            Marshal.SetLastPInvokeError(5);
            return new SafeFileHandle(new IntPtr(-1), false);
        }
        return new SafeFileHandle(new IntPtr(1), false);
    }

    public bool FlushFileBuffers(SafeHandle fileHandle)
    {
        FlushWasCalled = true;
        return FlushSucceeds;
    }
}
