; PrintPal NSIS Installer (Modern UI 2)
Unicode True
ManifestDPIAware true
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "LogicLib.nsh"

!define APP_NAME "PrintPal"
!define APP_VERSION "1.0.0"
!define APP_PUBLISHER "itsmontree"
!define APP_EXE "PrintPal.exe"
!define UNINSTALL_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_NAME}"
!define RUN_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "..\dist\PrintPal-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\${APP_NAME}"
InstallDirRegKey HKCU "${UNINSTALL_REG_KEY}" "InstallLocation"
RequestExecutionLevel user
ShowInstDetails show
ShowUninstDetails show

VIProductVersion "1.0.0.0"
VIAddVersionKey "ProductName" "PrintPal"
VIAddVersionKey "CompanyName" "itsmontree"
VIAddVersionKey "FileDescription" "PrintPal Setup"
VIAddVersionKey "FileVersion" "1.0.0.0"

; Modern UI 2 Configuration (qBittorrent-style)
!define MUI_ABORTWARNING
!define MUI_ICON "..\HpM1132Studio\Assets\PrintPal.ico"
!define MUI_UNICON "..\HpM1132Studio\Assets\PrintPal.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "wizard-header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "wizard-side.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "wizard-side.bmp"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_WELCOMEPAGE_TEXT "$(WELCOME_TEXT)"

; Installer Pages
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

; Uninstaller Pages
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

; Languages
!insertmacro MUI_LANGUAGE "Vietnamese"
!insertmacro MUI_LANGUAGE "English"

; Localized Strings
LangString SEC_CORE_NAME ${LANG_VIETNAMESE} "PrintPal (Bắt buộc)"
LangString SEC_CORE_NAME ${LANG_ENGLISH} "PrintPal (Required)"
LangString SEC_CORE_DESC ${LANG_VIETNAMESE} "Các tệp chương trình chính của PrintPal và trình gỡ cài đặt."
LangString SEC_CORE_DESC ${LANG_ENGLISH} "Core PrintPal application files and uninstaller."

LangString SEC_DESKTOP_NAME ${LANG_VIETNAMESE} "Tạo biểu tượng trên Desktop"
LangString SEC_DESKTOP_NAME ${LANG_ENGLISH} "Create Desktop Shortcut"
LangString SEC_DESKTOP_DESC ${LANG_VIETNAMESE} "Thêm lối tắt PrintPal ra màn hình nền (Desktop)."
LangString SEC_DESKTOP_DESC ${LANG_ENGLISH} "Create a PrintPal shortcut on your Desktop."

LangString SEC_STARTMENU_NAME ${LANG_VIETNAMESE} "Thêm lối tắt vào Start Menu"
LangString SEC_STARTMENU_NAME ${LANG_ENGLISH} "Create Start Menu Shortcuts"
LangString SEC_STARTMENU_DESC ${LANG_VIETNAMESE} "Tạo thư mục PrintPal trong Start Menu kèm lối tắt gỡ cài đặt."
LangString SEC_STARTMENU_DESC ${LANG_ENGLISH} "Create a PrintPal folder with app and uninstall shortcuts in the Start Menu."

LangString SEC_TASKBAR_NAME ${LANG_VIETNAMESE} "Thêm lối tắt vào Taskbar"
LangString SEC_TASKBAR_NAME ${LANG_ENGLISH} "Add Taskbar Shortcut"
LangString SEC_TASKBAR_DESC ${LANG_VIETNAMESE} "Tạo lối tắt PrintPal trong thư mục Taskbar."
LangString SEC_TASKBAR_DESC ${LANG_ENGLISH} "Create a PrintPal shortcut in the Taskbar Quick Launch folder."

LangString SEC_STARTUP_NAME ${LANG_VIETNAMESE} "Khởi động cùng Windows"
LangString SEC_STARTUP_NAME ${LANG_ENGLISH} "Start with Windows"
LangString SEC_STARTUP_DESC ${LANG_VIETNAMESE} "Tự động chạy PrintPal ẩn xuống khay hệ thống khi đăng nhập Windows."
LangString SEC_STARTUP_DESC ${LANG_ENGLISH} "Automatically launch PrintPal minimized to the system tray on Windows sign-in."

