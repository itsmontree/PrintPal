namespace PrintPal.Installer;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        string exeName = Path.GetFileName(Environment.ProcessPath ?? string.Empty);
        bool isUninstall = args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
                           || exeName.Equals("Uninstall.exe", StringComparison.OrdinalIgnoreCase);

        if (isUninstall)
        {
            UninstallerRunner.Run();
            return;
        }

        using var langDialog = new LanguageDialogForm();
        if (langDialog.ShowDialog() != DialogResult.OK)
            return;

        Application.Run(new SetupWizardForm(langDialog.IsVietnamese));
    }
}
