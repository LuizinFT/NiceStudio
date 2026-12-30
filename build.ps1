# Compila o NiceStudio.exe (WinForms); o arquivo .config permite inicialização com .NET Framework 4.5+ e atualização posterior para 4.8.
# Uso:  powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$windowsDir = Join-Path $root "Windows"
New-Item -ItemType Directory -Force -Path $windowsDir | Out-Null
$out = Join-Path $windowsDir "NiceStudio.exe"
$fallback = Join-Path $root "fallback"
$logo = Join-Path $root "NiceStudioLogo.png"

$config = Join-Path $windowsDir "NiceStudio.exe.config"

$cscCandidates = @(
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe nao encontrado. Instale o Visual Studio Build Tools (.NET compilers)." }
Write-Host "Compilador: $csc"

$files = Get-ChildItem (Join-Path $src "*.cs") | ForEach-Object { $_.FullName }
$dark = Join-Path $fallback "FoundationDarkTheme.json"
$light = Join-Path $fallback "FoundationLightTheme.json"
$zstd = Join-Path $root "lib\libzstd.dll"
if (-not (Test-Path $dark)) { throw "fallback\FoundationDarkTheme.json ausente" }
if (-not (Test-Path $light)) { throw "fallback\FoundationLightTheme.json ausente" }
if (-not (Test-Path $zstd)) { throw "lib\libzstd.dll ausente" }
if (-not (Test-Path $logo)) { throw "NiceStudioLogo.png ausente" }

if (-not (Test-Path $config)) { throw "NiceStudio.exe.config ausente" }

$refs = @(
    "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll",
    "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll", "System.Xml.dll"
) | ForEach-Object { "/r:$_" }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, WindowsBase
$refs += @([System.Windows.Automation.AutomationElement], [System.Windows.Automation.ControlType], [System.Windows.Rect]) | ForEach-Object { "/r:$($_.Assembly.Location)" }

$argsList = @(
    "/nologo", "/target:winexe", "/main:StudioChroma.Program", "/optimize+", "/platform:anycpu",
    "/out:$out",
    "/resource:$dark,StudioChroma.Fallback.FoundationDarkTheme.json",
    "/resource:$light,StudioChroma.Fallback.FoundationLightTheme.json",
    "/resource:$zstd,StudioChroma.Native.libzstd.dll",
    "/resource:$logo,NiceStudio.Logo.png"
) + $refs + $files

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (exit $LASTEXITCODE)" }
$fi = Get-Item $out
Write-Host ("OK: {0} ({1:N0} bytes)" -f $fi.FullName, $fi.Length)


Write-Host "O monitor e os overlays dos mods externos estão incorporados ao NiceStudio.exe."
