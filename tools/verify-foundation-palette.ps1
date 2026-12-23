param(
    [string]$ColorsFile,
    [string]$StudioExe,
    [string]$VersionDir
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$application = Join-Path $root "Windows\NiceStudio.exe"
$testSource = Join-Path $PSScriptRoot "FoundationPaletteCompatibilityTest.cs"
if (-not (Test-Path $application)) { throw "Build Windows/NiceStudio.exe before running the Foundation palette test." }

$cscCandidates = @(
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe not found for Foundation palette regression test." }

$temp = Join-Path $env:TEMP ("NiceStudio-FoundationPalette-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $temp | Out-Null
try {
    $testExe = Join-Path $temp "FoundationPaletteCompatibilityTest.exe"
    Copy-Item -LiteralPath $application -Destination (Join-Path $temp "NiceStudio.exe") -Force
    $references = @(
        "/r:$application",
        "/r:System.dll",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.IO.Compression.dll",
        "/r:System.IO.Compression.FileSystem.dll",
        "/out:$testExe",
        "/target:exe",
        "/nologo"
    )
    & $csc @references $testSource
    if ($LASTEXITCODE -ne 0) { throw "Could not compile Foundation palette regression test (exit $LASTEXITCODE)." }
    if ([string]::IsNullOrWhiteSpace($ColorsFile)) {
        & $testExe
    } elseif ([string]::IsNullOrWhiteSpace($StudioExe)) {
        & $testExe $ColorsFile
    } elseif ([string]::IsNullOrWhiteSpace($VersionDir)) {
        & $testExe $ColorsFile $StudioExe
    } else {
        & $testExe $ColorsFile $StudioExe $VersionDir
    }
    if ($LASTEXITCODE -ne 0) { throw "Foundation palette regression test failed (exit $LASTEXITCODE)." }
}
finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
