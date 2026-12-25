$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$cscCandidates = @(
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe not found for script preset verification." }

$temp = Join-Path $env:TEMP ("NiceStudio-ScriptPresets-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $source = @'
using System;
using System.Collections.Generic;
using StudioChroma;

internal static class ScriptPresetCheck
{
    private static int Main()
    {
        string[] expected = {
            "github-dark", "night-owl", "ayu-mirage", "ayu-light",
            "shades-of-purple", "cobalt2", "synthwave-84", "material-palenight",
            "rose-pine", "everforest", "andromeda", "tokyo-night-storm",
            "catppuccin-frappe", "catppuccin-macchiato", "catppuccin-latte",
            "one-monokai", "winter-is-coming", "material-ocean"
        };
        if (ScriptThemes.All.Length != 30)
            throw new Exception("Expected 30 script schemes including Roblox Default; found " + ScriptThemes.All.Length + ".");

        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int custom = 0;
        foreach (ScriptScheme scheme in ScriptThemes.All)
        {
            if (scheme == null || String.IsNullOrWhiteSpace(scheme.Id) || String.IsNullOrWhiteSpace(scheme.Name))
                throw new Exception("Every script scheme must have an ID and visible name.");
            if (!ids.Add(scheme.Id)) throw new Exception("Duplicate scheme ID: " + scheme.Id);
            if (!names.Add(scheme.Name)) throw new Exception("Duplicate scheme name: " + scheme.Name);
            if (scheme.Colors == null) continue;
            custom++;
            if (scheme.Colors.Length != ScriptThemes.Tokens.Length)
                throw new Exception(scheme.Name + " has " + scheme.Colors.Length + " colors; expected " + ScriptThemes.Tokens.Length + ".");
            for (int i = 0; i < scheme.Colors.Length; i++)
            {
                uint parsed;
                if (!ColorUtil.TryParse(scheme.Colors[i], out parsed))
                    throw new Exception(scheme.Name + " has an invalid color for token " + ScriptThemes.Tokens[i] + ": " + scheme.Colors[i]);
            }
        }

        foreach (string id in expected)
        {
            ScriptScheme scheme = ScriptThemes.Find(id);
            if (scheme == null || !String.Equals(scheme.Id, id, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Expected new community scheme not found: " + id);
        }

        Console.WriteLine("Script preset validation passed: " + ScriptThemes.All.Length +
            " schemes, " + custom + " custom palettes, " + ScriptThemes.Tokens.Length +
            " valid colors per palette, unique IDs/names.");
        return 0;
    }
}
'@
    $testFile = Join-Path $temp "ScriptPresetCheck.cs"
    $exe = Join-Path $temp "ScriptPresetCheck.exe"
    [IO.File]::WriteAllText($testFile, $source, (New-Object System.Text.UTF8Encoding($false)))
    & $csc /nologo /target:exe "/out:$exe" (Join-Path $root "src\ColorUtil.cs") (Join-Path $root "src\ScriptThemes.cs") $testFile
    if ($LASTEXITCODE -ne 0) { throw "Could not compile script preset verification harness." }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Script preset verification failed." }
    $main = [IO.File]::ReadAllText((Join-Path $root "src\MainForm.cs"))
    $localization = [IO.File]::ReadAllText((Join-Path $root "src\Localization.cs"))
    if (-not $main.Contains("_txtScriptPresetSearch.TextChanged2")) { throw "Script preset search is not wired to the refresh routine." }
    if (-not $main.Contains("searchable.IndexOf(query, StringComparison.CurrentCultureIgnoreCase)")) { throw "Script preset search must match names, IDs, and descriptions without case sensitivity." }
    if (-not $main.Contains("_txtScriptPresetSearch.Bounds")) { throw "Script preset search field must have a layout position." }
    if (-not $localization.Contains("Pesquisar esquema de script (ex.: Night Owl, Cobalt2, Tokyo Night)...")) { throw "Script preset search placeholder is missing from localization." }
    Write-Host "Script preset search and localization checks passed."
}
finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
