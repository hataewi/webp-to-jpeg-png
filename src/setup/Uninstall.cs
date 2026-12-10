using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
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
                    if (!TryDeleteFile(file))
                    {
                        errors++;
                    }
                }

                foreach (string subdirectory in Directory.GetDirectories(directory))
                {
                    if (!TryDeleteDirectory(subdirectory))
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
                Common.AppendLog(
                    "uninstall deferred: " + errors +
                    " locked item(s); the scheduled cleanup will retry");
                try { Console.Error.WriteLine("Some files were locked; deferred cleanup scheduled."); } catch { }
            }

            try
            {
                string cleanupScript = Path.Combine(
                    Path.GetTempPath(),
                    "WebpToJpegPng-cleanup-" + Guid.NewGuid().ToString("N") + ".cmd");
                string cleanupContent =
                    "@echo off\r\n" +
                    "for /l %%i in (1,1,30) do (\r\n" +
                    "  rmdir /s /q \"%~1\" 2>nul\r\n" +
                    "  if not exist \"%~1\" exit /b 0\r\n" +
                    "  ping 127.0.0.1 -n 2 >nul\r\n" +
                    ")\r\n";
                File.WriteAllText(cleanupScript, cleanupContent, Encoding.ASCII);

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = "cmd.exe";
                info.Arguments = "/c \"" + cleanupScript + "\" \"" + directory + "\"";
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                info.WorkingDirectory = Path.GetTempPath();
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Common.AppendLog("uninstall cleanup start: " + ex);
                Environment.Exit(1);
            }

            Common.AppendLog("uninstall OK");
            Environment.Exit(0);
        }

        private static bool TryDeleteFile(string file)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                    return true;
                }
                catch (Exception ex)
                {
                    if (attempt == 2)
                    {
                        Common.AppendLog("cannot delete file: " + file + " | " + ex.Message);
                        return false;
                    }
                    Thread.Sleep(200);
                }
            }
            return false;
        }

        private static bool TryDeleteDirectory(string directory)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    Directory.Delete(directory, true);
                    return true;
                }
                catch (Exception ex)
                {
                    if (attempt == 2)
                    {
                        Common.AppendLog("cannot delete directory: " + directory + " | " + ex.Message);
                        return false;
                    }
                    Thread.Sleep(200);
                }
            }
            return false;
        }
    }
}
