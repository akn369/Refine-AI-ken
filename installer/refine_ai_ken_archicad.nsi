; Refine AI.ken · instalador para Archicad (app de escritorio que se conecta a Archicad; captura con Tapir)
; Compilar con:  makensis refine_ai_ken_archicad.nsi   (antes: build_archicad.sh deja los .exe en ../out/archicad)

Unicode true
Target x86-unicode
!include "MUI2.nsh"
!include "LogicLib.nsh"

!define APPNAME   "Refine AI.ken"
!define VERSION   "0.9.19"
!define CHANNEL   "BETA"
!define VIVERSION "0.9.19.0"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RefineAIkenArchicad"
!define REGKEY    "Software\Refine AI.ken\Archicad"

Name "${APPNAME} ${VERSION} ${CHANNEL} para Archicad"
OutFile "Refine_AI_ken_Archicad_Setup_v${VERSION}_${CHANNEL}.exe"
InstallDir "$LOCALAPPDATA\Programs\Refine AI.ken Archicad"
InstallDirRegKey HKCU "${REGKEY}" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION} ${CHANNEL}"
VIProductVersion "${VIVERSION}"
VIAddVersionKey "ProductName" "${APPNAME} ${CHANNEL} para Archicad"
VIAddVersionKey "FileDescription" "Instalador de ${APPNAME} para Archicad (${CHANNEL})"
VIAddVersionKey "ProductVersion" "${VERSION} ${CHANNEL}"
VIAddVersionKey "FileVersion" "${VIVERSION}"
VIAddVersionKey "LegalCopyright" "${APPNAME}"

!define MUI_ICON   "refine.ico"
!define MUI_UNICON "refine.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"

!define MUI_WELCOMEPAGE_TITLE "Instalar ${APPNAME} ${CHANNEL} para Archicad"
!define MUI_WELCOMEPAGE_TEXT "Este asistente instala ${APPNAME} para Archicad.$\r$\n$\r$\nEl panel se conecta a Archicad, captura la ventana 3D y te devuelve un render realista con IA, usando tu propia cuenta de RunningHub. Para capturar solo la ventana 3D usa el complemento Tapir de Archicad.$\r$\n$\r$\nEs una versión ${CHANNEL}: todavía está en prueba y puede tener errores."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "${APPNAME} ${CHANNEL} está listo"
!define MUI_FINISHPAGE_TEXT "Abre Archicad y luego ${APPNAME} desde el menú Inicio o el acceso directo del escritorio.$\r$\n$\r$\nLa primera vez, pulsa $\"Conectar cuenta$\" en el panel para enlazar tu cuenta de RunningHub."
!define MUI_FINISHPAGE_RUN "$INSTDIR\RefineAIken_Archicad.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir ${APPNAME} ahora"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Section "-Instalar"
  SetOutPath "$INSTDIR"
  File "../out/archicad/RefineAIken_Archicad.exe"
  File "../out/archicad/RefineAIken_Archicad.exe.config"
  File "refine.ico"
  SetOutPath "$INSTDIR\tapir"
  File "../out/archicad/tapir/Refine_AI_ken.exe"
  SetOutPath "$INSTDIR\flow"
  File "../Max/Refine AI.ken Contextos API.json"
  File "../Max/Refine AI.ken Web.json"
  File "../Max/sin_foto.png"
  SetOutPath "$INSTDIR\fonts"
  File "../Max/fonts/*.*"
  SetOutPath "$INSTDIR\icons"
  File "../Max/icons/refine_ai_ken.ico"
  SetOutPath "$INSTDIR"
  WriteRegStr HKCU "${REGKEY}" "InstallDir" "$INSTDIR"
  CreateDirectory "$SMPROGRAMS\${APPNAME}"
  CreateShortCut "$SMPROGRAMS\${APPNAME}\${APPNAME} (Archicad).lnk" "$INSTDIR\RefineAIken_Archicad.exe" "" "$INSTDIR\refine.ico"
  CreateShortCut "$DESKTOP\${APPNAME} (Archicad).lnk" "$INSTDIR\RefineAIken_Archicad.exe" "" "$INSTDIR\refine.ico"
  WriteUninstaller "$INSTDIR\Desinstalar Refine AI.ken Archicad.exe"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME} ${CHANNEL} (Archicad)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION} ${CHANNEL}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\refine.ico"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar Refine AI.ken Archicad.exe"'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  SetOutPath "$TEMP"
  Delete "$SMPROGRAMS\${APPNAME}\${APPNAME} (Archicad).lnk"
  RMDir "$SMPROGRAMS\${APPNAME}"
  Delete "$DESKTOP\${APPNAME} (Archicad).lnk"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${REGKEY}"
  DeleteRegKey HKCU "${UNINSTKEY}"
  ; Se conservan tu configuración (API key) y tu historial en la carpeta de usuario .refine_ai_ken
SectionEnd
