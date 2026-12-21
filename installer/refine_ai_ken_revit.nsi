; Refine AI.ken · instalador para Revit 2025 o superior
; Compilar con:  makensis refine_ai_ken_revit.nsi   (antes: build_revit.sh deja RefineAIken.dll en ../out/revit)

Unicode true
Target x86-unicode
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"
!include "x64.nsh"

!define APPNAME   "Refine AI.ken"
!define VERSION   "0.9.19"
!define CHANNEL   "BETA"
!define VIVERSION "0.9.19.0"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RefineAIkenRevit"
!define ADDINID   "{4F6B2E1A-9C3D-4B7E-8A5F-2D1C3B4A5E6F}"

Name "${APPNAME} ${VERSION} ${CHANNEL} para Revit"
OutFile "Refine_AI_ken_Revit_Setup_v${VERSION}_${CHANNEL}.exe"
InstallDir "$LOCALAPPDATA\Programs\Refine AI.ken Revit"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION} ${CHANNEL}"
VIProductVersion "${VIVERSION}"
VIAddVersionKey "ProductName" "${APPNAME} ${CHANNEL} para Revit"
VIAddVersionKey "FileDescription" "Instalador de ${APPNAME} para Revit (${CHANNEL})"
VIAddVersionKey "ProductVersion" "${VERSION} ${CHANNEL}"
VIAddVersionKey "FileVersion" "${VIVERSION}"
VIAddVersionKey "LegalCopyright" "${APPNAME}"

!define MUI_ICON   "refine.ico"
!define MUI_UNICON "refine.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"

!define MUI_WELCOMEPAGE_TITLE "Instalar ${APPNAME} ${CHANNEL} para Revit"
!define MUI_WELCOMEPAGE_TEXT "Este asistente instala el panel ${APPNAME} en Revit 2025 o superior.$\r$\n$\r$\nCon él capturas la vista activa y obtienes un render realista con IA, usando tu propia cuenta de RunningHub.$\r$\n$\r$\nEs una versión ${CHANNEL}: todavía está en prueba y puede tener errores.$\r$\n$\r$\nAntes de continuar, cierra Revit."
!insertmacro MUI_PAGE_WELCOME
!define MUI_COMPONENTSPAGE_TEXT_TOP "Elige las versiones de Revit donde quieres usar ${APPNAME}. Las que están instaladas en tu PC ya vienen marcadas."
!define MUI_COMPONENTSPAGE_TEXT_COMPLIST "Qué instalar:"
!define MUI_COMPONENTSPAGE_NODESC
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "${APPNAME} ${CHANNEL} está listo"
!define MUI_FINISHPAGE_TEXT "Abre Revit: aparecerá la pestaña $\"${APPNAME}$\" con el botón $\"Refine AI.ken$\".$\r$\n$\r$\nLa primera vez, pulsa $\"Conectar cuenta$\" en el panel para enlazar tu cuenta de RunningHub."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Section "Revit 2025" SEC2025
SectionEnd
Section "Revit 2026" SEC2026
SectionEnd
Section "Revit 2027" SEC2027
SectionEnd

!macro DetectRevit SEC YEAR
  ${If} ${FileExists} "$PROGRAMFILES64\Autodesk\Revit ${YEAR}\Revit.exe"
  ${OrIf} ${FileExists} "$APPDATA\Autodesk\Revit\Addins\${YEAR}\*.*"
    !insertmacro SelectSection ${SEC}
    SectionSetText ${SEC} "Revit ${YEAR}  (instalado)"
  ${Else}
    !insertmacro UnselectSection ${SEC}
    SectionSetText ${SEC} "Revit ${YEAR}  (no detectado)"
  ${EndIf}
!macroend

Function .onInit
  SetRegView 64
  !insertmacro DetectRevit ${SEC2025} 2025
  !insertmacro DetectRevit ${SEC2026} 2026
  !insertmacro DetectRevit ${SEC2027} 2027
