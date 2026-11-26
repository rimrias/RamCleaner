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
$repoRoot = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repoRoot "RamCleaner\bin\Release\net10.0\RamCleaner.exe"
$ini = Join-Path $env:TEMP ("RamCleaner-native-" + [guid]::NewGuid() + ".ini")

if (-not (Test-Path $exe)) {
    throw "Release executable not found. Run: dotnet build .\RamCleaner.slnx --configuration Release"
}

if ($RunCleaning -and $CleaningConfirmation -ne "I understand this will run native WorkingSet cleaning") {
    throw "RunCleaning requires CleaningConfirmation."
}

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
        IntPtr token;
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        try {
            LUID luid = new LUID();
            if (!LookupPrivilegeValueW(null, "SeIncreaseQuotaPrivilege", ref luid))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            TOKEN_PRIVILEGES privileges = new TOKEN_PRIVILEGES();
            privileges.PrivilegeCount = 1;
            privileges.Privileges = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = SE_PRIVILEGE_ENABLED };
            if (!AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            CloseHandle(token);
        }
    }
}
}
'@
    [RamCleanerNativeIntegration.PrivilegeCheck]::Verify()
    Write-Host "Native privilege Lookup/Adjust verification passed."
}

$workingSet = "yes"
$thresholdPercent = if ($RunCleaning) { "0" } else { "100" }
$thresholdBytes = if ($RunCleaning) { "0" } else { "16TB" }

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
        Write-Host "Running opt-in native memory query with thresholds that will not execute cleaning."
    }
    & $exe "--config" $ini
    if ($LASTEXITCODE -ne 0) {
        throw "Native integration check failed with exit code $LASTEXITCODE."
    }
    Write-Host "Native integration check passed."
}
finally {
    Remove-Item -LiteralPath $ini -Force -ErrorAction SilentlyContinue
}
