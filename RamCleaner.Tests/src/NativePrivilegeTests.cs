using RamCleaner.Infrastructure;
using RamCleaner.Interop;

namespace RamCleaner.Tests;

[TestClass]
public sealed class NativePrivilegeTests
{


    [TestMethod]
    public void EnableMemoryCleanPrivileges_LooksUpAndAdjustsBothRequiredPrivileges()
    {
        var provider = new FakePrivilegeProvider();

        PrivilegeManager.EnableMemoryCleanPrivileges(provider);

        CollectionAssert.AreEquivalent(
            new[]
            {
                    "SeIncreaseQuotaPrivilege",
                    "SeProfileSingleProcessPrivilege"
            },
            provider.LookupNames);
        Assert.AreEqual(2, provider.AdjustCalls);
        Assert.IsTrue(provider.AdjustWasCalled);
    }

    [TestMethod]
    public void PrivilegeLookupFailureThrowsNativeFormattedError()
    {
        var provider = new FakePrivilegeProvider
        {
            LookupSucceeds = false,
            LookupError = 5
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.CreatePrivilegeStructure(
                "TestPrivilege",
                provider));
    }

    [TestMethod]
    public void PrivilegeAdjustmentFailureThrowsNativeFormattedError()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustSucceeds = false,
            AdjustError = 1300
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.AdjustPrivileges(
                new IntPtr(123),
                privilege,
                provider));
    }

    [TestMethod]
    public void PrivilegeAdjustmentSuccessReturnsNormally()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustError = 0
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        PrivilegeManager.AdjustPrivileges(
            new IntPtr(123),
            privilege,
            provider);

        Assert.IsTrue(provider.AdjustWasCalled);
    }

    [TestMethod]
    public void PrivilegeLookupSuccessBuildsPrivilegeStructure()
    {
        var provider = new FakePrivilegeProvider();

        var privilege = PrivilegeManager.CreatePrivilegeStructure(
            "SeTestPrivilege",
            provider);

        Assert.AreEqual(1, privilege.Count);
        Assert.AreEqual(2, privilege.Attr);
        Assert.AreEqual(1u, privilege.Luid.LowPart);
    }

    [TestMethod]
    public void PrivilegeAdjustmentWithNotAllAssignedThrows()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustSucceeds = true,
            AdjustError = 1300
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.AdjustPrivileges(
                new IntPtr(123),
                privilege,
                provider));
    }

    [TestMethod]
    public void EnablePrivilege_LooksUpAndAdjustsInjectedPrivilege()
    {
        var provider = new FakePrivilegeProvider();

        PrivilegeManager.EnablePrivilege(
            new IntPtr(123),
            "SeTestPrivilege",
            provider);

        CollectionAssert.AreEqual(
            new[] { "SeTestPrivilege" },
            provider.LookupNames);
        Assert.IsTrue(provider.AdjustWasCalled);
        Assert.AreEqual(1, provider.AdjustCalls);
    }

    [TestMethod]
    public void PrivilegeLookupAndAdjustmentCanUseIndependentResults()
    {
        var provider = new FakePrivilegeProvider
        {
            LookupSucceeds = true,
            AdjustSucceeds = false,
            AdjustError = 1300
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.EnablePrivilege(
                new IntPtr(123),
                "SeTestPrivilege",
                provider));
        Assert.HasCount(1, provider.LookupNames);
        Assert.IsTrue(provider.AdjustWasCalled);
    }

    [TestMethod]
    public void PrivilegeAdjustmentWithFalseResultThrowsNativeError()
    {
        var provider = new FakePrivilegeProvider
        {
            AdjustSucceeds = false,
            AdjustError = 0
        };
        var privilege = new TokPriv1Luid
        {
            Count = 1,
            Attr = 2
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            PrivilegeManager.AdjustPrivileges(
                new IntPtr(123),
                privilege,
                provider));
    }


}
