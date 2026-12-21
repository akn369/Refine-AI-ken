-- Refine AI.ken - se ejecuta cuando la interfaz de 3ds Max ya esta lista:
-- agrega la barra con el icono de Refine AI.ken (como las de V-Ray o Corona).
try
(
    refineAIken_py "import refine_ai_ken_toolbar as t; t.install()"
)
catch
(
    format "Refine AI.ken: no se pudo crear la barra de herramientas: %\n" (getCurrentException())
)
