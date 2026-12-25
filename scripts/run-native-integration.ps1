param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("I understand this is an opt-in native integration check")]
    [string]$Confirmation,

    [switch]$RunCleaning,

    [Parameter(Mandatory = $false)]
    [ValidateSet("I understand this will run native WorkingSet cleaning")]
    [string]$CleaningConfirmation,

    [switch]$VerifyNativePrivileges
)

$ErrorActionPreference = "Stop"

if ([Environment]::OSVersion.Platform -ne [System.PlatformID]::Win32NT) {
    throw "Native integration checks require Windows."
}

$principal = New-Object Security.Principal.WindowsPrincipal(
    [Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Native integration checks require an elevated administrator PowerShell."
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repoRoot "RamCleaner\bin\Release\net10.0\RamCleaner.exe"
$ini = Join-Path $env:TEMP ("RamCleaner-native-" + [guid]::NewGuid() + ".ini")

if (-not (Test-Path $exe)) {
    throw "Release executable not found. Run: dotnet build .\RamCleaner.slnx --configuration Release"
}

if ($RunCleaning -and $CleaningConfirmation -ne "I understand this will run native WorkingSet cleaning") {
    throw "RunCleaning requires CleaningConfirmation."
}

$integrationMode = if ($RunCleaning) { "OptInCleaning" } else { "SafeDryRun" }
Write-Host "Native integration mode: $integrationMode"

if ($VerifyNativePrivileges) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RamCleanerNativeIntegration
{
    [StructLayout(LayoutKind.Sequential)]
    public struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LUID_AND_ATTRIBUTES
    {
        public LUID Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public LUID_AND_ATTRIBUTES Privileges;
    }

public sealed class PrivilegeCheck {
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupPrivilegeValueW(string systemName, string name, ref LUID luid);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges, ref TOKEN_PRIVILEGES newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    public static void Verify() {
        const uint TOKEN_ADJUST_PRIVILEGES = 0x20;
        const uint TOKEN_QUERY = 0x08;
        const uint SE_PRIVILEGE_ENABLED = 0x2;
        const int ERROR_NOT_ALL_ASSIGNED = 1300;
        var failures = new System.Collections.Generic.List<string>();
        IntPtr token;
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        try {
            string[] privilegeNames =
            {
                "SeIncreaseQuotaPrivilege",
                "SeProfileSingleProcessPrivilege"
            };

            foreach (string privilegeName in privilegeNames)
            {
                LUID luid = new LUID();
                if (!LookupPrivilegeValueW(null, privilegeName, ref luid))
                {
                    int lookupError = Marshal.GetLastWin32Error();
                    failures.Add(
                        $"{privilegeName}: LookupPrivilegeValueW failed with Win32 error 0x{lookupError:X8}");
                    continue;
                }

                TOKEN_PRIVILEGES privileges = new TOKEN_PRIVILEGES();
                privileges.PrivilegeCount = 1;
                privileges.Privileges = new LUID_AND_ATTRIBUTES
                {
                    Luid = luid,
                    Attributes = SE_PRIVILEGE_ENABLED
                };

                bool adjusted = AdjustTokenPrivileges(
                    token,
                    false,
                    ref privileges,
                    0,
                    IntPtr.Zero,
                    IntPtr.Zero);
                int error = Marshal.GetLastWin32Error();
                if (!adjusted || error == ERROR_NOT_ALL_ASSIGNED)
                {
                    failures.Add(
                        $"{privilegeName}: AdjustTokenPrivileges failed with Win32 error 0x{error:X8}");
                }
                else
                {
                    Console.WriteLine($"{privilegeName}: Lookup/Adjust passed.");
                }
            }
        } finally {
            CloseHandle(token);
        }

        if (failures.Count > 0)
            throw new InvalidOperationException(
                "Native privilege verification failed: " +
                string.Join(" | ", failures));
    }
}
}
'@
    [RamCleanerNativeIntegration.PrivilegeCheck]::Verify()
    Write-Host "Native privilege Lookup/Adjust verification passed."
}

$workingSet = "yes"
$thresholdPercent = "0"
$thresholdBytes = "0"

@"
[Memory]
WorkingSet=$workingSet
UsagePercentThreshold=$thresholdPercent
UsedMemoryThreshold=$thresholdBytes
ThresholdMode=AND

[General]
Verbose=true
Strict=true
"@ | Set-Content -Path $ini -Encoding utf8

try {
    if ($RunCleaning) {
        Write-Warning "Running opt-in native WorkingSet cleaning. Both thresholds are disabled for this check."
    } else {
        Write-Host "Running opt-in native dry-run; no privilege changes or cleaning will be performed."
    }

    $arguments = @("--config", $ini)
    if (-not $RunCleaning) {
        $arguments += "--dry-run"
    }

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $exe
    $startInfo.UseShellExecute = $false
    foreach ($argument in $arguments) {
        $startInfo.ArgumentList.Add($argument)
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)
    if ($null -eq $process) {
        throw "Native integration process could not be started."
    }

    try {
        $process.WaitForExit()
        $exitCode = $process.ExitCode
    }
    finally {
        $process.Dispose()
    }

    if ($exitCode -ne 0) {
        throw "Native integration check failed with exit code $exitCode."
    }
    Write-Host "Native integration check passed."
}
finally {
    Remove-Item -LiteralPath $ini -Force -ErrorAction SilentlyContinue
}
