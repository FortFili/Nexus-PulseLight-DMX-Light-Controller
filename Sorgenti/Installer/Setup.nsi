Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!ifndef PAYLOAD
!define PAYLOAD "..\BUILD\PulseLight-NEXUS"
!endif
Name "PulseLight + NEXUS 2.4.4"
OutFile "PulseLight_NEXUS_2.4.4_Setup_x64.exe"
InstallDir "$LOCALAPPDATA\Programs\PulseLight-NEXUS-2.4.4"
RequestExecutionLevel user
SetCompressor zlib
CRCCheck force
ShowInstDetails show
VIProductVersion "2.4.4.0"
VIAddVersionKey "ProductName" "PulseLight + NEXUS"
VIAddVersionKey "FileDescription" "Installazione PulseLight + NEXUS x64"
VIAddVersionKey "LegalCopyright" "ChristianMesiano"
VIAddVersionKey "FileVersion" "2.4.4"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PulseLightNexus244"
!define MUI_ICON "..\PulseLight\Assets\PulseLight.ico"
!define MUI_WELCOMEPAGE_TITLE "PulseLight + NEXUS 2.4.4"
!define MUI_WELCOMEPAGE_TEXT "Chiudi PulseLight prima di continuare. Il programma viene installato per il tuo utente, in una cartella separata. Il runtime .NET è incluso.$\r$\n$\r$\nShow e preferenze esistenti sono condivisi. Il firmware degli ESP resta invariato. Al termine viene verificata l'interfaccia senza collegare i dispositivi."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\LEGGIMI.txt"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Apri la guida alla prima configurazione"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Italian"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "È richiesto Windows a 64 bit."
    Abort
  ${EndIf}
  System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "PulseLight.Studio") p.r0'
  StrCmp $0 0 closed
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_ICONSTOP "Chiudi PulseLight e riprova."
    Abort
  closed:
FunctionEnd

Section "PulseLight"
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /r /x "*.pdb" "${PAYLOAD}\*.*"
  File "LEGGIMI.txt"
  File "..\CONFIGURA-ANALISI.ps1"
  WriteUninstaller "$INSTDIR\Disinstalla.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "PulseLight + NEXUS 2.4.4"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "2.4.4"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\PulseLight.exe"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Disinstalla.exe"'
  DetailPrint "Verifica dell'interfaccia senza hardware..."
  Delete "$INSTDIR\UI-SMOKE.log"
  System::Call 'kernel32::SetEnvironmentVariableW(w "PULSELIGHT_UI_SMOKE", w "1") i.r1'
  StrCmp $1 0 failed
  nsExec::ExecToStack /TIMEOUT=60000 '"$INSTDIR\PulseLight.exe" --smoke-ui'
  Pop $0
  Pop $1
  System::Call 'kernel32::SetEnvironmentVariableW(w "PULSELIGHT_UI_SMOKE", p 0)'
  StrCmp $0 0 0 failed
  ClearErrors
  FileOpen $0 "$INSTDIR\UI-SMOKE.log" r
  IfErrors failed
  FileRead $0 $1
  FileClose $0
  StrCmp $1 "OK" passed failed
  failed:
    MessageBox MB_ICONSTOP "Test interfaccia fallito. Consulta UI-SMOKE.trace.log e UI-SMOKE.log in $INSTDIR. Restano disponibili la diagnosi e la disinstallazione."
    SetErrorLevel 1
    Abort
  passed:
  ; Keep the original settings when new shortcut names are first introduced.
  IfFileExists "$LOCALAPPDATA\PulseLight\show.json" 0 prefs
  IfFileExists "$LOCALAPPDATA\PulseLight\prima-2.4.4\show.json" prefs 0
  CreateDirectory "$LOCALAPPDATA\PulseLight\prima-2.4.4"
  CopyFiles /SILENT "$LOCALAPPDATA\PulseLight\show.json" "$LOCALAPPDATA\PulseLight\prima-2.4.4"
  prefs:
  IfFileExists "$LOCALAPPDATA\PulseLight\director-settings.json" 0 ready
  IfFileExists "$LOCALAPPDATA\PulseLight\prima-2.4.4\director-settings.json" ready 0
  CreateDirectory "$LOCALAPPDATA\PulseLight\prima-2.4.4"
  CopyFiles /SILENT "$LOCALAPPDATA\PulseLight\director-settings.json" "$LOCALAPPDATA\PulseLight\prima-2.4.4"
  ready:
  CreateShortcut "$DESKTOP\PulseLight + NEXUS 2.4.4.lnk" "$INSTDIR\PulseLight.exe"
  CreateShortcut "$SMPROGRAMS\PulseLight + NEXUS 2.4.4.lnk" "$INSTDIR\PulseLight.exe"
  SearchPath $0 "ffmpeg.exe"
  StrCmp $0 "" 0 done
  MessageBox MB_YESNO|MB_DEFBUTTON2 "FFmpeg non è nel PATH. Serve per preparare i brani Pulse. Vuoi installarlo tramite WinGet? Puoi usare la regia digitale anche senza FFmpeg." /SD IDNO IDNO done
  SearchPath $0 "winget.exe"
  StrCmp $0 "" noff
  ClearErrors
  ExecWait '"$0" install --id Gyan.FFmpeg --exact --source winget --accept-source-agreements --accept-package-agreements' $1
  IfErrors noff
  StrCmp $1 0 done
  noff:
  MessageBox MB_ICONINFORMATION "FFmpeg non installato. Consulta LEGGIMI.txt per configurarlo."
  done:
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "PulseLight.Studio") p.r0'
  StrCmp $0 0 free
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_ICONSTOP "Chiudi PulseLight e riprova."
    Abort
  free:
  Delete "$DESKTOP\PulseLight + NEXUS 2.4.4.lnk"
  Delete "$SMPROGRAMS\PulseLight + NEXUS 2.4.4.lnk"
  DeleteRegKey HKCU "${KEY}"
  !include "Files.nsh"
  Delete "$INSTDIR\LEGGIMI.txt"
  Delete "$INSTDIR\CONFIGURA-ANALISI.ps1"
  Delete "$INSTDIR\UI-SMOKE.log"
  Delete "$INSTDIR\UI-SMOKE.trace.log"
  Delete "$INSTDIR\Disinstalla.exe"
  RMDir "$INSTDIR"
SectionEnd
