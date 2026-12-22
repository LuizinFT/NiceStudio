$ErrorActionPreference='Stop'
$root='C:\Users\LuizinFT\Downloads\NiceStudio'
$p=Join-Path $root 'src\PluginPatcher.cs'
$s=[IO.File]::ReadAllText($p)
$needle=@'
            int patched = 0;

            // Modern Ribbon gradient and semantic background tokens.
'@
$insert=@'
            int patched = PatchNamedSemanticSurfaces(source, map);

            // Modern Ribbon gradient and semantic background tokens.
'@
if(-not $s.Contains($needle)){throw 'Ponto de insercao da cor semantica nao encontrado'}
$s=$s.Replace($needle,$insert)
$marker=@'
        private static void PatchTriplets(byte[] c, Dictionary<int, int> map, out int patched, out int total)
'@
$method=@'
        // Roblox occasionally adds new Ribbon/toolbar color tokens between Studio releases.
        // Decode only length-prefixed semantic token names; never recolor anonymous Color3
        // values here, so asset thumbnails, user images and viewport content remain untouched.
        private static int PatchNamedSemanticSurfaces(byte[] source, Dictionary<string, string> map)
        {
            if (source == null || map == null || map.Count == 0) return 0;
            string baseColor = MappedColor(map, "191A1F", "191A1F");
            string surfaceColor = MappedColor(map, "202227", "202227");
            string raisedColor = MappedColor(map, "353741", "353741");
            string selectedColor = MappedColor(map, "13235D", "13235D");
            string borderColor = MappedColor(map, "494D5A", "494D5A");
            int changed = 0;
            for (int i = 0; i + 10 < source.Length; i++)
            {
                if (source[i] != (byte)'#') continue;
                int rgb = 0;
                bool validHex = true;
                for (int h = 1; h <= 6; h++)
                {
                    int v = HexNibble(source[i + h]);
                    if (v < 0) { validHex = false; break; }
                    rgb = (rgb << 4) | v;
                }
                if (!validHex) continue;
                int nameLength = source[i + 7];
                if (nameLength < 3 || nameLength > 64 || i + 8 + nameLength > source.Length) continue;
                bool validName = true;
                for (int n = 0; n < nameLength; n++)
                {
                    byte ch = source[i + 8 + n];
                    if (!((ch >= 65 && ch <= 90) || (ch >= 97 && ch <= 122) ||
                        (ch >= 48 && ch <= 57) || ch == 95))
                    { validName = false; break; }
                }
                if (!validName) continue;
                string name = Encoding.ASCII.GetString(source, i + 8, nameLength);
                if (name.IndexOf("Thumbnail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Preview", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Avatar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Image", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Success", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Danger", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                bool ribbonRole = name.IndexOf("Ribbon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Toolbar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Tab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Group", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Button", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Surface", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Gradient", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("TableRow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("SelectInput", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!ribbonRole) continue;

                string target = null;
                if (name.IndexOf("Selected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Pressed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Emphasis", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = selectedColor;
                else if (name.IndexOf("Hover", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = raisedColor;
                else if (name.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = borderColor;
                else if (name.IndexOf("MainBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("RibbonBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("ToolbarBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("BlackGradient", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = baseColor;
                else
                    target = surfaceColor;

                int targetRgb;
                if (target == null || target.Length != 6 ||
                    !int.TryParse(target, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out targetRgb) ||
                    targetRgb == rgb) continue;
                string hex = targetRgb.ToString("X6", CultureInfo.InvariantCulture);
                byte[] replacement = Encoding.ASCII.GetBytes(hex);
                Buffer.BlockCopy(replacement, 0, source, i + 1, 6);
                changed++;
                i += 7 + nameLength;
            }
            return changed;
        }

        private static int HexNibble(byte value)
        {
            if (value >= 48 && value <= 57) return value - 48;
            if (value >= 65 && value <= 70) return value - 55;
            if (value >= 97 && value <= 102) return value - 87;
            return -1;
        }

        private static void PatchTriplets(byte[] c, Dictionary<int, int> map, out int patched, out int total)
'@
if(-not $s.Contains($marker)){throw 'Ponto de insercao do metodo semantico nao encontrado'}
$s=$s.Replace($marker,$method)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
Write-Output 'Patch semantico dinamico para tokens de Ribbon/toolbar adicionado.'
