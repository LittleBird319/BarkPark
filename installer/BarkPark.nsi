; Bark Park installer.
; Installs just for the current user (no administrator prompt) into AppData\Local\Programs\Bark Park.
; Never touches the sign-in or settings, on install, update or uninstall.
; Quiet update mode, used by Bark Park's updater:  "Bark Park Setup x.exe" /S /UPDATE
;   waits for Bark Park to close, installs, and opens Bark Park again.

Unicode true
!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef BUILD
  !define BUILD "../build"
!endif

!define APP "Bark Park"
!define EXE "Bark Park.exe"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\BarkPark"

!ifdef ICON
  Icon "${ICON}"
  UninstallIcon "${ICON}"
!endif

Name "${APP}"
OutFile "${OUTDIR}/Bark Park Setup ${VERSION}.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\${APP}"
InstallDirRegKey HKCU "Software\${APP}" "InstallDir"
SetCompressor /SOLID lzma
BrandingText "${APP} ${VERSION}"
VIProductVersion "${VERSION}.0.0"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "${APP} installer"
VIAddVersionKey "LegalCopyright" "${APP}"

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"

Var IsUpdate

!define MUI_ABORTWARNING
!define MUI_ABORTWARNING_TEXT "Stop installing Bark Park? Nothing has been changed yet."

!define MUI_WELCOMEPAGE_TITLE "Welcome to Bark Park ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "This installs Bark Park for you on this computer. It doesn't need administrator permission.$\r$\n$\r$\nInstalling, updating or uninstalling Bark Park never signs you out or changes your settings.$\r$\n$\r$\nPress Next to continue."
!insertmacro MUI_PAGE_WELCOME

!define MUI_DIRECTORYPAGE_TEXT_TOP "Bark Park will be installed in this folder. The suggested folder is fine for most people."
!insertmacro MUI_PAGE_DIRECTORY

!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "Bark Park is installed"
!define MUI_FINISHPAGE_TEXT "Bark Park is in your Start menu. To remove it later, use Installed apps in Windows Settings; your sign-in and settings are kept."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Open Bark Park now"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Add a Bark Park shortcut on the desktop"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION MakeDesktopShortcut
!insertmacro MUI_PAGE_FINISH

!define MUI_UNCONFIRMPAGE_TEXT_TOP "This removes the Bark Park program and its shortcuts. Your sign-in and settings are not removed. To forget your sign-in, choose Sign out in Bark Park first."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Function .onInit
  StrCpy $IsUpdate "0"
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    StrCpy $IsUpdate "1"
  ${EndIf}
  ; An update installs where Bark Park already is.
  ReadRegStr $R2 HKCU "Software\${APP}" "InstallDir"
  ${If} $R2 != ""
    StrCpy $INSTDIR $R2
  ${EndIf}
FunctionEnd

; Waits until Bark Park is closed, so its program file can be replaced.
Function WaitForAppToClose
  IfFileExists "$INSTDIR\${EXE}" 0 done
  StrCpy $R5 0
  loop:
    ClearErrors
    FileOpen $R4 "$INSTDIR\${EXE}" a
    ${IfNot} ${Errors}
      FileClose $R4
      Goto done
    ${EndIf}
    ${If} $IsUpdate == "1"
      IntOp $R5 $R5 + 1
      ${If} $R5 > 60
        Abort
      ${EndIf}
      Sleep 500
      Goto loop
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "Bark Park is open. Please close it, then choose Retry." IDRETRY loop
    Abort
  done:
FunctionEnd

