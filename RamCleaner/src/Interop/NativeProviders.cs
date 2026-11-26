using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace RamCleaner.Interop
{
    internal interface IPrivilegeNativeProvider
    {
        bool LookupPrivilegeValue(string? host, string name, ref LUID luid);
        bool AdjustTokenPrivileges(
            IntPtr token,
            bool disableAllPrivileges,
            ref TokPriv1Luid privileges,
            int bufferLength,
            IntPtr previousState,
            IntPtr returnLength);
    }

    internal interface INativeMemoryProvider
    {
        bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
        uint NtSetSystemInformation(int informationClass, IntPtr information, int length);
        bool EmptyWorkingSet(IntPtr processHandle);
    }

    internal interface IFileBufferNativeProvider
    {
        SafeFileHandle CreateFile(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile);
        bool FlushFileBuffers(SafeHandle fileHandle);
    }

    internal sealed class WindowsNativeProvider :
        IPrivilegeNativeProvider,
        INativeMemoryProvider,
        IFileBufferNativeProvider
    {
        public bool LookupPrivilegeValue(string? host, string name, ref LUID luid) =>
            NativeMethods.LookupPrivilegeValue(host, name, ref luid);

        public bool AdjustTokenPrivileges(
            IntPtr token,
            bool disableAllPrivileges,
            ref TokPriv1Luid privileges,
            int bufferLength,
            IntPtr previousState,
            IntPtr returnLength) =>
            NativeMethods.AdjustTokenPrivileges(
                token,
                disableAllPrivileges,
                ref privileges,
                bufferLength,
                previousState,
                returnLength);

        public bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status) =>
            NativeMethods.GlobalMemoryStatusEx(ref status);

        public uint NtSetSystemInformation(int informationClass, IntPtr information, int length) =>
            NativeMethods.NtSetSystemInformation(informationClass, information, length);

        public bool EmptyWorkingSet(IntPtr processHandle) =>
            NativeMethods.EmptyWorkingSet(processHandle);

        public SafeFileHandle CreateFile(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile) =>
            NativeMethods.CreateFile(
                fileName,
                desiredAccess,
                shareMode,
                securityAttributes,
                creationDisposition,
                flagsAndAttributes,
                templateFile);

        public bool FlushFileBuffers(SafeHandle fileHandle) =>
            NativeMethods.FlushFileBuffers(fileHandle);
    }
}
