using HpM1132Studio.Core.Services;
using HpM1132Studio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HpM1132Studio.Views;

public sealed class QueueJobRowView
{
    public uint JobId { get; init; }
    public string JobIdLabel { get; init; } = string.Empty;
    public string DocumentName { get; init; } = string.Empty;
    public string StatusText { get; init; } = string.Empty;
    public string PagesText { get; init; } = string.Empty;
    public string ForcePrintLabel { get; init; } = string.Empty;
    public string CancelLabel { get; init; } = string.Empty;
}

public sealed class HistoryRowView
{
    public string JobType { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;
    public string TimeDisplay { get; init; } = string.Empty;
}

public sealed partial class JobsPage : Page
{
    private readonly CheckpointService _checkpoints = new();
    private readonly SpoolerMonitorService _spooler = new();
    private readonly DispatcherTimer _queueTimer;

    public JobsPage()
    {
        InitializeComponent();
        ApplyLocalizedStrings();
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyLocalizedStrings();

        _queueTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _queueTimer.Tick += (_, _) => LoadQueue();
        Loaded += (_, _) => { _queueTimer.Start(); LoadQueue(); };
        Unloaded += (_, _) => _queueTimer.Stop();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadData();
    }

    private void ApplyLocalizedStrings()
    {
        var loc = LocalizationService.Instance;
        QueueHeader.Text = loc["QueueHeader"];
        QueueEmptyText.Text = loc["QueueEmpty"];
        ForceResumeQueueBtn.Content = loc["QueueForceResumeAllBtn"];
        CancelAllJobsBtn.Content = loc["QueueCancelAllBtn"];
        ActiveCheckpointHeader.Text = loc["JobsActiveCheckpoint"];
        HistoryHeader.Text = loc["JobsHistoryTitle"];
        ClearHistoryBtn.Content = loc["ClearHistoryBtn"];
        ResumeBtn.Content = loc["ResumeBtn"];
        ClearBtn.Content = loc["ClearCheckpoint"];
        LoadData();
    }

    private void LoadData()
    {
        LoadQueue();

        var loc = LocalizationService.Instance;
        var cp = _checkpoints.LoadCheckpoint();
        if (cp != null)
        {
            CheckpointDetailText.Text = string.Format(
                loc["CheckpointFoundMsg"],
                cp.DisplayName,
                cp.CurrentPass,
                cp.NextSheetIndex + 1,
                Math.Max(1, cp.TotalSheetsInPass));
            CheckpointButtonsPanel.Visibility = Visibility.Visible;
        }
        else
        {
            CheckpointDetailText.Text = loc["JobsNoCheckpoint"];
            CheckpointButtonsPanel.Visibility = Visibility.Collapsed;
        }

        HistoryListView.ItemsSource = _checkpoints.LoadHistory()
            .Select(h => new HistoryRowView
            {
                JobType = h.JobType,
                Title = $"{h.Title} ({h.PageCount}p)",
                Target = h.Target,
                TimeDisplay = h.TimestampUtc.ToLocalTime().ToString("dd/MM HH:mm")
            })
            .ToList();
    }

    private string GetTargetPrinter()
    {
        string? active = App.MainWindowInstance?.ActivePrinterName;
        if (!string.IsNullOrWhiteSpace(active)) return active;
        return _spooler.GetInstalledPrinters().FirstOrDefault() ?? string.Empty;
    }

    private void LoadQueue()
    {
        string printer = GetTargetPrinter();
        QueuePrinterText.Text = string.IsNullOrWhiteSpace(printer) ? "-" : printer;

        var jobs = _spooler.GetSpoolerJobs(printer);
        string forceLabel = LocalizationService.Instance["QueueForcePrintBtn"];
        string cancelLabel = LocalizationService.Instance["QueueCancelJobBtn"];

        QueueListView.ItemsSource = jobs.Select(j => new QueueJobRowView
        {
            JobId = j.JobId,
            JobIdLabel = $"#{j.JobId}",
            DocumentName = j.DocumentName,
            StatusText = j.StatusText,
            PagesText = j.TotalPages > 0 ? $"{j.PagesPrinted}/{j.TotalPages}" : "-",
            ForcePrintLabel = forceLabel,
            CancelLabel = cancelLabel
        }).ToList();

        bool empty = jobs.Count == 0;
        QueueEmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        QueueListView.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        ForceResumeQueueBtn.IsEnabled = !empty;
        CancelAllJobsBtn.IsEnabled = !empty;
    }

    private void RefreshQueueBtn_Click(object sender, RoutedEventArgs e) => LoadQueue();

    private void ForceResumeQueueBtn_Click(object sender, RoutedEventArgs e)
    {
        string printer = GetTargetPrinter();
        _spooler.ForceResumePrinter(printer);
        foreach (var j in _spooler.GetSpoolerJobs(printer))
            _spooler.ForceResumeJob(printer, j.JobId);
        LoadQueue();
    }

    private void ForcePrintJobBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is uint jobId)
        {
            _spooler.ForceResumeJob(GetTargetPrinter(), jobId);
            LoadQueue();
        }
    }

    private void ClearHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        _checkpoints.ClearHistory();
        LoadData();
    }

    private void CancelSingleJobBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is uint jobId)
        {
            _spooler.ForceCancelJob(GetTargetPrinter(), jobId);
            LoadQueue();
        }
    }

    private void CancelAllJobsBtn_Click(object sender, RoutedEventArgs e)
    {
        _spooler.ForceCancelAllJobs(GetTargetPrinter());
        LoadQueue();
    }

    private void ResumeBtn_Click(object sender, RoutedEventArgs e)
    {
        App.MainWindowInstance?.NavigateToPrintWithResume();
    }

    private void ClearBtn_Click(object sender, RoutedEventArgs e)
    {
        _checkpoints.ClearCheckpoint();
        LoadData();
    }
}
