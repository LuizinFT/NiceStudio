$ErrorActionPreference='Stop'
$csc='C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
& $csc /nologo /out:'C:\Users\LuizinFT\Downloads\NiceStudio\tools\RibbonPatchTest.exe' /r:'C:\Users\LuizinFT\Downloads\NiceStudio\Windows\NiceStudio.exe' 'C:\Users\LuizinFT\Downloads\NiceStudio\RibbonPatchTest.cs'
if($LASTEXITCODE -ne 0){throw 'compile test failed'}
& 'C:\Users\LuizinFT\Downloads\NiceStudio\tools\RibbonPatchTest.exe'