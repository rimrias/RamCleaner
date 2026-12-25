using System.Runtime.InteropServices;
using RamCleaner.Interop;
using RamCleaner.Core;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeFileBufferTests
{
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
    [TestCategory(NativeIntegrationTest.Category)]
    public void WindowsNativeProvider_ExposesSafeFileOperations()
    {
        NativeIntegrationTest.RequireWindows();
        string path = Path.Combine(
            Path.GetTempPath(),
            "RamCleaner-provider-" + Guid.NewGuid() + ".tmp");

        try
        {
            var provider = new WindowsNativeProvider();
            using SafeHandle handle = provider.CreateFile(
                path,
                0x40000000,
                0x00000003,
                IntPtr.Zero,
                2,
                0,
                IntPtr.Zero);

            Assert.IsFalse(handle.IsInvalid);
            Assert.IsTrue(provider.FlushFileBuffers(handle));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

}
