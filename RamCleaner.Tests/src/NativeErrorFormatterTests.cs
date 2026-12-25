using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativeErrorFormatterTests
{
    [TestMethod]
    [DataRow("CreateFile", 0)]
    [DataRow("FlushFileBuffers", 5)]
    [DataRow("LookupPrivilegeValue", -1)]
    [DataRow("NativeCall", int.MaxValue)]
    [DataRow("NativeCall", int.MinValue)]
    public void Format_IncludesApiNameAndUnsignedEightDigitError(
        string apiName,
        int error)
    {
        string message = NativeErrorFormatter.Format(apiName, error);

        StringAssert.Contains(message, apiName);
        StringAssert.Contains(
            message,
            $"0x{error & 0xFFFFFFFF:X8}");
    }
}
