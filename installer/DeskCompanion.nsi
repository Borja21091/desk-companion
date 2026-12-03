; Desk Companion installer (NSIS 3, Unicode).
;
; Per-user install: needs NO administrator rights. Installs to %LOCALAPPDATA%\Programs, writes only to HKCU, and puts
; shortcuts in the current user's Start menu / desktop.
;
; The app updates itself by running this installer as `DeskCompanion-Setup-x.y.z.exe /S /UPDATE`: silent, it waits for
; the app to quit, keeps the earlier desktop-shortcut choice, and starts the app again when done.
;
; The native DLLs stay next to the exe instead of being unpacked into %TEMP% when the app starts, because managed PCs
; often block code that runs from %TEMP% or from Downloads.
;
; Build (tools/publish.sh does this on Linux): after a Windows publish into publish/win-x64-setup,
;   makensis -DVERSION=0.2.0 -DVERSION_NUM=0.2.0.0 -DPUBLISHDIR=publish/win-x64-setup -DOUTFILE=dist/DeskCompanion-Setup-0.2.0.exe installer/DeskCompanion.nsi

Unicode true
SetCompressor /SOLID lzma

!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef VERSION_NUM
  !define VERSION_NUM "0.0.0.0"
!endif
!ifndef PUBLISHDIR
  !define PUBLISHDIR "..\publish\win-x64-setup"
!endif
!ifndef APPICON
  !define APPICON "..\src\DeskCompanion\Assets\app.ico"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\dist\DeskCompanion-Setup-${VERSION}.exe"
!endif

!define APPNAME "Desk Companion"
!define EXENAME "DeskCompanion.exe"
; Shortcut icon as its own file, so Windows does not keep an icon it cached for an older exe at the same path.
!define ICONNAME "DeskCompanion.ico"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\DeskCompanion"
!define APPKEY "Software\DeskCompanion"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APPNAME}"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\${APPNAME}"
InstallDirRegKey HKCU "${APPKEY}" "InstallDir"
RequestExecutionLevel user
BrandingText "${APPNAME} ${VERSION}"

VIProductVersion "${VERSION_NUM}"
VIAddVersionKey "ProductName" "${APPNAME}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION_NUM}"
VIAddVersionKey "FileDescription" "${APPNAME} installer"
VIAddVersionKey "LegalCopyright" "Desk Companion"

!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include Sections.nsh

; 1 when started by the app's updater (/UPDATE).
Var IsUpdate

!define MUI_ICON "${APPICON}"
!define MUI_UNICON "${APPICON}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXENAME}"
!define MUI_FINISHPAGE_RUN_TEXT "Start ${APPNAME}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Section "${APPNAME} (required)" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"

  ; The updater starts this installer and then quits: wait (up to a minute) until the exe can be replaced.
  ${If} ${FileExists} "$INSTDIR\${EXENAME}"
    StrCpy $R2 0
    ${Do}
      ClearErrors
      FileOpen $R3 "$INSTDIR\${EXENAME}" a
      ${IfNot} ${Errors}
        FileClose $R3
        ${Break}
      ${EndIf}
      IntOp $R2 $R2 + 1
      ${If} $R2 >= 120
        ${Break}
      ${EndIf}
      ; A copy that is still running (not an update) is closed; it is a single instance.
      ${If} $IsUpdate != 1
      ${AndIf} $R2 == 4
        nsExec::Exec 'taskkill /F /IM "${EXENAME}"'
        Pop $R0
      ${EndIf}
      Sleep 500
    ${Loop}
  ${EndIf}

  File "${PUBLISHDIR}\${EXENAME}"
  File "${PUBLISHDIR}\*.dll"
  File "/oname=${ICONNAME}" "${APPICON}"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateShortcut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\${EXENAME}" "" "$INSTDIR\${ICONNAME}" 0

  WriteRegStr HKCU "${APPKEY}" "InstallDir" "$INSTDIR"
  ; Remembered so a silent update does not add a desktop shortcut the user did not want.
  WriteRegStr HKCU "${APPKEY}" "DesktopShortcut" "0"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${ICONNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
SectionEnd

Section "Desktop shortcut" SecDesktop
  WriteRegStr HKCU "${APPKEY}" "DesktopShortcut" "1"
  CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\${EXENAME}" "" "$INSTDIR\${ICONNAME}" 0
SectionEnd

Function .onInit
  StrCpy $IsUpdate 0
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    StrCpy $IsUpdate 1
  ${EndIf}
  ; Silent install: keep the desktop-shortcut choice of the first install.
  ${If} ${Silent}
    ReadRegStr $R1 HKCU "${APPKEY}" "DesktopShortcut"
    ${If} $R1 == "0"
      !insertmacro UnselectSection ${SecDesktop}
    ${EndIf}
  ${EndIf}
FunctionEnd

Function .onInstSuccess
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
  ; The finish page (with "Start Desk Companion") is not shown in a silent install: start the app after an update.
  ${If} $IsUpdate == 1
    Exec '"$INSTDIR\${EXENAME}"'
  ${EndIf}
FunctionEnd

LangString DESC_SecApp ${LANG_ENGLISH} "The application (installed for the current user only; no administrator rights needed)."
LangString DESC_SecDesktop ${LANG_ENGLISH} "Add a shortcut to the desktop."
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} $(DESC_SecApp)
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} $(DESC_SecDesktop)
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  nsExec::Exec 'taskkill /F /IM "${EXENAME}"'
  Pop $R0
  Sleep 500
  Delete "$INSTDIR\${EXENAME}"
  Delete "$INSTDIR\*.dll"
  Delete "$INSTDIR\${ICONNAME}"
  Delete "$INSTDIR\Uninstall.exe"
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  Delete "$DESKTOP\${APPNAME}.lnk"
  RMDir "$INSTDIR"
  ; Start with the computer was set by the app itself.
  DeleteRegValue HKCU "${RUNKEY}" "DeskCompanion"
  ; Settings and statistics in %AppData%\DeskCompanion stay, so that a reinstall finds the companions again.
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "${APPKEY}"
SectionEnd
