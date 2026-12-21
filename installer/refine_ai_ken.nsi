; Refine AI.ken · instalador para 3ds Max
; Compilar con:  makensis refine_ai_ken.nsi

Unicode true
Target x86-unicode                 ; el instalador funciona en Windows de 64 bits (lee el registro de 64 bits)
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"
!include "FileFunc.nsh"

!define APPNAME   "Refine AI.ken"
!define VERSION   "0.9.19"
!define CHANNEL   "BETA"
!define VIVERSION "0.9.19.0"
!define BUNDLE    "RefineAIken.bundle"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RefineAIken"

Name "${APPNAME} ${VERSION} ${CHANNEL}"
OutFile "Refine_AI_ken_Setup_v${VERSION}_${CHANNEL}.exe"
InstallDir "$APPDATA\Autodesk\ApplicationPlugins\${BUNDLE}"
RequestExecutionLevel user          ; no pide permisos de administrador
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION} ${CHANNEL}"
VIProductVersion "${VIVERSION}"
VIAddVersionKey "ProductName" "${APPNAME} ${CHANNEL}"
VIAddVersionKey "FileDescription" "Instalador de ${APPNAME} para 3ds Max (${CHANNEL})"
VIAddVersionKey "ProductVersion" "${VERSION} ${CHANNEL}"
VIAddVersionKey "FileVersion" "${VIVERSION}"
VIAddVersionKey "LegalCopyright" "${APPNAME}"

!define MUI_ICON   "refine.ico"
!define MUI_UNICON "refine.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"

!define MUI_WELCOMEPAGE_TITLE "Instalar ${APPNAME} ${CHANNEL}"
!define MUI_WELCOMEPAGE_TEXT "Este asistente instala el panel ${APPNAME} en 3ds Max.$\r$\n$\r$\nCon él capturas tu viewport y obtienes un render realista con IA, usando tu propia cuenta de RunningHub.$\r$\n$\r$\nEs una versión ${CHANNEL}: todavía está en prueba y puede tener errores.$\r$\n$\r$\nAntes de continuar, cierra 3ds Max."
!insertmacro MUI_PAGE_WELCOME

!define MUI_COMPONENTSPAGE_TEXT_TOP "Elige las versiones de 3ds Max donde quieres usar ${APPNAME}. Las que están instaladas en tu PC ya vienen marcadas. Si se encontraron versiones anteriores del plugin, puedes quitarlas."
!define MUI_COMPONENTSPAGE_TEXT_COMPLIST "Qué instalar:"
!define MUI_COMPONENTSPAGE_NODESC
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "${APPNAME} ${CHANNEL} está listo"
!define MUI_FINISHPAGE_TEXT "Abre 3ds Max: arriba aparecerá el menú $\"${APPNAME}$\" (3ds Max 2025 o superior). También puedes poner el botón en una barra desde Customize, categoría $\"${APPNAME}$\".$\r$\n$\r$\nLa primera vez, pulsa $\"Conectar cuenta$\" en el panel para enlazar tu cuenta de RunningHub."
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Spanish"

Var OldCount      ; archivos de versiones anteriores encontrados
Var OldMode       ; 0 = contar, 1 = borrar
Var OldShared     ; copia manual en C:\ProgramData (requiere permisos de administrador)

; ---------------------------------------------------------------- versiones
Section "3ds Max 2022" SEC2022
SectionEnd
Section "3ds Max 2023" SEC2023
SectionEnd
Section "3ds Max 2024" SEC2024
SectionEnd
Section "3ds Max 2025" SEC2025
SectionEnd
Section "3ds Max 2026" SEC2026
SectionEnd
Section "3ds Max 2027" SEC2027
SectionEnd

; ---------------------------------------------------------------- versiones anteriores del plugin
; Instalaciones manuales previas: scripts y botones en las carpetas de usuario de cada 3ds Max
!macro OldFile PATH
  ${If} ${FileExists} "${PATH}"
    IntOp $OldCount $OldCount + 1
    ${If} $OldMode == 1
      Delete "${PATH}"
    ${EndIf}
  ${EndIf}
!macroend

