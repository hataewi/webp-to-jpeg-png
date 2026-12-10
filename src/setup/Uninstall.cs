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
            Common.AppendLog("uninstall begin: " + directory);
            try { Directory.SetCurrentDirectory(Path.GetTempPath()); } catch { }

            Common.Unregister();

            int errors = 0;
            try
            {
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (string.Equals(
                        Path.GetFileName(file),
                        "Uninstall.exe",
                        StringComparison.OrdinalIgnoreCase))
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
                    "WebpToJpegPng-cleanup-" + Guid.NewGuid().ToString("N") + ".ps1");
                string cleanupContent =
                    "param([string]$Path)\r\n" +
                    "for ($i = 0; $i -lt 30; $i++) {\r\n" +
                    "  try { Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop } catch { }\r\n" +
                    "  if (-not (Test-Path -LiteralPath $Path)) { break }\r\n" +
                    "  Start-Sleep -Seconds 1\r\n" +
                    "}\r\n";
                File.WriteAllText(cleanupScript, cleanupContent, new UTF8Encoding(true));

                string powershell = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "System32",
                    "WindowsPowerShell",
                    "v1.0",
                    "powershell.exe");

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = powershell;
                info.Arguments =
                    "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" +
                    cleanupScript + "\" -Path \"" + directory + "\"";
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
