using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

namespace WebpToJpegPng
{
    internal static class SetupProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool silent = false;
            string installDir = Common.DefaultInstallDir;

            foreach (string arg in args)
            {
                if (string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "-S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "/SILENT", StringComparison.OrdinalIgnoreCase))
                {
                    silent = true;
                }
                else if (arg.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase) ||
                         arg.StartsWith("/D=", StringComparison.OrdinalIgnoreCase))
                {
                    int equals = arg.IndexOf('=');
                    string value = arg.Substring(equals + 1).Trim('"');
                    if (value.Length > 0)
                    {
                        installDir = value;
                    }
                }
            }

            try
            {
                installDir = Path.GetFullPath(installDir);
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show(
                        "Invalid install path.\r\n\r\n" + ex.Message,
                        "Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                Environment.Exit(1);
            }

            if (silent)
            {
                string error = Installer.Install(installDir);
                if (error != null)
                {
                    Common.AppendLog("ERROR " + error);
                    try { Console.Error.WriteLine(error); } catch { }
                    Environment.Exit(1);
                }
                Common.AppendLog("OK installed to " + installDir);
                try { Console.Out.WriteLine("Installed to " + installDir); } catch { }
                Environment.Exit(0);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(installDir));
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly string installDir;
        private readonly Label infoLabel;
        private readonly ProgressBar progress;
        private readonly Button installButton;
        private readonly Button cancelButton;
        private readonly BackgroundWorker worker;

        public SetupForm(string installDir)
        {
            this.installDir = installDir;

            Text = "WebP to JPEG/PNG";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(540, 270);
            Font = new Font("Segoe UI", 9F);

            Label title = new Label();
            title.Text = "WebP to JPEG/PNG";
            title.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(18, 16);
            Controls.Add(title);

            infoLabel = new Label();
            infoLabel.Text =
                "The command \"Convert WEBP to JPEG/PNG\" will be added to the context menu of .webp files.\r\n\r\n" +
                "Transparent images are saved as PNG; opaque images are saved as JPEG.\r\n\r\n" +
                "Version " + Common.DisplayVersion + "\r\n\r\n" +
                "Install directory:\r\n" + installDir;
            infoLabel.AutoSize = false;
            infoLabel.Location = new Point(20, 56);
            infoLabel.Size = new Size(500, 140);
            Controls.Add(infoLabel);

            progress = new ProgressBar();
            progress.Style = ProgressBarStyle.Marquee;
            progress.MarqueeAnimationSpeed = 25;
            progress.Visible = false;
            progress.Location = new Point(20, 204);
            progress.Size = new Size(500, 18);
            Controls.Add(progress);

            installButton = new Button();
            installButton.Text = "Install";
            installButton.Location = new Point(330, 234);
            installButton.Size = new Size(90, 28);
            installButton.Click += InstallButtonClick;
            Controls.Add(installButton);

            cancelButton = new Button();
            cancelButton.Text = "Cancel";
            cancelButton.Location = new Point(426, 234);
            cancelButton.Size = new Size(90, 28);
            cancelButton.Click += delegate { Close(); };
            Controls.Add(cancelButton);

            AcceptButton = installButton;
            CancelButton = cancelButton;

            worker = new BackgroundWorker();
            worker.DoWork += WorkerDoWork;
            worker.RunWorkerCompleted += WorkerCompleted;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (worker != null && worker.IsBusy)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        private void InstallButtonClick(object sender, EventArgs e)
        {
            installButton.Enabled = false;
            cancelButton.Enabled = false;
            progress.Visible = true;
            infoLabel.Text = "Installing...";
            worker.RunWorkerAsync();
        }

        private void WorkerDoWork(object sender, DoWorkEventArgs e)
        {
            e.Result = Installer.Install(installDir);
        }

        private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            progress.Visible = false;
            string error = e.Error != null ? e.Error.Message : (e.Result as string);
            if (error != null)
            {
                installButton.Enabled = true;
                cancelButton.Enabled = true;
                infoLabel.Text =
                    "The menu item was not installed. Fix the problem and try again.\r\n\r\n" +
                    "Install directory:\r\n" + installDir;
                MessageBox.Show(
                    this,
                    error,
                    "Installation error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show(
                this,
                "Done. Right-click a .webp file and choose \"Convert WEBP to JPEG/PNG\".\r\n\r\n" +
                "If the item does not appear, restart Explorer.",
                "Installation complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            Close();
        }
    }

    internal static class Installer
    {
        public static string Install(string installDir)
        {
            Common.AppendLog("install begin: " + installDir);
            try { Directory.SetCurrentDirectory(Path.GetTempPath()); } catch { }

            if (!Environment.Is64BitOperatingSystem)
            {
                return "64-bit Windows is required.";
            }

            string normalized = installDir.TrimEnd('\\');
            if (normalized.Length == 0)
            {
                return "The install directory is not specified.";
            }

            string pathRoot = Path.GetPathRoot(normalized);
            if (pathRoot == null ||
                string.Equals(
                    pathRoot.TrimEnd('\\'),
                    normalized,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "Invalid install directory: " + installDir;
            }

            bool existingInstall =
                File.Exists(Path.Combine(installDir, "pythonw.exe")) &&
                File.Exists(Path.Combine(installDir, "convert_webp.py")) &&
                File.Exists(Path.Combine(installDir, "Uninstall.exe"));
            if (Directory.Exists(installDir) && !existingInstall)
            {
                string[] entries = Directory.GetFileSystemEntries(installDir);
                if (entries.Length > 0)
                {
                    return
                        "The directory already exists and is not a WebP to JPEG/PNG installation:\r\n" +
                        installDir +
                        "\r\n\r\nChoose another directory or empty it. Existing files were not changed.";
                }
            }

            string parent = Path.GetDirectoryName(normalized);
            try
            {
                if (parent != null)
                {
                    Directory.CreateDirectory(parent);
                }
            }
            catch (Exception ex)
            {
                return "Could not create the install directory: " + ex.Message;
            }

            string configPath = Path.Combine(normalized, "config.json");
            string savedConfig = null;
            if (File.Exists(configPath))
            {
                try
                {
                    savedConfig = File.ReadAllText(configPath);
                }
                catch
                {
                }
            }

            string staging = normalized + ".new";
            try
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
                Directory.CreateDirectory(staging);
            }
            catch (Exception ex)
            {
                return "Could not create the temporary directory: " + ex.Message;
            }

            try
            {
                ExtractPayload(staging);
            }
            catch (Exception ex)
            {
                TryDelete(staging);
                Common.AppendLog("extract failed: " + ex);
                return "Could not extract the installer files: " + ex.Message;
            }

            if (savedConfig != null)
            {
                try
                {
                    File.WriteAllText(Path.Combine(staging, "config.json"), savedConfig);
                }
                catch
                {
                }
            }

            try
            {
                if (Directory.Exists(normalized))
                {
                    Directory.Delete(normalized, true);
                }
                Directory.Move(staging, normalized);
            }
            catch (Exception ex)
            {
                TryDelete(staging);
                Common.AppendLog("replace failed: " + ex);
                return
                    "Could not replace the installed files. Close the converter and Explorer, then try again.\r\n\r\n" +
                    ex.Message;
            }

            try
            {
                Common.Register(normalized);
            }
            catch (Exception ex)
            {
                Common.AppendLog("registry failed: " + ex);
                return
                    "Files were installed, but the context-menu item could not be added:\r\n" +
                    ex.Message;
            }

            Common.AppendLog("install OK: " + normalized);
            return null;
        }

        private static void ExtractPayload(string targetDir)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream resource = assembly.GetManifestResourceStream("Payload.zip"))
            {
                if (resource == null)
                {
                    throw new InvalidOperationException("The installer does not contain payload.zip.");
                }

                using (ZipArchive archive = new ZipArchive(resource, ZipArchiveMode.Read))
                {
                    string root = Path.GetFullPath(targetDir);
                    if (!root.EndsWith(Path.DirectorySeparatorChar.ToString()))
                    {
                        root += Path.DirectorySeparatorChar;
                    }

                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        string destination = Path.GetFullPath(Path.Combine(targetDir, relative));
                        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "Invalid path in the archive: " + entry.FullName);
                        }

                        if (entry.Name.Length == 0)
                        {
                            Directory.CreateDirectory(destination);
                            continue;
                        }

                        string directory = Path.GetDirectoryName(destination);
                        if (directory != null)
                        {
                            Directory.CreateDirectory(directory);
                        }

                        using (Stream source = entry.Open())
                        using (FileStream target = File.Create(destination))
                        {
                            source.CopyTo(target);
                        }
                    }
                }
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }
    }
}
