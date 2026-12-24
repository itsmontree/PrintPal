# PrintPal

WinUI 3 print & scan studio built for Windows 11 (designed around **HP LaserJet M1132 MFP**, compatible with any Windows printer and TWAIN/WIA scanner).

## Features
- **Streaming Print Engine**: Immediate print mode (stream pages while rendering), custom margins & 2-up gap, page range, odd/even side filtering, copy grouping, and out-of-paper checkpoint recovery.
- **Manual Duplex & Booklet**: 1-up, 2-up, Manual Duplex (face-down HP M1132 reverse Pass 2), and Saddle-Stitch Booklet with interactive zoomable + mouse-drag sheet preview.
- **Color & High-DPI Scanning**: 32-bit TWAIN worker (`24-bit Color`, Grayscale, B&W) + WinRT WIA fallback, multi-page reorder/rotate/delete, zoom/pan preview, export to multi-page PDF or PNG/JPG/TIFF.
- **System Tray & Virtual Printer Hook**: Dedicated **Minimize to system tray on close** setting (with tray context menu and silent `--startup` mode) plus optional `"PrintPal"` virtual printer to intercept `Ctrl+P` from Edge/Word/apps.
- **NSIS Installer (`PrintPal-Setup.exe`)**: Bilingual (Tiếng Việt / English) NSIS Modern UI 2 installer with component selection (Desktop, Start Menu, Taskbar, Start with Windows), custom install folder, LZMA solid compression, and built-in `Uninstall.exe`.

## Build Installer (`PrintPal-Setup.exe`)
Requires **.NET 9 SDK** and **NSIS 3.x** (`D:\Tools\NSIS\makensis.exe` or on `PATH`):
```powershell
dotnet restore HpM1132Studio.sln
.\build-setup.ps1
```
Output: `dist\PrintPal-Setup.exe`
