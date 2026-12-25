$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$controls = [IO.File]::ReadAllText((Join-Path $root "src\UiControls.cs"))
$form = [IO.File]::ReadAllText((Join-Path $root "src\MainForm.cs"))

foreach ($className in @("ScriptSchemeListBox", "PresetListBox")) {
    $start = $controls.IndexOf("public sealed class $className : ListBox")
    if ($start -lt 0) { throw "$className was not found." }
    $next = $controls.IndexOf("public sealed class ", $start + 20)
    if ($next -lt 0) { $next = $controls.Length }
    $block = $controls.Substring($start, $next - $start)
    if (-not $block.Contains("SelectionMode = SelectionMode.One;")) {
        throw "$className must allow exactly one selected item."
    }
    if (-not $block.Contains("protected override void OnSelectedIndexChanged(EventArgs e)")) {
        throw "$className must repaint when selection changes."
    }
    if (-not $block.Contains("base.OnSelectedIndexChanged(e);") -or -not $block.Contains("Invalidate();")) {
        throw "$className must invalidate its list after selection changes."
    }
}

if (-not $form.Contains("_lstPresets.Invalidate();")) {
    throw "The Script palette list must be repainted after its items are rebuilt."
}
if (-not $form.Contains("_layoutPresetList.Invalidate();")) {
    throw "The Layout palette list must be repainted after its items are rebuilt."
}

Write-Host "Palette selection regression checks passed."
