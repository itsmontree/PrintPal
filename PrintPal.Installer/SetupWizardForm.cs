using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace PrintPal.Installer;

public sealed class SetupWizardForm : Form
{
    private readonly Color _bgColor = Color.FromArgb(30, 30, 36);
    private readonly Color _cardColor = Color.FromArgb(43, 43, 51);
    private readonly Color _accentColor = Color.FromArgb(96, 205, 255);
    private readonly Color _textColor = Color.FromArgb(245, 245, 248);
    private readonly Color _mutedColor = Color.FromArgb(176, 176, 186);

    private readonly Panel _cardPanel = new();
    private readonly Label _titleLabel = new();
    private readonly Label _subtitleLabel = new();
    private readonly Button _backBtn = new();
    private readonly Button _nextBtn = new();
    private readonly Button _cancelBtn = new();

    // Step 0: Language
    private readonly Panel _step0Panel = new();
    private readonly RadioButton _viRadio = new();
    private readonly RadioButton _enRadio = new();

    // Step 1: Install Path
    private readonly Panel _step1Panel = new();
    private readonly Label _pathPromptLabel = new();
    private readonly TextBox _pathBox = new();
    private readonly Button _browseBtn = new();
    private readonly Label _spaceLabel = new();

    // Step 2: Options
    private readonly Panel _step2Panel = new();
    private readonly CheckBox _desktopChk = new();
    private readonly CheckBox _startMenuChk = new();
    private readonly CheckBox _taskbarChk = new();
    private readonly CheckBox _startupChk = new();

    // Step 3: Installing
    private readonly Panel _step3Panel = new();
    private readonly ProgressBar _progressBar = new();
    private readonly Label _installStatusLabel = new();

    // Step 4: Finish
    private readonly Panel _step4Panel = new();
    private readonly Label _finishSummaryLabel = new();
    private readonly CheckBox _launchNowChk = new();

    private int _step = 0;
    private bool _isVietnamese = true;
    private bool _isInstalling = false;

    public SetupWizardForm()
    {
        Text = "PrintPal Setup";
        Size = new Size(600, 440);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _bgColor;
        ForeColor = _textColor;
        Font = new Font("Segoe UI", 10f);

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
        _titleLabel.Font = new Font("Segoe UI Semibold", 16f);
        _titleLabel.ForeColor = _textColor;
        _titleLabel.Location = new Point(24, 18);
        _titleLabel.Size = new Size(540, 32);

        _subtitleLabel.Font = new Font("Segoe UI", 9.5f);
        _subtitleLabel.ForeColor = _mutedColor;
        _subtitleLabel.Location = new Point(24, 52);
        _subtitleLabel.Size = new Size(540, 22);

        _cardPanel.BackColor = _cardColor;
        _cardPanel.Location = new Point(24, 84);
        _cardPanel.Size = new Size(536, 252);

        // Step 0: Language
        _step0Panel.Dock = DockStyle.Fill;
        _step0Panel.Padding = new Padding(20);
        _viRadio.Checked = true;
        _viRadio.ForeColor = _textColor;
        _viRadio.Location = new Point(24, 40);
        _viRadio.Size = new Size(300, 30);
        _viRadio.CheckedChanged += (_, _) =>
        {
            _isVietnamese = _viRadio.Checked;
            ApplyLanguage();
        };

        _enRadio.ForeColor = _textColor;
        _enRadio.Location = new Point(24, 80);
        _enRadio.Size = new Size(300, 30);
        _step0Panel.Controls.Add(_viRadio);
        _step0Panel.Controls.Add(_enRadio);

        // Step 1: Install Path
        _step1Panel.Dock = DockStyle.Fill;
        _pathPromptLabel.ForeColor = _textColor;
        _pathPromptLabel.Location = new Point(24, 28);
        _pathPromptLabel.Size = new Size(480, 24);

        _pathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "PrintPal");
        _pathBox.BackColor = Color.FromArgb(30, 30, 36);
        _pathBox.ForeColor = _textColor;
        _pathBox.BorderStyle = BorderStyle.FixedSingle;
        _pathBox.Location = new Point(24, 60);
        _pathBox.Size = new Size(388, 28);
        _pathBox.TextChanged += (_, _) => UpdateFreeSpaceText();

        _browseBtn.Location = new Point(420, 59);
        _browseBtn.Size = new Size(92, 28);
        _browseBtn.FlatStyle = FlatStyle.Flat;
        _browseBtn.BackColor = Color.FromArgb(62, 62, 74);
        _browseBtn.ForeColor = _textColor;
        _browseBtn.FlatAppearance.BorderSize = 0;
        _browseBtn.Click += BrowseBtn_Click;

