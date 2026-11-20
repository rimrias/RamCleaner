using RamCleaner.Infrastructure;
using RamCleaner.Core;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class IniFileReaderTests
{
    [TestMethod]
    public void ReadMemorySize_ParsesUnitSuffixes()
    {
        using var ini = new TemporaryIni("[Memory]\nUsedMemoryThreshold=8GB\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(8L * 1024 * 1024 * 1024, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 0));
    }

    [TestMethod]
    public void ReadMemorySize_OverflowUsesDefault()
    {
        using var ini = new TemporaryIni("[Memory]\nUsedMemoryThreshold=999999999999999999GB\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(1234L, reader.ReadMemorySize("Memory", "UsedMemoryThreshold", 1234));
    }

    [TestMethod]
    public void ReadPercent_OutOfRangeUsesDefault()
    {
        using var ini = new TemporaryIni("[Memory]\nUsagePercentThreshold=101\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(80, reader.ReadPercent("Memory", "UsagePercentThreshold", 80));
    }

    [TestMethod]
    public void ReadThresholdMode_ParsesOrCaseInsensitively()
    {
        using var ini = new TemporaryIni("[Memory]\nThresholdMode=or\n");
        var reader = new IniFileReader(ini.Path);

        Assert.AreEqual(ThresholdMode.Or, reader.ReadThresholdMode("Memory", "ThresholdMode", ThresholdMode.And));
    }

    [TestMethod]
    public void ReadBoolean_AcceptsYesAndNumericValues()
    {
        using var ini = new TemporaryIni("[General]\nVerbose=yes\nEnabled=1\n");
        var reader = new IniFileReader(ini.Path);

        Assert.IsTrue(reader.ReadBoolean("General", "Verbose", false));
        Assert.IsTrue(reader.ReadBoolean("General", "Enabled", false));
    }

    [TestMethod]
    public void NativeErrorFormatter_IncludesApiAndHexCode()
    {
        string message = NativeErrorFormatter.Format("TestApi", 5);

        StringAssert.Contains(message, "TestApi");
        StringAssert.Contains(message, "0x00000005");
    }

    [TestMethod]
    public void MemoryRegions_FlagsRemainIndependent()
    {
        var regions = MemoryRegions.WorkingSet | MemoryRegions.ProcessWorkingSet;

        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.WorkingSet);
        Assert.AreNotEqual(MemoryRegions.None, regions & MemoryRegions.ProcessWorkingSet);
        Assert.AreEqual(MemoryRegions.None, regions & MemoryRegions.StandbyList);
    }

    private sealed class TemporaryIni : IDisposable
    {
        internal TemporaryIni(string content)
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".ini");
            File.WriteAllText(Path, content);
        }

        internal string Path { get; }

        public void Dispose()
        {
            if (File.Exists(Path))
                File.Delete(Path);
        }
    }
}