LangString UNINSTALL_LINK_NAME ${LANG_VIETNAMESE} "Gỡ cài đặt PrintPal"
LangString UNINSTALL_LINK_NAME ${LANG_ENGLISH} "Uninstall PrintPal"

LangString WELCOME_TEXT ${LANG_VIETNAMESE} "Trình trợ lí sẽ hướng dẫn bạn cài đặt PrintPal ${APP_VERSION}.$\r$\n$\r$\nNhấn Tiếp để tiếp tục."
LangString WELCOME_TEXT ${LANG_ENGLISH} "Setup will guide you through the installation of PrintPal ${APP_VERSION}.$\r$\n$\r$\nClick Next to continue."

LangString BTN_BACK ${LANG_VIETNAMESE} "< &Quay lại"
LangString BTN_BACK ${LANG_ENGLISH} "< &Back"
LangString BTN_NEXT ${LANG_VIETNAMESE} "&Tiếp >"
LangString BTN_NEXT ${LANG_ENGLISH} "&Next >"
LangString BTN_CANCEL ${LANG_VIETNAMESE} "&Hủy"
LangString BTN_CANCEL ${LANG_ENGLISH} "&Cancel"
LangString BTN_CLOSE ${LANG_VIETNAMESE} "Đón&g"
LangString BTN_CLOSE ${LANG_ENGLISH} "&Close"
MiscButtonText "$(BTN_BACK)" "$(BTN_NEXT)" "$(BTN_CANCEL)" "$(BTN_CLOSE)"

Function .onInit
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Section "$(SEC_CORE_NAME)" SecCore
  SectionIn RO

  nsExec::ExecToStack 'taskkill /F /IM "${APP_EXE}"'
  Pop $0
  Pop $1

  SetOutPath "$INSTDIR"
  File /r "..\dist\publish\*.*"

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayIcon" "$INSTDIR\Assets\PrintPal.ico"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoRepair" 1

  ${If} $LANGUAGE == ${LANG_VIETNAMESE}
    StrCpy $R0 "vi-VN"
  ${Else}
    StrCpy $R0 "en-US"
  ${EndIf}

  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "Language" "$R0"
  CreateDirectory "$LOCALAPPDATA\HpM1132Studio"
  FileOpen $0 "$LOCALAPPDATA\HpM1132Studio\installer-lang.txt" w
  FileWrite $0 "$R0"
  FileClose $0
SectionEnd

Section "$(SEC_DESKTOP_NAME)" SecDesktop
  SetOutPath "$INSTDIR"
  CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\Assets\PrintPal.ico" 0
SectionEnd

Section "$(SEC_STARTMENU_NAME)" SecStartMenu
  SetOutPath "$INSTDIR"
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\Assets\PrintPal.ico" 0
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\$(UNINSTALL_LINK_NAME).lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\Assets\PrintPal.ico" 0
SectionEnd

Section /o "$(SEC_TASKBAR_NAME)" SecTaskbar
  SetOutPath "$INSTDIR"
  CreateDirectory "$APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
  CreateShortcut "$APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\Assets\PrintPal.ico" 0
SectionEnd

Section /o "$(SEC_STARTUP_NAME)" SecStartup
  WriteRegStr HKCU "${RUN_REG_KEY}" "${APP_NAME}" '"$INSTDIR\${APP_EXE}" --startup'
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecCore} "$(SEC_CORE_DESC)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(SEC_DESKTOP_DESC)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartMenu} "$(SEC_STARTMENU_DESC)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecTaskbar} "$(SEC_TASKBAR_DESC)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "$(SEC_STARTUP_DESC)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  nsExec::ExecToStack 'taskkill /F /IM "${APP_EXE}"'
  Pop $0
  Pop $1

  Delete "$DESKTOP\${APP_NAME}.lnk"
  RMDir /r "$SMPROGRAMS\${APP_NAME}"
  Delete "$APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\${APP_NAME}.lnk"

  DeleteRegValue HKCU "${RUN_REG_KEY}" "${APP_NAME}"
  DeleteRegKey HKCU "${UNINSTALL_REG_KEY}"

  Delete "$INSTDIR\Uninstall.exe"
  RMDir /r "$INSTDIR"
SectionEnd
