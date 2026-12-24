using System.Reflection;

namespace PrintPal.Installer;

/// <summary>
/// Classic NSIS "Installer Language" selection popup shown before the main setup wizard.
/// </summary>
public sealed class LanguageDialogForm : Form
{
    private readonly ComboBox _langCombo = new();

    public bool IsVietnamese => _langCombo.SelectedIndex == 0;

    public LanguageDialogForm()
    {
        Text = "Installer Language";
        Size = new Size(320, 154);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);

        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PrintPal.ico");
            if (stream != null)
                Icon = new Icon(stream);
        }
        catch { }

        var iconBox = new PictureBox
        {
            Location = new Point(16, 16),
            Size = new Size(32, 32),
            SizeMode = PictureBoxSizeMode.StretchImage,
            Image = Icon?.ToBitmap()
        };

        var prompt = new Label
        {
            Text = "Please select a language.",
            Location = new Point(58, 22),
            Size = new Size(234, 20)
        };

        _langCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _langCombo.Location = new Point(58, 48);
        _langCombo.Size = new Size(230, 24);
        _langCombo.Items.AddRange(["Tiếng Việt", "English"]);
        _langCombo.SelectedIndex = 0;

        var okBtn = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(132, 84),
            Size = new Size(75, 25),
            UseVisualStyleBackColor = true
        };

        var cancelBtn = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(213, 84),
            Size = new Size(75, 25),
            UseVisualStyleBackColor = true
        };

        AcceptButton = okBtn;
        CancelButton = cancelBtn;

        Controls.AddRange([iconBox, prompt, _langCombo, okBtn, cancelBtn]);
    }
}
