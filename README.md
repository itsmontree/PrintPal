# PrintPal

WinUI 3 print & scan studio built for Windows 11 (designed around **HP LaserJet M1132 MFP**, compatible with any Windows printer and TWAIN/WIA scanner).

## Features
- **Streaming Print Engine**: Immediate print mode (stream pages while rendering), custom margins & 2-up gap, page range, odd/even side filtering, copy grouping, and out-of-paper checkpoint recovery.
- **Manual Duplex & Booklet**: 1-up, 2-up, Manual Duplex (face-down HP M1132 reverse Pass 2), and Saddle-Stitch Booklet with interactive zoomable + mouse-drag sheet preview.
- **Color & High-DPI Scanning**: 32-bit TWAIN worker (`24-bit Color`, Grayscale, B&W) + WinRT WIA fallback, multi-page reorder/rotate/delete, zoom/pan preview, export to multi-page PDF or PNG/JPG/TIFF.
- **Virtual Printer Hook**: Optional `"PrintPal"` virtual printer to intercept `Ctrl+P` from Edge/Word/apps directly into PrintPal.
- **PrintPal-Setup.exe**: Bilingual (Tiếng Việt / English) single-file installer with custom install path, Desktop/Start Menu/Taskbar shortcuts, Start with Windows toggle, and built-in `Uninstall.exe`.

## Build Installer (`PrintPal-Setup.exe`)
```powershell
dotnet restore HpM1132Studio.sln
dotnet restore PrintPal.Installer\PrintPal.Installer.csproj
.\build-setup.ps1
```
Output: `dist\PrintPal-Setup.exe`
