Unicode true
RequestExecutionLevel user
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\LumaCast"
Name "LumaCast"
OutFile "LumaCast-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\LumaCast"
Caption "Установка LumaCast"
UninstallCaption "Удаление LumaCast"
BrandingText "LumaCast 1.3   ·   Windows x64"
SetCompressor zlib

VIProductVersion "1.3.0.0"
VIAddVersionKey "ProductName" "LumaCast"
VIAddVersionKey "FileDescription" "Установщик LumaCast"
VIAddVersionKey "FileVersion" "1.3.0"
VIAddVersionKey "ProductVersion" "1.3.0"
VIAddVersionKey "LegalCopyright" "LumaCast — GPLv3"
!define MUI_ICON "LumaCast.ico"
!define MUI_UNICON "LumaCast.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP ".work\setup\welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP ".work\setup\header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP ".work\setup\header.bmp"
!define MUI_HEADERIMAGE_RIGHT
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Установка LumaCast"
!define MUI_WELCOMEPAGE_TEXT "Показывайте экран iPhone или Android на компьютере. Подключайтесь по Wi-Fi или используйте USB для Android.$\r$\n$\r$\nВыберите папку на следующем шаге. Программа установится для текущего пользователя.$\r$\n$\r$\nЯрлык появится в меню «Пуск». Настройки брандмауэра не изменятся."
!insertmacro MUI_PAGE_WELCOME
!define MUI_DIRECTORYPAGE_TEXT_TOP "Выберите папку для LumaCast. Чтобы обновить приложение на месте, оставьте прежний путь. Для переноса мастер предложит удалить старую версию."
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE ValidateInstallFolder
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "LumaCast установлен"
!define MUI_FINISHPAGE_TEXT "Запустите LumaCast и выберите вкладку iPhone или Android.$\r$\n$\r$\nДля iPhone используйте «Повтор экрана». Для Android выберите подключение по Wi-Fi или USB и следуйте подсказкам."
!define MUI_FINISHPAGE_RUN "$INSTDIR\LumaCast.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить LumaCast"
!define MUI_FINISHPAGE_SHOWREADME
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Создать ярлык на рабочем столе"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION DesktopIcon
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

!macro CheckRunning
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\LumaCastAirPlayOne") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_ICONEXCLAMATION|MB_OK "Закройте LumaCast и повторите попытку. Трансляция не будет прервана автоматически." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
!macroend

Function .onInit
  SetShellVarContext current
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP|MB_OK "Для LumaCast нужна Windows 10 или 11 x64." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 528040
    MessageBox MB_ICONSTOP|MB_OK "Установите .NET Framework 4.8 через Центр обновления Windows и запустите установку ещё раз." /SD IDOK
    Abort
  ${EndIf}
  !insertmacro CheckRunning
  ReadRegStr $0 HKCU "${APPKEY}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
FunctionEnd

Function ValidateInstallFolder
  ReadRegStr $0 HKCU "${APPKEY}" "InstallLocation"
  ${If} $0 != $INSTDIR
  ${AndIf} ${FileExists} "$INSTDIR\*.*"
    MessageBox MB_ICONEXCLAMATION|MB_OK "Папка $INSTDIR уже занята. Выберите пустую папку." /SD IDOK
    Abort
  ${EndIf}
  ${If} $0 != ""
  ${AndIf} $0 != $INSTDIR
    MessageBox MB_ICONQUESTION|MB_YESNO|MB_DEFBUTTON2 "LumaCast уже установлен в $0. Чтобы сменить папку, нужно удалить старую версию. Открыть мастер удаления?" /SD IDNO IDYES move_ok
    Abort
    move_ok:
    ExecWait '"$0\Uninstall.exe"'
    ReadRegStr $1 HKCU "${APPKEY}" "InstallLocation"
    ${If} $1 != ""
      MessageBox MB_ICONINFORMATION|MB_OK "Завершите удаление старой версии и нажмите «Установить» ещё раз." /SD IDOK
      Abort
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  !insertmacro CheckRunning
  ReadRegStr $0 HKCU "${APPKEY}" "InstallLocation"
  ${If} $0 != $INSTDIR
    MessageBox MB_ICONSTOP|MB_OK "Папка не совпадает с зарегистрированной папкой приложения." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Function DesktopIcon
  ${IfNot} ${FileExists} "$DESKTOP\LumaCast.lnk"
    SetOutPath "$INSTDIR"
    ClearErrors
    CreateShortcut "$DESKTOP\LumaCast.lnk" "$INSTDIR\LumaCast.exe"
    ${IfNot} ${Errors}
      WriteRegDWORD HKCU "${APPKEY}" "DesktopShortcut" 1
    ${EndIf}
  ${EndIf}
FunctionEnd

Section "LumaCast"
  Call ValidateInstallFolder
  SetRegView 64
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File ".work\setup\LumaCast.exe"
  File /oname=Справка.txt "Установка.txt"
  File /oname=LICENSE.txt ".work\UxPlay-1.73.7\LICENSE"
  File ".work\dependencies.rtf"
  !include ".work\setup\payload.nsh"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${APPKEY}" "DisplayName" "LumaCast"
  WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "1.3.0"
  WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\LumaCast.exe,0"
  WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${APPKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $1 $2 $3
  WriteRegDWORD HKCU "${APPKEY}" "EstimatedSize" "$1"
  ${IfNot} ${FileExists} "$SMPROGRAMS\LumaCast.lnk"
    ClearErrors
    CreateShortCut "$SMPROGRAMS\LumaCast.lnk" "$INSTDIR\LumaCast.exe"
    ${IfNot} ${Errors}
      WriteRegDWORD HKCU "${APPKEY}" "StartShortcut" 1
    ${EndIf}
  ${EndIf}
SectionEnd

Section "Uninstall"
  SetRegView 64
  SetShellVarContext current
  ReadRegDWORD $0 HKCU "${APPKEY}" "DesktopShortcut"
  ${If} $0 == 1
    Delete "$DESKTOP\LumaCast.lnk"
  ${EndIf}
  ReadRegDWORD $0 HKCU "${APPKEY}" "StartShortcut"
  ${If} $0 == 1
    Delete "$SMPROGRAMS\LumaCast.lnk"
  ${EndIf}
  !include ".work\setup\remove.nsh"
  RMDir "$INSTDIR\Engine\Android"
  RMDir "$INSTDIR\Engine\lib\gstreamer-1.0"
  RMDir "$INSTDIR\Engine\lib"
  RMDir "$INSTDIR\Engine"
  Delete "$INSTDIR\plugins-Engine.bin"
  Delete "$INSTDIR\LumaCast.exe"
  Delete "$INSTDIR\Справка.txt"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\dependencies.rtf"
  Delete "$INSTDIR\Uninstall.exe"
  DeleteRegKey HKCU "${APPKEY}"
  RMDir "$INSTDIR"
SectionEnd
