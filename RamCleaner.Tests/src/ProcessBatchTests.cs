using System.Diagnostics;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class ProcessBatchTests
{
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
    [TestCategory(NativeIntegrationTest.Category)]
    public void ProcessCandidate_StartTimeIdentityDetectsProcessReplacement()
    {
        NativeIntegrationTest.RequireWindows();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        long originalTicks = process.StartTime.Ticks;

        Assert.IsFalse(
            ProcessWorkingSetCleaner.IsStartTimeDifferent(
                process,
                originalTicks));
        Assert.IsTrue(
            ProcessWorkingSetCleaner.IsStartTimeDifferent(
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
    public void ProcessBatch_OperationSkipIsAggregatedAsSkipped()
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
        using var error = new StringWriter();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider(),
            error);

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(1234, "normal-a"));

        Assert.AreEqual(ProcessWorkingSetCleaner.ProcessClearResult.Skipped, result);
        StringAssert.Contains(error.ToString(), "process=normal-a");
        StringAssert.Contains(error.ToString(), "reason=start time unavailable");
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsProcessOperations_EnumeratesCandidates()
    {
        NativeIntegrationTest.RequireWindows();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider());

        var candidates = operations.GetCandidates();

        Assert.IsNotEmpty(candidates);
        Assert.IsTrue(candidates.All(candidate => candidate.Id >= 0));
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsProcessOperations_IdentityChangeIsSkipped()
    {
        NativeIntegrationTest.RequireWindows();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        using var error = new StringWriter();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider(),
            error);

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(
                process.Id,
                process.ProcessName,
                process.StartTime.Ticks + 1));

        Assert.AreEqual(ProcessWorkingSetCleaner.ProcessClearResult.Skipped, result);
        StringAssert.Contains(error.ToString(), "reason=process identity changed");
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    [DataRow(true)]
    [DataRow(false)]
    public void WindowsProcessOperations_IdentityMatchDelegatesToProvider(
        bool nativeSucceeded)
    {
        NativeIntegrationTest.RequireWindows();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        using var error = new StringWriter();
        var provider = new FakeMemoryProvider
        {
            EmptyWorkingSetSucceeds = nativeSucceeded
        };
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            provider,
            error);

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(
                process.Id,
                process.ProcessName,
                process.StartTime.Ticks));

        Assert.AreEqual(
            nativeSucceeded
                ? ProcessWorkingSetCleaner.ProcessClearResult.Succeeded
                : ProcessWorkingSetCleaner.ProcessClearResult.Failed,
            result);
        Assert.AreEqual(1, provider.EmptyWorkingSetCalls);
    }

    [TestMethod]
    public void ProcessBatch_SkippedOnlyResultRemainsSuccessful()
    {
        int attempts = 0;
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(0, "invalid"),
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, "lsass")
            },
            999,
            _ =>
            {
                attempts++;
                return ProcessWorkingSetCleaner.ProcessClearResult.Succeeded;
            });

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(2, result.Skipped);
        Assert.AreEqual(0, attempts);
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public void ProcessBatch_ExceptionWritesProcessAndExceptionDiagnostics()
    {
        using var error = new StringWriter();
        var candidate = new ProcessWorkingSetCleaner.ProcessCandidate(
            1234,
            "normal-a");

        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[] { candidate },
            999,
            _ => throw new InvalidOperationException("process batch failure"),
            error);

        Assert.AreEqual(1, result.Failed);
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(error.ToString(), "process=normal-a");
        StringAssert.Contains(error.ToString(), "InvalidOperationException");
        StringAssert.Contains(error.ToString(), "process batch failure");
    }

    [TestMethod]
    public void ProcessBatch_EmptyInputReturnsSuccessfulAggregate()
    {
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            Array.Empty<ProcessWorkingSetCleaner.ProcessCandidate>(),
            999,
            _ => ProcessWorkingSetCleaner.ProcessClearResult.Succeeded);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(0, result.Skipped);
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsProcessOperations_NonexistentProcessReportsFailedNotSkipped()
    {
        NativeIntegrationTest.RequireWindows();
        using var error = new StringWriter();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            new FakeNativeMemoryProvider(),
            error);
        var candidate = new ProcessWorkingSetCleaner.ProcessCandidate(
            int.MaxValue,
            "missing-process",
            1L);

        var result = operations.TryClear(candidate);

        Assert.AreEqual(
            ProcessWorkingSetCleaner.ProcessClearResult.Failed,
            result);
        StringAssert.Contains(error.ToString(), "process=missing-process");
    }

    [TestMethod]
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsProcessOperations_ProcessExitAfterEnumerationReportsFailed()
    {
        NativeIntegrationTest.RequireWindows();
        using Process process = Process.Start(
            new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/d /c exit 0",
                CreateNoWindow = true,
                UseShellExecute = false
            })!;
        int processId = process.Id;
        string processName = process.ProcessName;
        long startTimeTicks = process.StartTime.Ticks;
        Assert.IsTrue(process.WaitForExit(5_000));

        var provider = new FakeMemoryProvider();
        using var error = new StringWriter();
        var operations = new ProcessWorkingSetCleaner.WindowsProcessOperations(
            provider,
            error);

        var result = operations.TryClear(
            new ProcessWorkingSetCleaner.ProcessCandidate(
                processId,
                processName,
                startTimeTicks));

        Assert.AreEqual(
            ProcessWorkingSetCleaner.ProcessClearResult.Failed,
            result);
        Assert.AreEqual(0, provider.EmptyWorkingSetCalls);
        StringAssert.Contains(error.ToString(), "process=" + processName);
    }

    [TestMethod]
    [DataRow(int.MinValue, false)]
    [DataRow(-1, false)]
    [DataRow(0, false)]
    [DataRow(1, true)]
    [DataRow(998, true)]
    [DataRow(999, false)]
    [DataRow(1000, true)]
    [DataRow(1234, true)]
    [DataRow(100000, true)]
    [DataRow(int.MaxValue, true)]
    public void ProcessBatch_ClassifiesProcessIdsBySafetyBoundary(
        int processId,
        bool shouldAttempt)
    {
        int attempts = 0;
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(
                    processId,
                    "normal")
            },
            999,
            _ =>
            {
                attempts++;
                return true;
            });

        Assert.AreEqual(shouldAttempt ? 1 : 0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(shouldAttempt ? 0 : 1, result.Skipped);
        Assert.AreEqual(shouldAttempt ? 1 : 0, attempts);
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    [DataRow("IDLE")]
    [DataRow("system")]
    [DataRow("SMSS")]
    [DataRow("csrss")]
    [DataRow("WinInit")]
    [DataRow("SERVICES")]
    [DataRow("LsAsS")]
    [DataRow("WINLOGON")]
    [DataRow("dwm")]
    [DataRow("SVCHOST")]
    [DataRow("EXPLORER")]
    public void ProcessBatch_ProtectedProcessNamesAreCaseInsensitive(
        string processName)
    {
        int attempts = 0;
        var result = ProcessWorkingSetCleaner.RunProcessBatch(
            new[]
            {
                new ProcessWorkingSetCleaner.ProcessCandidate(1234, processName)
            },
            999,
            _ =>
            {
                attempts++;
                return true;
            });

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(0, result.Failed);
        Assert.AreEqual(1, result.Skipped);
        Assert.AreEqual(0, attempts);
        Assert.IsTrue(result.IsSuccess);
    }
}
