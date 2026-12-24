using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace PrintPal.Installer;

/// <summary>
/// Classic NSIS MUI2-style setup wizard for PrintPal.
/// </summary>
public sealed class SetupWizardForm : Form
{
    private readonly bool _isVietnamese;

    private readonly Panel _headerPanel = new();
    private readonly Label _titleLabel = new();
    private readonly Label _subtitleLabel = new();
    private readonly PictureBox _headerIcon = new();
    private readonly Label _headerDivider = new();

    private readonly Panel _contentHost = new();
    private readonly Label _footerDivider = new();
    private readonly Label _watermarkLabel = new();
    private readonly Button _backBtn = new();
    private readonly Button _nextBtn = new();
    private readonly Button _cancelBtn = new();

    // Page 0: Destination Folder
    private readonly Panel _page0Panel = new();
    private readonly Label _destDescLabel = new();
    private readonly GroupBox _destGroup = new();
    private readonly TextBox _pathBox = new();
    private readonly Button _browseBtn = new();
    private readonly Label _spaceLabel = new();

    // Page 1: Shortcuts & Startup Options
    private readonly Panel _page1Panel = new();
    private readonly Label _optDescLabel = new();
    private readonly CheckBox _desktopChk = new();
    private readonly CheckBox _startMenuChk = new();
    private readonly CheckBox _taskbarChk = new();
    private readonly CheckBox _startupChk = new();

    // Page 2: Installing
    private readonly Panel _page2Panel = new();
    private readonly Label _installStatusLabel = new();
    private readonly ProgressBar _progressBar = new();
    private readonly ListBox _logList = new();

    // Page 3: Finish
    private readonly Panel _page3Panel = new();
    private readonly Label _finishSummaryLabel = new();
    private readonly CheckBox _launchNowChk = new();

    private int _step = 0;
    private bool _isInstalling = false;

    public SetupWizardForm(bool isVietnamese)
    {
        _isVietnamese = isVietnamese;

        Size = new Size(504, 388);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);

