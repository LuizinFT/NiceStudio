$ErrorActionPreference='Stop'
$exe='C:\Users\LuizinFT\Downloads\NiceStudio\Windows\NiceStudio.exe'
$audio='C:\Users\LuizinFT\Downloads\smoke-alarm-beep.mp3'
$f=Get-Item $exe
Write-Output ("NiceStudio.exe: {0} bytes; atualizado em {1}" -f $f.Length,$f.LastWriteTime)
Write-Output ("NiceStudio em execucao: " + [bool](Get-Process NiceStudio -ErrorAction SilentlyContinue))
Write-Output ("Roblox Studio em execucao: " + [bool](Get-Process RobloxStudioBeta -ErrorAction SilentlyContinue))
if(-not (Test-Path $audio)){throw "Audio nao encontrado: $audio"}
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class MciNiceStudioFinal {
 [DllImport("winmm.dll", CharSet=CharSet.Auto)] public static extern int mciSendString(string command, StringBuilder result, int length, IntPtr callback);
 [DllImport("winmm.dll", CharSet=CharSet.Auto)] public static extern bool mciGetErrorString(int code, StringBuilder text, int size);
}
"@
function Invoke-Mci([string]$cmd){
 $rc=[MciNiceStudioFinal]::mciSendString($cmd,$null,0,[IntPtr]::Zero)
 if($rc -ne 0){$m=New-Object Text.StringBuilder 256;[void][MciNiceStudioFinal]::mciGetErrorString($rc,$m,$m.Capacity);throw "MCI $rc $m"}
}
try {
 Invoke-Mci ('open "'+$audio+'" type mpegvideo alias niceFinal')
 for($i=1;$i -le 2;$i++){Invoke-Mci 'seek niceFinal to start';Invoke-Mci 'play niceFinal wait';Write-Output "Audio reproduzido $i/2"}
} finally { [void][MciNiceStudioFinal]::mciSendString('close niceFinal',$null,0,[IntPtr]::Zero) }
