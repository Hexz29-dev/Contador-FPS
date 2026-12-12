; Instalador do Contador de FPS (NSIS 3, MUI2, Unicode).
; Compilar via build-installer.ps1 (passa /DVERSION, /DAPP_DIR, /DOUTFILE, /DAPP_SIZE_KB).
Unicode true

!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!ifndef APP_DIR
  !define APP_DIR "..\dist\installer-app"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\dist\Setup-ContadorFPS-${VERSION}.exe"
!endif
!ifndef APP_SIZE_KB
  !define APP_SIZE_KB 70000
!endif

!define APP_NAME "Contador de FPS"
!define APP_EXE "FpsCounter.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ContadorDeFPS"

!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"
!include "WordFunc.nsh"
!include "TextFunc.nsh"
!insertmacro WordFind
!insertmacro TrimNewLines

Name "${APP_NAME}"
OutFile "${OUTFILE}"
InstallDir "$PROGRAMFILES64\${APP_NAME}"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
ShowInstDetails show
ShowUninstDetails show

VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1046 "ProductName" "${APP_NAME}"
VIAddVersionKey /LANG=1046 "FileDescription" "Instalador do ${APP_NAME}"
VIAddVersionKey /LANG=1046 "LegalCopyright" "Contador de FPS"
VIAddVersionKey /LANG=1046 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1046 "ProductVersion" "${VERSION}"

!define MUI_ICON "..\src\FpsCounter\Assets\app.ico"
!define MUI_UNICON "..\src\FpsCounter\Assets\app.ico"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o ${APP_NAME} agora"
!define MUI_FINISHPAGE_RUN_FUNCTION LaunchApp
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "PortugueseBR"

Function LaunchApp
  Exec '"$INSTDIR\${APP_EXE}"'
FunctionEnd

Section "${APP_NAME}" SecMain
  SectionIn RO
  SetRegView 64
  SetShellVarContext all

  ; Atualizacao por cima: fecha o app se estiver rodando.
  DetailPrint "Fechando o ${APP_NAME}, se estiver aberto..."
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM "${APP_EXE}" /F'
  Pop $0
  Sleep 1000

  ; Remove a tarefa e o atalho antigos; as secoes opcionais recriam o que foi escolhido.
  nsExec::ExecToLog '"$SYSDIR\schtasks.exe" /Delete /TN "${APP_NAME}" /F'
  Pop $0
  Delete "$DESKTOP\${APP_NAME}.lnk"

  ; Atualizacao: apaga arquivos da versao anterior listados em Instalados.txt (so caminhos relativos seguros).
  Call CleanOldFiles

  ; Lista gerada pelo build-installer.ps1: SetOutPath/File de cada arquivo e gravacao de Instalados.txt.
  SetOutPath "$INSTDIR"
  FileOpen $9 "$INSTDIR\Instalados.txt" w
  !include "generated\files-install.nsh"
  FileClose $9
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"

  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0

  WriteRegStr HKLM "Software\ContadorDeFPS" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKLM "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr HKLM "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\Desinstalar.exe" /S'
  WriteRegStr HKLM "${UNINST_KEY}" "Publisher" "${APP_NAME}"
  WriteRegDWORD HKLM "${UNINST_KEY}" "EstimatedSize" ${APP_SIZE_KB}
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoRepair" 1
  WriteRegDWORD HKLM "Software\ContadorDeFPS" "Desktop" 0
  WriteRegDWORD HKLM "Software\ContadorDeFPS" "Startup" 0
SectionEnd

Section "Atalho na Área de Trabalho" SecDesktop
  SetShellVarContext all
  CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  WriteRegDWORD HKLM "Software\ContadorDeFPS" "Desktop" 1
SectionEnd

