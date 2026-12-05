using RamCleaner.Core;
using RamCleaner.Interop;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace RamCleaner.Tests;

[TestClass]
public sealed class CleaningContinuityTests
{
    [TestMethod]
    public void FixedDriveBatch_ContinuesAfterFailureAndReportsAggregate()
    {
        var drives = new[]
        {
            new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
            new FileSystemCacheCleaner.FixedDrive(@"\\.\\D:"),
            new FileSystemCacheCleaner.FixedDrive(@"\\.\\E:")
        };
        var attempts = new List<string>();

        var result = FileSystemCacheCleaner.RunFixedDriveBatch(drives, drive =>
        {
            attempts.Add(drive.VolumeName);
            if (drive.VolumeName.EndsWith("D:", StringComparison.Ordinal))
                return false;
            if (drive.VolumeName.EndsWith("E:", StringComparison.Ordinal))
                throw new InvalidOperationException("test failure");
            return true;
        });

        Assert.AreEqual(1, result.Succeeded);
        Assert.AreEqual(2, result.Failed);
        Assert.IsFalse(result.IsSuccess);
        CollectionAssert.AreEqual(
            drives.Select(drive => drive.VolumeName).ToArray(),
            attempts);
    }

    [TestMethod]
    public void FixedDriveBatch_AllSuccessfulReturnsSuccess()
    {
        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            new[]
            {
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:")
            },
            _ => true);

        Assert.AreEqual(1, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public void ProcessBatch_ContinuesAfterFailureAndSkipCountsCurrentAndProtectedProcesses()
    {
        var processes = new[]
        {
            new ProcessWorkingSetCleaner.ProcessCandidate(100, "normal-a"),
            new ProcessWorkingSetCleaner.ProcessCandidate(Environment.ProcessId, "testhost"),
            new ProcessWorkingSetCleaner.ProcessCandidate(101, "lsass"),
            new ProcessWorkingSetCleaner.ProcessCandidate(102, "normal-b")
        };
        var attempts = new List<int>();

        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            processes,
            Environment.ProcessId,
            process =>
            {
                attempts.Add(process.Id);
                if (process.Id == 102)
                    throw new InvalidOperationException("test failure");
                return true;
            });

        Assert.AreEqual(1, result.Succeeded);
        Assert.AreEqual(1, result.Failed);
        Assert.AreEqual(2, result.Skipped);
        Assert.IsFalse(result.IsSuccess);
        CollectionAssert.AreEqual(new[] { 100, 102 }, attempts);
    }

