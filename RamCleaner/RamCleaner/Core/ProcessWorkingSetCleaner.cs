using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using RamCleaner.Interop;

namespace RamCleaner.Core
{
    internal static class ProcessWorkingSetCleaner
    {
        private static readonly HashSet<string> ProtectedProcessNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Idle",
            "System",
            "smss",
            "csrss",
            "wininit",
            "services",
            "lsass",
            "winlogon",
            "dwm",
            "svchost",
            "explorer"
        };

        internal static bool ClearAllProcesses(bool verbose = false)
        {
            var currentProcessId = Environment.ProcessId;
            bool succeeded = true;

            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    if (ShouldSkipProcess(process, currentProcessId))
                        continue;

                    succeeded &= TryClearProcess(process);
                }
            }

            if (verbose)
                Console.WriteLine("[OK] ProcessWorkingSet");

            return succeeded;
        }

        private static bool ShouldSkipProcess(Process process, int currentProcessId)
        {
            if (process.Id == 0 || process.Id == currentProcessId)
                return true;

            if (ProtectedProcessNames.Contains(process.ProcessName))
                return true;

            return false;
        }

        private static bool TryClearProcess(Process process)
        {
            try
            {
                if (!NativeMethods.EmptyWorkingSet(process.Handle))
                {
                    int error = Marshal.GetLastPInvokeError();
                    Console.Error.WriteLine($"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={process.ProcessName} exception=Win32Exception message={NativeErrorFormatter.Format("EmptyWorkingSet", error)}");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={process.ProcessName} exception={ex.GetType().Name} message={ex.Message}");
                return false;
            }
        }
    }
}
