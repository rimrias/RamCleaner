using System.Runtime.InteropServices;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeStructureTests
{
    [TestMethod]
    public void NativeMemoryStructuresHaveStableMarshalSizes()
    {
        Assert.AreEqual(
            36,
            Marshal.SizeOf<SYSTEM_CACHE_INFORMATION>());
        Assert.AreEqual(
            72,
            Marshal.SizeOf<SYSTEM_CACHE_INFORMATION_64_BIT>());
        Assert.AreEqual(
            24,
            Marshal.SizeOf<MEMORY_COMBINE_INFORMATION_EX_64>());
        Assert.AreEqual(
            16,
            Marshal.SizeOf<MEMORY_COMBINE_INFORMATION_EX_32>());
    }

    [TestMethod]
    public void MemoryStatusStructureIncludesNativeLengthContract()
    {
        var status = new MEMORYSTATUSEX();

        status.dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();

        Assert.AreEqual(
            (uint)Marshal.SizeOf<MEMORYSTATUSEX>(),
            status.dwLength);
    }

    [TestMethod]
    public void CacheInformation32BitKeepsMinimumAndMaximumValues()
    {
        var cache = new SYSTEM_CACHE_INFORMATION
        {
            MinimumWorkingSet = 123,
            MaximumWorkingSet = 456
        };

        Assert.AreEqual(123u, cache.MinimumWorkingSet);
        Assert.AreEqual(456u, cache.MaximumWorkingSet);
    }

    [TestMethod]
    public void CacheInformation64BitKeepsMinimumAndMaximumValues()
    {
        var cache = new SYSTEM_CACHE_INFORMATION_64_BIT
        {
            MinimumWorkingSet = -123,
            MaximumWorkingSet = -456
        };

        Assert.AreEqual(-123L, cache.MinimumWorkingSet);
        Assert.AreEqual(-456L, cache.MaximumWorkingSet);
    }

    [TestMethod]
    public void LuidRetainsLowAndHighParts()
    {
        var luid = new LUID
        {
            LowPart = 1234,
            HighPart = 5678
        };

        Assert.AreEqual(1234u, luid.LowPart);
        Assert.AreEqual(5678, luid.HighPart);
    }

    [TestMethod]
    public void TokPrivLuidRetainsCountLuidAndAttributes()
    {
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Luid = new LUID { LowPart = 77, HighPart = 88 },
            Attr = 2
        };

        Assert.AreEqual(1, privilege.Count);
        Assert.AreEqual(77u, privilege.Luid.LowPart);
        Assert.AreEqual(88, privilege.Luid.HighPart);
        Assert.AreEqual(2, privilege.Attr);
    }

    [TestMethod]
    public void CombineInformation32RetainsHandlesAndCounters()
    {
        var information = new MEMORY_COMBINE_INFORMATION_EX_32
        {
            Handle = new IntPtr(123),
            PagesCombined = 456,
            Flags = 789
        };

        Assert.AreEqual(new IntPtr(123), information.Handle);
        Assert.AreEqual(456u, information.PagesCombined);
        Assert.AreEqual(789u, information.Flags);
    }

    [TestMethod]
    public void CombineInformation64RetainsHandlesAndCounters()
    {
        var information = new MEMORY_COMBINE_INFORMATION_EX_64
        {
            Handle = new IntPtr(321),
            PagesCombined = 654,
            Flags = 987
        };

        Assert.AreEqual(new IntPtr(321), information.Handle);
        Assert.AreEqual(654UL, information.PagesCombined);
        Assert.AreEqual(987UL, information.Flags);
    }


}
