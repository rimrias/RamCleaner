namespace RamCleaner.Tests;

internal static class NativeIntegrationTest
{
    internal const string Category = "NativeIntegration";

    internal static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("This test requires Windows.");
    }
}