        _spaceLabel.ForeColor = _mutedColor;
        _spaceLabel.Font = new Font("Segoe UI", 9f);
        _spaceLabel.Location = new Point(24, 102);
        _spaceLabel.Size = new Size(480, 24);

        _step1Panel.Controls.AddRange([_pathPromptLabel, _pathBox, _browseBtn, _spaceLabel]);

        // Step 2: Options
        _step2Panel.Dock = DockStyle.Fill;
        _desktopChk.Checked = true;
        _startMenuChk.Checked = true;
        _taskbarChk.Checked = false;
        _startupChk.Checked = false;

        int y = 28;
        foreach (var chk in new[] { _desktopChk, _startMenuChk, _taskbarChk, _startupChk })
        {
            chk.ForeColor = _textColor;
            chk.Location = new Point(24, y);
            chk.Size = new Size(480, 30);
            _step2Panel.Controls.Add(chk);
            y += 42;
        }

        // Step 3: Installing
        _step3Panel.Dock = DockStyle.Fill;
        _installStatusLabel.ForeColor = _textColor;
        _installStatusLabel.Location = new Point(24, 64);
        _installStatusLabel.Size = new Size(488, 28);

        _progressBar.Location = new Point(24, 102);
        _progressBar.Size = new Size(488, 22);
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        _step3Panel.Controls.AddRange([_installStatusLabel, _progressBar]);

        // Step 4: Finish
        _step4Panel.Dock = DockStyle.Fill;
        _finishSummaryLabel.ForeColor = _textColor;
        _finishSummaryLabel.Location = new Point(24, 36);
        _finishSummaryLabel.Size = new Size(488, 60);

        _launchNowChk.Checked = true;
        _launchNowChk.ForeColor = _textColor;
        _launchNowChk.Location = new Point(24, 112);
        _launchNowChk.Size = new Size(460, 30);
        _step4Panel.Controls.AddRange([_finishSummaryLabel, _launchNowChk]);

        _cardPanel.Controls.AddRange([_step0Panel, _step1Panel, _step2Panel, _step3Panel, _step4Panel]);

        // Bottom Buttons
        _backBtn.Location = new Point(272, 352);
        _backBtn.Size = new Size(92, 34);
        _backBtn.FlatStyle = FlatStyle.Flat;
        _backBtn.BackColor = Color.FromArgb(62, 62, 74);
        _backBtn.ForeColor = _textColor;
        _backBtn.FlatAppearance.BorderSize = 0;
        _backBtn.Click += (_, _) => { if (_step > 0 && !_isInstalling) ShowStep(_step - 1); };

        _nextBtn.Location = new Point(372, 352);
        _nextBtn.Size = new Size(92, 34);
        _nextBtn.FlatStyle = FlatStyle.Flat;
        _nextBtn.BackColor = _accentColor;
        _nextBtn.ForeColor = Color.FromArgb(20, 20, 24);
        _nextBtn.Font = new Font("Segoe UI Semibold", 10f);
        _nextBtn.FlatAppearance.BorderSize = 0;
        _nextBtn.Click += NextBtn_Click;

        _cancelBtn.Location = new Point(472, 352);
        _cancelBtn.Size = new Size(88, 34);
        _cancelBtn.FlatStyle = FlatStyle.Flat;
        _cancelBtn.BackColor = Color.FromArgb(62, 62, 74);
        _cancelBtn.ForeColor = _textColor;
        _cancelBtn.FlatAppearance.BorderSize = 0;
        _cancelBtn.Click += (_, _) => { if (!_isInstalling) Close(); };

