using System.Diagnostics;
using System.Runtime.InteropServices;
using RamCleaner.Interop;

namespace RamCleaner.Core
{
    internal static class ProcessWorkingSetCleaner
    {
        internal readonly record struct ProcessCandidate(int Id, string Name, long? StartTimeTicks = null);

        internal enum ProcessClearResult
        {
            Succeeded,
            Failed,
            Skipped
        }

        internal interface IProcessOperations
        {
            IReadOnlyList<ProcessCandidate> GetCandidates();
            ProcessClearResult TryClear(ProcessCandidate candidate);
        }

        internal sealed class WindowsProcessOperations : IProcessOperations
        {
            private readonly INativeMemoryProvider nativeProvider;
            private readonly TextWriter error;

            public WindowsProcessOperations(
                INativeMemoryProvider? provider = null,
                TextWriter? error = null)
            {
                nativeProvider = provider ?? new WindowsNativeProvider();
                this.error = error ?? Console.Error;
            }

            public IReadOnlyList<ProcessCandidate> GetCandidates()
            {
                var candidates = new List<ProcessCandidate>();
                foreach (var process in Process.GetProcesses())
                {
                    using (process)
                    {
                        try
                        {
                            long? startTimeTicks = null;
                            try
                            {
                                startTimeTicks = process.StartTime.Ticks;
                            }
                            catch (Exception ex) when (ex is InvalidOperationException or
                                System.ComponentModel.Win32Exception)
                            {
                            }

                            candidates.Add(new ProcessCandidate(
                                process.Id,
                                process.ProcessName,
                                startTimeTicks));
                        }
                        catch (Exception ex)
                        {
                            this.error.WriteLine(
                                $"[RamCleaner] [ERROR] operation=ProcessWorkingSet process=unknown exception={ex.GetType().Name} message={ex.Message}");
                        }
                    }
                }

                return candidates;
            }

            public ProcessClearResult TryClear(ProcessCandidate candidate)
            {
                try
                {
                    if (!candidate.StartTimeTicks.HasValue)
                    {
                        this.error.WriteLine(
                            $"[RamCleaner] [SKIP] operation=EmptyWorkingSet process={candidate.Name} reason=start time unavailable");
                        return ProcessClearResult.Skipped;
                    }

                    using var process = Process.GetProcessById(candidate.Id);
                    if (candidate.StartTimeTicks.HasValue &&
                        IsStartTimeDifferent(process, candidate.StartTimeTicks.Value))
                    {
                        Console.Error.WriteLine(
                            $"[RamCleaner] [SKIP] operation=EmptyWorkingSet process={candidate.Name} reason=process identity changed");
                        return ProcessClearResult.Skipped;
                    }

                    return TryClearProcess(
                        process,
                        candidate.Name,
                        nativeProvider,
                        error)
                        ? ProcessClearResult.Succeeded
                        : ProcessClearResult.Failed;
                }
                catch (Exception ex)
                {
                    error.WriteLine(
                        $"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={candidate.Name} exception={ex.GetType().Name} message={ex.Message}");
                    return ProcessClearResult.Failed;
                }
            }
        }

        internal readonly record struct ProcessBatchResult(int Succeeded, int Failed, int Skipped)
        {
            internal bool IsSuccess => Failed == 0;
        }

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
            return ClearAllProcesses(
                verbose,
                new WindowsProcessOperations(),
                Console.Out,
                Console.Error);
        }

        internal static bool ClearAllProcesses(
            bool verbose,
            TextWriter output,
            TextWriter error)
        {
            return ClearAllProcesses(
                verbose,
                new WindowsProcessOperations(error: error),
                output,
                error);
        }

        internal static bool ClearAllProcesses(
            bool verbose,
            IProcessOperations operations,
            TextWriter? output = null,
            TextWriter? error = null)
        {
            output ??= Console.Out;
            error ??= Console.Error;
            var result = RunProcessBatch(
                operations.GetCandidates(),
                Environment.ProcessId,
                operations.TryClear,
                error);

            if (verbose)
            {
                if (result.IsSuccess)
                    output.WriteLine("[OK] ProcessWorkingSet");
                else
                    output.WriteLine("[ERROR] ProcessWorkingSet");
            }

            return result.IsSuccess;
        }

        internal static ProcessBatchResult RunProcessBatch(
            IEnumerable<ProcessCandidate> processes,
            int currentProcessId,
            Func<ProcessCandidate, bool> clear)
        {
            return RunProcessBatch(
                processes,
                currentProcessId,
                process => clear(process)
                    ? ProcessClearResult.Succeeded
                    : ProcessClearResult.Failed);
        }

        internal static ProcessBatchResult RunProcessBatch(
            IEnumerable<ProcessCandidate> processes,
            int currentProcessId,
            Func<ProcessCandidate, ProcessClearResult> clear,
            TextWriter? error = null)
        {
            error ??= Console.Error;
            int succeeded = 0;
            int failed = 0;
            int skipped = 0;

            foreach (var process in processes)
            {
                if (ShouldSkipProcess(process.Id, process.Name, currentProcessId))
                {
                    skipped++;
                    continue;
                }

                try
                {
                    switch (clear(process))
                    {
                        case ProcessClearResult.Succeeded:
                            succeeded++;
                            break;
                        case ProcessClearResult.Skipped:
                            skipped++;
                            break;
                        default:
                            failed++;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    error.WriteLine(
                        $"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={process.Name} exception={ex.GetType().Name} message={ex.Message}");
                }
            }

            return new ProcessBatchResult(succeeded, failed, skipped);
        }

        private static bool ShouldSkipProcess(int processId, string processName, int currentProcessId)
        {
            if (processId <= 0 || processId == currentProcessId)
                return true;

            return ProtectedProcessNames.Contains(processName);
        }

        internal static bool TryClearProcess(
            Process process,
            string processName,
            INativeMemoryProvider provider,
            TextWriter? error = null)
        {
            error ??= Console.Error;
            try
            {
                if (!provider.EmptyWorkingSet(process.Handle))
                {
                    int nativeError = Marshal.GetLastPInvokeError();
                    error.WriteLine($"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={processName} exception=Win32Exception message={NativeErrorFormatter.Format("EmptyWorkingSet", nativeError)}");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error.WriteLine($"[RamCleaner] [ERROR] operation=EmptyWorkingSet process={processName} exception={ex.GetType().Name} message={ex.Message}");
                return false;
            }
        }

        internal static bool IsStartTimeDifferent(Process process, long expectedTicks)
        {
            try
            {
                return process.StartTime.Ticks != expectedTicks;
            }
            catch (Exception ex) when (ex is InvalidOperationException or
                System.ComponentModel.Win32Exception)
            {
                return true;
            }
        }
    }
}
