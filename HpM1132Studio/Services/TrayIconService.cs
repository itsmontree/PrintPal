using System.Runtime.InteropServices;

namespace HpM1132Studio.Services;

/// <summary>
/// Manages a native Win32 system tray icon and context menu for PrintPal.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const uint WM_NULL = 0x0000;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_TRAYICON = 0x8000 + 100;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x0010;
    private const uint LR_DEFAULTSIZE = 0x0040;

    private const uint MF_STRING = 0x00000000;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_RETURNCMD = 0x0100;

    private const int CMD_OPEN = 1001;
    private const int CMD_EXIT = 1002;
    private const nuint SUBCLASS_ID = 42;

    private readonly IntPtr _hwnd;
    private readonly IntPtr _hIcon;
    private readonly Action _onRestore;
    private readonly Action _onExit;
    private readonly Func<(string openText, string exitText)> _getMenuLabels;
    private readonly SubclassProc _subclassProc;
    private readonly uint _wmTaskbarCreated;
    private bool _isShown;
    private bool _disposed;

    public TrayIconService(
        IntPtr hwnd,
        string iconPath,
        Action onRestore,
        Action onExit,
        Func<(string openText, string exitText)> getMenuLabels)
    {
        _hwnd = hwnd;
        _onRestore = onRestore;
        _onExit = onExit;
        _getMenuLabels = getMenuLabels;
        _wmTaskbarCreated = RegisterWindowMessageW("TaskbarCreated");

        if (File.Exists(iconPath))
            _hIcon = LoadImageW(IntPtr.Zero, iconPath, IMAGE_ICON, 16, 16, LR_LOADFROMFILE | LR_DEFAULTSIZE);

        _subclassProc = WindowSubclassProc;
        SetWindowSubclass(_hwnd, _subclassProc, SUBCLASS_ID, 0);
    }

    public void Show()
    {
        if (_disposed || _isShown) return;
        var nid = CreateNotifyIconData();
        _isShown = Shell_NotifyIconW(NIM_ADD, ref nid);
    }

    public void Hide()
    {
        if (!_isShown) return;
        var nid = CreateNotifyIconData();
        Shell_NotifyIconW(NIM_DELETE, ref nid);
        _isShown = false;
    }

    private NOTIFYICONDATAW CreateNotifyIconData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
        uCallbackMessage = WM_TRAYICON,
        hIcon = _hIcon,
        szTip = "PrintPal"
    };

    private nint WindowSubclassProc(IntPtr hWnd, uint uMsg, nuint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData)
    {
        if (uMsg == WM_TRAYICON)
        {
            uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseMsg is WM_LBUTTONUP or WM_LBUTTONDBLCLK)
            {
                _onRestore();
                return 0;
            }
            if (mouseMsg == WM_RBUTTONUP)
            {
                ShowContextMenu();
                return 0;
            }
        }
        else if (_wmTaskbarCreated != 0 && uMsg == _wmTaskbarCreated && _isShown)
        {
            var nid = CreateNotifyIconData();
            Shell_NotifyIconW(NIM_ADD, ref nid);
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        IntPtr hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero) return;

        try
        {
            var (openText, exitText) = _getMenuLabels();
            AppendMenuW(hMenu, MF_STRING, (nuint)CMD_OPEN, openText);
            AppendMenuW(hMenu, MF_STRING, (nuint)CMD_EXIT, exitText);
            SetMenuDefaultItem(hMenu, (uint)CMD_OPEN, 0);

            GetCursorPos(out var pt);
            SetForegroundWindow(_hwnd);
            int cmd = TrackPopupMenu(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, WM_NULL, 0, 0);

            if (cmd == CMD_OPEN)
                _onRestore();
            else if (cmd == CMD_EXIT)
                _onExit();
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Hide();
        RemoveWindowSubclass(_hwnd, _subclassProc, SUBCLASS_ID);
        if (_hIcon != IntPtr.Zero)
            DestroyIcon(_hIcon);
    }

    private delegate nint SubclassProc(IntPtr hWnd, uint uMsg, nuint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool SetMenuDefaultItem(IntPtr hMenu, uint uItem, uint fByPos);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint Msg, nuint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, nuint uIdSubclass, nuint dwRefData);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, nuint uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(IntPtr hWnd, uint uMsg, nuint wParam, nint lParam);
}
