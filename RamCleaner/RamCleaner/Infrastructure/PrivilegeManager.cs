using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using RamCleaner.Interop;

namespace RamCleaner.Infrastructure
{
    internal static class PrivilegeManager
    {
        private const int SE_PRIVILEGE_ENABLED = 2;
        private const int ERROR_NOT_ALL_ASSIGNED = 1300;
        private const string SE_INCREASE_QUOTA_NAME = "SeIncreaseQuotaPrivilege";
        private const string SE_PROFILE_SINGLE_PROCESS_NAME = "SeProfileSingleProcessPrivilege";

        internal static void EnableMemoryCleanPrivileges()
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Memory cleaning privileges require Windows.");

            using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query | TokenAccessLevels.AdjustPrivileges);
            EnablePrivilege(identity.Token, SE_INCREASE_QUOTA_NAME);
            EnablePrivilege(identity.Token, SE_PROFILE_SINGLE_PROCESS_NAME);
        }

        private static void EnablePrivilege(IntPtr token, string privilegeName)
        {
            var privilege = CreatePrivilegeStructure(privilegeName);
            AdjustPrivileges(token, privilege);
        }

        private static TokPriv1Luid CreatePrivilegeStructure(string privilegeName)
        {
            var privilege = new TokPriv1Luid
            {
                Count = 1,
                Luid = default,
                Attr = SE_PRIVILEGE_ENABLED
            };

            if (!NativeMethods.LookupPrivilegeValue(null, privilegeName, ref privilege.Luid))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new InvalidOperationException(
                    NativeErrorFormatter.Format("LookupPrivilegeValue", error),
                    new Win32Exception(error));
            }

            return privilege;
        }

        private static void AdjustPrivileges(IntPtr token, TokPriv1Luid privilege)
        {
            bool result = NativeMethods.AdjustTokenPrivileges(token, false, ref privilege, 0, IntPtr.Zero, IntPtr.Zero);
            int lastError = Marshal.GetLastPInvokeError();

            if (!result || lastError == ERROR_NOT_ALL_ASSIGNED)
            {
                throw new InvalidOperationException(
                    $"{NativeErrorFormatter.Format("AdjustTokenPrivileges", lastError)} for privilege",
                    new Win32Exception(lastError));
            }
        }
    }
}
