using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using RamCleaner.Infrastructure;
using RamCleaner.Interop;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeProviderTests
{
    [TestMethod]
    public void WindowsNativeProvider_ReadsMemoryStatus()
    {
        Assert.IsTrue(OperatingSystem.IsWindows());
        var provider = new WindowsNativeProvider();
        var status = new MEMORYSTATUSEX
        {
            dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
        };

        Assert.IsTrue(provider.GlobalMemoryStatusEx(ref status));
        Assert.IsGreaterThan(0uL, status.ullTotalPhys);
        Assert.IsInRange(0u, 100u, status.dwMemoryLoad);
    }

    [TestMethod]
    public void WindowsNativeProvider_LooksUpMemoryPrivilege()
    {
        Assert.IsTrue(OperatingSystem.IsWindows());
        var provider = new WindowsNativeProvider();
        var luid = new LUID();

        bool succeeded = provider.LookupPrivilegeValue(
            null,
            "SeIncreaseQuotaPrivilege",
            ref luid);

        Assert.IsTrue(succeeded);
    }

    [TestMethod]
    public void PrivilegeLookupFailureThrowsNativeFormattedError()
    {
        var provider = new FakePrivilegeProvider
        {
            LookupSucceeds = false,
            LookupError = 5
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.CreatePrivilegeStructure(
                "TestPrivilege",
                provider));
    }

    [TestMethod]
    public void PrivilegeAdjustmentFailureThrowsNativeFormattedError()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustSucceeds = false,
            AdjustError = 1300
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.AdjustPrivileges(
                new IntPtr(123),
                privilege,
                provider));
    }

    [TestMethod]
    public void MemoryStatusProviderReturnsSnapshot()
    {
        var provider = new FakeMemoryProvider
        {
            MemoryStatus = new MEMORYSTATUSEX
            {
                dwMemoryLoad = 75,
                ullTotalPhys = 16UL * 1024 * 1024 * 1024,
                ullAvailPhys = 4UL * 1024 * 1024 * 1024
            }
        };

        var snapshot = SystemMemoryHelper.GetMemorySnapshot(provider);

        Assert.AreEqual((uint)75, snapshot.PercentUsed);
        Assert.AreEqual(12UL * 1024 * 1024 * 1024, snapshot.UsedPhysicalBytes);
    }

    [TestMethod]
    public void MemoryStatusProviderFailureThrowsFormattedError()
    {
        var provider = new FakeMemoryProvider
        {
            MemoryStatusSucceeds = false
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            SystemMemoryHelper.GetMemorySnapshot(provider));
    }

    [TestMethod]
    public void NtStatusProviderFailureThrowsNativeError()
    {
        var provider = new FakeMemoryProvider
        {
            NtStatus = 0xC0000001
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            SystemMemoryHelper.SetSystemMemoryListInformation(
                MemoryClearType.MemoryPurgeStandbyList,
                provider));
    }

    [TestMethod]
    public void EmptyWorkingSetProviderFailureReturnsFalse()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var provider = new FakeMemoryProvider
        {
            EmptyWorkingSetSucceeds = false
        };

        Assert.IsFalse(ProcessWorkingSetCleaner.TryClearProcess(
            process,
            "testhost",
            provider));
    }

    [TestMethod]
    public void FlushProviderFailureThrowsNativeError()
    {
        var provider = new FakeFileBufferProvider
        {
            FlushSucceeds = false
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            FileSystemCacheCleaner.FlushFixedDrive(
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
                provider));
    }

    [TestMethod]
    public void FlushProviderInvalidHandleThrowsNativeError()
    {
        var provider = new FakeFileBufferProvider
        {
            CreateHandleIsInvalid = true
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            FileSystemCacheCleaner.FlushFixedDrive(
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
                provider));
    }

    [TestMethod]
    public void RegistryCacheProviderFailureThrowsNativeError()
    {
        var provider = new FakeMemoryProvider
        {
            NtStatus = 0xC0000001
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            SystemMemoryHelper.ReconcileRegistryCache(provider));
    }

    [TestMethod]
    public void RegistryCacheProviderSuccessReturnsNormally()
    {
        var provider = new FakeMemoryProvider();

        SystemMemoryHelper.ReconcileRegistryCache(provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
    }

    [TestMethod]
    public void CombinePhysicalMemoryProviderFailureThrowsNativeError()
    {
        var provider = new FakeMemoryProvider
        {
            NtStatus = 0xC0000001
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            SystemMemoryHelper.CombinePhysicalMemory(provider));
    }

    [TestMethod]
    public void CombinePhysicalMemoryProviderSuccessReturnsNormally()
    {
        var provider = new FakeMemoryProvider();

        SystemMemoryHelper.CombinePhysicalMemory(provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
    }

    [TestMethod]
    public void PrivilegeAdjustmentSuccessReturnsNormally()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustError = 0
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        PrivilegeManager.AdjustPrivileges(
            new IntPtr(123),
            privilege,
            provider);

        Assert.IsTrue(provider.AdjustWasCalled);
    }

    [TestMethod]
    public void PrivilegeLookupSuccessBuildsPrivilegeStructure()
    {
        var provider = new FakePrivilegeProvider();

        var privilege = PrivilegeManager.CreatePrivilegeStructure(
            "SeTestPrivilege",
            provider);

        Assert.AreEqual(1, privilege.Count);
        Assert.AreEqual(2, privilege.Attr);
        Assert.AreEqual(1u, privilege.Luid.LowPart);
    }

    [TestMethod]
    public void EmptyWorkingSetProviderSuccessReturnsTrue()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var provider = new FakeMemoryProvider
        {
            EmptyWorkingSetSucceeds = true
        };

        Assert.IsTrue(ProcessWorkingSetCleaner.TryClearProcess(
            process,
            "testhost",
            provider));
    }

    [TestMethod]
    public void SetSystemMemoryList_PassesExpectedInformationClass()
    {
        MemoryClearType[] clearTypes =
        [
            MemoryClearType.MemoryEmptyWorkingSets,
            MemoryClearType.MemoryFlushModifiedList,
            MemoryClearType.MemoryPurgeStandbyList,
            MemoryClearType.MemoryPurgeLowPriorityStandbyList
        ];

        foreach (var clearType in clearTypes)
        {
            var provider = new FakeMemoryProvider();

            SystemMemoryHelper.SetSystemMemoryListInformation(clearType, provider);

            Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
            Assert.AreEqual(0x0050, provider.LastInformationClass);
            Assert.AreEqual(sizeof(int), provider.LastInformationLength);
        }
    }

    [TestMethod]
    public void FlushProviderSuccessReturnsTrue()
    {
        var provider = new FakeFileBufferProvider();

        bool succeeded = FileSystemCacheCleaner.FlushFixedDrive(
            new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
            provider);

        Assert.IsTrue(succeeded);
    }

    [TestMethod]
    public void FlushProviderReceivesVolumeAndFlags()
    {
        var provider = new FakeFileBufferProvider();

        bool succeeded = FileSystemCacheCleaner.FlushFixedDrive(
            new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
            provider);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(@"\\.\\C:", provider.LastFileName);
        Assert.AreEqual(0x40000000u, provider.LastDesiredAccess);
        Assert.AreEqual(3u, provider.LastShareMode);
        Assert.AreEqual(3u, provider.LastCreationDisposition);
        Assert.IsTrue(provider.FlushWasCalled);
    }

    [TestMethod]
    public void RegistryCacheUsesZeroLengthAndZeroBuffer()
    {
        var provider = new FakeMemoryProvider();

        SystemMemoryHelper.ReconcileRegistryCache(provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
        Assert.AreEqual(0x009B, provider.LastInformationClass);
        Assert.AreEqual(0, provider.LastInformationLength);
        Assert.AreEqual(IntPtr.Zero, provider.LastInformation);
    }

    [TestMethod]
    public void CombinePhysicalMemoryUsesExpectedInformationClass()
    {
        var provider = new FakeMemoryProvider();

        SystemMemoryHelper.CombinePhysicalMemory(provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
        Assert.AreEqual(0x0082, provider.LastInformationClass);
    }

    [TestMethod]
    public void PrivilegeAdjustmentWithNotAllAssignedThrows()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustSucceeds = true,
            AdjustError = 1300
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.AdjustPrivileges(
                new IntPtr(123),
                privilege,
                provider));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FileSystemCacheSuccessUsesArchitectureSpecificStructure(bool is64Bit)
    {
        var provider = new FakeMemoryProvider();

        FileSystemCacheCleaner.ClearFileSystemCache(is64Bit, provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
        Assert.AreEqual(is64Bit ? 72 : 36, provider.LastInformationLength);
        Assert.AreEqual(0x0015, provider.LastInformationClass);
    }

    [TestMethod]
    public void NtFileCacheFailureThrowsNativeError()
    {
        var provider = new FakeMemoryProvider
        {
            NtStatus = 0xC0000001
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            SystemMemoryHelper.SetFileSystemCacheInformation(
                new SYSTEM_CACHE_INFORMATION_64_BIT
                {
                    MinimumWorkingSet = -1L,
                    MaximumWorkingSet = -1L
                },
                provider));
    }

    private sealed class FakePrivilegeProvider : IPrivilegeNativeProvider
    {
        public bool LookupSucceeds { get; set; } = true;
        public bool AdjustSucceeds { get; set; } = true;
        public int LookupError { get; set; }
        public int AdjustError { get; set; }
        public bool AdjustWasCalled { get; private set; }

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
            Marshal.SetLastPInvokeError(AdjustError);
            if (!AdjustSucceeds)
            {
                return false;
            }
            return true;
        }
    }

    private sealed class FakeMemoryProvider : INativeMemoryProvider
    {
        public bool MemoryStatusSucceeds { get; set; } = true;
        public MEMORYSTATUSEX MemoryStatus { get; set; }
        public uint NtStatus { get; set; }
        public bool EmptyWorkingSetSucceeds { get; set; } = true;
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

        public bool EmptyWorkingSet(IntPtr processHandle) =>
            EmptyWorkingSetSucceeds;
    }

    private sealed class FakeFileBufferProvider : IFileBufferNativeProvider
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
}
