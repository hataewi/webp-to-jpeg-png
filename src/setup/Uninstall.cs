using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace WebpToJpegPng
{
    internal static class UninstallProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool silent = false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "-S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "/SILENT", StringComparison.OrdinalIgnoreCase))
                {
                    silent = true;
                }
            }

            if (!silent)
            {
                DialogResult answer = MessageBox.Show(
                    "Remove the WebP to JPEG/PNG converter and its context-menu item?",
                    "Uninstall",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                {
                    return;
                }
            }

            string directory = Path.GetDirectoryName(Application.ExecutablePath);
            string self = Application.ExecutablePath;
            Common.AppendLog("uninstall begin: " + directory);
            try { Directory.SetCurrentDirectory(Path.GetTempPath()); } catch { }

            Common.Unregister();

            int errors = 0;
            try
            {
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (string.Equals(file, self, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                        File.Delete(file);
                    }
                    catch
                    {
                        errors++;
                    }
                }

                foreach (string subdirectory in Directory.GetDirectories(directory))
                {
                    try
                    {
                        Directory.Delete(subdirectory, true);
                    }
                    catch
                    {
                        errors++;
                    }
                }
            }
            catch (Exception ex)
            {
                Common.AppendLog("uninstall files: " + ex);
                errors++;
            }

            if (errors > 0)
            {
                string message =
                    "Could not delete all files. Delete the folder manually:\r\n" + directory;
                Common.AppendLog("uninstall errors: " + errors);
                if (!silent)
                {
                    MessageBox.Show(
                        message,
                        "Uninstall",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                try { Console.Error.WriteLine(message); } catch { }
                Environment.Exit(1);
            }

            try
            {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = "cmd.exe";
                info.Arguments =
                    "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + directory + "\"";
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                info.WorkingDirectory = Path.GetTempPath();
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Common.AppendLog("uninstall rmdir: " + ex);
            }

            Common.AppendLog("uninstall OK");
            Environment.Exit(0);
        }
    }
}