Function ScanOld
  StrCpy $OldCount 0
  FindFirst $R2 $R3 "$LOCALAPPDATA\Autodesk\3dsMax\*"
  loop1:
    StrCmp $R3 "" done1
    StrCmp $R3 "." next1
    StrCmp $R3 ".." next1
    FindFirst $R4 $R5 "$LOCALAPPDATA\Autodesk\3dsMax\$R3\*"
    loop2:
      StrCmp $R5 "" done2
      StrCmp $R5 "." next2
      StrCmp $R5 ".." next2
      StrCpy $R6 "$LOCALAPPDATA\Autodesk\3dsMax\$R3\$R5"
      !insertmacro OldFile "$R6\scripts\VP_AI_Render.py"
      !insertmacro OldFile "$R6\scripts\Refine_AI_ken.py"
      !insertmacro OldFile "$R6\usermacros\VP Studio-VP_AI_Render.mcr"
      !insertmacro OldFile "$R6\usermacros\Refine AI.ken-Refine_AI_ken.mcr"
      next2:
      FindNext $R4 $R5
      Goto loop2
    done2:
    FindClose $R4
    next1:
    FindNext $R2 $R3
    Goto loop1
  done1:
  FindClose $R2
  ; copia manual del paquete en la carpeta de todos los usuarios
  ReadEnvStr $R7 PROGRAMDATA
  StrCpy $OldShared ""
  ${If} ${FileExists} "$R7\Autodesk\ApplicationPlugins\${BUNDLE}\*.*"
    StrCpy $OldShared "$R7\Autodesk\ApplicationPlugins\${BUNDLE}"
  ${EndIf}
FunctionEnd

Section "Quitar versiones anteriores del plugin" SECOLD
  StrCpy $OldMode 1
  Call ScanOld
  DetailPrint "Versiones anteriores eliminadas ($OldCount archivos)."
  ${If} $OldShared != ""
    RMDir /r "$OldShared"
    ${If} ${FileExists} "$OldShared\*.*"
      MessageBox MB_ICONINFORMATION "Hay una copia anterior en:$\r$\n$OldShared$\r$\n$\r$\nBórrala a mano (Windows pide permiso de administrador para esa carpeta)." /SD IDOK
    ${EndIf}
  ${EndIf}
SectionEnd

; Marca solo las versiones de 3ds Max instaladas (clave de registro de cada versión)
!macro DetectMax SEC YEAR REGVER
  ClearErrors
  ReadRegStr $0 HKLM "SOFTWARE\Autodesk\3dsMax\${REGVER}" "Installdir"
  ${If} $0 == ""
    !insertmacro UnselectSection ${SEC}
    SectionSetText ${SEC} "3ds Max ${YEAR}  (no detectado)"
  ${Else}
    !insertmacro SelectSection ${SEC}
    SectionSetText ${SEC} "3ds Max ${YEAR}  (instalado)"
  ${EndIf}
!macroend

Function .onInit
  SetRegView 64
  !insertmacro DetectMax ${SEC2022} 2022 "24.0"
  !insertmacro DetectMax ${SEC2023} 2023 "25.0"
  !insertmacro DetectMax ${SEC2024} 2024 "26.0"
  !insertmacro DetectMax ${SEC2025} 2025 "27.0"
  !insertmacro DetectMax ${SEC2026} 2026 "28.0"
  !insertmacro DetectMax ${SEC2027} 2027 "29.0"
  ; versiones anteriores: solo aparece la opción si se encontró algo
  StrCpy $OldMode 0
  Call ScanOld
  ${If} $OldCount == 0
  ${AndIf} $OldShared == ""
    !insertmacro UnselectSection ${SECOLD}
    SectionSetText ${SECOLD} ""
  ${Else}
    !insertmacro SelectSection ${SECOLD}
    ${If} $OldShared != ""
      IntOp $OldCount $OldCount + 1
    ${EndIf}
    SectionSetText ${SECOLD} "Quitar versiones anteriores del plugin  ($OldCount encontradas)"
  ${EndIf}
FunctionEnd

; Escribe un bloque de PackageContents.xml para una versión elegida
!macro WriteVersion SEC YEAR
  ${If} ${SectionIsSelected} ${SEC}
    FileWrite $9 '    <Components Description="pre-start-up scripts parts">$\r$\n'
    FileWrite $9 '        <RuntimeRequirements OS="Win64" Platform="3ds Max" SeriesMin="${YEAR}" SeriesMax="${YEAR}" />$\r$\n'
    FileWrite $9 '        <ComponentEntry AppName="RefineAIken" Version="${VERSION}.0" ModuleName="./Contents/refine_ai_ken_startup.ms" />$\r$\n'
    FileWrite $9 '    </Components>$\r$\n'
    FileWrite $9 '    <Components Description="post-start-up scripts parts">$\r$\n'
    FileWrite $9 '        <RuntimeRequirements OS="Win64" Platform="3ds Max" SeriesMin="${YEAR}" SeriesMax="${YEAR}" />$\r$\n'
    FileWrite $9 '        <ComponentEntry AppName="RefineAIkenToolbar" Version="${VERSION}.0" ModuleName="./Contents/refine_ai_ken_post.ms" />$\r$\n'
    FileWrite $9 '    </Components>$\r$\n'
  ${EndIf}
