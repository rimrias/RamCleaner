using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class FixedDriveBatchTests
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
    public void FixedDriveBatch_MixedBooleanAndExceptionResultsAggregateFailure()
    {
        var drives = new[]
        {
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\D:")
            };
        using var error = new StringWriter();

        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            drives,
            drive =>
            {
                if (drive.VolumeName.EndsWith("C:", StringComparison.Ordinal))
                    return false;
                throw new InvalidOperationException("unexpected flush failure");
            },
            error);

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(2, result.Failed);
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(error.ToString(), @"volume=\\.\\D:");
    }

    [TestMethod]
    public void FixedDriveBatch_FalseAndSuccessResultsAggregateCorrectly()
    {
        var drives = new[]
        {
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\D:")
            };

        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            drives,
            drive => drive.VolumeName.EndsWith("C:", StringComparison.Ordinal));

        Assert.AreEqual(1, result.Succeeded);
        Assert.AreEqual(1, result.Failed);
        Assert.IsFalse(result.IsSuccess);
    }

    [TestMethod]
    public void Clear_ModifiedFileCacheWithNoDrivesReturnsSuccess()
    {
        var operations = new RecordingCacheOperations();

        bool succeeded = FileSystemCacheCleaner.Clear(
            MemoryRegions.ModifiedFileCache,
            false,
            operations);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(0, operations.FlushCalls);
    }

    [TestMethod]
    public void FixedDriveBatch_AllExceptionResultsStillContinue()
    {
        var drives = new[]
        {
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\C:"),
                new FileSystemCacheCleaner.FixedDrive(@"\\.\\D:")
            };
        var attempts = new List<string>();

        var result = FileSystemCacheCleaner.RunFixedDriveBatch(
            drives,
            drive =>
            {
                attempts.Add(drive.VolumeName);
                throw new InvalidOperationException("flush");
            });

        Assert.AreEqual(0, result.Succeeded);
        Assert.AreEqual(2, result.Failed);
        CollectionAssert.AreEqual(
            drives.Select(drive => drive.VolumeName).ToArray(),
            attempts);
    }




}
