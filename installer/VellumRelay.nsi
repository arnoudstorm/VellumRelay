; SPDX-License-Identifier: GPL-3.0-or-later
Unicode true
Name "VellumRelay"
OutFile "release\VellumRelay-Setup-0.24.0-alpha.1-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\VellumRelay"
InstallDirRegKey HKCU "Software\VellumRelay\Install" "Path"
RequestExecutionLevel user
SetCompressor /SOLID zlib
VIProductVersion "0.24.0.0"
VIAddVersionKey "ProductName" "VellumRelay"
VIAddVersionKey "CompanyName" "arnoudstorm"
VIAddVersionKey "LegalCopyright" "Copyright (C) 2026 arnoudstorm and VellumRelay contributors"
VIAddVersionKey "FileDescription" "VellumRelay Windows x64 setup"
VIAddVersionKey "FileVersion" "0.24.0-alpha.1"

!include "x64.nsh"
!include "MUI2.nsh"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "VellumRelay requires a Windows x64 system." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "out\VellumRelay.exe"
  File "out\RelaySupervisor.exe"
  File "out\RelayFixture.exe"
  File "LICENSE"
  File "LICENSE-EXCEPTION.md"
  File "THIRD_PARTY_NOTICES.md"
  SetOutPath "$INSTDIR\licenses"
  File "licenses\NSIS-COPYING.txt"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\VellumRelay"
  CreateShortCut "$SMPROGRAMS\VellumRelay\VellumRelay.lnk" "$INSTDIR\VellumRelay.exe"
  WriteRegStr HKCU "Software\VellumRelay\Install" "Path" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "DisplayName" "VellumRelay"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "Publisher" "arnoudstorm"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "DisplayVersion" "0.24.0-alpha.1"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "DisplayIcon" "$INSTDIR\VellumRelay.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay" "NoModify" 1
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$SMPROGRAMS\VellumRelay\VellumRelay.lnk"
  RMDir "$SMPROGRAMS\VellumRelay"
  Delete "$INSTDIR\VellumRelay.exe"
  Delete "$INSTDIR\RelaySupervisor.exe"
  Delete "$INSTDIR\RelayFixture.exe"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\LICENSE-EXCEPTION.md"
  Delete "$INSTDIR\THIRD_PARTY_NOTICES.md"
  Delete "$INSTDIR\licenses\NSIS-COPYING.txt"
  RMDir "$INSTDIR\licenses"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "Software\VellumRelay\Install"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VellumRelay"
SectionEnd
