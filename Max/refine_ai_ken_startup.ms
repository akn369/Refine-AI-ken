-- Refine AI.ken - se carga solo al iniciar 3ds Max (paquete en ApplicationPlugins)
-- Registra la accion "Refine AI.ken" con su icono. El boton en la barra de herramientas
-- lo crea refine_ai_ken_post.ms cuando la interfaz ya esta lista.

global refineAIken_dir = getFilenamePath (getSourceFileName())

-- Ejecuta codigo Python con la carpeta del plugin disponible para importar
fn refineAIken_py cmd =
(
    python.Execute ("import sys\nfrom pymxs import runtime as rt\n_d = str(rt.refineAIken_dir)\nif _d not in sys.path: sys.path.insert(0, _d)\n" + cmd)
)

macroScript Refine_AI_ken
    category:"Refine AI.ken"
    buttonText:"Refine AI.ken"
    toolTip:"Refine AI.ken - render con IA en RunningHub"
    iconName:"RefineAIken/refine_ai_ken"
(
    local f = ""
    if refineAIken_dir != undefined do f = pathConfig.appendPath refineAIken_dir "Refine_AI_ken.py"
    if not doesFileExist f do f = pathConfig.appendPath (getDir #userScripts) "Refine_AI_ken.py"
    if doesFileExist f then
        python.ExecuteFile f
    else
        messageBox "No encuentro Refine_AI_ken.py. Vuelve a instalar Refine AI.ken." title:"Refine AI.ken"
)

macroScript Refine_AI_ken_toolbar
    category:"Refine AI.ken"
    buttonText:"Mostrar barra Refine AI.ken"
    toolTip:"Vuelve a mostrar la barra con el icono de Refine AI.ken"
    iconName:"RefineAIken/refine_ai_ken"
(
    try (refineAIken_py "import refine_ai_ken_toolbar as t; t.install(force_show=True)") catch (messageBox (getCurrentException()) title:"Refine AI.ken")
)

-- Copia el icono a la carpeta de iconos del usuario (para 3ds Max 2022-2024,
-- que no leen iconos PNG desde el paquete). Solo si falta o cambio.
fn refineAIken_copyIcons =
(
    local src = refineAIken_dir + "icons\\Light\\RefineAIken\\"
    local base = getDir #userIcons
    if base == undefined or not doesFileExist src do return false
    for theme in #("Light", "Dark") do
    (
        local dst = base + "\\" + theme + "\\RefineAIken\\"
        makeDir dst all:true
        for f in getFiles (src + "*.png") do
        (
            local d = dst + (filenameFromPath f)
            if not doesFileExist d or (getFileSize d) != (getFileSize f) do
            (
                deleteFile d
                copyFile f d
            )
        )
    )
    true
)
try (refineAIken_copyIcons()) catch ()

-- quita el menu de texto de versiones anteriores (3ds Max 2025+)
try (callbacks.removeScripts id:#refineAIkenMenu) catch ()