    [TestMethod]
    public void ProcessBatch_AllEligibleProcessesSuccessfulReturnsSuccess()
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(100, "normal-a"),
                new ProcessWorkingSetCleaner.ProcessCandidate(101, "normal-b")
            },
            999,
            _ => true);

        Assert.AreEqual(2, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(0, result.Skipped);
        Assert.IsTrue(result.IsSuccess);
    }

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
    [DataRow(true, true, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, true)]
    public void RunOptionalRegion_AggregatesSupportAndActionResult(
        bool isSupported,
        bool actionSucceeds,
        bool expected)
    {
        bool succeeded = FileSystemCacheCleaner.RunOptionalRegion(
            "TestRegion",
            isSupported,
            "unsupported",
            () =>
            {
                if (!actionSucceeds)
                    throw new InvalidOperationException("action test failure");
            },
            false);

        Assert.AreEqual(expected, succeeded);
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
    public void Clear_ModifiedFileCacheUsesInjectedDriveOperations()
    {
        var operations = new FakeCacheOperations
        {
            Drives =
            [
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:")
            ]
        };

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.ModifiedFileCache,
            false,
            operations);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(1, operations.FlushCalls);
    }

    [TestMethod]
    public void ProcessCandidate_StartTimeIdentityDetectsProcessReplacement()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        long originalTicks = process.StartTime.Ticks;

        Assert.IsFalse(ProcessWorkingSetCleaner.IsStartTimeDifferent(
            process,
            originalTicks));
        Assert.IsTrue(ProcessWorkingSetCleaner.IsStartTimeDifferent(
            process,
            originalTicks + 1));
    }

    [TestMethod]
    public void ProcessOperationsCanBeInjected()
    {
        var operations = new FakeProcessOperations();

        bool succeeded = ProcessWorkingSetCleaner.ClearAllProcesses(
            false,
            operations);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(1, operations.CandidatesRead);
        Assert.AreEqual(1, operations.ClearCalls);
    }

    [TestMethod]
    [DataRow(true, "[OK] ProcessWorkingSet")]
    [DataRow(false, "[ERROR] ProcessWorkingSet")]
    public void ClearAllProcesses_VerboseReportsAggregateResult(
        bool succeeds,
        string expectedOutput)
    {
        var operations = new FakeProcessOperations
        {
            Result = succeeds
                ? ProcessWorkingSetCleaner.ProcessClearResult.Succeeded
                : ProcessWorkingSetCleaner.ProcessClearResult.Failed
        };
        using var output = new StringWriter();

        bool result = ProcessWorkingSetCleaner.ClearAllProcesses(
            true,
            operations,
            output);

        Assert.AreEqual(succeeds, result);
        StringAssert.Contains(output.ToString(), expectedOutput);
    }

    [TestMethod]
    [DataRow(true, 1, 0)]
    [DataRow(false, 0, 1)]
    public void ProcessBatch_BooleanAdapterAggregatesResult(
        bool succeeds,
        int expectedSucceeded,
        int expectedFailed)
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a")
            },
            999,
            _ => succeeds);

        Assert.AreEqual(expectedSucceeded, result.Succeeded);
        Assert.AreEqual(expectedFailed, result.Failed);
        Assert.AreEqual(succeeds, result.IsSuccess);
    }

    [TestMethod]
    public void ProcessBatch_IdentityReplacementIsSkippedRatherThanSucceeded()
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a")
            },
            999,
            _ => ProcessWorkingSetCleaner.ProcessClearResult.Skipped);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(1, result.Skipped);
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public void ProcessCandidate_WithoutStartTimeIsSkipped()
    {
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider());

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a"));

        Assert.AreEqual(ProcessWorkingSetCleaner.ProcessClearResult.Skipped, result);
    }

    [TestMethod]
    public void WindowsProcessOperations_EnumeratesCandidates()
    {
        Assert.IsTrue(OperatingSystem.IsWindows());
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider());

        var candidates = operations.GetCandidates();

        Assert.IsNotEmpty(candidates);
        Assert.IsTrue(candidates.All(candidate => candidate.Id >= 0));
    }

    [TestMethod]
    public void WindowsProcessOperations_IdentityChangeIsSkipped()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider(),
            new StringWriter());

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(
                process.Id,
                process.ProcessName,
                process.StartTime.Ticks + 1));

        Assert.AreEqual(ProcessWorkingSetCleaner.ProcessClearResult.Skipped, result);
    }

    [TestMethod]
    public void WindowsCacheOperations_EnumeratesFixedDrives()
    {
        Assert.IsTrue(OperatingSystem.IsWindows());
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
    [DataRow(0)]
    [DataRow(-1)]
    public void ProcessBatch_ZeroAndNegativeProcessIdsAreSkipped(int processId)
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(processId, "normal")
            },
            999,
            _ => true);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(1, result.Skipped);
    }

    [TestMethod]
    [DataRow("Idle")]
    [DataRow("LSASS")]
    [DataRow("ExPlOrEr")]
    public void ProcessBatch_ProtectedNamesAreCaseInsensitive(string processName)
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, processName)
            },
            999,
            _ => true);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(1, result.Skipped);
    }

    [TestMethod]
    public void FixedDriveBatch_EmptyInputReturnsSuccessfulAggregate()
    {
        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            Array.Empty<FileSystemCacheCleaner.FixedDrive>(),
            _ => true);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.IsTrue(result.IsSuccess);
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
    public void Clear_ModifiedFileCacheFailureAggregatesAsRegionFailure()
    {
        var operations = new RecordingCacheOperations
        {
            Drives =
            [
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:")
            ],
            FailFlush = true
        };

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.ModifiedFileCache,
            false,
            operations);

        Assert.IsFalse(succeeded);
        Assert.AreEqual(1, operations.FlushCalls);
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
    public void FixedDriveBatch_ExceptionWritesVolumeDiagnostic()
    {
        var drive = new FileSystemCacheCleaner.FixedDrive(@"\\.\\D:");
        using var error = new StringWriter();

        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            new[] { drive },
            _ => throw new InvalidOperationException("flush failed"),
            error);

        Assert.AreEqual(1, result.Failed);
        StringAssert.Contains(error.ToString(), @"volume=\\.\\D:");
        StringAssert.Contains(error.ToString(), "InvalidOperationException");
    }

    [TestMethod]
    public void ClearOptionalRegion_UnsupportedAndSupportedPaths(
        )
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

    private sealed class FakeCacheOperations : FileSystemCacheCleaner.ICacheOperations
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

        public void SetSystemMemoryList(RamCleaner.Interop.MemoryClearType type)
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

    private sealed class FakeProcessOperations :
        ProcessWorkingSetCleaner.IProcessOperations
    {
        internal ProcessWorkingSetCleaner.ProcessClearResult Result { get; set; } =
            ProcessWorkingSetCleaner.ProcessClearResult.Succeeded;
        internal int CandidatesRead { get; private set; }
        internal int ClearCalls { get; private set; }

        public IReadOnlyList<ProcessWorkingSetCleaner.ProcessCandidate> GetCandidates()
        {
            CandidatesRead++;
            return new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a")
            };
        }

        public ProcessWorkingSetCleaner.ProcessClearResult TryClear(
            ProcessWorkingSetCleaner.ProcessCandidate candidate)
        {
            ClearCalls++;
            return Result;
        }
    }

    private sealed class RecordingCacheOperations :
        FileSystemCacheCleaner.ICacheOperations
    {
        internal IReadOnlyList<FileSystemCacheCleaner.FixedDrive> Drives { get; set; } =
            Array.Empty<FileSystemCacheCleaner.FixedDrive>();
        internal bool FailSystemFileCache { get; set; }
        internal bool FailFlush { get; set; }
        internal bool RegistrySupported { get; set; } = true;
        internal bool CombineSupported { get; set; } = true;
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

    private sealed class FakeNativeMemoryProvider : INativeMemoryProvider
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

    private sealed class FakeFileBufferNativeProvider : IFileBufferNativeProvider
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
}