        LoadEmbeddedIcon();
        BuildLayout();
        ApplyLanguage();
        ShowStep(0);
    }

    private void LoadEmbeddedIcon()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PrintPal.ico");
            if (stream != null)
                Icon = new Icon(stream);
        }
        catch { }
    }

    private void BuildLayout()
    {
        // Classic NSIS White Header Banner
        _headerPanel.BackColor = Color.White;
        _headerPanel.Location = new Point(0, 0);
        _headerPanel.Size = new Size(492, 58);

        _titleLabel.Font = new Font("Segoe UI Semibold", 10.5f);
        _titleLabel.ForeColor = Color.Black;
        _titleLabel.Location = new Point(16, 10);
        _titleLabel.Size = new Size(412, 20);

        _subtitleLabel.Font = new Font("Segoe UI", 8.5f);
        _subtitleLabel.ForeColor = Color.FromArgb(80, 80, 80);
        _subtitleLabel.Location = new Point(26, 32);
        _subtitleLabel.Size = new Size(402, 18);

        _headerIcon.Location = new Point(440, 11);
        _headerIcon.Size = new Size(36, 36);
        _headerIcon.SizeMode = PictureBoxSizeMode.StretchImage;
        _headerIcon.Image = Icon?.ToBitmap();

        _headerPanel.Controls.AddRange([_titleLabel, _subtitleLabel, _headerIcon]);

        _headerDivider.BorderStyle = BorderStyle.Fixed3D;
        _headerDivider.Location = new Point(0, 58);
        _headerDivider.Size = new Size(492, 2);

        _contentHost.Location = new Point(16, 70);
        _contentHost.Size = new Size(456, 224);

        // Page 0: Destination Folder
        _page0Panel.Dock = DockStyle.Fill;
        _destDescLabel.Location = new Point(0, 4);
        _destDescLabel.Size = new Size(452, 42);

        _destGroup.Location = new Point(0, 58);
        _destGroup.Size = new Size(452, 74);

        _pathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "PrintPal");
        _pathBox.Location = new Point(12, 28);
        _pathBox.Size = new Size(334, 23);
        _pathBox.TextChanged += (_, _) => UpdateFreeSpaceText();

        _browseBtn.Location = new Point(354, 27);
        _browseBtn.Size = new Size(84, 25);
        _browseBtn.UseVisualStyleBackColor = true;
        _browseBtn.Click += BrowseBtn_Click;

        _destGroup.Controls.AddRange([_pathBox, _browseBtn]);

        _spaceLabel.Location = new Point(0, 198);
        _spaceLabel.Size = new Size(452, 20);

        _page0Panel.Controls.AddRange([_destDescLabel, _destGroup, _spaceLabel]);

        // Page 1: Shortcuts & Startup
        _page1Panel.Dock = DockStyle.Fill;
        _optDescLabel.Location = new Point(0, 4);
        _optDescLabel.Size = new Size(452, 24);

        _desktopChk.Checked = true;
        _startMenuChk.Checked = true;
        _taskbarChk.Checked = false;
        _startupChk.Checked = false;

        int y = 38;
        _page1Panel.Controls.Add(_optDescLabel);
        foreach (var chk in new[] { _desktopChk, _startMenuChk, _taskbarChk, _startupChk })
        {
            chk.Location = new Point(12, y);
            chk.Size = new Size(432, 24);
            chk.UseVisualStyleBackColor = true;
            _page1Panel.Controls.Add(chk);
            y += 32;
        }

        // Page 2: Installing
        _page2Panel.Dock = DockStyle.Fill;
        _installStatusLabel.Location = new Point(0, 4);
        _installStatusLabel.Size = new Size(452, 20);

        _progressBar.Location = new Point(0, 28);
        _progressBar.Size = new Size(452, 20);
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;

        _logList.Location = new Point(0, 58);
        _logList.Size = new Size(452, 160);
        _logList.IntegralHeight = false;

        _page2Panel.Controls.AddRange([_installStatusLabel, _progressBar, _logList]);

        // Page 3: Finish
        _page3Panel.Dock = DockStyle.Fill;
        _finishSummaryLabel.Location = new Point(0, 12);
        _finishSummaryLabel.Size = new Size(452, 56);

        _launchNowChk.Checked = true;
        _launchNowChk.Location = new Point(0, 84);
        _launchNowChk.Size = new Size(440, 24);
        _launchNowChk.UseVisualStyleBackColor = true;

        _page3Panel.Controls.AddRange([_finishSummaryLabel, _launchNowChk]);

        _contentHost.Controls.AddRange([_page0Panel, _page1Panel, _page2Panel, _page3Panel]);

        // Bottom Footer Divider & Classic NSIS Buttons
        _footerDivider.BorderStyle = BorderStyle.Fixed3D;
        _footerDivider.Location = new Point(0, 304);
        _footerDivider.Size = new Size(492, 2);

        _watermarkLabel.Text = "PrintPal Setup";
        _watermarkLabel.ForeColor = SystemColors.GrayText;
        _watermarkLabel.Font = new Font("Segoe UI", 8f);
        _watermarkLabel.Location = new Point(14, 320);
        _watermarkLabel.Size = new Size(160, 18);

        _backBtn.Location = new Point(220, 315);
        _backBtn.Size = new Size(80, 25);
        _backBtn.UseVisualStyleBackColor = true;
        _backBtn.Click += (_, _) => { if (_step > 0 && !_isInstalling) ShowStep(_step - 1); };

        _nextBtn.Location = new Point(304, 315);
        _nextBtn.Size = new Size(84, 25);
        _nextBtn.UseVisualStyleBackColor = true;
        _nextBtn.Click += NextBtn_Click;

        _cancelBtn.Location = new Point(394, 315);
        _cancelBtn.Size = new Size(80, 25);
        _cancelBtn.UseVisualStyleBackColor = true;
        _cancelBtn.Click += (_, _) => { if (!_isInstalling) Close(); };

        AcceptButton = _nextBtn;
        CancelButton = _cancelBtn;

        Controls.AddRange([_headerPanel, _headerDivider, _contentHost, _footerDivider, _watermarkLabel, _backBtn, _nextBtn, _cancelBtn]);
    }

    private void ApplyLanguage()
    {
        if (_isVietnamese)
        {
            Text = "Cài đặt PrintPal";
            _destDescLabel.Text = "Trình cài đặt sẽ sao chép PrintPal vào thư mục dưới đây. Nhấn Chọn... để đổi sang thư mục khác.";
            _destGroup.Text = "Thư mục đích";
            _browseBtn.Text = "Chọn...";
            _optDescLabel.Text = "Chọn các lối tắt và tùy chọn khởi động mong muốn:";
            _desktopChk.Text = "Thêm biểu tượng ra Desktop";
            _startMenuChk.Text = "Thêm lối tắt vào Start Menu";
            _taskbarChk.Text = "Ghim lối tắt vào thanh Taskbar";
            _startupChk.Text = "Khởi động cùng Windows";
            _finishSummaryLabel.Text = "PrintPal đã được cài đặt thành công trên máy tính của bạn.\r\nNhấn Hoàn tất để đóng trình cài đặt.";
            _launchNowChk.Text = "Mở PrintPal ngay";
            _backBtn.Text = "< Quay lại";
            _cancelBtn.Text = "Hủy";
        }
        else
        {
            Text = "PrintPal Setup";
            _destDescLabel.Text = "Setup will install PrintPal in the following folder. Click Browse... to select another folder.";
            _destGroup.Text = "Destination Folder";
            _browseBtn.Text = "Browse...";
            _optDescLabel.Text = "Select the shortcuts and startup options to apply:";
            _desktopChk.Text = "Create Desktop shortcut";
            _startMenuChk.Text = "Add Start Menu shortcut";
            _taskbarChk.Text = "Pin shortcut to Taskbar";
            _startupChk.Text = "Start PrintPal with Windows";
            _finishSummaryLabel.Text = "PrintPal has been installed on your computer.\r\nClick Finish to close Setup.";
            _launchNowChk.Text = "Run PrintPal now";
            _backBtn.Text = "< Back";
            _cancelBtn.Text = "Cancel";
        }

        UpdateStepHeaders();
        UpdateFreeSpaceText();
    }

    private void UpdateStepHeaders()
    {
        if (_isVietnamese)
        {
            (_titleLabel.Text, _subtitleLabel.Text) = _step switch
            {
                0 => ("Chọn vị trí cài đặt", "Chọn thư mục nơi bạn muốn cài đặt PrintPal."),
                1 => ("Tùy chọn lối tắt", "Chọn tạo shortcut và khởi động cùng Windows."),
                2 => ("Đang cài đặt", "Vui lòng đợi trong khi PrintPal được cài đặt..."),
                _ => ("Hoàn tất cài đặt PrintPal", "PrintPal đã sẵn sàng sử dụng.")
            };
            _nextBtn.Text = _step switch
            {
                1 => "Cài đặt",
                3 => "Hoàn tất",
                _ => "Tiếp tục >"
            };
        }
        else
        {
            (_titleLabel.Text, _subtitleLabel.Text) = _step switch
            {
                0 => ("Choose Install Location", "Choose the folder in which to install PrintPal."),
                1 => ("Installation Options", "Select shortcuts and Windows startup preferences."),
                2 => ("Installing", "Please wait while PrintPal is being installed."),
                _ => ("Completing PrintPal Setup", "PrintPal has been installed on your computer.")
            };
            _nextBtn.Text = _step switch
            {
                1 => "Install",
                3 => "Finish",
                _ => "Next >"
            };
        }
    }

    private void ShowStep(int step)
    {
        _step = step;
        _page0Panel.Visible = step == 0;
        _page1Panel.Visible = step == 1;
        _page2Panel.Visible = step == 2;
        _page3Panel.Visible = step == 3;

        _backBtn.Enabled = step == 1;
        _backBtn.Visible = step < 3;
        _cancelBtn.Visible = step < 3;
        _cancelBtn.Enabled = step != 2;
        _nextBtn.Enabled = step != 2;
        UpdateStepHeaders();
    }

    private void BrowseBtn_Click(object? sender, EventArgs e)
    {
        using var dlg = new FolderBrowserDialog
        {
            SelectedPath = _pathBox.Text,
            UseDescriptionForTitle = true,
            Description = _destGroup.Text
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            string selected = dlg.SelectedPath;
            if (!selected.EndsWith("PrintPal", StringComparison.OrdinalIgnoreCase))
                selected = Path.Combine(selected, "PrintPal");
            _pathBox.Text = selected;
        }
    }

    private void UpdateFreeSpaceText()
    {
        try
        {
            string? root = Path.GetPathRoot(_pathBox.Text.Trim());
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                _spaceLabel.Text = _isVietnamese
                    ? $"Dung lượng trống trên ổ {drive.Name.TrimEnd('\\')}: {freeGb:F1} GB"
                    : $"Space available on {drive.Name.TrimEnd('\\')}: {freeGb:F1} GB";
                return;
            }
        }
        catch { }
        _spaceLabel.Text = string.Empty;
    }

    private async void NextBtn_Click(object? sender, EventArgs e)
    {
        if (_step == 0)
        {
            ShowStep(1);
            return;
        }

        if (_step == 1)
        {
            string targetDir = _pathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir)) return;

            _logList.Items.Clear();
            ShowStep(2);
            _isInstalling = true;
            try
            {
                await RunInstallAsync(targetDir);
                _isInstalling = false;
                ShowStep(3);
            }
            catch (Exception ex)
            {
                _isInstalling = false;
                MessageBox.Show(this, ex.Message, "PrintPal Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ShowStep(1);
            }
            return;
        }

        if (_step == 3)
        {
            if (_launchNowChk.Checked)
            {
                string exe = Path.Combine(_pathBox.Text.Trim(), "PrintPal.exe");
                if (File.Exists(exe))
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }
            Close();
        }
    }

    private async Task RunInstallAsync(string targetDir)
    {
        foreach (var proc in Process.GetProcessesByName("PrintPal"))
        {
            try { proc.Kill(); proc.WaitForExit(3000); } catch { }
        }

        Directory.CreateDirectory(targetDir);

        await Task.Run(() =>
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PrintPal.payload.zip")
                ?? throw new InvalidOperationException("Embedded PrintPal payload was not found.");

            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            int total = Math.Max(1, archive.Entries.Count);
            int done = 0;

            foreach (var entry in archive.Entries)
            {
                string destPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                    continue;

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destPath);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                    entry.ExtractToFile(destPath, overwrite: true);
                }

                done++;
                int pct = Math.Clamp((int)(done * 85.0 / total), 0, 85);
                BeginInvoke(() =>
                {
                    _progressBar.Value = pct;
                    _installStatusLabel.Text = $"Extract: {entry.FullName}";
                    _logList.Items.Add($"Extract: {entry.FullName}");
                    _logList.TopIndex = Math.Max(0, _logList.Items.Count - 1);
                });
            }

            string? selfExe = Environment.ProcessPath;
            string uninstallerPath = Path.Combine(targetDir, "Uninstall.exe");
            if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe))
                File.Copy(selfExe, uninstallerPath, overwrite: true);

            BeginInvoke(() =>
            {
                _progressBar.Value = 92;
                _installStatusLabel.Text = _isVietnamese ? "Đang tạo lối tắt & cấu hình..." : "Creating shortcuts...";
            });

            string appExe = Path.Combine(targetDir, "PrintPal.exe");
            string iconPath = Path.Combine(targetDir, "Assets", "PrintPal.ico");
            if (!File.Exists(iconPath)) iconPath = appExe;

            if (_desktopChk.Checked)
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PrintPal.lnk");
                CreateShortcut(desktopLnk, appExe, targetDir, iconPath, "PrintPal");
            }

            if (_startMenuChk.Checked)
            {
                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "PrintPal");
                Directory.CreateDirectory(smDir);
                CreateShortcut(Path.Combine(smDir, "PrintPal.lnk"), appExe, targetDir, iconPath, "PrintPal");
                CreateShortcut(Path.Combine(smDir, "Uninstall PrintPal.lnk"), uninstallerPath, targetDir, iconPath, "Uninstall PrintPal", "--uninstall");
            }

            if (_taskbarChk.Checked)
            {
                string tbDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar");
                Directory.CreateDirectory(tbDir);
                string tbLnk = Path.Combine(tbDir, "PrintPal.lnk");
                CreateShortcut(tbLnk, appExe, targetDir, iconPath, "PrintPal");
                TryPinToTaskbar(tbLnk);
            }

            SetStartupRegistry(_startupChk.Checked, appExe);
            SaveInitialAppSettings(_isVietnamese ? "vi-VN" : "en-US", _startupChk.Checked);
            RegisterUninstallEntry(targetDir, iconPath, uninstallerPath);

            BeginInvoke(() =>
            {
                _progressBar.Value = 100;
                _installStatusLabel.Text = _isVietnamese ? "Hoàn tất!" : "Completed";
                _logList.Items.Add("Created uninstaller: Uninstall.exe");
                _logList.TopIndex = Math.Max(0, _logList.Items.Count - 1);
            });
        });
    }

    private static void CreateShortcut(string lnkPath, string targetPath, string workingDir, string iconPath, string description, string? args = null)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(lnkPath);
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDir;
        shortcut.IconLocation = iconPath;
        shortcut.Description = description;
        if (!string.IsNullOrEmpty(args))
            shortcut.Arguments = args;
        shortcut.Save();
        Marshal.FinalReleaseComObject(shortcut);
        Marshal.FinalReleaseComObject(shell);
    }

    private static void TryPinToTaskbar(string lnkPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic folder = shell.NameSpace(Path.GetDirectoryName(lnkPath));
            dynamic item = folder.ParseName(Path.GetFileName(lnkPath));
            foreach (dynamic verb in item.Verbs())
            {
                string name = ((string)verb.Name).Replace("&", string.Empty);
                if (name.Contains("taskbar", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("tác vụ", StringComparison.OrdinalIgnoreCase))
                {
                    verb.DoIt();
                    break;
                }
            }
        }
        catch { }
    }

    private static void SetStartupRegistry(bool enable, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
        if (enable)
            key?.SetValue("PrintPal", $"\"{exePath}\" --startup");
        else
            key?.DeleteValue("PrintPal", throwOnMissingValue: false);
    }

    private static void SaveInitialAppSettings(string language, bool startWithWindows)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HpM1132Studio");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "settings.json");

            JsonObject obj = File.Exists(path)
                ? (JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject())
                : new JsonObject();

            obj["Language"] = language;
            obj["StartWithWindows"] = startWithWindows;
            File.WriteAllText(path, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private static void RegisterUninstallEntry(string installDir, string iconPath, string uninstallerPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PrintPal", writable: true);
        if (key == null) return;

        long totalKb = 0;
        try
        {
            totalKb = Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories)
                .Sum(f => new FileInfo(f).Length) / 1024;
        }
        catch { }

        key.SetValue("DisplayName", "PrintPal");
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "PrintPal");
        key.SetValue("DisplayIcon", iconPath);
        key.SetValue("InstallLocation", installDir);
        key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
        key.SetValue("EstimatedSize", (int)Math.Max(1, totalKb), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
}
