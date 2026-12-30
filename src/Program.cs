using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace StudioChroma
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Headless modes used by the desktop mod watcher and its overlays.
            try
            {
                if (args != null && args.Length > 0)
                {
                    if (string.Equals(args[0], "--mods-watch", StringComparison.OrdinalIgnoreCase))
                    {
                        ModRuntime.RunWatcher();
                        return;
                    }

                    int studioPid;
                    if (args.Length >= 4 &&
                        int.TryParse(args[1], out studioPid) &&
                        string.Equals(args[0], "--mod-gif", StringComparison.OrdinalIgnoreCase))
                    {
                        ModRuntime.RunGif(studioPid, args[2], args[3]);
                        return;
                    }

                    if (args.Length >= 4 &&
                        int.TryParse(args[1], out studioPid) &&
                        string.Equals(args[0], "--mod-oneko", StringComparison.OrdinalIgnoreCase))
                    {
                        OnekoOverlay.Run(studioPid, args[2], args[3]);
                        return;
                    }

                    if (args.Length >= 4 &&
                        int.TryParse(args[1], out studioPid) &&
                        string.Equals(args[0], "--mod-glass", StringComparison.OrdinalIgnoreCase))
                    {
                        GlassRuntime.Run(studioPid, args[2], args[3]);
                        return;
                    }

                    if (args.Length >= 4 &&
                        int.TryParse(args[1], out studioPid) &&
                        string.Equals(args[0], "--mod-motion", StringComparison.OrdinalIgnoreCase))
                    {
                        MotionRuntime.Run(studioPid, args[2], args[3]);
                        return;
                    }

                    if (string.Equals(args[0], "--install-bundled-mods", StringComparison.OrdinalIgnoreCase))
                    {
                        string mods = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods");
                        string gif = Path.Combine(mods, "GIF Aleatório");
                        ModRuntime.InstallGif(
                            Path.Combine(gif, "cyberleekedit.gif"),
                            "NiceStudio_RandomGifs.plugin.lua");
                        string oneko = Path.Combine(mods, "Oneko");
                        ModRuntime.InstallOneko(Path.Combine(oneko, "images"), null);
                        ModRuntime.Log("Migração dos overlays GIF e Oneko para aplicativos externos concluída.");
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                ModRuntime.Log("Falha ao executar o modo externo do NiceStudio: " + ex);
                return;
            }

            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96f;
                    if (s < 1f) s = 1f;
                    if (s > 3f) s = 3f;
                    Ui.Scale = s;
                }
            }
            catch { Ui.Scale = 1f; }

            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Erro inesperado no NiceStudio:\n\n" + e.Exception.Message, "NiceStudio", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                MessageBox.Show("Erro inesperado no NiceStudio:\n\n" + (ex != null ? ex.Message : "erro desconhecido"), "NiceStudio", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            Application.Run(new MainForm());
        }
    }
}