Section "Iniciar com o Windows" SecStartup
  SetRegView 64
  ; Por seguranca, a tarefa elevada so e criada se o programa estiver em Arquivos de Programas.
  StrLen $1 "$PROGRAMFILES64\"
  StrCpy $2 "$INSTDIR" $1
  ${If} "$2" != "$PROGRAMFILES64\"
    MessageBox MB_OK|MB_ICONEXCLAMATION "A opção 'Iniciar com o Windows' só é permitida quando o programa é instalado em Arquivos de Programas, por segurança. Ela será desativada." /SD IDOK
    Goto startup_done
  ${EndIf}
  ; Tarefa agendada elevada (sem UAC a cada login); detalhes em register-task.ps1.
  InitPluginsDir
  File "/oname=$PLUGINSDIR\register-task.ps1" "register-task.ps1"
  ${DisableX64FSRedirection}
  nsExec::ExecToLog '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$PLUGINSDIR\register-task.ps1" -Exe "$INSTDIR\${APP_EXE}"'
  Pop $0
  ${EnableX64FSRedirection}
  ${If} $0 != 0
    DetailPrint "Não foi possível criar a tarefa de inicialização (código $0)."
    MessageBox MB_OK|MB_ICONEXCLAMATION "Não foi possível configurar o início com o Windows. O programa foi instalado normalmente." /SD IDOK
  ${Else}
    WriteRegDWORD HKLM "Software\ContadorDeFPS" "Startup" 1
  ${EndIf}
  startup_done:
SectionEnd

Function CleanOldFiles
  ClearErrors
  FileOpen $0 "$INSTDIR\Instalados.txt" r
  ${If} ${Errors}
    Return
  ${EndIf}
  loop:
    FileRead $0 $1
    ${If} ${Errors}
      Goto done
    ${EndIf}
    ${TrimNewLines} "$1" $1
    ${If} $1 == ""
      Goto loop
    ${EndIf}
    StrCpy $2 $1 1
    StrCpy $3 $1 1 1
    ${If} $2 == "\"
    ${OrIf} $3 == ":"
      Goto loop
    ${EndIf}
    ${WordFind} "$1" ".." "E+1" $4
    ${If} ${Errors}
      ClearErrors
      Delete "$INSTDIR\$1"
    ${EndIf}
    Goto loop
  done:
  FileClose $0
FunctionEnd

Function .onInit
  SetRegView 64
  ReadRegStr $0 HKLM "Software\ContadorDeFPS" "InstallDir"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
    ; Atualizacao: mantem as escolhas da instalacao anterior.
    ClearErrors
    ReadRegDWORD $1 HKLM "Software\ContadorDeFPS" "Desktop"
    ${IfNot} ${Errors}
    ${AndIf} $1 = 0
      !insertmacro UnselectSection ${SecDesktop}
    ${EndIf}
    ClearErrors
    ReadRegDWORD $1 HKLM "Software\ContadorDeFPS" "Startup"
    ${IfNot} ${Errors}
    ${AndIf} $1 = 0
      !insertmacro UnselectSection ${SecStartup}
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "O programa e o atalho no Menu Iniciar."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Cria um atalho na Área de Trabalho."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "Abre o ${APP_NAME} automaticamente ao entrar no Windows, sem pedir permissão de administrador."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  SetRegView 64
  SetShellVarContext all

  DetailPrint "Fechando o ${APP_NAME}, se estiver aberto..."
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM "${APP_EXE}" /F'
  Pop $0
  Sleep 1000

  nsExec::ExecToLog '"$SYSDIR\schtasks.exe" /Delete /TN "${APP_NAME}" /F'
  Pop $0

  ; Lista gerada pelo build-installer.ps1: Delete de cada arquivo instalado e RMDir (nao recursivo) das subpastas.
  !include "generated\files-uninstall.nsh"
  Delete "$INSTDIR\Instalados.txt"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  Delete "$DESKTOP\${APP_NAME}.lnk"

  DeleteRegKey HKLM "${UNINST_KEY}"
  DeleteRegKey HKLM "Software\ContadorDeFPS"

  SetShellVarContext current
  IfFileExists "$APPDATA\FpsCounter\*.*" 0 +3
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Remover também as configurações salvas do ${APP_NAME}?" /SD IDNO IDNO +2
    RMDir /r "$APPDATA\FpsCounter"
SectionEnd
