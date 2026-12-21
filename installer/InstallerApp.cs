using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CupShowInstaller
{
    public static class InstallerCore
    {
        public const string AppName = "CupSHOW Libre";
        public const string AppVersion = "1.0.0";
        public const string Publisher = "CupSHOW Libre (Uso Gratuito)";
        public const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CupShowLibre";
        public const string EmbeddedExeResource = "CupShowLibre.exe";
        public const string EmbeddedIconResource = "app.ico";

        public static string DefaultInstallDir
        {
            get
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localApp, "CupShowLibre");
            }
        }

        public static bool IsSafeInstallDirectory(string path, out string reason)
        {
            reason = "";
            if (string.IsNullOrWhiteSpace(path))
            {
                reason = "La ruta de instalación no puede estar vacía.";
                return false;
            }
            try
            {
                string full = Path.GetFullPath(path).TrimEnd('\\');
                string root = Path.GetPathRoot(full).TrimEnd('\\');
                if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                {
                    reason = "No se puede instalar directamente en la raíz de una unidad (" + full + "). Elegí una subcarpeta.";
                    return false;
                }
                string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
                if (full.StartsWith(winDir, StringComparison.OrdinalIgnoreCase))
                {
                    reason = "No se permite instalar dentro de la carpeta del sistema Windows.";
                    return false;
                }
                if (full.IndexOfAny(new char[] { '&', '|', '^', '%', ';', '"' }) >= 0)
                {
                    reason = "La ruta contiene caracteres no permitidos.";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = "Ruta inválida: " + ex.Message;
                return false;
            }
        }

        public static void ExtractResource(string resourceName, string targetPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) throw new InvalidOperationException("No se encontró el recurso embebido: " + resourceName);
                using (FileStream fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }

        public static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string workingDir, string iconPath, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                if (!string.IsNullOrEmpty(arguments))
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); } catch { }
            }
        }

        public static void InstallFiles(string installDir, bool createDesktopShortcut, bool createStartMenuShortcut, bool registerUninstall, Action<int, string> onProgress)
        {
            string err;
            if (!IsSafeInstallDirectory(installDir, out err))
                throw new InvalidOperationException(err);

            if (onProgress != null) onProgress(10, "Creando carpeta de instalación...");
            Directory.CreateDirectory(installDir);

            // Cerrar instancia en ejecución si existe
            TryStopRunningApp();

            string exeTarget = Path.Combine(installDir, "CupShowLibre.exe");
            string iconTarget = Path.Combine(installDir, "CupShowLibre.ico");
            string uninstTarget = Path.Combine(installDir, "Desinstalar.exe");

            if (onProgress != null) onProgress(35, "Copiando CupShowLibre.exe...");
            ExtractResource(EmbeddedExeResource, exeTarget);

            if (onProgress != null) onProgress(55, "Copiando ícono de la aplicación...");
            ExtractResource(EmbeddedIconResource, iconTarget);

            if (onProgress != null) onProgress(70, "Instalando desinstalador...");
            string selfPath = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(uninstTarget), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfPath, uninstTarget, true);
            }

            if (createDesktopShortcut)
            {
                if (onProgress != null) onProgress(80, "Creando acceso directo en el Escritorio...");
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnk = Path.Combine(desktop, AppName + ".lnk");
                CreateShortcut(lnk, exeTarget, "", installDir, iconTarget, "CupSHOW Libre - Impresión Comestible");
            }

            if (createStartMenuShortcut)
            {
                if (onProgress != null) onProgress(88, "Creando accesos directos en el Menú Inicio...");
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                string appMenuDir = Path.Combine(programs, AppName);
                Directory.CreateDirectory(appMenuDir);
                CreateShortcut(Path.Combine(appMenuDir, AppName + ".lnk"), exeTarget, "", installDir, iconTarget, "CupSHOW Libre - Impresión Comestible");
                CreateShortcut(Path.Combine(appMenuDir, "Desinstalar " + AppName + ".lnk"), uninstTarget, "--desinstalar", installDir, iconTarget, "Desinstalar CupSHOW Libre");
            }

            if (registerUninstall)
            {
                if (onProgress != null) onProgress(95, "Registrando aplicación en Windows...");
                RegisterInAddRemovePrograms(installDir, exeTarget, iconTarget, uninstTarget);
            }

            if (onProgress != null) onProgress(100, "¡Instalación completada con éxito!");
        }

        private static void RegisterInAddRemovePrograms(string installDir, string exePath, string iconPath, string uninstPath)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                if (key == null) return;
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", AppVersion);
                key.SetValue("Publisher", Publisher);
                key.SetValue("InstallLocation", installDir);
                key.SetValue("DisplayIcon", iconPath);
                key.SetValue("UninstallString", "\"" + uninstPath + "\" --desinstalar");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 500, RegistryValueKind.DWord);
            }
        }

        public static void TryStopRunningApp()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("CupShowLibre");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        procs[i].CloseMainWindow();
                        if (!procs[i].WaitForExit(1500)) procs[i].Kill();
                    }
                    catch { }
                    finally { procs[i].Dispose(); }
                }
            }
            catch { }
        }

        public static void Uninstall(string installDir, bool removeUserData, bool cleanRegistryAndShortcuts)
        {
            TryStopRunningApp();

            if (cleanRegistryAndShortcuts)
            {
                try
                {
                    string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
                    if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
                }
                catch { }

                try
                {
                    string appMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName);
                    if (Directory.Exists(appMenuDir)) Directory.Delete(appMenuDir, true);
                }
                catch { }

                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false);
                }
                catch { }
            }

            if (Directory.Exists(installDir))
            {
                string[] filesToDelete = new string[]
                {
                    Path.Combine(installDir, "CupShowLibre.exe"),
                    Path.Combine(installDir, "CupShowLibre.ico")
                };
                for (int i = 0; i < filesToDelete.Length; i++)
                {
                    try { if (File.Exists(filesToDelete[i])) File.Delete(filesToDelete[i]); } catch { }
                }

                if (removeUserData)
                {
                    string dataDir = Path.Combine(installDir, "data");
                    try { if (Directory.Exists(dataDir)) Directory.Delete(dataDir, true); } catch { }
                }
            }
        }
    }

    public class FormInstaller : Form
    {
        private TextBox _txtPath;
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkLaunch;
        private ProgressBar _progress;
        private Label _lblStatus;
        private Button _btnInstall;
        private Button _btnBrowse;
        private Button _btnCancel;
        private bool _installed;
        private string _installedExePath;

        public FormInstaller()
        {
            BuildUi();
        }

        private void BuildUi()
        {
            this.Text = "Instalador - CupSHOW Libre";
            this.Size = new Size(560, 440);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            // Cabecera oscura elegante
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 84;
            header.BackColor = Color.FromArgb(24, 24, 27);

            Label lblTitle = new Label();
            lblTitle.Text = "CupSHOW Libre  v" + InstallerCore.AppVersion;
            lblTitle.ForeColor = Color.Gold;
            lblTitle.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            lblTitle.Location = new Point(24, 14);
            lblTitle.AutoSize = true;

            Label lblSub = new Label();
            lblSub.Text = "Asistente de instalación — Impresión comestible gratuita en español (HP DJ 1110 + Elevador)";
            lblSub.ForeColor = Color.FromArgb(220, 220, 220);
            lblSub.Font = new Font("Segoe UI", 9f);
            lblSub.Location = new Point(26, 48);
            lblSub.AutoSize = true;

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);

            Label lblDesc = new Label();
            lblDesc.Text = "Este asistente instalará CupSHOW Libre en tu computadora, creará los accesos directos y dejará todo listo para imprimir sin licencias ni cuentas en la nube.";
            lblDesc.Font = new Font("Segoe UI", 9.5f);
            lblDesc.ForeColor = Color.FromArgb(55, 55, 55);
            lblDesc.Location = new Point(24, 98);
            lblDesc.Size = new Size(500, 40);

            Label lblFolder = new Label();
            lblFolder.Text = "Carpeta de destino:";
            lblFolder.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblFolder.Location = new Point(24, 148);
            lblFolder.AutoSize = true;

            _txtPath = new TextBox();
            _txtPath.Text = InstallerCore.DefaultInstallDir;
            _txtPath.Font = new Font("Segoe UI", 9.5f);
            _txtPath.Location = new Point(24, 172);
            _txtPath.Size = new Size(392, 26);

            _btnBrowse = new Button();
            _btnBrowse.Text = "Examinar...";
            _btnBrowse.Location = new Point(424, 170);
            _btnBrowse.Size = new Size(98, 28);
            _btnBrowse.FlatStyle = FlatStyle.Flat;
            _btnBrowse.BackColor = Color.FromArgb(243, 244, 246);
            _btnBrowse.Click += delegate
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "Seleccioná la carpeta donde instalar CupSHOW Libre";
                    fbd.SelectedPath = _txtPath.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        string sel = fbd.SelectedPath;
                        if (!sel.EndsWith("CupShowLibre", StringComparison.OrdinalIgnoreCase))
                            sel = Path.Combine(sel, "CupShowLibre");
                        _txtPath.Text = sel;
                    }
                }
            };

            _chkDesktop = new CheckBox();
            _chkDesktop.Text = "Crear acceso directo en el Escritorio";
            _chkDesktop.Checked = true;
            _chkDesktop.Font = new Font("Segoe UI", 9.5f);
            _chkDesktop.Location = new Point(26, 212);
            _chkDesktop.AutoSize = true;

            _chkStartMenu = new CheckBox();
            _chkStartMenu.Text = "Crear accesos directos en el Menú Inicio";
            _chkStartMenu.Checked = true;
            _chkStartMenu.Font = new Font("Segoe UI", 9.5f);
            _chkStartMenu.Location = new Point(26, 238);
            _chkStartMenu.AutoSize = true;

            _chkLaunch = new CheckBox();
            _chkLaunch.Text = "Abrir CupSHOW Libre al finalizar la instalación";
            _chkLaunch.Checked = true;
            _chkLaunch.Font = new Font("Segoe UI", 9.5f);
            _chkLaunch.Location = new Point(26, 264);
            _chkLaunch.AutoSize = true;

            _progress = new ProgressBar();
            _progress.Location = new Point(24, 300);
            _progress.Size = new Size(498, 22);
            _progress.Minimum = 0;
            _progress.Maximum = 100;

            _lblStatus = new Label();
            _lblStatus.Text = "Listo para instalar.";
            _lblStatus.Font = new Font("Segoe UI", 9f);
            _lblStatus.ForeColor = Color.DimGray;
            _lblStatus.Location = new Point(24, 326);
            _lblStatus.Size = new Size(498, 22);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 56;
            footer.BackColor = Color.FromArgb(245, 243, 240);

            _btnInstall = new Button();
            _btnInstall.Text = "Instalar ahora";
            _btnInstall.Location = new Point(282, 10);
            _btnInstall.Size = new Size(135, 36);
            _btnInstall.FlatStyle = FlatStyle.Flat;
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.BackColor = Color.FromArgb(22, 163, 74);
            _btnInstall.ForeColor = Color.White;
            _btnInstall.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _btnInstall.Cursor = Cursors.Hand;
            _btnInstall.Click += BtnInstall_Click;

            _btnCancel = new Button();
            _btnCancel.Text = "Cancelar";
            _btnCancel.Location = new Point(426, 10);
            _btnCancel.Size = new Size(96, 36);
            _btnCancel.FlatStyle = FlatStyle.Flat;
            _btnCancel.FlatAppearance.BorderSize = 0;
            _btnCancel.BackColor = Color.FromArgb(107, 114, 128);
            _btnCancel.ForeColor = Color.White;
            _btnCancel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnCancel.Cursor = Cursors.Hand;
            _btnCancel.Click += delegate { this.Close(); };

            footer.Controls.Add(_btnInstall);
            footer.Controls.Add(_btnCancel);

            this.Controls.Add(header);
            this.Controls.Add(lblDesc);
            this.Controls.Add(lblFolder);
            this.Controls.Add(_txtPath);
            this.Controls.Add(_btnBrowse);
            this.Controls.Add(_chkDesktop);
            this.Controls.Add(_chkStartMenu);
            this.Controls.Add(_chkLaunch);
            this.Controls.Add(_progress);
            this.Controls.Add(_lblStatus);
            this.Controls.Add(footer);
        }

        private void BtnInstall_Click(object sender, EventArgs e)
        {
            if (_installed)
            {
                if (_chkLaunch.Checked && File.Exists(_installedExePath))
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(_installedExePath);
                        psi.WorkingDirectory = Path.GetDirectoryName(_installedExePath);
                        Process.Start(psi);
                    }
                    catch { }
                }
                this.Close();
                return;
            }

            string targetDir = (_txtPath.Text ?? "").Trim();
            string err;
            if (!InstallerCore.IsSafeInstallDirectory(targetDir, out err))
            {
                MessageBox.Show(err, "Ruta inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnInstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtPath.Enabled = false;
            _chkDesktop.Enabled = false;
            _chkStartMenu.Enabled = false;

            try
            {
                InstallerCore.InstallFiles(
                    targetDir,
                    _chkDesktop.Checked,
                    _chkStartMenu.Checked,
                    true,
                    delegate(int pct, string msg)
                    {
                        _progress.Value = Math.Min(100, Math.Max(0, pct));
                        _lblStatus.Text = msg;
                        Application.DoEvents();
                    });

                _installed = true;
                _installedExePath = Path.Combine(targetDir, "CupShowLibre.exe");
                _lblStatus.ForeColor = Color.ForestGreen;
                _btnInstall.Text = "Finalizar";
                _btnInstall.BackColor = Color.FromArgb(37, 99, 235);
                _btnInstall.Enabled = true;
                _btnCancel.Visible = false;
            }
            catch (Exception ex)
            {
                _lblStatus.ForeColor = Color.Red;
                _lblStatus.Text = "Error: " + ex.Message;
                MessageBox.Show("No se pudo completar la instalación:\n" + ex.Message,
                    "Error de Instalación", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _btnInstall.Enabled = true;
                _btnBrowse.Enabled = true;
                _txtPath.Enabled = true;
                _chkDesktop.Enabled = true;
                _chkStartMenu.Enabled = true;
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool isUninstall = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--desinstalar", StringComparison.OrdinalIgnoreCase))
                {
                    isUninstall = true;
                    break;
                }
            }

            if (isUninstall)
            {
                RunUninstallFlow();
                return;
            }

            Application.Run(new FormInstaller());
        }

        private static void RunUninstallFlow()
        {
            string installDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string err;
            if (!InstallerCore.IsSafeInstallDirectory(installDir, out err))
            {
                MessageBox.Show("Ubicación de desinstalación no válida: " + err, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            DialogResult confirm = MessageBox.Show(
                "¿Deseás desinstalar CupSHOW Libre de esta computadora?",
                "Desinstalar CupSHOW Libre",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            DialogResult delData = MessageBox.Show(
                "¿También querés eliminar tu configuración de calibración, materiales y plantillas guardadas (carpeta data)?\n\nElegí 'No' si pensás reinstalar más adelante.",
                "Datos del usuario",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            try
            {
                InstallerCore.Uninstall(installDir, delData == DialogResult.Yes, true);

                // Programar borrado diferido del propio Desinstalar.exe después de cerrar
                string selfPath = Assembly.GetExecutingAssembly().Location;
                string delCmd = (delData == DialogResult.Yes)
                    ? string.Format("/C ping 127.0.0.1 -n 2 > nul & del /F /Q \"{0}\" & rmdir \"{1}\"", selfPath, installDir)
                    : string.Format("/C ping 127.0.0.1 -n 2 > nul & del /F /Q \"{0}\"", selfPath);

                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", delCmd);
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.CreateNoWindow = true;
                Process.Start(psi);

                MessageBox.Show("CupSHOW Libre fue desinstalado correctamente.", "Desinstalación completa", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error durante la desinstalación:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
