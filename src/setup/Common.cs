using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WebpToJpegPng
{
    internal static class Common
    {
        public const string AppTitle = "WebP to JPEG/PNG";
        public const string MenuText = "Convert WEBP to JPEG/PNG";
        public const string DisplayName = "WebP to JPEG/PNG (context menu)";
        public const string Publisher = "WebP to JPEG/PNG contributors";

        public static string DisplayVersion
        {
            get
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                return version == null ? "1.0.0" : version.ToString(3);
            }
        }

        public const string MenuKey =
            @"Software\Classes\SystemFileAssociations\.webp\shell\WebpToJpegPng";
        public const string UninstallKey =
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WebpToJpegPng";

        public static string DefaultInstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    "WebpToJpegPng");
            }
        }

        public static string BuildCommand(string installDir)
        {
            string pythonw = Path.Combine(installDir, "pythonw.exe");
            string script = Path.Combine(installDir, "convert_webp.py");
            return "\"" + pythonw + "\" -E -s -B \"" + script + "\" \"%1\"";
        }

        public static void Register(string installDir)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(MenuKey))
            {
                key.SetValue("", MenuText, RegistryValueKind.String);
                key.SetValue("MUIVerb", MenuText, RegistryValueKind.String);
                key.SetValue("Icon", Path.Combine(installDir, "app.ico"), RegistryValueKind.String);
                key.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                using (RegistryKey command = key.CreateSubKey("command"))
                {
                    command.SetValue("", BuildCommand(installDir), RegistryValueKind.String);
                }
            }

            using (RegistryKey uninstall = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                uninstall.SetValue("DisplayName", DisplayName, RegistryValueKind.String);
                uninstall.SetValue("DisplayVersion", DisplayVersion, RegistryValueKind.String);
                uninstall.SetValue("Publisher", Publisher, RegistryValueKind.String);
                uninstall.SetValue("DisplayIcon", Path.Combine(installDir, "app.ico"), RegistryValueKind.String);
                uninstall.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                uninstall.SetValue(
                    "UninstallString",
                    "\"" + Path.Combine(installDir, "Uninstall.exe") + "\"",
                    RegistryValueKind.String);
                uninstall.SetValue(
                    "QuietUninstallString",
                    "\"" + Path.Combine(installDir, "Uninstall.exe") + "\" /S",
                    RegistryValueKind.String);
                uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
                uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                uninstall.SetValue(
                    "EstimatedSize",
                    GetEstimatedSizeKb(installDir),
                    RegistryValueKind.DWord);
            }

            NotifyAssocChanged();
        }

        public static void Unregister()
        {
            DeleteTree(MenuKey);
            DeleteTree(UninstallKey);

            DeleteIfEmpty(@"Software\Classes\SystemFileAssociations\.webp\shell");
            DeleteIfEmpty(@"Software\Classes\SystemFileAssociations\.webp");

            NotifyAssocChanged();
        }

        private static void DeleteTree(string path)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(path, false);
            }
            catch
            {
            }
        }

        private static void DeleteIfEmpty(string path)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, true))
                {
                    if (key == null)
                    {
                        return;
                    }
                    if (key.SubKeyCount == 0 && key.ValueCount == 0)
                    {
                        Registry.CurrentUser.DeleteSubKey(path, false);
                    }
                }
            }
            catch
            {
            }
        }

        private static int GetEstimatedSizeKb(string installDir)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        total += new FileInfo(file).Length;
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            long kb = total / 1024;
            if (kb > int.MaxValue)
            {
                kb = int.MaxValue;
            }
            return (int)kb;
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);

        public static void NotifyAssocChanged()
        {
            try
            {
                SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
            }
        }

        public static void AppendLog(string text)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "WebpToJpegPng-setup.log");
                File.AppendAllText(
                    path,
                    DateTime.Now.ToString("s") + " " + text + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}
