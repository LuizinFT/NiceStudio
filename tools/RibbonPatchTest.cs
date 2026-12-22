using System;
using System.Collections.Generic;
using System.IO;
using StudioChroma;
class RibbonPatchTest {
 static void Main() {
  var map=new Dictionary<string,string>(StringComparer.Ordinal) {
   {"121215","181825"},{"191A1F","181825"},{"202227","1E1E2E"},{"272930","313244"},
   {"282931","313244"},{"2E2E38","313244"},{"353741","45475A"},{"494D5A","585B70"},
   {"6A6F81","6C7086"},{"BCBEC8","BAC2DE"},{"E6E7EA","CDD6F4"},{"F7F7F8","CDD6F4"},
   {"13235D","45475A"}
  };
  string dir=@"C:\Users\LuizinFT\AppData\Local\StudioChroma\backup\version-f4c79f07a7ec40d0";
  foreach(string name in new[]{"Ribbon.rbxm","ExplorerPlugin.rbxm","DeviceSimulatorToolbar.rbxm"}) {
   byte[] input=File.ReadAllBytes(Path.Combine(dir,name)); int patched,total;
   byte[] output=PluginPalette.PatchRbxm(input,map,out patched,out total);
   Console.WriteLine(name+": patched="+patched+" total="+total+" changed="+(output.Length!=input.Length || !Equal(input,output))+" bytes="+output.Length);
  }
 }
 static bool Equal(byte[] a,byte[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
}