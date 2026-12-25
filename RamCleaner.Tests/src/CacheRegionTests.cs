using RamCleaner.Core;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class CacheRegionTests
{
    [TestMethod]
    public void Clear_NoPrivilegeActionPerformsOnlySelectedRegions()
    {
        var operations = new FakeCacheOperations();

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.WorkingSet,
            false,
            operations);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(1, operations.MemoryListCalls);
        Assert.AreEqual(0, operations.FileCacheCalls);
        Assert.AreEqual(0, operations.RegistryCalls);
        Assert.AreEqual(0, operations.CombineCalls);
        Assert.AreEqual(0, operations.FlushCalls);
    }

    [TestMethod]
    public void RunOptionalRegion_UnsupportedFeatureSkipsWithoutExecution()
    {
        bool actionExecuted = false;

        bool succeeded = FileSystemCacheCleaner.RunOptionalRegion(
            "RegistryCache",
            false,
            "Windows 8.1以降が必要です",
            () => actionExecuted = true,
            false);

        Assert.IsTrue(succeeded);
        Assert.IsFalse(actionExecuted);
    }


    [TestMethod]
    public void Clear_CacheOperationsCanBeFullyFaked()
    {
        var operations = new FakeCacheOperations();

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.All & ~MemoryRegions.ModifiedFileCache,
            false,
            operations);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(1, operations.FileCacheCalls);
        Assert.AreEqual(1, operations.RegistryCalls);
        Assert.AreEqual(1, operations.CombineCalls);
        Assert.AreEqual(4, operations.MemoryListCalls);
    }


    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsCacheOperations_EnumeratesFixedDrives()
    {
        NativeIntegrationTest.RequireWindows();
        var operations = new FileSystemCacheCleaner.WindowsCacheOperations(
            new FakeFileBufferNativeProvider(),
            new FakeNativeMemoryProvider());

        var drives = operations.GetFixedDrives();

        Assert.IsNotEmpty(drives);
        Assert.IsTrue(drives.All(drive =>
            drive.VolumeName.StartsWith(@"\\.\", StringComparison.Ordinal)));
        Assert.AreEqual(
            Environment.Is64BitProcess,
            operations.Is64BitProcess);
    }

    [TestMethod]
    public void WindowsCacheOperations_DelegatesAllOperationsToProviders()
    {
        var fileProvider = new FakeFileBufferProvider();
        var memoryProvider = new FakeNativeMemoryProvider();
        var operations = new FileSystemCacheCleaner.WindowsCacheOperations(
            fileProvider,
            memoryProvider);
        var drive = new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:");

        Assert.IsTrue(operations.FlushFixedDrive(drive));
        operations.SetSystemMemoryList(MemoryClearType.MemoryEmptyWorkingSets);
        operations.SetFileSystemCache();
        operations.ReconcileRegistryCache();
        operations.CombinePhysicalMemory();

        Assert.IsTrue(fileProvider.FlushWasCalled);
        Assert.AreEqual(4, memoryProvider.NtSetSystemInformationCalls);
        Assert.AreEqual(operations.Is64BitProcess, Environment.Is64BitProcess);
    }

    [TestMethod]
    public void Clear_MemoryListRegionPassesCorrectNativeCommand(
            )
    {
        (MemoryRegions Region, MemoryClearType Type)[] cases =
        [
            (MemoryRegions.WorkingSet, MemoryClearType.MemoryEmptyWorkingSets),
                (MemoryRegions.ModifiedPageList, MemoryClearType.MemoryFlushModifiedList),
                (MemoryRegions.StandbyList, MemoryClearType.MemoryPurgeStandbyList),
                (MemoryRegions.StandbyPriority0List, MemoryClearType.MemoryPurgeLowPriorityStandbyList)
        ];

        foreach (var testCase in cases)
        {
            var operations = new RecordingCacheOperations();

            bool succeeded = FileSystemCacheCleaner.Clear(
                testCase.Region,
                false,
                operations);

            Assert.IsTrue(succeeded);
            CollectionAssert.AreEqual(
                new[] { testCase.Type },
                operations.MemoryListTypes);
        }
    }

    [TestMethod]
    public void Clear_WritesDiagnosticsToInjectedWriters()
    {
        var operations = new RecordingCacheOperations
        {
            FailSystemFileCache = true,
            RegistrySupported = false
        };
        using var output = new StringWriter();
        using var error = new StringWriter();

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.SystemFileCache | MemoryRegions.RegistryCache,
            true,
            operations,
            output,
            error);

        Assert.IsFalse(succeeded);
        StringAssert.Contains(error.ToString(), "operation=SystemFileCache");
        StringAssert.Contains(error.ToString(), "[SKIP] RegistryCache");
    }

    [TestMethod]
    public void Clear_OneRegionFailureDoesNotPreventLaterRegion()
    {
        var operations = new RecordingCacheOperations
        {
            FailSystemFileCache = true
        };

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.WorkingSet | MemoryRegions.SystemFileCache |
            MemoryRegions.StandbyList,
            false,
            operations);

        Assert.IsFalse(succeeded);
        CollectionAssert.AreEqual(
            new[]
            {
                    MemoryClearType.MemoryEmptyWorkingSets,
                    MemoryClearType.MemoryPurgeStandbyList
            },
            operations.MemoryListTypes);
    }

    [TestMethod]
    public void Clear_VerboseSuccessWritesOperationResult()
    {
        var operations = new RecordingCacheOperations();
        using var output = new StringWriter();

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.WorkingSet,
            true,
            operations,
            output);

        Assert.IsTrue(succeeded);
        StringAssert.Contains(output.ToString(), "[OK] WorkingSet");
    }

    [TestMethod]
    public void ClearOptionalRegion_UnsupportedAndSupportedPaths()
    {
        foreach (var region in new[]
                 {
                         MemoryRegions.RegistryCache,
                         MemoryRegions.CombineMemoryLists
                     })
        {
            foreach (bool supported in new[] { false, true })
            {
                var operations = new RecordingCacheOperations
                {
                    RegistrySupported = supported,
                    CombineSupported = supported
                };

                bool succeeded = FileSystemCacheCleaner.Clear(
                    region,
                    false,
                    operations);

                Assert.IsTrue(succeeded);
                if (supported)
                {
                    Assert.AreEqual(
                        region == MemoryRegions.RegistryCache ? 1 : 0,
                        operations.RegistryCalls);
                    Assert.AreEqual(
                        region == MemoryRegions.CombineMemoryLists ? 1 : 0,
                        operations.CombineCalls);
                }
                else
                {
                    Assert.AreEqual(0, operations.RegistryCalls);
                    Assert.AreEqual(0, operations.CombineCalls);
                }
            }
        }
    }

    [TestMethod]
    public void ClearOptionalRegion_SupportedExceptionPropagatesAsRegionFailure()
    {
        var operations = new RecordingCacheOperations
        {
            FailSystemFileCache = true
        };

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.SystemFileCache,
            false,
            operations);

        Assert.IsFalse(succeeded);
    }

    [TestMethod]
    public void WindowsCacheOperations_DefaultDependenciesReportPlatformSupport()
    {
        var operations = new FileSystemCacheCleaner.WindowsCacheOperations();

        Assert.AreEqual(Environment.Is64BitProcess, operations.Is64BitProcess);
        Assert.AreEqual(
            OperatingSystem.IsWindowsVersionAtLeast(6, 3),
            operations.IsRegistryCacheSupported());
        Assert.AreEqual(
            OperatingSystem.IsWindowsVersionAtLeast(10, 0),
            operations.IsCombineMemoryListsSupported());
    }

}
