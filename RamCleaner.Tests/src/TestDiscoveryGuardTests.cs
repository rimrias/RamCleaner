using System.Reflection;

namespace RamCleaner.Tests;

[TestClass]
public sealed class TestDiscoveryGuardTests
{
    [TestMethod]
    public void TestClasses_OnlyExposeAttributedTestMethods()
    {
        Assembly assembly = typeof(TestDiscoveryGuardTests).Assembly;
        var missingAttributes = assembly.GetTypes()
            .Where(type => type.IsDefined(
                typeof(TestClassAttribute),
                inherit: true))
            .SelectMany(type => type.GetMethods(
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.DeclaredOnly)
                .Where(method =>
                    !method.IsSpecialName &&
                    !method.IsDefined(
                        typeof(TestMethodAttribute),
                        inherit: true))
                .Select(method => $"{type.FullName}.{method.Name}"))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.HasCount(
            0,
            missingAttributes,
            "Public methods in MSTest classes must have [TestMethod]: " +
            string.Join(Environment.NewLine, missingAttributes));
    }

    [TestMethod]
    public void AttributedTestMethods_BelongToTestClasses()
    {
        Assembly assembly = typeof(TestDiscoveryGuardTests).Assembly;
        var missingTestClasses = assembly.GetTypes()
            .Where(type =>
                !type.IsDefined(
                    typeof(TestClassAttribute),
                    inherit: true))
            .SelectMany(type => type.GetMethods(
                    BindingFlags.Instance |
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly)
                .Where(method => method.IsDefined(
                    typeof(TestMethodAttribute),
                    inherit: true))
                .Select(method => $"{type.FullName}.{method.Name}"))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.HasCount(
            0,
            missingTestClasses,
            "Methods with [TestMethod] must belong to [TestClass] types: " +
            string.Join(Environment.NewLine, missingTestClasses));
    }
}
