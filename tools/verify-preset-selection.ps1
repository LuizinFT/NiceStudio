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
    if (-not $block.Contains("SelectionMode = SelectionMode.One;")) { throw "$className must allow only one selected item." }
    if (-not $block.Contains("protected override void OnSelectedIndexChanged(EventArgs e)")) { throw "$className must repaint on selection change." }
    if (-not $block.Contains("base.OnSelectedIndexChanged(e);") -or -not $block.Contains("Invalidate();")) { throw "$className must invalidate after selection changes." }
}
if (-not $form.Contains("_lstPresets.Invalidate();")) { throw "Script palette refresh must repaint the list." }
if (-not $form.Contains("_layoutPresetList.Invalidate();")) { throw "Layout palette refresh must repaint the list." }
if ($form.Contains("Para aplicar, clique em Aplicar fonte ao Studio.")) { throw "The redundant font instruction must stay removed." }
if ($form.IndexOf('Fonte: " + fam + " - " + st;', [StringComparison]::Ordinal) -lt 0) { throw "The font status must keep family and style in a single compact line." }
if (-not $form.Contains("Math.Min(Ui.S(20), noteSpace - Ui.S(22))")) { throw "The font status area is not compact." }
Write-Host "UI regression checks passed: exclusive palette selection and compact font status."
