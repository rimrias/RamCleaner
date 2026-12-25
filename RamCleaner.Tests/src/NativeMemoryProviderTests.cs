using System.Runtime.InteropServices;
using System.Diagnostics;
using RamCleaner.Infrastructure;
using RamCleaner.Interop;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeMemoryProviderTests
{
    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsNativeProvider_ReadsMemoryStatus()
    {
        NativeIntegrationTest.RequireWindows();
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

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsMemorySnapshot_IsAvailableThroughSystemHelper()
    {
        NativeIntegrationTest.RequireWindows();

        var snapshot = SystemMemoryHelper.GetMemorySnapshot();

        Assert.IsInRange(0u, 100u, snapshot.PercentUsed);
        Assert.IsGreaterThan(0uL, snapshot.TotalPhysicalBytes);
    }

    [TestMethod]
    public void RealThresholdPolicy_NoThresholdsSkipsMemorySnapshot()
    {
        Assert.IsTrue(SystemMemoryHelper.ShouldExecute(
            0,
            0,
            ThresholdMode.And));
    }


    [TestMethod]
    public void NtStatusSuccessDoesNotThrow()
    {
        var provider = new FakeMemoryProvider
        {
            NtStatus = 0
        };

        SystemMemoryHelper.SetSystemMemoryListInformation(
            MemoryClearType.MemoryPurgeStandbyList,
            provider);

        Assert.AreEqual(1, provider.NtSetSystemInformationCalls);
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void EmptyWorkingSetProviderFailureReturnsFalse()
    {
        using Process process = Process.GetCurrentProcess();
        using var error = new StringWriter();
        var provider = new FakeMemoryProvider
        {
            EmptyWorkingSetSucceeds = false
        };

        bool result = ProcessWorkingSetCleaner.TryClearProcess(
            process,
            "testhost",
            provider,
            error);

        Assert.IsFalse(result);
        Assert.AreEqual(1, provider.EmptyWorkingSetCalls);
        StringAssert.Contains(error.ToString(), "Win32Exception");
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void EmptyWorkingSetProviderSuccessReturnsTrue()
    {
        using Process process = Process.GetCurrentProcess();
        using var error = new StringWriter();
        var provider = new FakeMemoryProvider
        {
            EmptyWorkingSetSucceeds = true
        };

        bool result = ProcessWorkingSetCleaner.TryClearProcess(
            process,
            "testhost",
            provider,
            error);

        Assert.IsTrue(result);
        Assert.AreEqual(1, provider.EmptyWorkingSetCalls);
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void EmptyWorkingSetProviderExceptionReturnsFalse()
    {
        using Process process = Process.GetCurrentProcess();
        using var error = new StringWriter();
        var provider = new FakeMemoryProvider
        {
            ThrowOnEmptyWorkingSet = true
        };

        bool result = ProcessWorkingSetCleaner.TryClearProcess(
            process,
            "testhost",
            provider,
            error);

        Assert.IsFalse(result);
        Assert.AreEqual(1, provider.EmptyWorkingSetCalls);
        StringAssert.Contains(error.ToString(), "InvalidOperationException");
        StringAssert.Contains(error.ToString(), "empty working set failed");
    }

    [TestMethod]
    [DataRow(0u)]
    [DataRow(1u)]
    [DataRow(50u)]
    [DataRow(99u)]
    [DataRow(100u)]
    [DataRow(101u)]
    [DataRow(uint.MaxValue)]
    [DataRow(0x80000000u)]
    [DataRow(0xFFFFFFFEu)]
    [DataRow(0x7FFFFFFFu)]
    public void NativeMemoryLoadBoundaryMatrix(
        uint memoryLoad)
    {
        var status = new MEMORYSTATUSEX
        {
            dwMemoryLoad = memoryLoad,
            ullTotalPhys = 4096,
            ullAvailPhys = 1024
        };
        var provider = new FakeMemoryProvider
        {
            MemoryStatus = status
        };

        var snapshot = SystemMemoryHelper.GetMemorySnapshot(provider);

        Assert.AreEqual(memoryLoad, snapshot.PercentUsed);
    }
}