Section "Bark Park" Main
  SectionIn RO
  Call WaitForAppToClose
  SetOutPath "$INSTDIR"
  File "${BUILD}/${EXE}"
  File "${BUILD}/${EXE}.config"
  File "${BUILD}/../help/Bark Park Help.html"
  File "${BUILD}/../lib/*.dll"
  File "/oname=Other software notices.txt" "${BUILD}/../lib/NOTICE.txt"
  File "/oname=README.txt" "${BUILD}/../README.md"
  SetOutPath "$INSTDIR\sounds"
  File "${BUILD}/../sounds/*.wav"
  File "${BUILD}/../sounds/CREDITS.txt"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall Bark Park.exe"

  CreateShortCut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "A Mastodon client for everyone."

  WriteRegStr HKCU "Software\${APP}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APP}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall Bark Park.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall Bark Park.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $R0 $R1 $R2
  IntFmt $R0 "0x%08X" $R0
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" "$R0"
SectionEnd

Function MakeDesktopShortcut
  CreateShortCut "$DESKTOP\${APP}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "A Mastodon client for everyone."
FunctionEnd

Function .onInstSuccess
  ; After a quiet update, open Bark Park again.
  ${If} $IsUpdate == "1"
    Exec '"$INSTDIR\${EXE}"'
  ${EndIf}
FunctionEnd

Section "Uninstall"
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\${EXE}.config"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\Bark Park Help.html"
  Delete "$INSTDIR\Other software notices.txt"
  Delete "$INSTDIR\IndexRange.dll"
  Delete "$INSTDIR\Microsoft.Bcl.AsyncInterfaces.dll"
  Delete "$INSTDIR\System.Buffers.dll"
  Delete "$INSTDIR\System.Collections.Immutable.dll"
  Delete "$INSTDIR\System.Memory.dll"
  Delete "$INSTDIR\System.Numerics.Vectors.dll"
  Delete "$INSTDIR\System.Runtime.CompilerServices.Unsafe.dll"
  Delete "$INSTDIR\System.Text.Encodings.Web.dll"
  Delete "$INSTDIR\System.Text.Json.dll"
  Delete "$INSTDIR\System.Threading.Tasks.Extensions.dll"
  Delete "$INSTDIR\System.ValueTuple.dll"
  Delete "$INSTDIR\WTelegramClient.dll"
  Delete "$INSTDIR\Concentus.dll"
  Delete "$INSTDIR\Concentus.Oggfile.dll"
  Delete "$INSTDIR\NLayer.dll"
  Delete "$INSTDIR\nvdaControllerClient32.dll"
  Delete "$INSTDIR\nvdaControllerClient64.dll"
  Delete "$INSTDIR\sounds\boost.wav"
  Delete "$INSTDIR\sounds\startup.wav"
  Delete "$INSTDIR\sounds\mention.wav"
  Delete "$INSTDIR\sounds\message.wav"
  Delete "$INSTDIR\sounds\error.wav"
  Delete "$INSTDIR\sounds\favorite.wav"
  Delete "$INSTDIR\sounds\newpost.wav"
  Delete "$INSTDIR\sounds\open.wav"
  Delete "$INSTDIR\sounds\dismiss.wav"
  Delete "$INSTDIR\sounds\update.wav"
  Delete "$INSTDIR\sounds\sent.wav"
  Delete "$INSTDIR\sounds\notification.wav"
  Delete "$INSTDIR\sounds\picture.wav"
  Delete "$INSTDIR\sounds\audio.wav"
  Delete "$INSTDIR\sounds\video.wav"
  Delete "$INSTDIR\sounds\voice.wav"
  Delete "$INSTDIR\sounds\tgmessage.wav"
  Delete "$INSTDIR\sounds\tggroup.wav"
  Delete "$INSTDIR\sounds\tgmention.wav"
  Delete "$INSTDIR\sounds\tgsent.wav"
  Delete "$INSTDIR\sounds\tgmedia.wav"
  Delete "$INSTDIR\sounds\tgreaction.wav"
  Delete "$INSTDIR\sounds\CREDITS.txt"
  RMDir "$INSTDIR\sounds"
  Delete "$INSTDIR\Uninstall Bark Park.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${APP}.lnk"
  Delete "$DESKTOP\${APP}.lnk"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\${APP}"
  ; Starting with Windows, if it was turned on in Options.
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${APP}"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run" "${APP}"
SectionEnd
