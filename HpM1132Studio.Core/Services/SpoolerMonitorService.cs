using System.Drawing.Printing;
using System.Runtime.InteropServices;
using HpM1132Studio.Core.Models;

namespace HpM1132Studio.Core.Services;

public sealed class SpoolerMonitorService
{
    private const uint PRINTER_STATUS_PAUSED = 0x00000001;
    private const uint PRINTER_STATUS_ERROR = 0x00000002;
    private const uint PRINTER_STATUS_PAPER_JAM = 0x00000008;
    private const uint PRINTER_STATUS_PAPER_OUT = 0x00000010;
    private const uint PRINTER_STATUS_MANUAL_FEED = 0x00000020;
    private const uint PRINTER_STATUS_PAPER_PROBLEM = 0x00000040;
    private const uint PRINTER_STATUS_OFFLINE = 0x00000080;
    private const uint PRINTER_STATUS_NOT_AVAILABLE = 0x00001000;
    private const uint PRINTER_STATUS_USER_INTERVENTION = 0x00100000;
    private const uint PRINTER_STATUS_PRINTING = 0x00000400;
    private const uint PRINTER_ATTRIBUTE_WORK_OFFLINE = 0x00000400;
    private const uint PRINTER_ALL_ACCESS = 0x000F000C;
    private const uint JOB_CONTROL_RESUME = 2;
    private const uint JOB_CONTROL_CANCEL = 3;
    private const uint JOB_CONTROL_RESTART = 4;
    private const uint JOB_CONTROL_DELETE = 5;
    private const uint PRINTER_CONTROL_RESUME = 2;
    private const uint PRINTER_CONTROL_PURGE = 3;

