# Refine AI.ken

Plugin para **3ds Max, SketchUp, Revit y Archicad** que convierte una captura del viewport en un render fotorrealista con un flujo de ComfyUI (Flux Klein 9B + SeedVR2) que corre en [RunningHub](https://www.runninghub.ai).

**Versión actual:** 0.9.19 BETA · Autor: Aiken Chavez

## Cómo funciona
- **Modo gratis (web):** el plugin arma el flujo con tu captura, abre el [workflow público de Refine AI.ken](https://www.runninghub.ai/workflow/2134806694889885698) y tú lo arrastras al lienzo y pulsas *Run* con los créditos gratis diarios de RunningHub.
- **Modo API (créditos pagados):** el plugin envía la captura a la AI App *Refine AI.ken* (`2114488147722715138`) y descarga el resultado en el panel.

Opciones del panel: contextos, hora del día, vista de cámara, entorno on/off, foto del sitio, resolución 1K/2K/4K, variación, historial y comparador antes/después.

## Instalación
Descarga los instaladores desde **[Releases](../../releases)**:
| Programa | Archivo |
|---|---|
| 3ds Max | `Refine_AI_ken_Setup_v0.9.19_BETA.exe` |
| SketchUp | `Refine_AI_ken_SketchUp_v0.9.19_BETA.rbz` (Extensiones → Extension Manager → Install) |
| Revit 2025–2027 | `Refine_AI_ken_Revit_Setup_v0.9.19_BETA.exe` |
| Archicad (vía Tapir) | `Refine_AI_ken_Archicad_Setup_v0.9.19_BETA.exe` |

Tu API key de RunningHub se guarda solo en tu PC (`~/.refine_ai_ken/config.json`); nunca forma parte del código.

## Estructura
```
Core/  UI/        núcleo C# compartido (WinForms) para Revit y Archicad
Revit/ Archicad/  Launcher/   add-in de Revit, app de Archicad, lanzador Tapir
Max/              plugin de 3ds Max (Python + Qt)
SketchUp/         extensión de SketchUp (Ruby + HtmlDialog)
installer/        scripts NSIS y recursos de los instaladores
workflows/        flujo de ComfyUI para usar directamente en RunningHub/ComfyUI
stubs/            firmas mínimas de la API de Revit para compilar sin Revit instalado
```
Compilar: `build_revit.sh` y `build_archicad.sh` (.NET SDK + referencias .NET Framework 4.8); instaladores con `makensis`.

## Créditos
- Flujo basado en parte en el trabajo de **user_t7pvfr00** en RunningHub: <https://www.runninghub.ai/post/2016100671904292866>
- **Diego Nancay** ayudó con el orden final de salida de la imagen.
- Plugin, interfaz y resto del flujo: **Aiken Chavez**.
