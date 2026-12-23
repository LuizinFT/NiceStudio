using System;
using System.IO;
using System.Text;
using StudioChroma;

internal static class FoundationPaletteCompatibilityTest
{
    private static int Main(string[] args)
    {
        string[] stockDark = new[]
        {
            "Color3.fromRGB(33, 34, 44)",    // 21222C - base surface
            "Color3.fromRGB(40, 42, 54)",    // 282A36 - main surface
            "Color3.fromRGB(47, 49, 64)",    // 2F3140 - raised surface
            "Color3.fromRGB(201, 205, 226)", // C9CDE2 - secondary text
            "Color3.fromRGB(189, 147, 249)", // BD93F9 - accent
            "Color3.fromRGB(201, 166, 250)", // C9A6FA - softened accent
            "Color3.fromRGB(247, 242, 254)", // F7F2FE - hover surface
            "Color3.fromRGB(237, 225, 253)", // EDE1FD - soft emphasis
            "Color3.fromRGB(255, 85, 85)",   // FF5555 - alert
            "Color3.fromRGB(241, 250, 140)"  // F1FA8C - success
        };

        StringBuilder fixture = new StringBuilder();
        fixture.AppendLine("local function createDark()");
        fixture.AppendLine("    return {");
        for (int i = 0; i < stockDark.Length; i++)
            fixture.AppendLine("        Token" + i.ToString() + " = { Color3 = " + stockDark[i] + ", Transparency = 0 },");
        fixture.AppendLine("    }");
        fixture.AppendLine("end");
        fixture.AppendLine("local function createLight()");
        fixture.AppendLine("    return { Surface = { Color3 = Color3.fromRGB(239, 241, 245), Transparency = 0 } }");
        fixture.AppendLine("end");
        fixture.AppendLine("return { Dark = createDark, Light = createLight }");

        ThemeSettings dark = new ThemeSettings { Preset = "cyberpunk" };
        ThemeSettings light = new ThemeSettings { Preset = "light-default" };

        int patched;
        int total;
        byte[] original = new UTF8Encoding(false).GetBytes(fixture.ToString());
        byte[] result = PluginPalette.PatchFoundationColors(original, dark, light, out patched, out total);
        string output = Encoding.UTF8.GetString(result);

        if (patched != stockDark.Length)
        {
            Console.Error.WriteLine("Expected " + stockDark.Length + " dark Foundation tokens to be remapped; got " + patched + " (scanned " + total + ").");
            return 1;
        }
        if (total != stockDark.Length)
        {
            Console.Error.WriteLine("Expected to scan " + stockDark.Length + " dark colors; got " + total + ".");
            return 2;
        }
        for (int i = 0; i < stockDark.Length; i++)
        {
            if (output.Contains(stockDark[i]))
            {
                Console.Error.WriteLine("Foundation stock color was not remapped: " + stockDark[i]);
                return 3;
            }
        }
        if (!output.Contains("Color3.fromRGB(239, 241, 245)") || !output.Contains("Transparency = 0"))
        {
            Console.Error.WriteLine("The unselected stock light palette or token transparency was unexpectedly modified.");
            return 4;
        }

        Console.WriteLine("Foundation 6.4.0 fixture passed: " + patched + " of " + total + " selected dark tokens remapped; default light tokens preserved.");

        if (args != null && args.Length > 0)
        {
            if (!File.Exists(args[0]))
            {
                Console.Error.WriteLine("Installed Colors.lua file not found: " + args[0]);
                return 5;
            }

            byte[] liveOriginal = File.ReadAllBytes(args[0]);
            int livePatched;
            int liveTotal;
            byte[] liveResult = PluginPalette.PatchFoundationColors(liveOriginal, dark, light, out livePatched, out liveTotal);
            if (livePatched <= 0 || liveResult == null || liveResult.Length == 0)
            {
                Console.Error.WriteLine("Installed Roblox Studio Colors.lua was not remapped (patched=" + livePatched + ", scanned=" + liveTotal + ").");
                return 6;
            }
            if (liveResult.Length == liveOriginal.Length)
            {
                bool equal = true;
                for (int i = 0; i < liveOriginal.Length; i++)
                    if (liveOriginal[i] != liveResult[i]) { equal = false; break; }
                if (equal)
                {
                    Console.Error.WriteLine("Patch output is byte-for-byte identical to the installed source.");
                    return 7;
                }
            }

            // This is a read-only test: neither the original array nor the installed file is written.
            Console.WriteLine("Installed Roblox Studio Colors.lua passed: " + livePatched + " colors remapped from " + liveTotal + " scanned color calls. Source file left untouched.");
        }

        if (args != null && args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
        {
            long signatureOffset;
            byte[] signatureOriginal;
            byte[] signaturePatched;
            string signatureError;
            bool signatureSiteFound = Patcher.FindSigBypassSite(
                args[1], out signatureOffset, out signatureOriginal, out signaturePatched, out signatureError);
            if (!signatureSiteFound)
            {
                Console.Error.WriteLine("Roblox Studio plugin signature site was not recognized: " + signatureError);
                return 8;
            }
            Console.WriteLine("Roblox Studio plugin signature site recognized at offset " + signatureOffset + "; no executable bytes were changed.");
        }

        if (args != null && args.Length > 2 && !string.IsNullOrWhiteSpace(args[2]))
        {
            string versionDir = args[2];
            System.Collections.Generic.Dictionary<string, string> pluginMap = PluginPalette.BuildMap(dark);
            int foundBundles = 0;
            foreach (string relativePath in PluginPalette.TargetRelativePaths)
            {
                string fullPath = Path.Combine(versionDir, relativePath);
                if (!File.Exists(fullPath)) continue;
                foundBundles++;
                byte[] originalBundle = File.ReadAllBytes(fullPath);
                int bundlePatched;
                int bundleTotal;
                byte[] changedBundle = PluginPalette.PatchRbxm(originalBundle, pluginMap, out bundlePatched, out bundleTotal);
                if (bundlePatched == 0 || changedBundle == null || changedBundle.Length == 0)
                {
                    Console.Error.WriteLine("Built-in plugin has no compatible palette entries: " + relativePath + " (scanned " + bundleTotal + ").");
                    return 9;
                }
                Console.WriteLine(Path.GetFileName(relativePath) + ": " + bundlePatched + " palette entries mapped from " + bundleTotal + " RGB values.");
            }
            if (foundBundles == 0)
            {
                Console.Error.WriteLine("No built-in Roblox Studio plugin bundles were found in " + versionDir);
                return 10;
            }
            Console.WriteLine("Built-in plugin dry-run passed for " + foundBundles + " bundles. No plugin bundle was written.");
        }
        return 0;
    }
}
