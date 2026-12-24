using System.ComponentModel;

namespace HpM1132Studio.Services;

public sealed class LocalizationService : INotifyPropertyChanged
{
    public static LocalizationService Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private string _language;

    public string CurrentLanguage
    {
        get => _language;
        set
        {
            if (_language != value)
            {
                _language = value;
                AppSettingsService.Instance.Current.Language = value;
                AppSettingsService.Instance.Save();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? LanguageChanged;

    private LocalizationService()
    {
        _language = AppSettingsService.Instance.Current.Language;
    }

    public string this[string key] => Get(key);

    public string Get(string key)
    {
        var dict = _language == "en-US" ? En : Vi;
        if (dict.TryGetValue(key, out var val))
            return val;
        return Vi.TryGetValue(key, out var fallback) ? fallback : key;
    }

    private static readonly Dictionary<string, string> Vi = new()
    {
        ["AppTitle"] = "PrintPal",
        ["NavPrint"] = "In tài liệu",
        ["NavScan"] = "Quét tài liệu",
        ["NavJobs"] = "Lịch sử & Khôi phục",
        ["NavSettings"] = "Cài đặt",
        ["StatusReady"] = "Sẵn sàng",
        ["StatusBusy"] = "Đang bận",
        ["StatusPrinting"] = "Đang in",
        ["StatusPaperOut"] = "Hết giấy",
        ["StatusPaperJam"] = "Kẹt giấy",
        ["StatusOffline"] = "Ngoại tuyến",
        ["StatusError"] = "Lỗi máy in",
        ["StatusUnknown"] = "Chưa kết nối",

        ["SelectFile"] = "Chọn tệp để in...",
        ["DropHint"] = "Hỗ trợ PDF, Ảnh (PNG, JPG, BMP, TIFF) và Office (.docx, .xlsx, .pptx) — hoặc kéo thả tệp vào đây",
        ["NoFileLoaded"] = "Chưa chọn tài liệu nào",
        ["PreviewTitle"] = "Xem trước bố cục tờ in",
        ["Pass1"] = "Mặt 1 (Lượt đầu)",
        ["Pass2"] = "Mặt 2 (Sau khi lật)",
        ["PrevSheet"] = "Tờ trước",
        ["NextSheet"] = "Tờ sau",
        ["RemoveLastSheetWarn"] = "Lưu ý: Số mặt lẻ — cần rút bỏ tờ trên cùng của xấp giấy trước khi nạp lại Mặt 2.",

        ["LoadingProgress"] = "Tiến trình tải & dựng trang",
        ["PrintingProgress"] = "Tiến trình in",
        ["PrinterLabel"] = "Máy in",
        ["RefreshPrinters"] = "Làm mới",
        ["LayoutModeLabel"] = "Chế độ bố cục & Lật mặt",
        ["ModeSingle1Up"] = "In 1 mặt (1 trang / mặt)",
        ["ModeSingle2Up"] = "In 1 mặt (2 trang / mặt)",
        ["ModeDuplex1Up"] = "In 2 mặt thủ công (1 trang / mặt)",
        ["ModeDuplex2Up"] = "In 2 mặt thủ công (2 trang / mặt tuần tự)",
        ["ModeBooklet"] = "Đóng quyển Booklet (gấp đôi thành sách)",
        ["FlipEdgeLabel"] = "Cạnh lật giấy",
        ["FlipLongEdge"] = "Lật cạnh dài (Long Edge)",
        ["FlipShortEdge"] = "Lật cạnh ngắn (Short Edge)",
        ["ReversePass2"] = "Đảo thứ tự Mặt 2 (chuẩn khay ra úp mặt HP M1132)",
        ["PageRangeLabel"] = "Khoảng trang (ví dụ: 1-5, 8)",
        ["PageRangePlaceholder"] = "Tất cả trang",
        ["CopiesLabel"] = "Số bản",
        ["PaperSizeLabel"] = "Khổ giấy",
        ["ImmediatePrintLabel"] = "In ngay lập tức (không đợi tải hết trang)",
        ["ImmediatePrintDesc"] = "Bật: In ngay tờ đầu tiên khi vừa tải xong, vừa tải vừa in. Tắt: Đợi tải toàn bộ trang rồi mới in.",
        ["StartPrint"] = "Bắt đầu in",
        ["PausePrint"] = "Tạm dừng",
        ["CancelPrint"] = "Hủy lệnh",

        ["CheckpointFoundTitle"] = "Phát hiện phiên in đang dở dang",
        ["CheckpointFoundMsg"] = "Tài liệu \"{0}\" đang dừng ở Mặt {1}, tờ {2}/{3}. Bạn có muốn in tiếp không?",
        ["ResumeBtn"] = "Khôi phục & In tiếp",
        ["DiscardBtn"] = "Bỏ qua",

        ["OutOfPaperTitle"] = "Máy in đã hết giấy hoặc tạm dừng!",
        ["OutOfPaperMsg"] = "Đang dừng ở tờ {0}/{1} (Mặt {2}). Hãy nạp thêm giấy vào khay, sau đó chọn hành động:",
        ["ContinueFromSheet"] = "In tiếp từ tờ hiện tại",
        ["StepBackAndContinue"] = "Lùi lại 1 tờ & In tiếp",

        ["FlipDialogTitle"] = "Hướng dẫn lật giấy — HP LaserJet M1132 MFP",
        ["FlipDialogStep1"] = "1. Lấy toàn bộ xấp giấy vừa in xong từ khay ra phía trên (mặt đã in đang úp xuống).",
        ["FlipDialogStep2"] = "2. Giữ nguyên hướng chữ, lật úp cả xấp giấy lại sao cho mặt trắng hướng lên trên (hoặc theo cạnh đã chọn) và đặt gọn vào khay nạp giấy phía dưới.",
        ["FlipDialogRemoveWarn"] = "QUAN TRỌNG: Hãy rút bỏ tờ trên cùng ra khỏi xấp giấy trước khi nạp lại vì tờ cuối chỉ in 1 mặt!",
        ["FlipDialogConfirm"] = "Đã lật giấy, In Mặt 2",
        ["FlipDialogCancel"] = "Hủy",

        ["ScanDevicesLabel"] = "Thiết bị Scan (WIA)",
        ["ScanDpiLabel"] = "Độ phân giải (DPI)",
        ["ScanColorLabel"] = "Chế độ màu",
        ["ColorModeColor"] = "Màu (Color)",
        ["ColorModeGray"] = "Thang xám (Grayscale)",
        ["ColorModeBW"] = "Đen trắng (B&W)",
        ["ScanNowBtn"] = "Quét trang (Scan)",
        ["ScanningStatus"] = "Đang quét từ máy HP M1132...",
        ["RotateLeft"] = "Xoay trái 90°",
        ["RotateRight"] = "Xoay phải 90°",
        ["MoveLeft"] = "Lên trước",
        ["MoveRight"] = "Xuống sau",
        ["DeletePage"] = "Xóa trang",
        ["ClearAll"] = "Xóa tất cả",
        ["ExportPdf"] = "Lưu thành 1 file PDF",
        ["ExportImages"] = "Lưu từng ảnh (PNG/JPG/TIFF)",
        ["NoScannedPages"] = "Chưa có trang nào được quét. Đặt tài liệu lên mặt kính và nhấn \"Quét trang\".",

        ["JobsActiveCheckpoint"] = "Phiên in có thể khôi phục",
        ["JobsNoCheckpoint"] = "Không có phiên in dở dang nào.",
        ["JobsHistoryTitle"] = "Lịch sử In & Scan gần đây",
        ["ClearCheckpoint"] = "Xóa checkpoint",

        ["SettingsLanguage"] = "Ngôn ngữ giao diện",
        ["SettingsTheme"] = "Chủ đề (Theme)",
        ["ThemeSystem"] = "Theo hệ thống Windows",
        ["ThemeLight"] = "Sáng (Light)",
        ["ThemeDark"] = "Tối (Dark)",
        ["SettingsDefaultPrinter"] = "Máy in mặc định",
        ["SettingsOfficeStatus"] = "Bộ chuyển đổi Office (.docx/.xlsx/.pptx)",

        ["OnlineBadge"] = "Trực tuyến",
        ["OfflineBadge"] = "Ngoại tuyến",
        ["OfflinePrintWarnTitle"] = "Máy in đang ngoại tuyến (Offline)",
        ["OfflinePrintWarnMsg"] = "Máy in \"{0}\" hiện đang Offline (chưa cắm cáp USB hoặc chưa bật nguồn). Bạn có muốn gửi lệnh in vào hàng đợi Spooler không?",
        ["PrintAnywayBtn"] = "Vẫn gửi lệnh in",

        ["OrientationLabel"] = "Hướng giấy",
        ["OrientationAuto"] = "Tự động (theo hướng tài liệu)",
        ["OrientationPortrait"] = "Dọc (Portrait)",
        ["OrientationLandscape"] = "Ngang (Landscape)",

        ["MarginsLabel"] = "Căn lề giấy (Margin - mm)",
        ["MarginPresetSafe"] = "An toàn HP M1132 (4.2 mm)",
        ["MarginPresetNone"] = "Không lề (0 mm)",
        ["MarginPresetStandard"] = "Tiêu chuẩn (10 mm)",
        ["MarginPresetCustom"] = "Tùy chỉnh",
        ["MarginTop"] = "Trên (mm)",
        ["MarginBottom"] = "Dưới (mm)",
        ["MarginLeft"] = "Trái (mm)",
        ["MarginRight"] = "Phải (mm)",
        ["TwoUpGapLabel"] = "Khoảng cách giữa 2 trang (mm)",

        ["CopyGroupingLabel"] = "Số bản khi trang lẻ",
        ["CopyGroupingSeparate"] = "In riêng từng bản (chèn mặt trống tách bộ)",
        ["CopyGroupingMerge"] = "Gộp chung liên tục (tiết kiệm giấy)",

        ["NavJobsQueue"] = "Hàng đợi & Lịch sử",
        ["AddFilesBtn"] = "Thêm tệp...",
        ["ClearFilesBtn"] = "Bỏ tất cả",
        ["MultiFileModeLabel"] = "Chế độ in nhiều tệp",
        ["MultiFileSequential"] = "In tuần tự từng tệp (lật mặt riêng)",
        ["MultiFileMerged"] = "Gộp tất cả tệp (lật mặt 1 lần)",
        ["SideFilterLabel"] = "Lọc mặt in",
        ["SideFilterAll"] = "Tất cả các mặt",
        ["SideFilterOdd"] = "Chỉ in mặt lẻ (Pass 1)",
        ["SideFilterEven"] = "Chỉ in mặt chẵn (Pass 2)",
        ["ForcePrintToggle"] = "Buộc in không đợi hàng đợi (bỏ qua kẹt tiến trình)",
        ["ForcePrintDesc"] = "Đẩy thẳng từng tờ ra máy in không chờ Windows Spooler báo xong.",
        ["ForcePrintNowBtn"] = "Buộc in ngay",
        ["QueueHeader"] = "Hàng đợi đang đợi in (Windows Spooler)",
        ["QueueEmpty"] = "Không có lệnh nào đang chờ trong hàng đợi.",
        ["QueueCancelJobBtn"] = "Buộc hủy",
        ["QueueCancelAllBtn"] = "Buộc hủy tất cả",

        ["CancelScanBtn"] = "Hủy quét",
        ["ScannerBusyRetry"] = "Đang chờ máy quét sẵn sàng (thử lại {0}/4)...",
        ["ScanCancelled"] = "Đã hủy quét.",
        ["ScanWiaDialogBtn"] = "Quét qua giao diện HP TWAIN (Cắt vùng / Chỉnh màu)",
        ["DriverCapsLabel"] = "Hỗ trợ driver:",

        ["QueueForcePrintBtn"] = "Buộc in",
        ["QueueForceResumeAllBtn"] = "Buộc in hàng đợi",
        ["ClearHistoryBtn"] = "Xóa lịch sử",
        ["SettingsPrintHookLabel"] = "Bắt lệnh in từ ứng dụng khác (Edge, Word...)",
        ["SettingsPrintHookDesc"] = "Tạo máy in ảo \"PrintPal\". Khi nhấn Ctrl+P ở trình duyệt/app khác và chọn máy in này, phần mềm sẽ tự nạp file PDF và hiện lên để bạn chọn in 2 mặt / 2 trang.",
        ["PrintHookStatusOn"] = "Đang bật — Máy in ảo \"PrintPal\" đã sẵn sàng",
        ["PrintHookStatusOff"] = "Đang tắt",
        ["SettingsStartWithWindows"] = "Khởi động cùng Windows",
        ["SettingsStartWithWindowsDesc"] = "Tự động mở PrintPal khi bạn đăng nhập vào Windows.",
        ["SettingsMinimizeToTray"] = "Thu gọn xuống khay hệ thống khi đóng",
        ["SettingsMinimizeToTrayDesc"] = "Bấm nút đóng (X) sẽ ẩn PrintPal xuống khay hệ thống thay vì thoát hẳn. Nhấp chuột phải vào biểu tượng ở khay hệ thống để thoát.",
        ["TrayOpen"] = "Mở PrintPal",
        ["TrayExit"] = "Thoát hoàn toàn"
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["AppTitle"] = "PrintPal",
        ["NavPrint"] = "Print",
        ["NavScan"] = "Scan",
        ["NavJobs"] = "Jobs & Recovery",
        ["NavSettings"] = "Settings",
        ["StatusReady"] = "Ready",
        ["StatusBusy"] = "Busy",
        ["StatusPrinting"] = "Printing",
        ["StatusPaperOut"] = "Out of Paper",
        ["StatusPaperJam"] = "Paper Jam",
        ["StatusOffline"] = "Offline",
        ["StatusError"] = "Printer Error",
        ["StatusUnknown"] = "Not Connected",

        ["SelectFile"] = "Choose file to print...",
        ["DropHint"] = "Supports PDF, Images (PNG, JPG, BMP, TIFF) & Office (.docx, .xlsx, .pptx) — or drag & drop here",
        ["NoFileLoaded"] = "No document selected",
        ["PreviewTitle"] = "Sheet Layout Preview",
        ["Pass1"] = "Pass 1 (Front)",
        ["Pass2"] = "Pass 2 (Back)",
        ["PrevSheet"] = "Previous",
        ["NextSheet"] = "Next",
        ["RemoveLastSheetWarn"] = "Note: Odd sheet count — remove the top sheet from the stack before reloading Pass 2.",

        ["LoadingProgress"] = "Page Loading & Rendering",
        ["PrintingProgress"] = "Print Progress",
        ["PrinterLabel"] = "Printer",
        ["RefreshPrinters"] = "Refresh",
        ["LayoutModeLabel"] = "Layout & Duplex Mode",
        ["ModeSingle1Up"] = "Single-sided (1 page / side)",
        ["ModeSingle2Up"] = "Single-sided (2 pages / side)",
        ["ModeDuplex1Up"] = "Manual Duplex (1 page / side)",
        ["ModeDuplex2Up"] = "Manual Duplex (2 pages / side sequential)",
        ["ModeBooklet"] = "Booklet (saddle-stitch fold)",
        ["FlipEdgeLabel"] = "Flip Edge",
        ["FlipLongEdge"] = "Long Edge",
        ["FlipShortEdge"] = "Short Edge",
        ["ReversePass2"] = "Reverse Pass 2 order (HP M1132 face-down tray)",
        ["PageRangeLabel"] = "Page Range (e.g. 1-5, 8)",
        ["PageRangePlaceholder"] = "All pages",
        ["CopiesLabel"] = "Copies",
        ["PaperSizeLabel"] = "Paper Size",
        ["ImmediatePrintLabel"] = "Print immediately (stream while loading)",
        ["ImmediatePrintDesc"] = "On: Start printing sheet 1 right away while remaining pages load. Off: Wait for all pages to load first.",
        ["StartPrint"] = "Start Print",
        ["PausePrint"] = "Pause",
        ["CancelPrint"] = "Cancel",

        ["CheckpointFoundTitle"] = "Unfinished print job detected",
        ["CheckpointFoundMsg"] = "Document \"{0}\" paused at Pass {1}, sheet {2}/{3}. Resume printing?",
        ["ResumeBtn"] = "Resume & Print",
        ["DiscardBtn"] = "Discard",

        ["OutOfPaperTitle"] = "Printer out of paper or paused!",
        ["OutOfPaperMsg"] = "Paused at sheet {0}/{1} (Pass {2}). Load paper into the tray, then choose an action:",
        ["ContinueFromSheet"] = "Continue from current sheet",
        ["StepBackAndContinue"] = "Step back 1 sheet & Continue",

        ["FlipDialogTitle"] = "Flip Paper Guide — HP LaserJet M1132 MFP",
        ["FlipDialogStep1"] = "1. Take the printed stack from the top output bin (printed side is face-down).",
        ["FlipDialogStep2"] = "2. Keep orientation aligned, flip the stack over so the blank side faces up, and place it neatly into the bottom input tray.",
        ["FlipDialogRemoveWarn"] = "IMPORTANT: Remove the top sheet from the stack before reloading because the last sheet is single-sided!",
        ["FlipDialogConfirm"] = "Paper Flipped, Print Pass 2",
        ["FlipDialogCancel"] = "Cancel",

        ["ScanDevicesLabel"] = "Scanner Device (WIA)",
        ["ScanDpiLabel"] = "Resolution (DPI)",
        ["ScanColorLabel"] = "Color Mode",
        ["ColorModeColor"] = "Color",
        ["ColorModeGray"] = "Grayscale",
        ["ColorModeBW"] = "Black & White",
        ["ScanNowBtn"] = "Scan Page",
        ["ScanningStatus"] = "Scanning from HP M1132...",
        ["RotateLeft"] = "Rotate Left 90°",
        ["RotateRight"] = "Rotate Right 90°",
        ["MoveLeft"] = "Move Earlier",
        ["MoveRight"] = "Move Later",
        ["DeletePage"] = "Delete Page",
        ["ClearAll"] = "Clear All",
        ["ExportPdf"] = "Save as Multi-page PDF",
        ["ExportImages"] = "Save Images (PNG/JPG/TIFF)",
        ["NoScannedPages"] = "No scanned pages yet. Place a document on the flatbed and click \"Scan Page\".",

        ["JobsActiveCheckpoint"] = "Recoverable Print Session",
        ["JobsNoCheckpoint"] = "No unfinished print session.",
        ["JobsHistoryTitle"] = "Recent Print & Scan History",
        ["ClearCheckpoint"] = "Clear Checkpoint",

        ["SettingsLanguage"] = "Interface Language",
        ["SettingsTheme"] = "App Theme",
        ["ThemeSystem"] = "Use Windows System Theme",
        ["ThemeLight"] = "Light",
        ["ThemeDark"] = "Dark",
        ["SettingsDefaultPrinter"] = "Default Printer",
        ["SettingsOfficeStatus"] = "Office Converter (.docx/.xlsx/.pptx)",

        ["OnlineBadge"] = "Online",
        ["OfflineBadge"] = "Offline",
        ["OfflinePrintWarnTitle"] = "Printer is Offline",
        ["OfflinePrintWarnMsg"] = "Printer \"{0}\" is currently Offline (unplugged or powered off). Send the print job to the Windows Spooler queue anyway?",
        ["PrintAnywayBtn"] = "Send to Queue Anyway",

        ["OrientationLabel"] = "Paper Orientation",
        ["OrientationAuto"] = "Auto (match document orientation)",
        ["OrientationPortrait"] = "Portrait",
        ["OrientationLandscape"] = "Landscape",

        ["MarginsLabel"] = "Page Margins (mm)",
        ["MarginPresetSafe"] = "HP M1132 Safe (4.2 mm)",
        ["MarginPresetNone"] = "Borderless (0 mm)",
        ["MarginPresetStandard"] = "Standard (10 mm)",
        ["MarginPresetCustom"] = "Custom",
        ["MarginTop"] = "Top (mm)",
        ["MarginBottom"] = "Bottom (mm)",
        ["MarginLeft"] = "Left (mm)",
        ["MarginRight"] = "Right (mm)",
        ["TwoUpGapLabel"] = "Gap between 2 pages (mm)",

        ["CopyGroupingLabel"] = "Multi-copy Odd Page Handling",
        ["CopyGroupingSeparate"] = "Separate copies (insert blank back)",
        ["CopyGroupingMerge"] = "Merge continuously (save paper)",

        ["NavJobsQueue"] = "Queue & History",
        ["AddFilesBtn"] = "Add files...",
        ["ClearFilesBtn"] = "Clear all",
        ["MultiFileModeLabel"] = "Multi-file Print Mode",
        ["MultiFileSequential"] = "Sequential per file (flip per file)",
        ["MultiFileMerged"] = "Merge all files (single flip)",
        ["SideFilterLabel"] = "Page Sides",
        ["SideFilterAll"] = "All Sides",
        ["SideFilterOdd"] = "Odd Sides Only (Pass 1)",
        ["SideFilterEven"] = "Even Sides Only (Pass 2)",
        ["ForcePrintToggle"] = "Force print without waiting (bypass stall)",
        ["ForcePrintDesc"] = "Send sheets directly to printer without waiting for Spooler completion.",
        ["ForcePrintNowBtn"] = "Force Print Now",
        ["QueueHeader"] = "Active Print Queue (Windows Spooler)",
        ["QueueEmpty"] = "No jobs currently in the print queue.",
        ["QueueCancelJobBtn"] = "Force Cancel",
        ["QueueCancelAllBtn"] = "Force Cancel All",

        ["CancelScanBtn"] = "Cancel Scan",
        ["ScannerBusyRetry"] = "Waiting for scanner to be ready (retry {0}/4)...",
        ["ScanCancelled"] = "Scan cancelled.",
        ["ScanWiaDialogBtn"] = "Scan via HP TWAIN UI (Crop / Color)",
        ["DriverCapsLabel"] = "Driver:",

        ["QueueForcePrintBtn"] = "Force Print",
        ["QueueForceResumeAllBtn"] = "Force Resume Queue",
        ["ClearHistoryBtn"] = "Clear History",
        ["SettingsPrintHookLabel"] = "Capture Print Jobs from Other Apps (Edge, Word...)",
        ["SettingsPrintHookDesc"] = "Creates virtual printer \"PrintPal\". Printing to it from Edge or any app sends the PDF straight into PrintPal for 2-up / manual duplex.",
        ["PrintHookStatusOn"] = "Enabled — Virtual printer \"PrintPal\" is active",
        ["PrintHookStatusOff"] = "Disabled",
        ["SettingsStartWithWindows"] = "Start with Windows",
        ["SettingsStartWithWindowsDesc"] = "Automatically launch PrintPal when you sign in to Windows.",
        ["SettingsMinimizeToTray"] = "Minimize to system tray on close",
        ["SettingsMinimizeToTrayDesc"] = "Clicking Close (X) hides PrintPal to the system tray instead of exiting. Right-click the tray icon to exit.",
        ["TrayOpen"] = "Open PrintPal",
        ["TrayExit"] = "Exit PrintPal"
    };
}
