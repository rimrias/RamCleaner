using System.ComponentModel;

namespace RamCleaner.Interop
{
    internal static class NativeErrorFormatter
    {
        internal static string Format(string apiName, int error)
        {
            string description = new Win32Exception(error).Message;
            return $"{apiName} failed with Win32 error 0x{error:X8}: {description}";
        }
    }
}