FunctionEnd

; copia el complemento y su manifiesto en la carpeta de complementos de esa versión de Revit
!macro InstallYear SEC YEAR
  ${If} ${SectionIsSelected} ${SEC}
    IntOp $7 $7 + 1
    StrCpy $1 "$APPDATA\Autodesk\Revit\Addins\${YEAR}"
    ; manifiestos de instalaciones anteriores (para no cargar el complemento dos veces)
    Delete "$1\Refine AI.ken.addin"
    Delete "$1\Refine_AI_ken.addin"
    Delete "$1\RefineAI.ken.addin"
    Delete "$1\RefineAIken.addin"
    RMDir /r "$1\RefineAIken"
    SetOutPath "$1\RefineAIken"
    File "../out/revit/RefineAIken.dll"
    SetOutPath "$1\RefineAIken\icons"
    File "../revit_assets/icons/*.*"
    SetOutPath "$1\RefineAIken\flow"
    File "../Max/Refine AI.ken Contextos API.json"
    File "../Max/Refine AI.ken Web.json"
    File "../Max/sin_foto.png"
    SetOutPath "$1\RefineAIken\fonts"
    File "../Max/fonts/*.*"
    FileOpen $9 "$1\RefineAIken.addin" w
    FileWrite $9 '<?xml version="1.0" encoding="utf-8"?>$\r$\n'
    FileWrite $9 '<RevitAddIns>$\r$\n'
    FileWrite $9 '  <AddIn Type="Application">$\r$\n'
    FileWrite $9 '    <Name>${APPNAME}</Name>$\r$\n'
    FileWrite $9 '    <Assembly>RefineAIken\RefineAIken.dll</Assembly>$\r$\n'
    FileWrite $9 '    <AddInId>${ADDINID}</AddInId>$\r$\n'
    FileWrite $9 '    <FullClassName>AIken.Refine.RevitAddin.App</FullClassName>$\r$\n'
    FileWrite $9 '    <VendorId>AIKEN</VendorId>$\r$\n'
    FileWrite $9 '    <VendorDescription>${APPNAME}</VendorDescription>$\r$\n'
    FileWrite $9 '  </AddIn>$\r$\n'
    FileWrite $9 '</RevitAddIns>$\r$\n'
    FileClose $9
    WriteRegStr HKCU "Software\Refine AI.ken\Revit" "Addins${YEAR}" "$1"
  ${EndIf}
!macroend

Section "-Instalar"
  StrCpy $7 0
  !insertmacro InstallYear ${SEC2025} 2025
  !insertmacro InstallYear ${SEC2026} 2026
  !insertmacro InstallYear ${SEC2027} 2027
  ${If} $7 == 0
    MessageBox MB_ICONEXCLAMATION "No elegiste ninguna versión de Revit. Vuelve a ejecutar el instalador y marca al menos una." /SD IDOK
    Abort
  ${EndIf}
  SetOutPath "$INSTDIR"
  File "refine.ico"
  WriteUninstaller "$INSTDIR\Desinstalar Refine AI.ken Revit.exe"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME} ${CHANNEL} (Revit)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION} ${CHANNEL}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\refine.ico"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar Refine AI.ken Revit.exe"'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
SectionEnd

!macro UninstallYear YEAR
  RMDir /r "$APPDATA\Autodesk\Revit\Addins\${YEAR}\RefineAIken"
  Delete "$APPDATA\Autodesk\Revit\Addins\${YEAR}\RefineAIken.addin"
!macroend

Section "Uninstall"
  SetOutPath "$TEMP"
  !insertmacro UninstallYear 2025
  !insertmacro UninstallYear 2026
  !insertmacro UninstallYear 2027
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "Software\Refine AI.ken\Revit"
  DeleteRegKey HKCU "${UNINSTKEY}"
  ; Se conservan tu configuración (API key) y tu historial en la carpeta de usuario .refine_ai_ken
SectionEnd