        Controls.AddRange([_titleLabel, _subtitleLabel, _cardPanel, _backBtn, _nextBtn, _cancelBtn]);
    }

    private void ApplyLanguage()
    {
        if (_isVietnamese)
        {
            Text = "Cài đặt PrintPal";
            _viRadio.Text = "Tiếng Việt (Khuyên dùng)";
            _enRadio.Text = "English";
            _pathPromptLabel.Text = "Chọn thư mục cài đặt PrintPal:";
            _browseBtn.Text = "Chọn...";
            _desktopChk.Text = "Tạo biểu tượng trên Màn hình nền (Desktop)";
            _startMenuChk.Text = "Thêm lối tắt vào Start Menu";
            _taskbarChk.Text = "Ghim lối tắt vào thanh Taskbar";
            _startupChk.Text = "Khởi động cùng Windows";
            _finishSummaryLabel.Text = "PrintPal đã được cài đặt thành công trên máy tính của bạn.";
            _launchNowChk.Text = "Mở PrintPal ngay sau khi hoàn tất";
            _backBtn.Text = "Quay lại";
            _cancelBtn.Text = "Hủy";
        }
        else
        {
            Text = "PrintPal Setup";
            _viRadio.Text = "Tiếng Việt (Vietnamese)";
            _enRadio.Text = "English";
            _pathPromptLabel.Text = "Choose installation folder for PrintPal:";
            _browseBtn.Text = "Browse...";
            _desktopChk.Text = "Create a Desktop shortcut";
            _startMenuChk.Text = "Add Start Menu shortcut";
            _taskbarChk.Text = "Pin shortcut to Taskbar";
            _startupChk.Text = "Start PrintPal with Windows";
            _finishSummaryLabel.Text = "PrintPal has been successfully installed on your computer.";
            _launchNowChk.Text = "Launch PrintPal now";
            _backBtn.Text = "Back";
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
                0 => ("Chào mừng đến với PrintPal", "Bước 1/4: Chọn ngôn ngữ cài đặt & giao diện"),
                1 => ("Vị trí cài đặt", "Bước 2/4: Chọn thư mục lưu tệp chương trình"),
                2 => ("Tùy chọn lối tắt & khởi động", "Bước 3/4: Chọn nơi tạo shortcut và chế độ khởi động"),
                3 => ("Đang cài đặt PrintPal...", "Vui lòng chờ trong giây lát"),
                _ => ("Hoàn tất cài đặt!", "PrintPal đã sẵn sàng sử dụng")
            };
            _nextBtn.Text = _step switch
            {
                2 => "Cài đặt",
                4 => "Hoàn tất",
                _ => "Tiếp tục"
            };
        }
        else
        {
            (_titleLabel.Text, _subtitleLabel.Text) = _step switch
            {
                0 => ("Welcome to PrintPal", "Step 1/4: Choose installer & app language"),
                1 => ("Install Location", "Step 2/4: Choose destination folder"),
                2 => ("Shortcuts & Startup", "Step 3/4: Select shortcuts and Windows startup options"),
                3 => ("Installing PrintPal...", "Please wait while files are extracted"),
                _ => ("Installation Complete!", "PrintPal is ready to use")
            };
            _nextBtn.Text = _step switch
            {
                2 => "Install",
                4 => "Finish",
                _ => "Next"
            };
        }
    }

    private void ShowStep(int step)
    {
        _step = step;
        _step0Panel.Visible = step == 0;
        _step1Panel.Visible = step == 1;
        _step2Panel.Visible = step == 2;
        _step3Panel.Visible = step == 3;
        _step4Panel.Visible = step == 4;

        _backBtn.Visible = step is 1 or 2;
        _cancelBtn.Visible = step < 4;
        _cancelBtn.Enabled = step != 3;
        _nextBtn.Enabled = step != 3;
        UpdateStepHeaders();
    }

    private void BrowseBtn_Click(object? sender, EventArgs e)
    {
        using var dlg = new FolderBrowserDialog
        {
            SelectedPath = _pathBox.Text,
            UseDescriptionForTitle = true,
            Description = _pathPromptLabel.Text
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
                    : $"Available free space on {drive.Name.TrimEnd('\\')}: {freeGb:F1} GB";
                return;
            }
        }
        catch { }
        _spaceLabel.Text = string.Empty;
    }

    private async void NextBtn_Click(object? sender, EventArgs e)
    {
        if (_step < 2)
        {
            ShowStep(_step + 1);
            return;
        }

        if (_step == 2)
        {
            string targetDir = _pathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir)) return;

            ShowStep(3);
            _isInstalling = true;
            try
            {
                await RunInstallAsync(targetDir);
                _isInstalling = false;
                ShowStep(4);
            }
            catch (Exception ex)
            {
                _isInstalling = false;
                MessageBox.Show(this, ex.Message, "PrintPal Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ShowStep(2);
            }
            return;
        }

        if (_step == 4)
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
                    _installStatusLabel.Text = entry.FullName;
                });
            }

            string? selfExe = Environment.ProcessPath;
            string uninstallerPath = Path.Combine(targetDir, "Uninstall.exe");
            if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe))
                File.Copy(selfExe, uninstallerPath, overwrite: true);

            BeginInvoke(() =>
            {
                _progressBar.Value = 92;
                _installStatusLabel.Text = _isVietnamese ? "Đang tạo lối tắt & cấu hình..." : "Creating shortcuts & registering...";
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
            RegisterUninstallEntry(targetDir, appExe, iconPath, uninstallerPath);

            BeginInvoke(() =>
            {
                _progressBar.Value = 100;
                _installStatusLabel.Text = _isVietnamese ? "Hoàn tất!" : "Done!";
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
            key?.SetValue("PrintPal", $"\"{exePath}\"");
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

    private static void RegisterUninstallEntry(string installDir, string exePath, string iconPath, string uninstallerPath)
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
