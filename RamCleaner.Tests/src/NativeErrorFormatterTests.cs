using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeErrorFormatterTests
{
    [TestMethod]
    public void Format_IncludesApiNameAndHexCode()
    {
        string message = NativeErrorFormatter.Format("TestApi", 5);

        StringAssert.Contains(message, "TestApi");
        StringAssert.Contains(message, "0x00000005");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(1234)]
    public void Format_AlwaysIncludesApiAndEightDigitHex(int error)
    {
        string message = NativeErrorFormatter.Format("NativeCall", error);

        StringAssert.Contains(message, "NativeCall");
        StringAssert.Contains(message, $"0x{error & 0xFFFFFFFF:X8}");
    }
}
