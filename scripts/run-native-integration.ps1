param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("I understand this is an opt-in native integration check")]
    [string]$Confirmation,

    [switch]$RunCleaning,

    [Parameter(Mandatory = $false)]
    [ValidateSet("I understand this will run native WorkingSet cleaning")]
    [string]$CleaningConfirmation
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
