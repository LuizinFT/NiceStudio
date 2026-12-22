$ErrorActionPreference='Stop'
$exe='C:\Users\LuizinFT\Downloads\NiceStudio\Windows\NiceStudio.exe'
$root='C:\Users\LuizinFT\AppData\Local\StudioChroma\backup\version-f4c79f07a7ec40d0'
[void][Reflection.Assembly]::LoadFrom($exe)
$t=[StudioChroma.PluginPalette]
$map=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
@{'121215'='181825';'191A1F'='181825';'202227'='1E1E2E';'272930'='313244';'282931'='313244';'2E2E38'='313244';'353741'='45475A';'494D5A'='585B70';'6A6F81'='6C7086';'BCBEC8'='BAC2DE';'E6E7EA'='CDD6F4';'F7F7F8'='CDD6F4';'13235D'='45475A'}.GetEnumerator() | ForEach-Object {$map.Add($_.Key,$_.Value)}
foreach($f in @('Ribbon.rbxm','ExplorerPlugin.rbxm','DeviceSimulatorToolbar.rbxm')){
 $bytes=[IO.File]::ReadAllBytes((Join-Path $root $f)); $p=0; $total=0
 $ia=New-Object object[] 4; $ia[0]=$bytes; $ia[1]=$map; $ia[2]=[ref]$p; $ia[3]=[ref]$total
 $patched=$t.GetMethod('PatchRbxm').Invoke($null,$ia)
 $same=([Convert]::ToBase64String($patched) -eq [Convert]::ToBase64String($bytes))
 Write-Output ('{0}: patched={1}; total={2}; changed={3}; size={4}' -f $f,$p,$total,(-not $same),$patched.Length)
}