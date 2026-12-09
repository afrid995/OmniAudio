using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("OmniAudio Setup")]
[assembly: AssemblyVersion("0.3.0.0")]
internal static class Setup
{
    private const string Marker = "OmniAudio-package-109fe47d-7f54-4a70-9822-cad0a350725d";
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OmniAudio";
    private static readonly string InstallPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OmniAudio");
    private static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "OmniAudio.lnk");
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--test-install") { Install(Path.GetFullPath(args[1]), false); return 0; }
            if (args.Length == 2 && args[0] == "--test-uninstall") { return RunTestUninstall(Path.GetFullPath(args[1])); }
            if (args.Length == 3 && args[0] == "--test-uninstall-worker")
            {
                int parentId = Int32.Parse(args[2]);
                try { using (Process parent = Process.GetProcessById(parentId)) { parent.WaitForExit(10000); } } catch (ArgumentException) { }
                Remove(Path.GetFullPath(args[1]), false); return 0;
            }
            if (args.Length == 3 && args[0] == "--remove")
            {
                int parentId = Int32.Parse(args[2]);
                try { using (Process parent = Process.GetProcessById(parentId)) { if (!parent.WaitForExit(10000)) throw new IOException("Close the uninstaller first"); } } catch (ArgumentException) { }
                Remove(Path.GetFullPath(args[1]), true); MessageBox.Show("OmniAudio removed. Saved profiles were kept in LocalAppData\\OmniAudio.", "OmniAudio"); return 0;
            }
            Application.EnableVisualStyles();
#if UNINSTALL
            if (MessageBox.Show("Remove OmniAudio for this Windows account? Close OmniAudio first. Saved profiles will be kept.", "Uninstall OmniAudio", MessageBoxButtons.OKCancel) != DialogResult.OK) return 0;
            string temporary = Path.Combine(Path.GetTempPath(), "OmniAudio-uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, temporary);
            Process.Start(new ProcessStartInfo(temporary, "--remove \"" + InstallPath + "\" " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            return 0;
#else
            using (Form form = new Form { Text = "Install OmniAudio", ClientSize = new Size(540, 240), StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, Font = new Font("Segoe UI", 10) })
            {
                Label text = new Label { Left = 24, Top = 24, Width = 490, Height = 135, Text = "OmniAudio 0.3.0 — Windows x64\r\n\r\nInstall for this account:\r\n" + InstallPath + "\r\n\r\nNo drivers, default-device changes or network access.\r\nUnsigned validation build; see known limitations." };
                Button install = new Button { Left = 370, Top = 180, Width = 140, Height = 36, Text = "Install" };
                install.Click += delegate
                {
                    install.Enabled = false;
                    try { Install(InstallPath, true); MessageBox.Show(form, "Installed. Open OmniAudio from the Start menu.", "OmniAudio"); form.Close(); }
                    catch (Exception ex) { MessageBox.Show(form, ex.Message, "Installation failed"); install.Enabled = true; }
                };
                form.Controls.Add(text); form.Controls.Add(install); Application.Run(form);
            }
            return 0;
#endif
        }
        catch (Exception ex)
        {
            if (args.Length > 0 && args[0].StartsWith("--test-")) { Console.Error.WriteLine(ex); return 1; }
            MessageBox.Show(ex.Message, "OmniAudio setup", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1;
        }
    }
    private static void Install(string destination, bool register)
    {
        if (Directory.Exists(destination)) throw new IOException("Destination already exists. Uninstall the previous version first; existing files will not be overwritten.");
        string parent = Path.GetDirectoryName(destination); Directory.CreateDirectory(parent); VerifyAncestors(parent);
        string staging = destination + ".staging-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        try
        {
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (payload == null) throw new InvalidDataException("Missing installation payload");
                using (ZipArchive archive = new ZipArchive(payload, ZipArchiveMode.Read))
                {
                    long total = 0;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        total = checked(total + entry.Length); if (total > 1024L * 1024 * 1024) throw new InvalidDataException("Package exceeds installation limit");
                        string target = Path.GetFullPath(Path.Combine(staging, entry.FullName));
                        if (!target.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid archive path");
                        if (entry.Name.Length == 0) { Directory.CreateDirectory(target); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using (Stream source = entry.Open()) using (Stream file = File.Create(target)) source.CopyTo(file);
                    }
                }
            }
            if (!File.Exists(Path.Combine(staging, "OmniAudio.Desktop.exe"))) throw new InvalidDataException("Application missing");
            File.WriteAllText(Path.Combine(staging, ".omniaudio-install"), Marker);
            Directory.Move(staging, destination);
            if (register)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryPath))
                {
                    key.SetValue("DisplayName", "OmniAudio"); key.SetValue("DisplayVersion", "0.3.0");
                    key.SetValue("InstallLocation", destination); key.SetValue("DisplayIcon", Path.Combine(destination, "OmniAudio.Desktop.exe"));
                    key.SetValue("UninstallString", "\"" + Path.Combine(destination, "Uninstall.exe") + "\"");
                    key.SetValue("NoModify", 1); key.SetValue("NoRepair", 1);
                }
                object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); object shortcut = null;
                try
                {
                    shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
                    shortcut.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { Path.Combine(destination, "OmniAudio.Desktop.exe") });
                    shortcut.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { destination });
                    shortcut.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                }
                finally { if (shortcut != null) Marshal.ReleaseComObject(shortcut); Marshal.ReleaseComObject(shell); }
            }
        }
        finally { if (Directory.Exists(staging)) { RejectReparse(staging); Directory.Delete(staging, true); } }
    }
    private static void RejectReparse(string directory)
    {
        VerifyAncestors(directory);
        foreach (string child in Directory.GetDirectories(directory)) RejectReparse(child);
        foreach (string file in Directory.GetFiles(directory)) if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new IOException("Refusing redirected files");
    }
    private static void VerifyAncestors(string directory)
    {
        DirectoryInfo current = new DirectoryInfo(directory);
        for (DirectoryInfo ancestor = current; ancestor != null; ancestor = ancestor.Parent)
            if ((ancestor.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Refusing a redirected installation path");
    }
    private static int RunTestUninstall(string destination)
    {
        // Copy to %TEMP% and exit immediately so the parent Uninstall.exe handle is released before deletion.
        string self = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
        string temporary = Path.Combine(Path.GetTempPath(), "OmniAudio-test-uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(self, temporary);
        Process.Start(new ProcessStartInfo(temporary, "--test-uninstall-worker \"" + destination + "\" " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
        return 0;
    }
    private static void Remove(string destination, bool registered)
    {
        if (registered && !String.Equals(destination, Path.GetFullPath(InstallPath), StringComparison.OrdinalIgnoreCase)) throw new IOException("Unexpected uninstall path");
        if (File.ReadAllText(Path.Combine(destination, ".omniaudio-install")) != Marker) throw new IOException("Installation marker mismatch");
        RejectReparse(destination);
        foreach (Process process in Process.GetProcessesByName("OmniAudio.Desktop"))
            using (process) { try { if (process.MainModule.FileName.StartsWith(destination + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Close OmniAudio before uninstalling"); } catch (System.ComponentModel.Win32Exception) { } }
        Directory.Delete(destination, true);
        if (registered) { Registry.CurrentUser.DeleteSubKeyTree(RegistryPath, false); if (File.Exists(Shortcut)) File.Delete(Shortcut); }
    }
}