!macroend

!macro CountVersion SEC
  ${If} ${SectionIsSelected} ${SEC}
    IntOp $7 $7 + 1
  ${EndIf}
!macroend

; ---------------------------------------------------------------- instalación
Section "-Instalar"
  StrCpy $7 0
  !insertmacro CountVersion ${SEC2022}
  !insertmacro CountVersion ${SEC2023}
  !insertmacro CountVersion ${SEC2024}
  !insertmacro CountVersion ${SEC2025}
  !insertmacro CountVersion ${SEC2026}
  !insertmacro CountVersion ${SEC2027}
  ${If} $7 == 0
    MessageBox MB_ICONEXCLAMATION "No elegiste ninguna versión de 3ds Max. Vuelve a ejecutar el instalador y marca al menos una." /SD IDOK
    Abort
  ${EndIf}

  ; reemplaza por completo una instalación anterior de este mismo instalador
  SetOutPath "$TEMP"
  RMDir /r "$INSTDIR\Contents"
  SetOutPath "$INSTDIR\Contents"
  File "../Max/Refine_AI_ken.py"
  File "../Max/refine_ai_ken_toolbar.py"
  File "../Max/refine_ai_ken_startup.ms"
  File "../Max/refine_ai_ken_post.ms"
  File "../Max/Refine AI.ken Contextos API.json"
  File "../Max/Refine AI.ken Web.json"
  File "../Max/sin_foto.png"
  SetOutPath "$INSTDIR\Contents\fonts"
  File "../Max/fonts/*.*"
  SetOutPath "$INSTDIR\Contents\icons"
  File /r "../Max/icons/*.*"

  FileOpen $9 "$INSTDIR\PackageContents.xml" w
  FileWrite $9 '<?xml version="1.0" encoding="utf-8"?>$\r$\n'
  FileWrite $9 '<ApplicationPackage SchemaVersion="1.0" AutodeskProduct="3ds Max" ProductType="Application"$\r$\n'
  FileWrite $9 '    Name="${APPNAME}" AppVersion="${VERSION}.0" Description="Render con IA desde 3ds Max (RunningHub) · ${CHANNEL}"$\r$\n'
  FileWrite $9 '    UpgradeCode="{6B1E7C3A-2F4D-4A8B-9C5E-1D2F3A4B5C6D}">$\r$\n'
  FileWrite $9 '    <CompanyDetails Name="${APPNAME}" />$\r$\n'
  FileWrite $9 '    <RuntimeRequirements OS="Win64" Platform="3ds Max" SeriesMin="2022" SeriesMax="2030" />$\r$\n'
  !insertmacro WriteVersion ${SEC2022} 2022
  !insertmacro WriteVersion ${SEC2023} 2023
  !insertmacro WriteVersion ${SEC2024} 2024
  !insertmacro WriteVersion ${SEC2025} 2025
  !insertmacro WriteVersion ${SEC2026} 2026
  !insertmacro WriteVersion ${SEC2027} 2027
  FileWrite $9 '    <Components Description="icons parts">$\r$\n'
  FileWrite $9 '        <RuntimeRequirements OS="Win64" Platform="3ds Max" SeriesMin="2025" SeriesMax="2030" />$\r$\n'
  FileWrite $9 '        <ComponentEntry AppName="RefineAIkenIcons" Version="${VERSION}.0" ModuleName="./Contents/icons" />$\r$\n'
  FileWrite $9 '    </Components>$\r$\n'
  FileWrite $9 '</ApplicationPackage>$\r$\n'
  FileClose $9

  ; desinstalador y entrada en "Agregar o quitar programas"
  SetOutPath "$INSTDIR"
  File "refine.ico"
  WriteUninstaller "$INSTDIR\Desinstalar Refine AI.ken.exe"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME} ${CHANNEL} (3ds Max)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION} ${CHANNEL}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\refine.ico"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar Refine AI.ken.exe"'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
SectionEnd

; ---------------------------------------------------------------- desinstalación
Section "Uninstall"
  SetOutPath "$TEMP"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  ; Se conservan tu configuración (API key) y tu historial en la carpeta de usuario .refine_ai_ken
SectionEnd