    private const uint JOB_STATUS_PAUSED = 0x00000001;
    private const uint JOB_STATUS_ERROR = 0x00000002;
    private const uint JOB_STATUS_DELETING = 0x00000004;
    private const uint JOB_STATUS_SPOOLING = 0x00000008;
    private const uint JOB_STATUS_PRINTING = 0x00000010;
    private const uint JOB_STATUS_OFFLINE = 0x00000020;
    private const uint JOB_STATUS_PAPEROUT = 0x00000040;
    private const uint JOB_STATUS_PRINTED = 0x00000080;
    private const uint JOB_STATUS_USER_INTERVENTION = 0x00000400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PRINTER_DEFAULTS
    {
        public string? pDatatype;
        public IntPtr pDevMode;
        public uint DesiredAccess;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, ref PRINTER_DEFAULTS pDefault);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetPrinter(
        IntPtr hPrinter, uint level, IntPtr pPrinter, uint cbBuf, out uint pcbNeeded);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EnumJobs(
        IntPtr hPrinter, uint firstJob, uint noJobs, uint level,
        IntPtr pJob, uint cbBuf, out uint pcbNeeded, out uint pcReturned);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetJob(
        IntPtr hPrinter, uint JobId, uint Level, IntPtr pJob, uint Command);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetPrinter(
        IntPtr hPrinter, uint Level, IntPtr pPrinter, uint Command);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PRINTER_INFO_2
    {
        public string? pServerName;
        public string? pPrinterName;
        public string? pShareName;
        public string? pPortName;
        public string? pDriverName;
        public string? pComment;
        public string? pLocation;
        public IntPtr pDevMode;
        public string? pSepFile;
        public string? pPrintProcessor;
        public string? pDatatype;
        public string? pParameters;
        public IntPtr pSecurityDescriptor;
        public uint Attributes;
        public uint Priority;
        public uint DefaultPriority;
        public uint StartTime;
        public uint UntilTime;
        public uint Status;
        public uint cJobs;
        public uint AveragePPM;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct JOB_INFO_1
    {
        public uint JobId;
        public string? pPrinterName;
        public string? pMachineName;
        public string? pUserName;
        public string? pDocument;
        public string? pDatatype;
        public string? pStatus;
        public uint Status;
        public uint Priority;
        public uint Position;
        public uint TotalPages;
        public uint PagesPrinted;
        public SYSTEMTIME Submitted;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEMTIME
    {
        public ushort wYear;
        public ushort wMonth;
        public ushort wDayOfWeek;
        public ushort wDay;
        public ushort wHour;
        public ushort wMinute;
        public ushort wSecond;
        public ushort wMilliseconds;
    }

    public IReadOnlyList<string> GetInstalledPrinters()
    {
        var list = new List<string>();
        foreach (string name in PrinterSettings.InstalledPrinters)
            list.Add(name);

        return list
            .OrderByDescending(n => n.Contains("M1132", StringComparison.OrdinalIgnoreCase))
            .ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public PrinterStatusInfo GetPrinterStatus(string printerName)
    {
        if (string.IsNullOrWhiteSpace(printerName))
            return new PrinterStatusInfo(printerName ?? string.Empty, PrinterHealthState.Unknown, 0, 0, "None");

        if (!OpenPrinter(printerName, out IntPtr hPrinter, IntPtr.Zero))
            return new PrinterStatusInfo(printerName, PrinterHealthState.Unknown, 0, 0, "Unavailable");

        try
        {
            GetPrinter(hPrinter, 2, IntPtr.Zero, 0, out uint needed);
            if (needed == 0)
                return new PrinterStatusInfo(printerName, PrinterHealthState.Unknown, 0, 0, "Unknown");

            IntPtr buffer = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (!GetPrinter(hPrinter, 2, buffer, needed, out _))
                    return new PrinterStatusInfo(printerName, PrinterHealthState.Unknown, 0, 0, "Error");

                var info = Marshal.PtrToStructure<PRINTER_INFO_2>(buffer);
                uint flags = info.Status;
                var health = (info.Attributes & PRINTER_ATTRIBUTE_WORK_OFFLINE) != 0
                    ? PrinterHealthState.Offline
                    : ClassifyPrinterStatus(flags);

                // Also inspect active jobs for paper-out / jam flags that some drivers report on the job rather than printer.
                if (info.cJobs > 0 && health is PrinterHealthState.Ready or PrinterHealthState.Printing)
                {
                    var jobHealth = InspectActiveJobsHealth(hPrinter, info.cJobs, out string? jobDoc);
                    if (jobHealth != PrinterHealthState.Ready)
                        health = jobHealth;
                }

                return new PrinterStatusInfo(
                    printerName,
                    health,
                    (int)info.cJobs,
                    flags,
                    health.ToString());
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    public async Task<SheetPrintOutcome> WaitForSheetJobAsync(
        string printerName,
        string jobTitle,
        CancellationToken ct)
    {
        // Give spooler a moment to register the job
        await Task.Delay(100, ct);

        var startUtc = DateTime.UtcNow;
        bool sawJob = false;

        while (!ct.IsCancellationRequested)
        {
            var status = GetPrinterStatus(printerName);
            if (status.HealthState == PrinterHealthState.PaperOut)
                return SheetPrintOutcome.OutOfPaper;
            if (status.HealthState == PrinterHealthState.PaperJam)
                return SheetPrintOutcome.PaperJam;
            if (status.HealthState is PrinterHealthState.Error or PrinterHealthState.Offline)
                return SheetPrintOutcome.PrinterError;

            var jobState = FindJobOutcome(printerName, jobTitle, out bool found);
            if (found)
            {
                sawJob = true;
                if (jobState != SheetPrintOutcome.Success)
                    return jobState;
            }
            else if (sawJob || status.ActiveJobs == 0 || (DateTime.UtcNow - startUtc).TotalSeconds > 4)
            {
                // Job left the queue without errors (or virtual printer like Microsoft Print to PDF finished immediately)
                return SheetPrintOutcome.Success;
            }

            await Task.Delay(200, ct);
        }

        return SheetPrintOutcome.Cancelled;
    }

    public IReadOnlyList<SpoolerJobInfo> GetSpoolerJobs(string printerName)
    {
        var result = new List<SpoolerJobInfo>();
        if (string.IsNullOrWhiteSpace(printerName) || !OpenPrinter(printerName, out IntPtr hPrinter, IntPtr.Zero))
            return result;

        try
        {
            EnumJobs(hPrinter, 0, 128, 1, IntPtr.Zero, 0, out uint needed, out _);
            if (needed == 0) return result;

            IntPtr buf = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (!EnumJobs(hPrinter, 0, 128, 1, buf, needed, out _, out uint returned))
                    return result;

                int structSize = Marshal.SizeOf<JOB_INFO_1>();
                for (int i = 0; i < returned; i++)
                {
                    var job = Marshal.PtrToStructure<JOB_INFO_1>(IntPtr.Add(buf, i * structSize));
                    DateTime submitted = DateTime.Now;
                    try
                    {
                        if (job.Submitted.wYear >= 1970)
                        {
                            submitted = new DateTime(
                                job.Submitted.wYear, job.Submitted.wMonth, job.Submitted.wDay,
                                job.Submitted.wHour, job.Submitted.wMinute, job.Submitted.wSecond,
                                DateTimeKind.Utc).ToLocalTime();
                        }
                    }
                    catch { }

                    result.Add(new SpoolerJobInfo(
                        JobId: job.JobId,
                        DocumentName: job.pDocument ?? $"Job #{job.JobId}",
                        StatusText: FormatJobStatus(job.Status, job.pStatus),
                        StatusFlags: job.Status,
                        TotalPages: job.TotalPages,
                        PagesPrinted: job.PagesPrinted,
                        UserName: job.pUserName ?? string.Empty,
                        SubmittedLocal: submitted));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }

        return result;
    }

    public bool ForceCancelJob(string printerName, uint jobId)
    {
        if (string.IsNullOrWhiteSpace(printerName)) return false;
        if (!OpenPrinterWithAdminFallback(printerName, out IntPtr hPrinter))
            return false;

        try
        {
            return SetJob(hPrinter, jobId, 0, IntPtr.Zero, JOB_CONTROL_DELETE) ||
                   SetJob(hPrinter, jobId, 0, IntPtr.Zero, JOB_CONTROL_CANCEL);
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    public bool ForceResumePrinter(string printerName)
    {
        if (string.IsNullOrWhiteSpace(printerName)) return false;
        if (!OpenPrinterWithAdminFallback(printerName, out IntPtr hPrinter))
            return false;

        try
        {
            return SetPrinter(hPrinter, 0, IntPtr.Zero, PRINTER_CONTROL_RESUME);
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    public bool ForceResumeJob(string printerName, uint jobId)
    {
        if (string.IsNullOrWhiteSpace(printerName)) return false;
        if (!OpenPrinterWithAdminFallback(printerName, out IntPtr hPrinter))
            return false;

        try
        {
            SetPrinter(hPrinter, 0, IntPtr.Zero, PRINTER_CONTROL_RESUME);
            bool resumed = SetJob(hPrinter, jobId, 0, IntPtr.Zero, JOB_CONTROL_RESUME);
            bool restarted = SetJob(hPrinter, jobId, 0, IntPtr.Zero, JOB_CONTROL_RESTART);
            return resumed || restarted;
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    public bool ForceCancelAllJobs(string printerName)
    {
        if (string.IsNullOrWhiteSpace(printerName)) return false;
        if (!OpenPrinterWithAdminFallback(printerName, out IntPtr hPrinter))
            return false;

        try
        {
            bool purged = SetPrinter(hPrinter, 0, IntPtr.Zero, PRINTER_CONTROL_PURGE);
            var jobs = GetSpoolerJobs(printerName);
            foreach (var job in jobs)
            {
                SetJob(hPrinter, job.JobId, 0, IntPtr.Zero, JOB_CONTROL_DELETE);
                SetJob(hPrinter, job.JobId, 0, IntPtr.Zero, JOB_CONTROL_CANCEL);
            }
            return purged || jobs.Count > 0;
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    private static bool OpenPrinterWithAdminFallback(string printerName, out IntPtr hPrinter)
    {
        var defaults = new PRINTER_DEFAULTS { DesiredAccess = PRINTER_ALL_ACCESS };
        if (OpenPrinter(printerName, out hPrinter, ref defaults))
            return true;
        return OpenPrinter(printerName, out hPrinter, IntPtr.Zero);
    }

    private static string FormatJobStatus(uint status, string? driverStatus)
    {
        if (!string.IsNullOrWhiteSpace(driverStatus)) return driverStatus;
        if ((status & JOB_STATUS_PAPEROUT) != 0) return "Out of Paper";
        if ((status & JOB_STATUS_ERROR) != 0) return "Error";
        if ((status & JOB_STATUS_OFFLINE) != 0) return "Offline";
        if ((status & JOB_STATUS_USER_INTERVENTION) != 0) return "User Intervention";
        if ((status & JOB_STATUS_PAUSED) != 0) return "Paused";
        if ((status & JOB_STATUS_DELETING) != 0) return "Deleting";
        if ((status & JOB_STATUS_PRINTING) != 0) return "Printing";
        if ((status & JOB_STATUS_SPOOLING) != 0) return "Spooling";
        if ((status & JOB_STATUS_PRINTED) != 0) return "Printed";
        return "Queued";
    }

    private static PrinterHealthState ClassifyPrinterStatus(uint flags)
    {
        if ((flags & PRINTER_STATUS_PAPER_OUT) != 0) return PrinterHealthState.PaperOut;
        if ((flags & PRINTER_STATUS_PAPER_JAM) != 0) return PrinterHealthState.PaperJam;
        if ((flags & PRINTER_STATUS_PAPER_PROBLEM) != 0) return PrinterHealthState.PaperOut;
        if ((flags & PRINTER_STATUS_OFFLINE) != 0 || (flags & PRINTER_STATUS_NOT_AVAILABLE) != 0)
            return PrinterHealthState.Offline;
        if ((flags & (PRINTER_STATUS_ERROR | PRINTER_STATUS_USER_INTERVENTION | PRINTER_STATUS_PAUSED)) != 0)
            return PrinterHealthState.Error;
        if ((flags & PRINTER_STATUS_PRINTING) != 0) return PrinterHealthState.Printing;
        if ((flags & PRINTER_STATUS_MANUAL_FEED) != 0) return PrinterHealthState.PaperOut;
        return PrinterHealthState.Ready;
    }

    private static PrinterHealthState InspectActiveJobsHealth(IntPtr hPrinter, uint maxJobs, out string? firstDoc)
    {
        firstDoc = null;
        EnumJobs(hPrinter, 0, Math.Min(maxJobs, 32), 1, IntPtr.Zero, 0, out uint needed, out _);
        if (needed == 0) return PrinterHealthState.Ready;

        IntPtr buf = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!EnumJobs(hPrinter, 0, Math.Min(maxJobs, 32), 1, buf, needed, out _, out uint returned))
                return PrinterHealthState.Ready;

            int structSize = Marshal.SizeOf<JOB_INFO_1>();
            for (int i = 0; i < returned; i++)
            {
                var job = Marshal.PtrToStructure<JOB_INFO_1>(IntPtr.Add(buf, i * structSize));
                firstDoc ??= job.pDocument;
                if ((job.Status & JOB_STATUS_PAPEROUT) != 0) return PrinterHealthState.PaperOut;
                if ((job.Status & JOB_STATUS_OFFLINE) != 0) return PrinterHealthState.Offline;
                if ((job.Status & (JOB_STATUS_ERROR | JOB_STATUS_USER_INTERVENTION | JOB_STATUS_PAUSED)) != 0)
                    return PrinterHealthState.Error;
            }

            return PrinterHealthState.Ready;
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    private static SheetPrintOutcome FindJobOutcome(string printerName, string jobTitle, out bool found)
    {
        found = false;
        if (!OpenPrinter(printerName, out IntPtr hPrinter, IntPtr.Zero))
            return SheetPrintOutcome.Success;

        try
        {
            EnumJobs(hPrinter, 0, 32, 1, IntPtr.Zero, 0, out uint needed, out _);
            if (needed == 0) return SheetPrintOutcome.Success;

            IntPtr buf = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (!EnumJobs(hPrinter, 0, 32, 1, buf, needed, out _, out uint returned))
                    return SheetPrintOutcome.Success;

                int structSize = Marshal.SizeOf<JOB_INFO_1>();
                for (int i = 0; i < returned; i++)
                {
                    var job = Marshal.PtrToStructure<JOB_INFO_1>(IntPtr.Add(buf, i * structSize));
                    if (string.Equals(job.pDocument, jobTitle, StringComparison.Ordinal))
                    {
                        found = true;
                        if ((job.Status & JOB_STATUS_PAPEROUT) != 0) return SheetPrintOutcome.OutOfPaper;
                        if ((job.Status & (JOB_STATUS_ERROR | JOB_STATUS_USER_INTERVENTION | JOB_STATUS_PAUSED | JOB_STATUS_OFFLINE)) != 0)
                            return SheetPrintOutcome.PrinterError;
                    }
                }
                return SheetPrintOutcome.Success;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }
}
