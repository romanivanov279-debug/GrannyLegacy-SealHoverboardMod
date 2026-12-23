using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GrannyLegacySealModInstaller
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string srcDir = AppDomain.CurrentDomain.BaseDirectory;
            string bepInExSrc = Path.Combine(srcDir, "BepInEx");
            string pluginDllSrc = Path.Combine(bepInExSrc, "plugins", "GrannyLegacySealMod", "GrannyLegacySealMod.dll");

            if (!File.Exists(pluginDllSrc))
            {
                MessageBox.Show(
                    "Не найдена папка BepInEx рядом с SealMod_Installer.exe!\n\n" +
                    "Сначала полностью распакуйте архив GrannyLegacy_SealHoverboardMod_Full.zip в любую папку, а затем запустите SealMod_Installer.exe.",
                    "Granny Legacy — Seal Hoverboard Mod v2.0.0",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            // If user already unpacked directly into the game folder, just fix fullscreen & offer launch!
            string gameDir = null;
            if (File.Exists(Path.Combine(srcDir, "Granny Legacy.exe")))
            {
                gameDir = srcDir;
                FixFullscreenRegistry();
                var res = MessageBox.Show(
                    "Мод Granny Legacy — Seal Hoverboard Mod v2.0.0 уже находится прямо в папке с игрой!\n" +
                    "Полноэкранный режим Windows настроен.\n\n" +
                    "Горячие клавиши:\n" +
                    "• F6 — превью плюшевого тюленчика в меню\n" +
                    "• F7 — тест 4-фазного нокаута ластами\n" +
                    "• F8 — тест броска гироскутера\n" +
                    "• F9 — громкость музыки погони\n" +
                    "• F11 / Alt+Enter — полный экран\n\n" +
                    "Запустить Granny Legacy.exe прямо сейчас?",
                    "Seal Hoverboard Mod v2.0.0 — Готово!",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );
                if (res == DialogResult.Yes)
                    LaunchGame(gameDir);
                return;
            }

            // Auto-search common locations for Granny Legacy.exe
            string autoFound = TryFindGameFolder();
            if (autoFound != null)
            {
                var confirm = MessageBox.Show(
                    "Найдена папка с Granny: Legacy:\n" + autoFound + "\n\n" +
                    "Установить Seal Hoverboard Mod v2.0.0 MEGA EDITION сюда?\n" +
                    "(Нажмите «Нет», чтобы выбрать другую папку вручную.)",
                    "Установка Seal Hoverboard Mod v2.0.0",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question
                );
                if (confirm == DialogResult.Cancel) return;
                if (confirm == DialogResult.Yes) gameDir = autoFound;
            }

            if (gameDir == null)
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "Выберите папку с игрой Granny: Legacy (где лежит Granny Legacy.exe)";
                    dlg.ShowNewFolderButton = false;
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    gameDir = dlg.SelectedPath;
                }
            }

            if (!File.Exists(Path.Combine(gameDir, "Granny Legacy.exe")))
            {
                MessageBox.Show(
                    "В выбранной папке не найден файл Granny Legacy.exe:\n" + gameDir + "\n\n" +
                    "Пожалуйста, выберите папку, в которой лежит именно Granny Legacy.exe.",
                    "Ошибка выбора папки",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }

            try
            {
                string[] topFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
                foreach (string f in topFiles)
                {
                    string s = Path.Combine(srcDir, f);
                    if (File.Exists(s))
                        File.Copy(s, Path.Combine(gameDir, f), true);
                }

                string[] topDirs = { "BepInEx", "dotnet" };
                foreach (string d in topDirs)
                {
                    string s = Path.Combine(srcDir, d);
                    if (Directory.Exists(s))
                        CopyDirectory(s, Path.Combine(gameDir, d));
                }

                FixFullscreenRegistry();

                var launch = MessageBox.Show(
                    "Seal Hoverboard Mod v2.0.0 MEGA EDITION успешно установлен!\n" +
                    "Папка игры: " + gameDir + "\n\n" +
                    "Горячие клавиши:\n" +
                    "• F6 — превью плюшевого тюленчика в меню\n" +
                    "• F7 — тест 4-фазного нокаута ластами\n" +
                    "• F8 — тест броска гироскутера\n" +
                    "• F9 — громкость музыки погони\n" +
                    "• F11 / Alt+Enter — полный экран\n\n" +
                    "Запустить Granny Legacy.exe прямо сейчас?",
                    "Установка завершена!",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );
                if (launch == DialogResult.Yes)
                    LaunchGame(gameDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ошибка при установке мода:\n" + ex.Message + "\n\nЗакройте игру, если она запущена, и попробуйте снова.",
                    "Ошибка установки",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        static string TryFindGameFolder()
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                @"C:\Program Files (x86)\Steam\steamapps\common",
                @"C:\Games"
            };
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (string dir in Directory.GetDirectories(root, "*Granny*"))
                    {
                        if (File.Exists(Path.Combine(dir, "Granny Legacy.exe")))
                            return dir;
                        foreach (string sub in Directory.GetDirectories(dir, "*Granny*"))
                        {
                            if (File.Exists(Path.Combine(sub, "Granny Legacy.exe")))
                                return sub;
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string sub in Directory.GetDirectories(sourceDir))
                CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
        }

        static void FixFullscreenRegistry()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Omega Mega Gigal Intel\Granny: Legacy", true))
                {
                    if (key == null) return;
                    var screen = Screen.PrimaryScreen.Bounds;
                    foreach (string name in key.GetValueNames())
                    {
                        if (name.StartsWith("Screenmanager Fullscreen mode"))
                            key.SetValue(name, 1, RegistryValueKind.DWord);
                        else if (name.StartsWith("Screenmanager Resolution Use Native"))
                            key.SetValue(name, 1, RegistryValueKind.DWord);
                        else if (name.StartsWith("Screenmanager Resolution Width"))
                            key.SetValue(name, screen.Width, RegistryValueKind.DWord);
                        else if (name.StartsWith("Screenmanager Resolution Height"))
                            key.SetValue(name, screen.Height, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        static void LaunchGame(string gameDir)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(gameDir, "Granny Legacy.exe"),
                    WorkingDirectory = gameDir,
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }
}
