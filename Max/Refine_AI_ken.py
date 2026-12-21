# -*- coding: utf-8 -*-
"""
Refine AI.ken  ·  3ds Max -> RunningHub

Envía la captura del viewport (o una imagen) a tu flujo de ComfyUI publicado
en RunningHub, espera el resultado y lo descarga junto a tu escena.

Uso en 3ds Max:  Scripting > Run Script... > Refine_AI_ken.py
Requiere 3ds Max 2022 o superior (Python 3 + PySide2/PySide6).
"""

import os
import re
import json
import time
import random
import uuid
import datetime
import subprocess
import sys
import urllib.request
import urllib.error
import urllib.parse

try:
    from PySide6 import QtCore, QtGui, QtWidgets
except ImportError:
    from PySide2 import QtCore, QtGui, QtWidgets

try:
    from pymxs import runtime as rt
    IN_MAX = True
except ImportError:
    rt = None
    IN_MAX = False

VERSION = "0.9.19"
# AI App pública de Refine AI.ken en RunningHub: el modo API la usa por defecto (cuenta para las recompensas de creador)
DEFAULT_APP_ID = "2114488147722715138"
# workflow público de Refine AI.ken: lo abre «Generar en la web» si el usuario no tiene su propio Workflow ID
DEFAULT_WEB_WORKFLOW_ID = "2134806694889885698"
CHANNEL = "BETA"          # versión en prueba
APP_NAME = "Refine AI.ken"
CONFIG_DIR = os.path.join(os.path.expanduser("~"), ".refine_ai_ken")
OLD_CONFIG_DIR = os.path.join(os.path.expanduser("~"), ".vp_ai_render")   # versiones anteriores
CONFIG_PATH = os.path.join(CONFIG_DIR, "config.json")
HISTORY_PATH = os.path.join(CONFIG_DIR, "history.json")
HISTORY_MAX = 300

DEFAULT_CONFIG = {
    "api_key": "",
    "app_id": DEFAULT_APP_ID,
    "web_workflow_id": DEFAULT_WEB_WORKFLOW_ID,   # AI App de Refine AI.ken (vacío = flujo propio por Workflow ID)
    "workflow_id": "",     # flujo "Refine AI.ken Contextos" en TU workspace de RunningHub
    "flow_version": 3,     # 3 = flujo con contextos, hora del día y foto del lugar
    "base_url": "https://www.runninghub.ai",
    "base_prompt": "High Definition HD, Increase Detail, 4k",
    "node_image": "262",
    "node_prompt": "236",
    "node_scale": "238",
    "node_save": "260",
    "node_site": "296",    # LoadImage de la foto del lugar (vacío = el flujo no la tiene)
    # Resolución: valor del nodo 238 (multiplicador sobre los ~2 MP de Klein)
    "scale_1k": "1",
    "scale_2k": "2",
    "scale_4k": "4",
    "res_scheme": 2,
    "output_dir": "",
    "poll_seconds": 5,
    "timeout_minutes": 30,
    # Semilla (variación): KSampler de Klein y KSamplerAdvanced de Z-Image
    "node_seed": "263",
    "node_seed_refine": "248",
    # Páginas de RunningHub que abre el asistente de cuenta
    "site_url": "https://www.runninghub.ai",
    "api_key_url": "https://www.runninghub.ai/call-api/bill-task?tab=keys&type=consumer",
    "billing_url": "https://www.runninghub.ai/call-api/bill-task",
    # Costo medido de los últimos renders (créditos) para estimar cuántos quedan
    "cost_history": {"1K": [], "2K": [], "4K": []},
    # Tiempo de proceso medido (segundos, sin contar la cola) para estimar cuánto falta
    "time_history": {"1K": [135], "2K": [], "4K": []},
    # Captura
    "clean_overlays": True,        # sin grilla, textos del viewport ni ViewCube
    "capture_no_shadows": True,    # sin sombras ni oclusión
    "capture_default_light": False,  # luz por defecto del viewport (si el techo queda oscuro)
    "capture_proxies": True,       # proxies en malla completa
    "cproxy_full_value": 3,        # Corona Proxy: previzType de "malla completa"
    "vrayproxy_full_value": 4,     # V-Ray Proxy: display "Show whole mesh"
    "ui": {},   # último estado del panel (resolución, variación, texto libre)
}

# Errores de RunningHub explicados en simple
ERRORS_ES = {
    810: "El flujo no está guardado o todavía no se corrió desde la web. Ábrelo en RunningHub, "
         "guárdalo y córrelo una vez con cualquier imagen; luego vuelve a generar.",
    380: "No se encontró el flujo. Revisa el Workflow ID en Cuenta.",
    821: "No te alcanzan los créditos pagados de RunningHub: con la API solo se gastan créditos comprados (los gratuitos no sirven). Recarga en RunningHub > tu perfil > Credits package > Top up, o usa «Generar en la web · créditos gratis».",
    416: "No te alcanzan los créditos de RunningHub. Recarga en RunningHub > tu perfil > Credits package > Top up y vuelve a generar.",
    412: "La API key no es válida. Vuelve a conectarla en Cuenta.",
    421: "Tu cola de RunningHub está llena (hay otra tarea en curso).",
    814: "Llegaste al límite de tareas en cola de tu plan de RunningHub.",
    901: "La AI App de Refine AI.ken no está disponible ahora en RunningHub (puede estar en revisión). Vuelve a intentarlo más tarde, usa «Generar en la web · créditos gratis», o usa tu propio flujo: deja vacío el AI App ID en Cuenta > Ajustes avanzados.",
}
QUEUE_FULL_CODES = (421, 814)          # se reintenta solo
STILL_WORKING_CODES = {804: "RUNNING", 813: "QUEUED"}   # la tarea sigue en curso

STATUS_ES = {
    "QUEUED": "En cola en RunningHub (esperando una máquina libre)…",
    "RUNNING": "Generando en RunningHub…",
    "SUCCESS": "Terminado",
    "FAILED": "Falló en RunningHub",
}

# Contextos: (clave, botón, prompt). Prompts cortos con comas, como le gustan a Klein.
# clave, etiqueta, entorno visto desde el suelo (a pie / elevada), entorno visto desde arriba (dron)
CONTEXTS = [
    ("ninguno", "Ninguno", "same surroundings as reference", "same surroundings as reference"),
    ("selva", "🌴 Selva", "Amazon rainforest surroundings, tall broadleaf trees and palms behind the building, dense green canopy, tropical plants and green lawn around it", "Amazon rainforest surroundings seen from above, dense green tree canopy around the site, green lawn and tropical plants next to the building"),
    ("andino", "⛰ Andino", "semi-arid Andean landscape, dry golden grass, scattered eucalyptus trees, brown mountains in the distance", "semi-arid Andean terrain seen from above, dry golden grass and scattered eucalyptus trees around the site, brown mountains at the horizon"),
    ("desierto", "🏜 Desierto", "coastal desert surroundings, golden sand dunes in the distance, sandy ground with a few dry shrubs and rocks around the building", "coastal desert terrain seen from above, sandy ground with wind ripples and a few dry shrubs around the site, dunes at the horizon"),
    ("playa", "🏖 Playa", "coastal beach surroundings, light sand, ocean in the distance, scattered palm trees, low coastal vegetation", "beachfront site seen from above, light sand, ocean along one side, scattered palm trees and low coastal vegetation"),
    ("hielo", "❄ Hielo", "high Andean setting, snow-capped mountains in the distance, snow on the ground and roofs, clean facade, warm interior lights on", "high Andean terrain seen from above, snow on the ground and roofs around the site, snow-capped mountains at the horizon, warm interior lights on"),
    ("urbano", "🏘 Urbano", "upscale residential neighborhood, modern neighbor houses on both sides, trees and gardens, paved street with sidewalk in front", "upscale residential neighborhood seen from above, modern neighbor houses with flat and hipped roofs around the site, trees, gardens and paved streets, wooded hills in the distance"),
]
CONTEXT_PROMPT = {k: p for k, _, p, _ in CONTEXTS}
CONTEXT_PROMPT_AERIAL = {k: a for k, _, _, a in CONTEXTS}
# tipo de vista: ancla la altura y el ángulo de la cámara para que el entorno no reemplace la escena
VIEWS = [
    ("pie", "A pie", "eye-level view, same camera height and angle as reference, building unchanged"),
    ("elevada", "Elevada", "elevated view, same camera height and angle as reference, building unchanged"),
    ("dron", "Dron", "aerial drone view, same camera height and angle as reference, building and site layout unchanged"),
]
VIEW_PROMPT = {k: p for k, _, p in VIEWS}
SITE_PHOTO_PROMPT = ("place the building from image 1 into the setting of image 2, same terrain, vegetation and "
                     "surroundings as image 2, building unchanged")

# Hora del día: (desde, hasta, ícono, nombre, prompt)
MOMENTS = [
    (5, 7, "🌅", "Amanecer", "early sunrise, soft warm low sunlight, pale pink and light blue sky, gentle long shadows"),
    (8, 10, "🌤", "Mañana", "morning daylight, fresh bright sunlight, clear blue sky, crisp soft shadows"),
    (11, 13, "☀", "Mediodía", "midday, high overhead sun, bright neutral daylight, short sharp shadows, deep blue sky"),
    (14, 16, "🌤", "Tarde", "afternoon daylight, warm bright sunlight, blue sky with a few white clouds, medium soft shadows"),
    (17, 18, "🌇", "Atardecer", "golden hour sunset, warm low sunlight, long soft shadows, orange and pink sky, "
                               "warm interior lights starting to glow"),
    (19, 19, "🌆", "Hora azul", "blue hour after sunset, deep blue twilight sky, warm interior lights on, "
                               "soft facade lighting, street lamps on"),
    (20, 4, "🌙", "Noche", "night scene, dark night sky, warm interior lights on, soft facade and landscape lighting, "
                         "street lamps glowing"),
]
NO_HOUR_PROMPT = "same lighting and sky as reference"


def moment_for_hour(hour):
    """Índice de MOMENTS para una hora 0-23 (igual que el flujo web)."""
    h = int(hour) % 24
    if h < 5 or h >= 20:
        return 6
    return sum((h >= 8, h >= 11, h >= 14, h >= 17, h >= 19))


def scene_prompt(base, context="ninguno", site_photo=False, hour=None, extra="", view="pie", context_on=True):
    """Prompt final = base + vista (cámara) + entorno (contexto o foto del lugar) + hora del día + indicaciones extra.
    Con el entorno apagado no se agrega vista ni entorno; con todo apagado queda solo el prompt base."""
    table = CONTEXT_PROMPT_AERIAL if view == "dron" else CONTEXT_PROMPT
    surround = None if not context_on else (SITE_PHOTO_PROMPT if site_photo else table.get(context, table["ninguno"]))
    light = (NO_HOUR_PROMPT if context_on else None) if hour is None else MOMENTS[moment_for_hour(hour)][4]
    return build_prompt(base, VIEW_PROMPT.get(view, VIEW_PROMPT["pie"]) if context_on else None, surround, light, extra)


def parse_workflow_id(text):
    """Acepta el ID o la URL completa (…/workflow/2114…)."""
    text = str(text or "").strip()
    m = re.search(r"workflow/(\d{8,})", text) or re.search(r"(\d{12,})", text)
    return m.group(1) if m else text


MAX_UPLOAD_BYTES = 9 * 1024 * 1024   # RunningHub acepta ~10 MB por imagen
SEED_MAX = 999999


# --------------------------------------------------------------------------
# Configuración
# --------------------------------------------------------------------------
def _migrate_old_config():
    """Trae la configuración de versiones anteriores (API key, saldo, historial) la primera vez."""
    old = os.path.join(OLD_CONFIG_DIR, "config.json")
    if not os.path.isfile(CONFIG_PATH) and os.path.isfile(old):
        try:
            os.makedirs(CONFIG_DIR, exist_ok=True)
            with open(old, "r", encoding="utf-8") as f_in, open(CONFIG_PATH, "w", encoding="utf-8") as f_out:
                f_out.write(f_in.read())
        except OSError:
            pass


def load_config():
    _migrate_old_config()
    cfg = dict(DEFAULT_CONFIG)
    saved = None
    try:
        with open(CONFIG_PATH, "r", encoding="utf-8") as f:
            saved = json.load(f)
        cfg.update(saved)
    except (OSError, ValueError):
        pass
    # versiones anteriores guardaban la portada como página de la API key
    if cfg.get("api_key_url") in ("", "https://www.runninghub.ai", "https://www.runninghub.ai/"):
        cfg["api_key_url"] = DEFAULT_CONFIG["api_key_url"]
    cfg.pop("presets", None)
    # v0.8: el flujo nuevo (contextos, hora, foto) corre por Workflow ID en el workspace de cada uno.
    # La AI App y los flujos anteriores no tienen esos nodos.
    if isinstance(saved, dict) and saved.get("flow_version") != DEFAULT_CONFIG["flow_version"]:
        if saved.get("app_id") or saved.get("workflow_id"):
            cfg["old_ids"] = {"app_id": saved.get("app_id", ""), "workflow_id": saved.get("workflow_id", "")}
        cfg["app_id"] = ""
        cfg["workflow_id"] = ""
        cfg["node_site"] = DEFAULT_CONFIG["node_site"]
        cfg["flow_version"] = DEFAULT_CONFIG["flow_version"]
    cfg["workflow_id"] = parse_workflow_id(cfg.get("workflow_id"))
    # una sola vez al actualizar: se pone la AI App de Refine AI.ken aunque hubiera otro ID guardado de versiones
    # anteriores; si luego el usuario la cambia o la borra en Ajustes avanzados, se respeta
    if str(cfg.get("app_default") or "") != DEFAULT_APP_ID:
        cfg["app_id"] = DEFAULT_APP_ID
        cfg["app_default"] = DEFAULT_APP_ID
    # un Workflow ID pegado en el campo de la AI App no es una app
    if cfg.get("workflow_id") and str(cfg.get("app_id") or "").strip() == str(cfg["workflow_id"]).strip():
        cfg["app_id"] = DEFAULT_APP_ID
    if not isinstance(cfg.get("cost_history"), dict):
        cfg["cost_history"] = dict(DEFAULT_CONFIG["cost_history"])
    # esquema anterior: botones 2K (=1) y 4K (=2)  ->  ahora 1K (=1), 2K (=2), 4K (=4)
    if isinstance(saved, dict) and saved.get("res_scheme") != 2:
        old = cfg.get("cost_history") or {}
        cfg["cost_history"] = {"1K": list(old.get("2K") or [28]), "2K": list(old.get("4K") or []), "4K": []}
        ui = dict(cfg.get("ui") or {})
        ui["res"] = {"2K": "1K", "4K": "2K"}.get(ui.get("res"), ui.get("res"))
        cfg["ui"] = ui
        for k in ("scale_1k", "scale_2k", "scale_4k"):
            cfg[k] = DEFAULT_CONFIG[k]
        cfg["res_scheme"] = 2
    # RunningHub cambió los RH coins por créditos: los costos medidos en coins ya no sirven para estimar
    if cfg.get("cost_unit") != COST_UNIT_CREDITS:
        cfg["cost_history"] = {"1K": [], "2K": [], "4K": []}
        cfg["cost_unit"] = COST_UNIT_CREDITS
    return cfg


def parse_int(value):
    try:
        return int(float(str(value).strip()))
    except (TypeError, ValueError):
        return None


# Saldo de la cuenta. RunningHub pasó de "RH coins" a "créditos": se aceptan los nombres nuevos
# si la API los manda (remainPoint = «Credits package» de la web) y, si no, remainCoins.
COST_UNIT_CREDITS = "credits"
CREDIT_KEYS = ("remainPoint", "remainPoints", "remainCredits", "remainCredit", "remain_credits", "credits", "creditBalance", "credit",
               "remainPoints", "points", "remainCoins", "remain_coins")
CREDIT_UNIT = "créditos"


def parse_credits(d):
    if not isinstance(d, dict):
        return None
    for k in CREDIT_KEYS:
        v = d.get(k)
        if v is None or isinstance(v, (dict, list)):
            continue
        try:
            return float(str(v).strip())
        except (TypeError, ValueError):
            continue
    return None


def tidy_credits(v):
    """880.0 -> 880 · 12.5 -> 12.5"""
    if v is None:
        return None
    r = round(float(v), 2)
    return int(round(r)) if abs(r - round(r)) < 0.005 else r


def fmt_credits(v):
    return str(tidy_credits(v))


def cost_text(r):
    """Costo guardado en el historial: los renders anteriores al cambio se midieron en RH coins."""
    if not r.get("cost"):
        return ""
    try:
        float(r["cost"])
    except (TypeError, ValueError):
        return ""
    return "%s %s" % (fmt_credits(r["cost"]), CREDIT_UNIT if r.get("cost_unit") == COST_UNIT_CREDITS else "RH coins")


# ------------------------------------------------------------ generar en la web (créditos gratuitos)
# Con la API solo se gastan créditos pagados; en la web de RunningHub también sirven los gratuitos.
WEB_BUTTON_TEXT = "Generar en la web · créditos gratis"
WEB_IMAGE_EXTS = (".png", ".jpg", ".jpeg", ".webp")
DOWNLOADS_OVERRIDE = [None]   # pruebas


def web_url(cfg):
    # tu propio workflow si lo tienes; si no, el workflow público de Refine AI.ken
    wid = str(cfg.get("workflow_id") or "").strip() or str(cfg.get("web_workflow_id") or "").strip()
    site = str(cfg.get("site_url") or "").strip().rstrip("/") or "https://www.runninghub.ai"
    return "%s/workflow/%s" % (site, wid) if wid else site


def downloads_dir():
    """Carpeta de Descargas del usuario (puede estar movida a otro disco)."""
    if DOWNLOADS_OVERRIDE[0]:
        return DOWNLOADS_OVERRIDE[0]
    try:
        import winreg
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,
                            r"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders") as k:
            d = os.path.expandvars(winreg.QueryValueEx(k, "{374DE290-123F-4565-9164-39C4925E467B}")[0])
            if d and os.path.isdir(d):
                return d
    except Exception:
        pass
    return os.path.join(os.path.expanduser("~"), "Downloads")


class DownloadWatcher:
    """Vigila Descargas: devuelve la primera imagen nueva cuando terminó de bajarse (tamaño estable)."""

    def __init__(self, folder, since=None):
        self.dir = folder
        self.since = since or time.time()
        self.before = {}
        self.sizes = {}
        for f in self._list():
            try:
                self.before[f] = os.path.getmtime(f)
            except OSError:
                pass

    def _list(self):
        try:
            return [os.path.join(self.dir, n) for n in os.listdir(self.dir)
                    if n.lower().endswith(WEB_IMAGE_EXTS) and os.path.isfile(os.path.join(self.dir, n))]
        except OSError:
            return []

    def poll(self):
        for f in self._list():
            try:
                m = os.path.getmtime(f)
                old = self.before.get(f)
                if old is not None and m <= old:
                    continue
                if f not in self.before and m < self.since - 5:
                    self.before[f] = m
                    continue
                size = os.path.getsize(f)
                if size > 0 and self.sizes.get(f) == size:
                    try:
                        with open(f, "rb"):
                            pass
                    except OSError:
                        continue
                    self.before[f] = m
                    self.sizes.pop(f, None)
                    return f
                self.sizes[f] = size
            except OSError:
                continue
        return None


def copy_image_to_clipboard(path):
    img = QtGui.QImage(path)
    if img.isNull():
        return False
    md = QtCore.QMimeData()
    md.setImageData(img)
    buf = QtCore.QBuffer()
    buf.open(QtCore.QIODevice.WriteOnly)
    img.save(buf, "PNG")
    md.setData("image/png", buf.data())
    md.setUrls([QtCore.QUrl.fromLocalFile(path)])
    QtWidgets.QApplication.clipboard().setMimeData(md)
    return True


_last_account_keys = [None]


def log_account(d):
    """Deja en el registro la respuesta de accountStatus cuando cambian sus campos."""
    if not isinstance(d, dict):
        return
    keys = ",".join(sorted(str(k) for k in d))
    if keys == _last_account_keys[0]:
        return
    _last_account_keys[0] = keys
    log_event("accountStatus: " + json.dumps(d, ensure_ascii=False))


def avg_time(cfg, tag):
    hist = [t for t in (cfg.get("time_history") or {}).get(tag, []) if isinstance(t, (int, float)) and t > 0]
    return (sum(hist) / float(len(hist))) if hist else None


def fmt_secs(secs):
    secs = int(max(0, secs))
    return "%d:%02d" % (secs // 60, secs % 60)


def describe_failure(reason, cfg=None):
    """Texto corto y claro para el motivo de fallo de RunningHub."""
    cfg = cfg or {}
    msg = str(reason.get("exception_message") or "").strip()
    kind = str(reason.get("exception_type") or "").strip()
    node = str(reason.get("node_name") or reason.get("node_type") or "").strip()
    nid = str(reason.get("node_id") or "").strip()
    low = (msg + " " + kind).lower()
    first = msg.splitlines()[0].strip() if msg else ""
    if len(first) > 220:
        first = first[:217] + "…"
    hint = ""
    if "out of memory" in low or "outofmemory" in low or "allocation on device" in low or "oom" in kind.lower():
        hint = "La máquina de RunningHub se quedó sin memoria: prueba en 1K o 2K."
    elif "cannot identify image" in low or "invalid image" in low or "truncated" in low:
        hint = "No se pudo leer una de las imágenes subidas: vuelve a capturar o usa un PNG/JPG."
    elif "no such file or directory" in low:
        hint = ("El flujo guardado apunta a una imagen que no existe: ábrelo en RunningHub, sube una imagen en ese nodo, "
                "guárdalo y córrelo una vez.")
    elif "value not in list" in low or "required input is missing" in low or "failed validation" in low:
        hint = "Un nodo del flujo pide un modelo o archivo que no está disponible: ábrelo en RunningHub y córrelo una vez."
    elif nid and nid == str(cfg.get("node_site") or ""):
        hint = "Falló la parte de la foto del lugar del flujo."
    where = ""
    if nid or node:
        where = "Falló el nodo %s%s" % (nid, (" (%s)" % node) if node else "")
    parts = [x for x in (where, first) if x]
    text = ": ".join(parts) if parts else "La tarea falló en RunningHub (no dio el motivo)."
    if not text.endswith((".", "…")):
        text += "."
    return text + ((" " + hint) if hint else "")


def log_event(text):
    """Registro local para diagnosticar (~/.refine_ai_ken/registro.txt)."""
    try:
        os.makedirs(CONFIG_DIR, exist_ok=True)
        path = os.path.join(CONFIG_DIR, "registro.txt")
        if os.path.isfile(path) and os.path.getsize(path) > 512 * 1024:
            os.replace(path, path + ".old")
        with open(path, "a", encoding="utf-8") as f:
            f.write("[%s] %s\n" % (datetime.datetime.now().isoformat(timespec="seconds"), text))
    except OSError:
        pass


# ---------------------------------------------------------------- historial
def load_history():
    try:
        with open(HISTORY_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        return data if isinstance(data, list) else []
    except (OSError, ValueError):
        return []


def save_history(items):
    os.makedirs(CONFIG_DIR, exist_ok=True)
    with open(HISTORY_PATH, "w", encoding="utf-8") as f:
        json.dump(items[:HISTORY_MAX], f, ensure_ascii=False, indent=1)


def add_history(record):
    items = [r for r in load_history() if r.get("result") != record.get("result")]
    items.insert(0, record)
    try:
        save_history(items)
    except OSError:
        pass
    return items


def update_history(result, **fields):
    items = load_history()
    for r in items:
        if r.get("result") == result:
            r.update(fields)
            break
    try:
        save_history(items)
    except OSError:
        pass


def remove_history(result):
    try:
        save_history([r for r in load_history() if r.get("result") != result])
    except OSError:
        pass


def avg_cost(cfg, tag):
    hist = [c for c in (cfg.get("cost_history") or {}).get(tag, []) if isinstance(c, (int, float)) and c > 0]
    return (sum(hist) / float(len(hist))) if hist else None


def save_config(cfg):
    os.makedirs(CONFIG_DIR, exist_ok=True)
    with open(CONFIG_PATH, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2)


def build_prompt(base, *extras):
    """Prompt base + frases extra (textos sueltos o listas), separados por comas."""
    items = [base]
    for e in extras:
        items.extend(e if isinstance(e, (list, tuple)) else [e])
    parts = [str(p).strip().strip(",").strip() for p in items if p]
    return ", ".join(p for p in parts if p)


# --------------------------------------------------------------------------
# Cliente de la API de RunningHub
# --------------------------------------------------------------------------
class RHError(Exception):
    def __init__(self, msg, code=None):
        super().__init__(msg)
        self.code = code


class RunningHubClient(object):
    UA = "Refine-AI-ken/%s (3ds Max)" % VERSION

    def __init__(self, api_key, base_url):
        self.api_key = api_key.strip()
        self.base_url = base_url.rstrip("/")
        self.v2_tasks = set()   # tareas lanzadas con la API v2 de AI Apps (se consultan con /openapi/v2/query)

    def _headers(self, extra=None):
        h = {"Authorization": "Bearer " + self.api_key, "User-Agent": self.UA}
        if extra:
            h.update(extra)
        return h

    def _send(self, req, timeout=60):
        try:
            with urllib.request.urlopen(req, timeout=timeout) as r:
                raw = r.read().decode("utf-8")
        except urllib.error.HTTPError as e:
            raise RHError("RunningHub respondió HTTP %s" % e.code)
        except urllib.error.URLError as e:
            raise RHError("Sin conexión con RunningHub (%s)" % e.reason)
        try:
            data = json.loads(raw)
        except ValueError:
            raise RHError("Respuesta no válida de RunningHub")
        if data.get("code") != 0:
            msg = data.get("msg") or "error desconocido"
            code = data.get("code")
            hint = ERRORS_ES.get(code)
            text = ("%s  [%s · código %s]" % (hint, msg, code)) if hint else ("RunningHub: %s (código %s)" % (msg, code))
            raise RHError(text, code)
        return data.get("data")

    def _post_json(self, path, payload, timeout=60):
        payload = dict(payload, apiKey=self.api_key)
        req = urllib.request.Request(
            self.base_url + path,
            data=json.dumps(payload).encode("utf-8"),
            headers=self._headers({"Content-Type": "application/json"}),
            method="POST",
        )
        return self._send(req, timeout)

    def upload_image(self, path):
        boundary = "----RefineAIken" + uuid.uuid4().hex
        name = os.path.basename(path)
        ext = os.path.splitext(name)[1].lower()
        ctype = "image/png" if ext == ".png" else "image/jpeg"
        with open(path, "rb") as f:
            content = f.read()
        body = bytearray()
        for key, val in (("apiKey", self.api_key), ("fileType", "input")):
            body += ("--%s\r\nContent-Disposition: form-data; name=\"%s\"\r\n\r\n%s\r\n"
                     % (boundary, key, val)).encode("utf-8")
        body += ("--%s\r\nContent-Disposition: form-data; name=\"file\"; filename=\"%s\"\r\n"
                 "Content-Type: %s\r\n\r\n" % (boundary, name, ctype)).encode("utf-8")
        body += content + ("\r\n--%s--\r\n" % boundary).encode("utf-8")
        req = urllib.request.Request(
            self.base_url + "/task/openapi/upload", data=bytes(body),
            headers=self._headers({"Content-Type": "multipart/form-data; boundary=" + boundary}),
            method="POST",
        )
        data = self._send(req, timeout=180) or {}
        file_name = data.get("fileName")
        if not file_name:
            raise RHError("RunningHub no devolvió el nombre del archivo subido")
        return file_name

    def create_task(self, workflow_id, node_info_list):
        data = self._post_json("/task/openapi/create", {
            "workflowId": str(workflow_id).strip(),
            "nodeInfoList": node_info_list,
        }) or {}
        return self._task_from(data)

    def run_app(self, app_id, node_info_list):
        """Lanza una AI App publicada: la API v2 de AI Apps (la que usa el Playground de RunningHub);
        si no la encuentra, la ruta clásica."""
        try:
            return self.run_app_v2(app_id, node_info_list)
        except RHError as e:
            if e.code not in (None, 901, 404):
                raise
            try:
                return self.run_app_classic(app_id, node_info_list)
            except RHError as e2:
                if e2.code not in (None, 901, 404):
                    raise
                raise e

    def _send_v2(self, req, timeout=60):
        """La API v2 responde el objeto directo y los errores en errorCode / errorMessage."""
        try:
            with urllib.request.urlopen(req, timeout=timeout) as r:
                raw = r.read().decode("utf-8")
        except urllib.error.HTTPError as e:
            raise RHError("RunningHub respondió HTTP %s" % e.code)
        except urllib.error.URLError as e:
            raise RHError("Sin conexión con RunningHub (%s)" % e.reason)
        try:
            data = json.loads(raw)
        except ValueError:
            raise RHError("Respuesta no válida de RunningHub")
        if not isinstance(data, dict):
            raise RHError("Respuesta no válida de RunningHub")
        if "code" in data and "taskId" not in data:
            if data.get("code") != 0:
                msg = data.get("msg") or "error desconocido"
                code = data.get("code")
                hint = ERRORS_ES.get(code)
                raise RHError(("%s  [%s · código %s]" % (hint, msg, code)) if hint else ("RunningHub: %s (código %s)" % (msg, code)), code)
            return data.get("data") or {}
        ec = str(data.get("errorCode") or "").strip()
        if ec and ec != "0":
            msg = data.get("errorMessage") or "error desconocido"
            code = int(ec) if ec.isdigit() else None
            hint = ERRORS_ES.get(code)
            raise RHError(("%s  [%s · código %s]" % (hint, msg, ec)) if hint else ("RunningHub: %s (código %s)" % (msg, ec)), code)
        return data

    def _post_v2(self, path, payload, timeout=60):
        req = urllib.request.Request(self.base_url + path, data=json.dumps(payload).encode("utf-8"),
                                     headers=self._headers({"Content-Type": "application/json"}), method="POST")
        return self._send_v2(req, timeout)

    def run_app_v2(self, app_id, node_info_list):
        # mismo formato que el Playground: cada campo con "description" y los valores como texto
        nodes = [{"nodeId": str(n.get("nodeId")), "fieldName": str(n.get("fieldName")),
                  "fieldValue": str(n.get("fieldValue")), "description": None} for n in node_info_list]
        payload = {"nodeInfoList": nodes, "instanceType": "default", "usePersonalQueue": "false"}
        try:
            data = self._post_v2("/openapi/v2/run/ai-app/" + urllib.parse.quote(str(app_id).strip()), payload)
            task_id, warn = self._task_from(data)
        except RHError as e:
            log_event("AI App v2 %s · enviado %s · error %s" % (str(app_id).strip(), json.dumps(payload)[:900], str(e)[:600]))
            raise
        self.v2_tasks.add(task_id)
        return task_id, warn

    def query_v2(self, task_id):
        return self._post_v2("/openapi/v2/query", {"taskId": task_id}) or {}

    def run_app_classic(self, app_id, node_info_list):
        wid = str(app_id).strip()
        data = self._post_json("/task/openapi/ai-app/run", {
            "webappId": int(wid) if wid.isdigit() else wid,
            "nodeInfoList": node_info_list,
        }) or {}
        return self._task_from(data)

    def app_fields(self, app_id):
        """Campos que la AI App deja cambiar: [(nodeId, fieldName), ...]"""
        query = urllib.parse.urlencode({"apiKey": self.api_key, "webappId": str(app_id).strip()})
        req = urllib.request.Request(self.base_url + "/api/webapp/apiCallDemo?" + query,
                                     headers=self._headers(), method="GET")
        data = self._send(req, timeout=20) or {}
        items = data.get("nodeInfoList") if isinstance(data, dict) else None
        return [(str(i.get("nodeId")), str(i.get("fieldName"))) for i in (items or []) if isinstance(i, dict)]

    def workflow_node_ids(self, workflow_id):
        """IDs de nodos del flujo guardado en el workspace (para no enviar nodos que no existen)."""
        data = self._post_json("/api/openapi/getJsonApiFormat",
                               {"apiKey": self.api_key, "workflowId": str(workflow_id).strip()}, timeout=20)
        prompt = data.get("prompt") if isinstance(data, dict) else None
        if isinstance(prompt, str):
            prompt = json.loads(prompt)
        return {str(k) for k in prompt} if isinstance(prompt, dict) else set()

    def _task_from(self, data):
        task_id = data.get("taskId")
        if not task_id:
            raise RHError("RunningHub no devolvió un ID de tarea")
        # La tarea ya está creada: los errores de nodos son solo avisos (puede ejecutar el resto)
        warn = ""
        tips = data.get("promptTips")
        if tips:
            try:
                errs = json.loads(tips).get("node_errors") or {}
            except (ValueError, AttributeError):
                errs = {}
            if errs:
                warn = "Aviso: RunningHub reportó problemas en los nodos %s" % ", ".join(errs.keys())
        return str(task_id), warn

    def task_status(self, task_id):
        if task_id in self.v2_tasks:
            return str(self.query_v2(task_id).get("status") or "FAILED").upper()
        data = self._post_json("/task/openapi/status", {"taskId": task_id})
        if isinstance(data, dict):
            data = data.get("taskStatus") or data.get("status")
        return str(data or "FAILED").upper()

    def task_failure(self, task_id):
        """Motivo del fallo de una tarea: RunningHub lo devuelve en /outputs (código 805, data.failedReason)."""
        if task_id in self.v2_tasks:
            try:
                q = self.query_v2(task_id)
            except RHError as e:
                return {"exception_message": str(e)}
            reason = q.get("failedReason")
            if isinstance(reason, str):
                try:
                    reason = json.loads(reason)
                except ValueError:
                    reason = {"exception_message": reason}
            return reason if isinstance(reason, dict) and reason else {"raw": json.dumps(q, ensure_ascii=False)[:3000]}
        req = urllib.request.Request(
            self.base_url + "/task/openapi/outputs",
            data=json.dumps({"taskId": task_id, "apiKey": self.api_key}).encode("utf-8"),
            headers=self._headers({"Content-Type": "application/json"}), method="POST")
        try:
            with urllib.request.urlopen(req, timeout=30) as r:
                obj = json.loads(r.read().decode("utf-8"))
        except Exception:
            return {}
        data = obj.get("data") if isinstance(obj, dict) else None
        reason = data.get("failedReason") if isinstance(data, dict) else None
        if isinstance(reason, str):
            try:
                reason = json.loads(reason)
            except ValueError:
                reason = {"exception_message": reason}
        if not isinstance(reason, dict):
            reason = {}
        if not reason and isinstance(obj, dict) and obj.get("code") not in (0, None):
            reason = {"exception_message": "%s (código %s)" % (obj.get("msg") or "", obj.get("code"))}
        if not reason.get("node_id") and not reason.get("node_name"):
            reason["raw"] = json.dumps(obj, ensure_ascii=False)[:3000]   # para diagnosticar formatos nuevos
        return reason

    def task_outputs(self, task_id):
        if task_id in self.v2_tasks:
            outs = []
            for res in (self.query_v2(task_id).get("results") or []):
                if not isinstance(res, dict):
                    continue
                url = res.get("url") or res.get("outputUrl") or ""
                ftype = res.get("outputType") or os.path.splitext(url.split("?")[0])[1].lstrip(".") or "png"
                outs.append({"fileUrl": url, "fileType": ftype, "nodeId": str(res.get("nodeId") or "")})
            return outs
        data = self._post_json("/task/openapi/outputs", {"taskId": task_id})
        return data if isinstance(data, list) else []

    def account_status(self):
        """Saldo y tareas en curso de la cuenta dueña de la API key."""
        data = self._post_json("/uc/openapi/accountStatus", {"apikey": self.api_key}, timeout=20)
        if isinstance(data, dict):
            log_account(data)
        return data if isinstance(data, dict) else {}

    def cancel_task(self, task_id):
        try:
            self._post_json("/task/openapi/cancel", {"taskId": task_id}, timeout=15)
        except RHError:
            pass

    def download(self, url, dest):
        req = urllib.request.Request(url, headers={"User-Agent": self.UA})
        try:
            with urllib.request.urlopen(req, timeout=300) as r, open(dest, "wb") as f:
                while True:
                    chunk = r.read(1 << 20)
                    if not chunk:
                        break
                    f.write(chunk)
        except (urllib.error.URLError, OSError) as e:
            raise RHError("No se pudo descargar el resultado (%s)" % e)
        return dest


FIELD_ES = {"image": "imagen", "text": "prompt", "value": "resolución", "seed": "variación", "noise_seed": "variación"}


def fit_to_app(nodes, exposed):
    """Deja solo los campos que la AI App permite cambiar. Si un campo existe con otro nodo
    (mismo tipo, único), lo reasigna a ese nodo. Devuelve (nodos, nombres omitidos)."""
    if not exposed:
        return list(nodes), []
    ex = [(str(n), str(f)) for n, f in exposed]
    out, skipped = [], []
    for item in nodes:
        key = (str(item["nodeId"]), item["fieldName"])
        if key in ex:
            out.append(item)
            continue
        same = [n for n, f in ex if f == item["fieldName"]]
        if len(same) == 1 and not any(str(o["nodeId"]) == same[0] and o["fieldName"] == item["fieldName"] for o in out) \
                and not any((str(n["nodeId"]), n["fieldName"]) == (same[0], item["fieldName"]) for n in nodes):
            out.append(dict(item, nodeId=same[0]))
        else:
            skipped.append(FIELD_ES.get(item["fieldName"], item["fieldName"]))
    names = []
    for n in skipped:
        if n not in names:
            names.append(n)
    return out, names


def pick_output(outputs, save_node):
    """Elige la imagen final: la del nodo SaveImage; si no, la última imagen."""
    images = [o for o in outputs if isinstance(o, dict) and o.get("fileUrl")
              and str(o.get("fileType", "png")).lower() in ("png", "jpg", "jpeg", "webp")]
    for o in images:
        if str(o.get("nodeId", "")) == str(save_node):
            return o
    return images[-1] if images else None


# --------------------------------------------------------------------------
# Trabajo en segundo plano (no congela 3ds Max)
# --------------------------------------------------------------------------
class RenderJob(QtCore.QThread):
    progress = QtCore.Signal(str)
    phase = QtCore.Signal(str, int, int)      # estado (QUEUED/RUNNING/WAIT_SLOT), seg. en cola, seg. generando
    finished_ok = QtCore.Signal(str)
    failed = QtCore.Signal(str)

    def __init__(self, cfg, image_path, prompt, scale_value, dest_path, seed, site_path=None, site_real=False,
                 parent=None):
        super().__init__(parent)
        self.cfg = cfg
        self.site_path = site_path      # foto del lugar real, o la imagen de 64 px que apaga esa rama
        self.site_is_real = bool(site_real)
        self.seed = int(seed)
        self.image_path = image_path
        self.prompt = prompt
        self.scale_value = scale_value
        self.dest_path = dest_path
        self._cancel = False
        self.task_id = None
        self.coins_before = None
        self.note = ""
        self.failure = None
        self.queue_secs = 0
        self.run_secs = 0
        self.client = RunningHubClient(cfg["api_key"], cfg["base_url"])

    def cancel(self):
        self._cancel = True

    def run(self):
        try:
            try:   # saldo exacto antes de enviar, para medir lo que cuesta este render
                d = self.client.account_status()
                self.coins_before = parse_credits(d)
            except RHError:
                self.coins_before = None
            self.progress.emit("Subiendo imagen…")
            file_name = self.client.upload_image(self.image_path)
            site_name = None
            # se manda siempre (sin_foto.png = sin foto); si la AI App no expone ese nodo, se quita después
            send_site = self.site_path and self.cfg.get("node_site")
            if send_site:
                self.progress.emit("Subiendo foto del lugar…")
                site_name = self.client.upload_image(self.site_path)
            if self._cancel:
                return self.failed.emit("Cancelado")

            self.progress.emit("Enviando al flujo…")
            c = self.cfg
            nodes = [
                {"nodeId": str(c["node_image"]), "fieldName": "image", "fieldValue": file_name},
                {"nodeId": str(c["node_prompt"]), "fieldName": "text", "fieldValue": self.prompt},
                {"nodeId": str(c["node_scale"]), "fieldName": "value", "fieldValue": str(self.scale_value)},
            ]
            if c.get("node_seed"):
                nodes.append({"nodeId": str(c["node_seed"]), "fieldName": "seed", "fieldValue": str(self.seed)})
            if c.get("node_seed_refine"):
                nodes.append({"nodeId": str(c["node_seed_refine"]), "fieldName": "noise_seed", "fieldValue": str(self.seed)})
            if site_name:
                nodes.append({"nodeId": str(c["node_site"]), "fieldName": "image", "fieldValue": site_name})
            # con AI App configurada se usa la app; si se dejó vacía, el flujo propio por Workflow ID
            app_id = str(c.get("app_id") or "").strip()
            note = ""
            if not app_id:
                # quita los nodos que el flujo guardado no tiene (p. ej. un flujo anterior sin foto del lugar)
                try:
                    existing = self.client.workflow_node_ids(c["workflow_id"])
                except (RHError, ValueError, TypeError):
                    existing = set()
                if existing:
                    if str(c["node_image"]) not in existing or str(c["node_prompt"]) not in existing:
                        return self.failed.emit("Ese Workflow ID no es el flujo de Refine AI.ken (no tiene los nodos %s y %s). "
                                                "Revisa el ID en Cuenta." % (c["node_image"], c["node_prompt"]))
                    missing = [n for n in nodes if str(n["nodeId"]) not in existing]
                    nodes = [n for n in nodes if str(n["nodeId"]) in existing]
                    if any(str(n["nodeId"]) == str(c.get("node_site")) for n in missing) and self.site_is_real:
                        note = "Tu flujo no tiene el nodo de foto del lugar: se generó sin ella. Sube el flujo nuevo."
                        self.note = note
            if app_id:
                try:
                    exposed = self.client.app_fields(app_id)
                except RHError:
                    exposed = []   # si no se puede consultar, se envía todo menos la 2.ª variación
                if not exposed:
                    nodes = [n for n in nodes if str(n["nodeId"]) != str(c.get("node_seed_refine"))]
                nodes, skipped = fit_to_app(nodes, exposed)
                # la semilla de Klein (seed) es la que define la variación; la de Z-Image (noise_seed) es opcional
                if "variación" in skipped and any(n["fieldName"] == "seed" for n in nodes):
                    skipped.remove("variación")
                if not any(n["fieldName"] == "image" for n in nodes):
                    return self.failed.emit("La AI App no permite cambiar la imagen de entrada. "
                                            "Al publicarla, deja editable el nodo de imagen (LoadImage).")
                if skipped:
                    note = "La AI App no permite cambiar: %s (se usa lo que tiene guardado)." % ", ".join(skipped)
                    self.note = note
                    self.progress.emit(note)
            start = time.time()
            limit = float(c.get("timeout_minutes", 30)) * 60
            poll = max(2, int(c.get("poll_seconds", 5)))

            # Si la cola de la cuenta está llena (código 421), espera y reintenta
            warn = ""
            while True:
                try:
                    if app_id:
                        self.task_id, warn = self.client.run_app(app_id, nodes)
                    else:
                        self.task_id, warn = self.client.create_task(c["workflow_id"], nodes)
                    break
                except RHError as e:
                    if e.code not in QUEUE_FULL_CODES:
                        raise
                    elapsed = int(time.time() - start)
                    if elapsed > limit:
                        return self.failed.emit("Tu cola de RunningHub siguió llena durante %d min" % (limit // 60))
                    self.phase.emit("WAIT_SLOT", elapsed, 0)
                    self.progress.emit("Tu cola de RunningHub está llena (otra tarea en curso). "
                                       "Reintento en 30 s…  %d:%02d" % (elapsed // 60, elapsed % 60))
                    for _ in range(300):
                        if self._cancel:
                            return self.failed.emit("Cancelado")
                        time.sleep(0.1)
            log_event("Tarea %s creada · %s %s · nodos %s" % (
                self.task_id, "app" if app_id else "flujo", app_id or c.get("workflow_id"),
                ", ".join("%s=%s" % (n["nodeId"], n["fieldValue"] if n["fieldName"] == "image" else n["fieldName"])
                          for n in nodes)))
            self.sent_nodes = [str(n["nodeId"]) for n in nodes]
            warn = " ".join(x for x in (note, warn) if x)
            if warn:
                self.progress.emit(warn)
            start = time.time()
            last = time.time()
            status = "QUEUED"
            queue_limit = max(limit, 60 * 60)     # en horas de alta demanda la cola puede ser larga
            while True:
                if self._cancel:
                    self.client.cancel_task(self.task_id)
                    return self.failed.emit("Cancelado")
                try:
                    status = self.client.task_status(self.task_id)
                except RHError as e:
                    if e.code in STILL_WORKING_CODES:
                        status = STILL_WORKING_CODES[e.code]
                    else:
                        self.progress.emit("Reintentando… (%s)" % e)
                        status = "RETRY"
                now = time.time()
                if status == "QUEUED":
                    self.queue_secs += now - last
                elif status == "RUNNING":
                    self.run_secs += now - last
                last = now
                if status == "SUCCESS":
                    break
                if status == "FAILED":
                    reason = self.client.task_failure(self.task_id)
                    self.failure = dict(reason, task_id=self.task_id)
                    log_event("Tarea %s FALLÓ: %s" % (self.task_id, json.dumps(reason, ensure_ascii=False)[:4000]))
                    return self.failed.emit(describe_failure(reason, c))
                if self.run_secs > limit or self.queue_secs > queue_limit:
                    return self.failed.emit("Se superó el tiempo de espera (%s en cola, %s generando)"
                                            % (fmt_secs(self.queue_secs), fmt_secs(self.run_secs)))
                if status != "RETRY":
                    self.phase.emit(status, int(self.queue_secs), int(self.run_secs))
                    secs = self.queue_secs if status == "QUEUED" else self.run_secs
                    line = "%s  %s" % (STATUS_ES.get(status, status), fmt_secs(secs))
                    self.progress.emit(line + ("\n" + warn if warn else ""))
                for _ in range(poll * 10):
                    if self._cancel:
                        break
                    time.sleep(0.1)

            self.progress.emit("Descargando resultado…")
            out = pick_output(self.client.task_outputs(self.task_id), c["node_save"])
            if not out:
                return self.failed.emit("La tarea terminó pero no devolvió ninguna imagen" + (". " + warn if warn else ""))
            ext = os.path.splitext(out["fileUrl"].split("?")[0])[1] or ".png"
            dest = os.path.splitext(self.dest_path)[0] + ext
            self.client.download(out["fileUrl"], dest)
            self.phase.emit("DONE", int(self.queue_secs), int(self.run_secs))
            self.finished_ok.emit(dest)
        except RHError as e:
            log_event("Error: %s" % e)
            self.failed.emit(str(e))
        except Exception as e:  # noqa
            log_event("Error inesperado: %r" % e)
            self.failed.emit("Error inesperado: %s" % e)




# --------------------------------------------------------------------------
# Utilidades de 3ds Max
# --------------------------------------------------------------------------
def max_main_window():
    if not IN_MAX:
        return None
    try:
        import qtmax
        return qtmax.GetQMaxMainWindow()
    except Exception:
        return None


def scene_info():
    """(carpeta de la escena, nombre de la escena) o (None, 'sin_titulo')."""
    if IN_MAX:
        folder, name = str(rt.maxFilePath or ""), str(rt.maxFileName or "")
        if folder and name:
            return folder, os.path.splitext(name)[0]
    return None, "sin_titulo"


def _swap(restore, getter, setter, value):
    """Cambia un ajuste de 3ds Max y guarda cómo devolverlo a su estado original."""
    try:
        old = getter()
        if old == value:
            return
        setter(value)
        restore.append(lambda: setter(old))
    except Exception:
        pass


def crop_to_aspect(path, aspect, inset=2):
    """Recorta la captura al área de render (Safe Frame): mayor rectángulo centrado con esa proporción."""
    img = QtGui.QImage(path)
    if img.isNull() or not aspect or aspect <= 0:
        return False
    W, H = img.width(), img.height()
    if W / float(H) > aspect:
        h, w = H, int(round(H * aspect))
    else:
        w, h = W, int(round(W / aspect))
    x, y = (W - w) // 2, (H - h) // 2
    rect = QtCore.QRect(x + inset, y + inset, max(1, w - 2 * inset), max(1, h - 2 * inset))
    return img.copy(rect).save(path, "PNG")


def trim_dark_borders(path, threshold=24):
    """Respaldo: quita franjas casi negras en los bordes si no se pudo leer la proporción de render."""
    img = QtGui.QImage(path)
    if img.isNull():
        return False
    W, H = img.width(), img.height()

    def dark_col(x):
        return all(max(QtGui.QColor(img.pixel(x, y)).getRgb()[:3]) < threshold for y in range(0, H, 6))

    def dark_row(y):
        return all(max(QtGui.QColor(img.pixel(x, y)).getRgb()[:3]) < threshold for x in range(0, W, 6))

    l, r, t, b = 0, W - 1, 0, H - 1
    while l < r and dark_col(l):
        l += 1
    while r > l and dark_col(r):
        r -= 1
    while t < b and dark_row(t):
        t += 1
    while b > t and dark_row(b):
        b -= 1
    if (l, t, r, b) == (0, 0, W - 1, H - 1) or r - l < W * 0.3 or b - t < H * 0.3:
        return False
    return img.copy(QtCore.QRect(l + 2, t + 2, r - l - 3, b - t - 3)).save(path, "PNG")


def _viewport_setting():
    try:
        return rt.NitrousGraphicsManager.GetActiveViewportSetting()
    except Exception:
        return None


def _set_attr(obj, name):
    return lambda v: setattr(obj, name, v)


def _get_attr(obj, name):
    return lambda: getattr(obj, name)


def _no_shadows(restore, default_light=False):
    """Quita sombras y oclusión del viewport (sin cambiar el resto de su aspecto).
    default_light: además usa la luz por defecto del viewport, por si el techo queda oscuro por falta de luz."""
    vs = _viewport_setting()
    if vs is None:
        return
    props = [("ShadowsEnabled", False), ("AmbientOcclusionEnabled", False)]
    if default_light:
        props += [("LightOption", rt.Name("DefaultLight")), ("DefaultLightMode", rt.Name("TwoLights"))]
    for prop, value in props:
        _swap(restore, _get_attr(vs, prop), _set_attr(vs, prop), value)


def _full_mesh_proxies(restore, cproxy_value, vray_value):
    """Muestra los proxies de Corona y V-Ray como malla completa (no nube de puntos ni caja)."""
    changed = 0
    for cls_name, prop, value in (("CProxy", "previzType", cproxy_value), ("VRayProxy", "display", vray_value)):
        if value is None or value == "":
            continue
        try:
            cls = getattr(rt, cls_name)
            insts = list(rt.getClassInstances(cls)) if cls is not None else []
        except Exception:
            insts = []
        for o in insts:
            before = len(restore)
            _swap(restore, _get_attr(o, prop), _set_attr(o, prop), int(value))
            changed += len(restore) - before
    return changed


def _clear_selection(restore):
    try:
        sel = list(rt.selection)
    except Exception:
        return
    if sel:
        rt.clearSelection()
        restore.append(lambda: rt.select(sel))


def _hide_overlays(restore):
    """Oculta grilla, etiquetas del viewport y ViewCube (los íconos de luces y cámaras los maneja el usuario)."""
    view = rt.viewport.activeViewport
    _swap(restore, lambda: rt.viewport.getGridVisibility(view), lambda v: rt.viewport.setGridVisibility(view, v), False)
    _swap(restore, _get_attr(rt.ViewportButtonMgr, "EnableButtons"), _set_attr(rt.ViewportButtonMgr, "EnableButtons"), False)
    _swap(restore, _get_attr(rt.ViewCubeOps, "Visibility"), _set_attr(rt.ViewCubeOps, "Visibility"), False)


def capture_viewport(path, clean=True, no_shadows=True, default_light=False, proxies=True,
                     cproxy_value=3, vray_value=4):
    """Captura rápida del viewport activo tal como se ve, recortada al encuadre de render. Devuelve (ruta, detalle).

    clean          oculta grilla, etiquetas [Perspective][Standard]... y ViewCube
    no_shadows     sin sombras ni oclusión en el viewport
    default_light  luz por defecto del viewport (si el techo sigue oscuro)
    proxies        proxies de Corona/V-Ray como malla completa
    Todo se restaura al terminar.
    """
    if not IN_MAX:
        raise RHError("La captura de viewport solo funciona dentro de 3ds Max")
    restore = []
    notes = []
    try:
        _clear_selection(restore)
        if clean:
            _hide_overlays(restore)
        if no_shadows or default_light:
            _no_shadows(restore, default_light)
        if proxies:
            n = _full_mesh_proxies(restore, cproxy_value, vray_value)
            if n:
                notes.append("%d proxies en malla completa" % n)
        # el Safe Frame hace que la vista coincida con el encuadre de render
        _swap(restore, _get_attr(rt, "displaySafeFrames"), _set_attr(rt, "displaySafeFrames"), True)
        rt.completeRedraw()
        dib = rt.gw.getViewportDib()
        dib.filename = path
        rt.save(dib)
        rt.close(dib)
        try:
            aspect = float(rt.getRendImageAspect())
        except Exception:
            aspect = None
    finally:
        for undo in reversed(restore):
            try:
                undo()
            except Exception:
                pass
        try:
            rt.completeRedraw()
        except Exception:
            pass
    if not os.path.isfile(path):
        raise RHError("No se pudo guardar la captura del viewport")
    if not (aspect and crop_to_aspect(path, aspect)):
        trim_dark_borders(path)
    return path, ", ".join(notes)


def shrink_if_needed(path, tmp_dir):
    """Si la imagen pesa más de lo que acepta RunningHub, la guarda como JPG."""
    if os.path.getsize(path) <= MAX_UPLOAD_BYTES:
        return path
    img = QtGui.QImage(path)
    if img.isNull():
        raise RHError("No se pudo abrir la imagen")
    out = os.path.join(tmp_dir, "refine_upload_%s.jpg" % uuid.uuid4().hex[:8])
    for q in (95, 90, 85, 80):
        img.save(out, "JPG", q)
        if os.path.getsize(out) <= MAX_UPLOAD_BYTES:
            return out
    raise RHError("La imagen es demasiado pesada para subirla (máx. ~10 MB)")


def bundled_flow_path():
    """El .json del flujo que viaja con el plugin (carpeta del script o del paquete)."""
    here = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else ""
    folders = [here, os.path.join(here, "flow"), os.path.dirname(here)]
    if IN_MAX:
        try:   # carpeta del paquete (la define el script de inicio)
            pkg = str(rt.refineAIken_dir or "")
            folders += [pkg, os.path.join(pkg, "Contents")]
        except Exception:
            pass
    for folder in folders:
        p = os.path.join(folder, "Refine AI.ken Contextos API.json")
        if folder and os.path.isfile(p):
            return p
    return ""


def no_site_image(tmp_dir):
    """Imagen gris de 64 px: le dice al flujo que no hay foto del lugar (esa rama se apaga sola)."""
    path = os.path.join(tmp_dir, "sin_foto.png")
    img = QtGui.QImage(64, 64, QtGui.QImage.Format_RGB32)
    img.fill(QtGui.QColor(128, 128, 128))
    img.save(path, "PNG")
    return path


def open_path(path):
    if sys.platform.startswith("win"):
        os.startfile(path)  # noqa
    elif sys.platform == "darwin":
        subprocess.Popen(["open", path])
    else:
        subprocess.Popen(["xdg-open", path])




# --------------------------------------------------------------------------
# Marca e interfaz
# --------------------------------------------------------------------------
try:
    from PySide6 import QtSvg
except ImportError:
    try:
        from PySide2 import QtSvg
    except ImportError:
        QtSvg = None

ACCENT = "#FF5A1F"
TEXT = "#ECEDF0"
BG = "#131418"
SURF = "#1A1B20"
SURF2 = "#1E2026"
LINE = "#22242A"
BORDER = "#26282E"
BORDER2 = "#2E3139"
BORDER3 = "#3A3D46"
MUTED = "#9A9DA6"
DIM = "#6C6F78"
SOFT = "#C9CBD1"
OFF = "#5A5D66"
VIEWER_BG = "#0E0F12"
GREEN = "#4CC38A"
RED = "#FF6B6B"
HEAD_FONT = "Space Grotesk"
BODY_FONT = "Segoe UI"

LOGO_SVG = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">'
            '<path d="M28 8 H16 a8 8 0 0 0 -8 8 v32 a8 8 0 0 0 8 8 H28 Z" fill="none" stroke="%s" stroke-width="5"/>'
            '<path d="M34 6 H48 a10 10 0 0 1 10 10 v32 a10 10 0 0 1 -10 10 H34 Z" fill="%s"/></svg>')

ICONS = {
    "camera": '<path d="M4 8h3l2-3h6l2 3h3v11H4z"/><circle cx="12" cy="13" r="3.5"/>',
    "paste": '<rect x="6" y="4" width="12" height="17" rx="2"/><path d="M9 4h6v3H9z"/>',
    "folder": '<path d="M3 7h6l2 2h10v10H3z"/>',
    "expand": '<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
    "image": '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 16l5-5 4 4 3-3 6 6"/>'
             '<circle cx="15.5" cy="9.5" r="1.5"/>',
    "down": '<path d="M6 9l6 6 6-6"/>',
    "up": '<path d="M6 15l6-6 6 6"/>',
    "eye": '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    "close": '<path d="M7 7l10 10M17 7L7 17"/>',
    "ninguno": '<path d="M5 12a7 7 0 1 0 14 0a7 7 0 1 0 -14 0M7 17L17 7"/>',
    "selva": '<path d="M5 19c0-8 6-13 14-14c-1 8-6 14-14 14zM5 19l8-8"/>',
    "andino": '<path d="M2 19l7-11l4 6l3-4l6 9z"/>',
    "desierto": '<path d="M2 17c4-5 8-5 12 0M10 17c3-3 7-4 12-1M17 6a2 2 0 1 0 0.1 0"/>',
    "playa": '<path d="M2 15c2 2 4 2 6 0s4-2 6 0s4 2 6 0M2 19c2 2 4 2 6 0s4-2 6 0s4 2 6 0M12 4v7M12 4c-3 0-5 2-5 3'
             'M12 4c3 0 5 2 5 3"/>',
    "hielo": '<path d="M12 3v18M4.2 7.5l15.6 9M4.2 16.5l15.6-9M9 4l3 2l3-2M9 20l3-2l3 2"/>',
    "urbano": '<path d="M3 20V10l5-3v13M8 20V5l7-2v17M15 20V9l6 2v9M2 20h20"/>',
    "refresh": '<path d="M19 12a7 7 0 1 1 -2.05 -4.95 M19 4v4h-4"/>',
    "cam_pie": '<path d="M10.2 4.6a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0 M12 8v6 M8.5 10.6l3.5-1.8 3.5 1.8 M9.6 20l2.4-6 2.4 6 M4 21h16"/>',
    "cam_elevada": '<path d="M2.5 7.5c2-2.4 4-3.5 6.5-3.5s4.5 1.1 6.5 3.5c-2 2.4-4 3.5-6.5 3.5s-4.5-1.1-6.5-3.5z M7.8 7.5a1.2 1.2 0 1 0 2.4 0a1.2 1.2 0 1 0 -2.4 0 M12.5 12.5l6.5 6.5 M14.5 19.5h5v-5"/>',
    "cam_dron": '<path d="M9.5 9.5h5v5h-5z M9.5 9.5L6.6 6.6 M14.5 9.5l2.9-2.9 M9.5 14.5l-2.9 2.9 M14.5 14.5l2.9 2.9 M2.6 5a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M16.6 5a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M2.6 19a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M16.6 19a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0"/>',
}
CTX_NAMES = {"ninguno": "Ninguno", "selva": "Selva", "andino": "Andino", "desierto": "Desierto",
             "playa": "Playa", "hielo": "Hielo", "urbano": "Urbano", "foto": "Foto del lugar"}
MOMENT_HOURS = (6, 9, 12, 15, 18, 19, 22)   # hora que elige cada chip de momento


def plugin_dirs():
    """Carpetas donde buscar los archivos que viajan con el plugin."""
    here = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else ""
    folders = [here, os.path.dirname(here)] if here else []
    if IN_MAX:
        try:
            pkg = str(rt.refineAIken_dir or "")
            if pkg:
                folders += [os.path.join(pkg, "Contents"), pkg]
        except Exception:
            pass
    return [f for f in folders if f]


def asset_path(*parts):
    for folder in plugin_dirs():
        p = os.path.join(folder, *parts)
        if os.path.exists(p):
            return p
    return ""


def svg_pixmap(svg, size, dpr=2.0):
    """Dibuja un SVG a un QPixmap nítido (si QtSvg no está, devuelve un pixmap vacío)."""
    w, h = (size, size) if isinstance(size, int) else size
    pm = QtGui.QPixmap(int(w * dpr), int(h * dpr))
    pm.fill(QtCore.Qt.transparent)
    if QtSvg is not None:
        r = QtSvg.QSvgRenderer(QtCore.QByteArray(svg.encode("utf-8")))
        p = QtGui.QPainter(pm)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        r.render(p)
        p.end()
    pm.setDevicePixelRatio(dpr)
    return pm


def icon_pixmap(name, color, size=18, stroke=1.6):
    body = ICONS.get(name, "")
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><g fill="none" stroke="%s" '
           'stroke-width="%s" stroke-linecap="round" stroke-linejoin="round">%s</g></svg>') % (color, stroke, body)
    return svg_pixmap(svg, size)


def make_icon(name, color=TEXT, size=18, on=None, disabled=OFF, stroke=1.6):
    ic = QtGui.QIcon()
    ic.addPixmap(icon_pixmap(name, color, size, stroke), QtGui.QIcon.Normal, QtGui.QIcon.Off)
    ic.addPixmap(icon_pixmap(name, on or color, size, stroke), QtGui.QIcon.Normal, QtGui.QIcon.On)
    ic.addPixmap(icon_pixmap(name, disabled, size, stroke), QtGui.QIcon.Disabled, QtGui.QIcon.Off)
    ic.addPixmap(icon_pixmap(name, disabled, size, stroke), QtGui.QIcon.Disabled, QtGui.QIcon.On)
    return ic


def logo_pixmap(size=26, light=TEXT):
    return svg_pixmap(LOGO_SVG % (light, ACCENT), size)


def app_icon():
    ico = asset_path("icons", "refine_ai_ken.ico")
    if ico:
        return QtGui.QIcon(ico)
    return QtGui.QIcon(logo_pixmap(64))


def cover_pixmap(path, w, h, radius=6):
    """Miniatura recortada para llenar w×h con esquinas redondeadas."""
    out = QtGui.QPixmap(int(w * 2), int(h * 2))
    out.fill(QtCore.Qt.transparent)
    reader = QtGui.QImageReader(path or "")
    size = reader.size()
    if not size.isValid():
        return QtGui.QPixmap()
    size.scale(int(w * 2), int(h * 2), QtCore.Qt.KeepAspectRatioByExpanding)
    reader.setScaledSize(size)
    img = reader.read()
    if img.isNull():
        return QtGui.QPixmap()
    p = QtGui.QPainter(out)
    p.setRenderHint(QtGui.QPainter.Antialiasing)
    path_r = QtGui.QPainterPath()
    path_r.addRoundedRect(QtCore.QRectF(0, 0, w * 2, h * 2), radius * 2, radius * 2)
    p.setClipPath(path_r)
    p.drawImage(QtCore.QPointF((w * 2 - img.width()) / 2.0, (h * 2 - img.height()) / 2.0), img)
    p.end()
    out.setDevicePixelRatio(2.0)
    return out


def thumb_pixmap(path, w=150, h=96):
    """Miniatura rápida (lee la imagen ya reducida)."""
    reader = QtGui.QImageReader(path)
    size = reader.size()
    if size.isValid():
        size.scale(w, h, QtCore.Qt.KeepAspectRatio)
        reader.setScaledSize(size)
    img = reader.read()
    return QtGui.QPixmap.fromImage(img) if not img.isNull() else QtGui.QPixmap()


def dot(color, text=""):
    return '<span style="color:%s;">&#9679;</span>&nbsp; %s' % (color, text)


def _ev_pos(e):
    return e.position() if hasattr(e, "position") else QtCore.QPointF(e.pos())


def _repolish(w):
    w.style().unpolish(w)
    w.style().polish(w)
    w.update()


_BRAND = {}


def _indicator_images(folder):
    """Casillas y radios dibujados con la marca (PNG, no necesitan el plugin de SVG de Qt)."""
    os.makedirs(folder, exist_ok=True)
    out = {}
    for kind in ("cb", "rb"):
        for on in (False, True):
            for dis in (False, True):
                key = "%s_%s%s" % (kind, "on" if on else "off", "_dis" if dis else "")
                for scale, suffix in ((1, ""), (2, "@2x")):
                    s = 16 * scale
                    img = QtGui.QImage(s, s, QtGui.QImage.Format_ARGB32)
                    img.fill(QtCore.Qt.transparent)
                    p = QtGui.QPainter(img)
                    p.setRenderHint(QtGui.QPainter.Antialiasing)
                    p.scale(scale, scale)
                    r = QtCore.QRectF(1, 1, 14, 14)
                    fill = QtGui.QColor(ACCENT if on else BG)
                    edge = QtGui.QColor(ACCENT if on else BORDER3)
                    if dis:
                        fill = QtGui.QColor("#3A2A24" if on else "#16171B")
                        edge = QtGui.QColor("#5A3A2E" if on else BORDER)
                    p.setPen(QtGui.QPen(edge, 1.2))
                    p.setBrush(fill)
                    if kind == "cb":
                        p.drawRoundedRect(r, 4, 4)
                        if on:
                            pen = QtGui.QPen(QtGui.QColor(BG if not dis else "#8A8D96"), 1.9)
                            pen.setCapStyle(QtCore.Qt.RoundCap)
                            pen.setJoinStyle(QtCore.Qt.RoundJoin)
                            p.setPen(pen)
                            p.setBrush(QtCore.Qt.NoBrush)
                            path = QtGui.QPainterPath(QtCore.QPointF(4.6, 8.3))
                            path.lineTo(7.0, 10.6)
                            path.lineTo(11.4, 5.6)
                            p.drawPath(path)
                    else:
                        p.drawEllipse(r)
                        if on:
                            p.setPen(QtCore.Qt.NoPen)
                            p.setBrush(QtGui.QColor(BG if not dis else "#8A8D96"))
                            p.drawEllipse(QtCore.QPointF(8, 8), 2.8, 2.8)
                    p.end()
                    fn = os.path.join(folder, key + suffix + ".png")
                    img.save(fn, "PNG")
                out[key] = '"%s"' % os.path.join(folder, key + ".png").replace("\\", "/")
    for scale, suffix in ((1, ""), (2, "@2x")):
        icon_pixmap("down", MUTED, 12 * scale, 2.2).toImage().save(os.path.join(folder, "arrow" + suffix + ".png"), "PNG")
    out["arrow"] = '"%s"' % os.path.join(folder, "arrow.png").replace("\\", "/")
    return out


def ensure_brand():
    """Carga la tipografía y arma la hoja de estilo (una sola vez por sesión)."""
    global HEAD_FONT, BODY_FONT, STYLE
    if _BRAND.get("ready"):
        return
    font = asset_path("fonts", "SpaceGrotesk-Medium.ttf")
    if font:
        QtGui.QFontDatabase.addApplicationFont(font)
    try:
        fams = set(QtGui.QFontDatabase.families())
    except TypeError:
        fams = set(QtGui.QFontDatabase().families())
    if "Space Grotesk" not in fams:
        HEAD_FONT = "Segoe UI Semibold" if "Segoe UI Semibold" in fams else BODY_FONT
    if "Segoe UI" not in fams:
        BODY_FONT = "Inter" if "Inter" in fams else QtWidgets.QApplication.font().family()
    try:
        ind = _indicator_images(os.path.join(CONFIG_DIR, "ui"))
    except Exception:
        ind = {}
    STYLE = build_style(ind)
    _BRAND["ready"] = True


def build_style(ind):
    v = dict(A=ACCENT, T=TEXT, BG=BG, S=SURF, S2=SURF2, L=LINE, B=BORDER, B2=BORDER2, B3=BORDER3, M=MUTED,
             D=DIM, SO=SOFT, OFF=OFF, V=VIEWER_BG, H=HEAD_FONT, F=BODY_FONT)
    css = """
QDialog#refinePanel, QDialog#refineDialog, QWidget#page {{ background: {BG}; }}
QWidget {{ color: {T}; font-family: "{F}"; font-size: 13px; }}
QToolTip {{ background: {S2}; color: {T}; border: 1px solid {B2}; padding: 6px 8px; }}
QMenu {{ background: {S2}; border: 1px solid {B2}; padding: 4px; }}
QMenu::item {{ padding: 6px 18px; border-radius: 6px; }}
QMenu::item:selected {{ background: rgba(255,90,31,0.18); }}
QMenu::item:disabled {{ color: {OFF}; }}
QFrame#header {{ background: {BG}; border-bottom: 1px solid {L}; }}
QLabel#brand {{ font-family: "{H}"; font-size: 18px; }}
QLabel#beta {{ font-size: 10px; font-weight: 600; padding: 2px 7px; border-radius: 9px; border: 1px solid {B3}; color: {SO}; }}
QLabel#slash {{ color: {D}; }}
QLabel#scene {{ color: {SO}; }}
QLabel#coins {{ background: {S2}; border: 1px solid {B2}; border-radius: 17px; padding: 0 12px; min-height: 32px; }}
QPushButton#tab {{ min-height: 34px; max-height: 34px; padding: 0 14px; border: 0; border-radius: 17px;
    background: transparent; color: {SO}; font-size: 12px; font-weight: 600; }}
QPushButton#tab:hover:!checked {{ background: {S2}; color: {T}; }}
QPushButton#tab:checked {{ background: {T}; color: {BG}; }}
QFrame#side {{ background: {BG}; border-right: 1px solid {L}; }}
QFrame#footer {{ background: {BG}; border-top: 1px solid {L}; }}
QScrollArea {{ background: transparent; border: 0; }}
QWidget#scrollBody {{ background: transparent; }}
QScrollBar:vertical {{ background: transparent; width: 8px; margin: 2px; }}
QScrollBar::handle:vertical {{ background: {B2}; border-radius: 2px; min-height: 30px; }}
QScrollBar::handle:vertical:hover {{ background: {B3}; }}
QScrollBar::add-line:vertical, QScrollBar::sub-line:vertical {{ height: 0; }}
QScrollBar::add-page:vertical, QScrollBar::sub-page:vertical {{ background: none; }}
QScrollBar:horizontal {{ height: 0; }}
QFrame#card {{ background: {S}; border: 1px solid {B}; border-radius: 12px; }}
QLabel#cardnum {{ font-family: "{H}"; font-size: 12px; color: {A}; }}
QLabel#cardtitle {{ font-family: "{H}"; font-size: 15px; }}
QLabel#cardsum {{ font-size: 12px; color: {M}; }}
QLabel#pagetitle {{ font-family: "{H}"; font-size: 15px; }}
QLabel#hint {{ color: {M}; font-size: 12px; }}
QLabel#soft {{ color: {SO}; }}
QLabel#final {{ color: #8A8D96; font-size: 11px; }}
QLabel#clock {{ font-family: "{H}"; font-size: 30px; }}
QLabel#moment {{ color: {M}; }}
QLabel#thumb {{ background: {BG}; border: 1px solid {B}; border-radius: 4px; }}
QCheckBox, QRadioButton {{ spacing: 8px; background: transparent; }}
QCheckBox#opt {{ color: {SO}; font-size: 12px; }}
QCheckBox:disabled, QRadioButton:disabled {{ color: {OFF}; }}
QCheckBox::indicator, QRadioButton::indicator {{ width: 16px; height: 16px; }}
QToolButton#tile {{ min-height: 60px; max-height: 60px; background: {BG}; border: 1px solid {B}; border-radius: 10px;
    color: {T}; font-size: 12px; font-weight: 500; padding: 4px 2px 3px 2px; }}
QToolButton#tile:hover:!checked {{ border-color: {B3}; }}
QToolButton#tile:checked {{ background: rgba(255,90,31,0.12); border-color: {A}; }}
QToolButton#tile:disabled {{ color: {OFF}; background: {BG}; border-color: {B}; }}
QFrame#dashed {{ background: {BG}; border: 1px dashed {B3}; border-radius: 8px; }}
QLineEdit {{ min-height: 34px; background: {BG}; border: 1px solid {B2}; border-radius: 8px; padding: 0 10px;
    color: {T}; selection-background-color: {A}; }}
QLineEdit:focus {{ border-color: {A}; }}
QLineEdit:disabled {{ color: {OFF}; border-color: {B}; }}
QSpinBox#seed {{ min-height: 34px; background: {BG}; border: 1px solid {A}; border-radius: 8px; padding: 0 10px;
    font-family: "{H}"; font-size: 15px; selection-background-color: {A}; }}
QComboBox {{ min-height: 34px; background: {BG}; border: 1px solid {B2}; border-radius: 8px; padding: 0 10px; }}
QComboBox QAbstractItemView {{ background: {S2}; color: {T}; selection-background-color: {A}; }}
QPlainTextEdit {{ background: {BG}; border: 1px solid {B2}; border-radius: 8px; padding: 6px; }}
QGroupBox {{ border: 1px solid {B2}; border-radius: 8px; margin-top: 14px; padding: 12px 8px 6px 8px; font-weight: 600; }}
QGroupBox::title {{ subcontrol-origin: margin; left: 10px; padding: 0 4px; color: {SO}; }}
QPushButton {{ min-height: 30px; padding: 0 14px; background: {S2}; border: 1px solid {B2}; border-radius: 8px; }}
QPushButton:hover {{ border-color: {B3}; }}
QPushButton:disabled {{ color: {OFF}; border-color: {B}; }}
QFrame#seg {{ background: {BG}; border: 1px solid {B2}; border-radius: 15px; }}
QFrame#vseg {{ background: {S}; border: 1px solid {B}; border-radius: 18px; }}
QPushButton#pill {{ min-height: 26px; max-height: 26px; padding: 0 11px; border: 0; border-radius: 13px;
    background: transparent; color: {SO}; font-size: 12px; font-weight: 600; }}
QPushButton#vpill {{ min-height: 30px; max-height: 30px; padding: 0 14px; border: 0; border-radius: 15px;
    background: transparent; color: {SO}; font-size: 12px; font-weight: 600; }}
QPushButton#pill:checked, QPushButton#vpill:checked {{ background: {T}; color: {BG}; }}
QPushButton#vpill:disabled {{ color: {OFF}; background: transparent; }}
QPushButton#chip {{ min-height: 28px; max-height: 28px; padding: 0 10px; border-radius: 14px; font-size: 12px;
    background: {BG}; color: {SO}; border: 1px solid {B}; }}
QPushButton#chip:hover:!checked {{ border-color: {B3}; }}
QPushButton#chip:checked {{ background: rgba(255,90,31,0.12); color: #FFB088; border-color: {A}; }}
QFrame#resseg {{ background: {S}; border: 1px solid {B}; border-radius: 10px; }}
QPushButton#res {{ min-height: 32px; max-height: 32px; border: 0; border-radius: 7px; background: transparent; color: {SO};
    font-family: "{H}"; font-size: 14px; }}
QPushButton#res:checked {{ background: {T}; color: {BG}; }}
QPushButton#go {{ min-height: 48px; border: 0; border-radius: 12px; font-size: 15px; font-weight: 600;
    background: {A}; color: {BG}; }}
QPushButton#go:hover {{ background: #FF6D38; }}
QPushButton#go:pressed {{ background: #E8501A; }}
QPushButton#go[busy="true"] {{ background: #262830; color: {T}; border: 1px solid {B3}; }}
QPushButton#go:disabled {{ background: #2A2C33; color: {D}; }}
QPushButton#primary {{ min-height: 42px; border: 0; border-radius: 10px; font-weight: 600; background: {A}; color: {BG}; }}
QPushButton#primary:hover {{ background: #FF6D38; }}
QPushButton#secondary {{ min-height: 36px; background: {S2}; border: 1px solid {B2}; border-radius: 8px; }}
QPushButton#ghost {{ min-height: 28px; max-height: 28px; padding: 0 10px; background: #262830; border: 1px solid {B2};
    border-radius: 6px; font-size: 12px; }}
QPushButton#ghostRound {{ min-height: 28px; max-height: 28px; padding: 0 10px; background: {BG}; border: 1px solid {B2};
    border-radius: 14px; font-size: 12px; }}
QPushButton#link {{ min-height: 0; padding: 0; background: transparent; border: 0; color: #FF8A5C; text-align: left; }}
QPushButton#link:hover {{ color: #FFB088; }}
QToolButton#round {{ min-width: 36px; max-width: 36px; min-height: 36px; max-height: 36px; background: {S};
    border: 1px solid {B}; border-radius: 18px; }}
QToolButton#round:hover {{ background: {S2}; border-color: {B3}; }}
QToolButton#small {{ min-width: 28px; max-width: 28px; min-height: 28px; max-height: 28px; background: #262830;
    border: 1px solid {B2}; border-radius: 6px; }}
QToolButton#small:hover, QToolButton#small:checked {{ border-color: {B3}; }}
QToolButton#xbtn {{ background: transparent; border: 0; }}
QFrame#viewer {{ background: {V}; }}
QFrame#busy {{ background: rgba(19,20,24,0.62); border: 1px solid rgba(255,255,255,0.06); border-radius: 12px; }}
QFrame#busy QLabel {{ background: transparent; }}
QLabel#bannerTitle {{ font-weight: 600; }}
QLabel#bannerTime, QLabel#bannerText {{ color: {M}; }}
QLabel#bannerText {{ font-size: 12px; }}
QFrame#errcard {{ background: rgba(36,16,18,0.94); border: 1px solid #7A2A2E; border-radius: 14px; }}
QFrame#webcard {{ background: {S}; border: 1px solid {B}; border-radius: 12px; }}
QFrame#webcard QLabel {{ background: transparent; }}
QLabel#webStep {{ color: {SO}; font-size: 12px; }}
QLabel#webWait {{ color: {M}; font-size: 12px; }}
QPushButton#webBtn {{ min-height: 32px; max-height: 32px; padding: 0 10px; background: #262830; border: 1px solid {B2};
    border-radius: 6px; font-size: 12px; }}
QPushButton#webBtn:hover {{ border-color: {B3}; }}
QPushButton#webBtn[on="true"] {{ border-color: {A}; }}
QFrame#errcard QLabel {{ background: transparent; }}
QLabel#errTitle {{ color: #FFB3B3; font-weight: 600; }}
QLabel#errText {{ color: #E6C2C2; font-size: 12px; }}
QProgressBar#thin {{ background: {B2}; border: 0; border-radius: 2px; min-height: 4px; max-height: 4px; }}
QProgressBar#thin::chunk {{ background: {A}; border-radius: 2px; }}
QLabel#status, QLabel#meta {{ color: {M}; font-size: 12px; }}
QLabel#status[error="true"] {{ color: #FF8C8C; }}
QListWidget#hist {{ background: transparent; border: 0; outline: 0; }}
QListWidget#hist::item {{ background: {S}; border: 1px solid {B}; border-radius: 10px; padding: 6px; margin: 0 0 8px 0; color: {T}; }}
QListWidget#hist::item:hover {{ border-color: {B3}; }}
QListWidget#hist::item:selected {{ border-color: {A}; background: rgba(255,90,31,0.08); }}
QMessageBox {{ background: {BG}; }}
""".format(**v)
    if ind.get("arrow"):
        css += ("QComboBox::drop-down { border: 0; width: 26px; }\n"
                "QComboBox::down-arrow { image: url(%s); width: 12px; height: 12px; }\n" % ind.pop("arrow"))
    for key, url in ind.items():
        kind, rest = key.split("_", 1)
        widget = "QCheckBox" if kind == "cb" else "QRadioButton"
        state = "checked" if rest.startswith("on") else "unchecked"
        sel = "%s::indicator:%s%s" % (widget, state, ":disabled" if rest.endswith("_dis") else "")
        css += "%s { image: url(%s); }\n" % (sel, url)
    return css


STYLE = ""


def keep_alive(thread):
    """Mantiene vivo un hilo hasta que termine, aunque se cierre o se recargue el panel
    (destruir un QThread en marcha puede cerrar 3ds Max)."""
    import builtins
    live = builtins.__dict__.setdefault("_refine_ai_ken_threads", set())
    live.add(thread)
    thread.finished.connect(lambda: live.discard(thread))
    return thread


class AccountCheck(QtCore.QThread):
    """Consulta el saldo de la cuenta sin congelar 3ds Max."""
    done = QtCore.Signal(dict)
    failed = QtCore.Signal(str)

    def __init__(self, api_key, base_url, parent=None):
        super().__init__(parent)
        self.client = RunningHubClient(api_key, base_url)

    def run(self):
        try:
            self.done.emit(self.client.account_status())
        except RHError as e:
            self.failed.emit(str(e))
        except Exception as e:  # noqa
            self.failed.emit(str(e))


class WebUpload(QtCore.QThread):
    """Sube la imagen y la foto del lugar a tu espacio de RunningHub (no gasta créditos)."""
    done = QtCore.Signal(str, str)
    failed = QtCore.Signal(str)

    def __init__(self, api_key, base_url, image, site, parent=None):
        super().__init__(parent)
        self.client = RunningHubClient(api_key, base_url)
        self.image, self.site = image, site

    def run(self):
        try:
            a = self.client.upload_image(self.image)
            b = self.client.upload_image(self.site)
            self.done.emit(a, b)
        except Exception as e:  # noqa
            self.failed.emit(str(e))


WEB_PREVIEW_TITLE = "SIN MARCA · clic derecho > Guardar imagen"


def build_web_flow(template, cfg, prompt, scale, seed, image, site):
    """Flujo listo para la web: el de Refine AI.ken (formato del editor) con lo elegido en el panel
    y un nodo «Vista previa» con la imagen final, que no lleva marca de agua."""
    with open(template, encoding="utf-8-sig") as f:
        flow = json.load(f)
    nodes = flow.get("nodes")
    if not isinstance(nodes, list):
        raise RHError("El flujo de Refine AI.ken está dañado: reinstala el plugin.")
    find = lambda nid: next((n for n in nodes if str(n.get("id")) == str(nid)), None)

    def set0(nid, value):
        n = find(nid)
        if n and isinstance(n.get("widgets_values"), list) and n["widgets_values"]:
            n["widgets_values"][0] = value

    set0(cfg.get("node_prompt"), prompt)
    try:
        sc = float(scale)
        set0(cfg.get("node_scale"), int(round(sc)) if abs(sc - round(sc)) < 1e-9 else sc)
    except (TypeError, ValueError):
        pass
    for nid in (cfg.get("node_seed"), cfg.get("node_seed_refine")):
        n = find(nid)
        if not n or not isinstance(n.get("widgets_values"), list):
            continue
        w = n["widgets_values"]
        i = 1 if n.get("type") == "KSamplerAdvanced" else 0
        if len(w) <= i:
            continue
        w[i] = int(seed)
        if len(w) > i + 1 and w[i + 1] in ("fixed", "randomize", "increment", "decrement"):
            w[i + 1] = "fixed"
    if image:
        set0(cfg.get("node_image"), image)
    if site:
        set0(cfg.get("node_site"), site)
    save = find(cfg.get("node_save"))
    links = flow.get("links")
    inp = next((i for i in (save or {}).get("inputs", []) if i.get("type") == "IMAGE" or i.get("name") == "images"), None)
    src = next((l for l in links if isinstance(l, list) and inp and l[0] == inp.get("link")), None) if isinstance(links, list) else None
    if any("SIN MARCA" in str(n.get("title") or "") for n in nodes):   # el flujo para la web ya la trae
        save = None
    if save and src:
        node_id = max(int(flow.get("last_node_id") or 0), max(int(n.get("id") or 0) for n in nodes)) + 1
        link_id = max(int(flow.get("last_link_id") or 0), max(int(l[0]) for l in links)) + 1
        x, y = (save.get("pos") or [0, 0])[:2]
        w, h = (save.get("size") or [420, 520])[:2]
        w, h = max(float(w), 300.0), max(float(h), 300.0)
        nodes.append({"id": node_id, "type": "PreviewImage", "pos": [float(x) + w + 40, float(y)], "size": [w, h], "flags": {},
                      "order": int(save.get("order") or 0) + 1, "mode": 0,
                      # igual que los nodos de vista previa del editor de RunningHub (salidas image_urls e images)
                      "inputs": [{"label": "images", "name": "images", "type": "IMAGE", "link": link_id}],
                      "outputs": [{"label": "image_urls", "name": "image_urls", "type": "STRING", "links": None},
                                  {"label": "images", "name": "images", "type": "IMAGE", "links": None}],
                      "title": WEB_PREVIEW_TITLE, "properties": {"Node name for S&R": "PreviewImage", "widget_ue_connectable": {}},
                      "widgets_values": [], "widgets_values_named": {},
                      "color": "#C2410C", "bgcolor": "#3B2218"})
        links.append([link_id, src[1], src[2], node_id, 0, "IMAGE"])
        origin = find(src[1])
        outs = origin.get("outputs") if origin else None
        if isinstance(outs, list) and int(src[2]) < len(outs) and isinstance(outs[int(src[2])], dict):
            o = outs[int(src[2])]
            if not isinstance(o.get("links"), list):
                o["links"] = []
            o["links"].append(link_id)
        flow["last_node_id"] = node_id
        flow["last_link_id"] = link_id
    for n in nodes:   # el editor de RunningHub guarda también los valores por nombre
        named, w = n.get("widgets_values_named"), n.get("widgets_values")
        if isinstance(named, dict) and isinstance(w, list) and len(named) == len(w):
            for k, v in zip(list(named.keys()), w):
                named[k] = v
    return flow


def skip_captioner(flow, nodes, prompt):
    """El «Runninghub Captioner» (descripción automática con IA de RunningHub) falla seguido en la web:
    se apaga y el texto que recibía (p. ej. el del Deepcleaner) pasa a ser el prompt del panel."""
    links = flow.get("links")
    if not isinstance(links, list):
        return
    for cap in [n for n in nodes if "captioner" in str(n.get("type", "")).lower()]:
        cap["mode"] = 2
        for o in cap.get("outputs") or []:
            for lid in list(o.get("links") or []):
                l = next((x for x in links if isinstance(x, list) and x[0] == lid), None)
                if not l:
                    continue
                links.remove(l)
                target = next((n for n in nodes if n.get("id") == l[3]), None)
                if not target:
                    continue
                ins = target.get("inputs") or []
                inp = next((i for i in ins if i.get("link") == lid), None)
                tw = target.get("widgets_values")
                if inp and inp.get("widget") and isinstance(tw, list) and tw:
                    if ins.index(inp) == len(ins) - 1:
                        ins.remove(inp)
                    else:
                        inp["link"] = None
                    tw[0] = prompt
                elif inp:
                    inp["link"] = None
                    target["mode"] = 2
            if isinstance(o.get("links"), list):
                o["links"] = []


def show_in_folder(path):
    try:
        subprocess.Popen(["explorer.exe", "/select,", os.path.normpath(path)])
    except Exception:
        open_url(QtCore.QUrl.fromLocalFile(os.path.dirname(path)).toString())


def coins_text(data):
    c = parse_credits(data)
    return ("%s %s" % (fmt_credits(c), CREDIT_UNIT)) if c is not None else ""


def open_url(url):
    QtGui.QDesktopServices.openUrl(QtCore.QUrl(url))


# --------------------------------------------------------------------------
# Piezas de la interfaz
# --------------------------------------------------------------------------
class FlowLayout(QtWidgets.QLayout):
    """Acomoda los botones en filas y salta de línea cuando no caben."""

    def __init__(self, parent=None, spacing=5):
        super().__init__(parent)
        self._items = []
        self._sp = spacing
        self.setContentsMargins(0, 0, 0, 0)

    def addItem(self, item):
        self._items.append(item)

    def count(self):
        return len(self._items)

    def itemAt(self, i):
        return self._items[i] if 0 <= i < len(self._items) else None

    def takeAt(self, i):
        return self._items.pop(i) if 0 <= i < len(self._items) else None

    def hasHeightForWidth(self):
        return True

    def heightForWidth(self, w):
        return self._do(QtCore.QRect(0, 0, w, 0), True)

    def setGeometry(self, rect):
        super().setGeometry(rect)
        self._do(rect, False)

    def sizeHint(self):
        return self.minimumSize()

    def minimumSize(self):
        s = QtCore.QSize()
        for it in self._items:
            s = s.expandedTo(it.minimumSize())
        return s

    def _do(self, rect, test):
        x, y, line = rect.x(), rect.y(), 0
        for it in self._items:
            hint = it.sizeHint()
            nx = x + hint.width() + self._sp
            if nx - self._sp > rect.right() + 1 and line > 0:
                x, y = rect.x(), y + line + self._sp
                nx, line = x + hint.width() + self._sp, 0
            if not test:
                it.setGeometry(QtCore.QRect(QtCore.QPoint(x, y), hint))
            x, line = nx, max(line, hint.height())
        return y + line - rect.y()


class ClickRow(QtWidgets.QWidget):
    clicked = QtCore.Signal()

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setCursor(QtCore.Qt.PointingHandCursor)

    def mouseReleaseEvent(self, e):
        if e.button() == QtCore.Qt.LeftButton and self.rect().contains(_ev_pos(e).toPoint()):
            self.clicked.emit()
        super().mouseReleaseEvent(e)


class ClickLabel(QtWidgets.QLabel):
    clicked = QtCore.Signal()

    def mouseReleaseEvent(self, e):
        if e.button() == QtCore.Qt.LeftButton:
            self.clicked.emit()
        super().mouseReleaseEvent(e)


class DragFileButton(QtWidgets.QPushButton):
    """Botón que se arrastra como un archivo (al lienzo de RunningHub)."""

    def __init__(self, text, path, parent=None):
        super().__init__(text, parent)
        self.path = path
        self._press = None

    def mousePressEvent(self, e):
        if e.button() == QtCore.Qt.LeftButton:
            self._press = e.pos()
        super().mousePressEvent(e)

    def mouseMoveEvent(self, e):
        if self._press is not None and (e.pos() - self._press).manhattanLength() >= QtWidgets.QApplication.startDragDistance():
            self._press = None
            md = QtCore.QMimeData()
            md.setUrls([QtCore.QUrl.fromLocalFile(self.path)])
            drag = QtGui.QDrag(self)
            drag.setMimeData(md)
            run = getattr(drag, "exec", None) or drag.exec_
            run(QtCore.Qt.CopyAction)
            self.setDown(False)
            return
        super().mouseMoveEvent(e)

    def mouseReleaseEvent(self, e):
        self._press = None
        super().mouseReleaseEvent(e)


class ReloadButton(QtWidgets.QAbstractButton):
    """Botón redondo para volver a leer los créditos: gira mientras consulta y queda verde un momento al terminar."""

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setFixedSize(34, 34)
        self.setCursor(QtCore.Qt.PointingHandCursor)
        self.setToolTip("Actualizar créditos")
        self.setAccessibleName("Actualizar créditos")
        self.angle = 0
        self.spinning = False
        self.ok_until = 0.0
        self._pm = {}
        self._timer = QtCore.QTimer(self)
        self._timer.setInterval(33)
        self._timer.timeout.connect(self._tick)

    def _tick(self):
        if self.spinning:
            self.angle = (self.angle + 12) % 360
        elif time.time() > self.ok_until:
            self._timer.stop()
        self.update()

    def set_spinning(self, on):
        self.spinning = bool(on)
        if on:
            self.ok_until = 0.0
            self._timer.start()
        self.update()

    def stop(self, ok):
        self.spinning = False
        self.angle = 0
        if ok:
            self.ok_until = time.time() + 1.2
            self._timer.start()
        self.update()

    def enterEvent(self, e):
        self.update()
        super().enterEvent(e)

    def leaveEvent(self, e):
        self.update()
        super().leaveEvent(e)

    def _pixmap(self, color):
        if color not in self._pm:
            self._pm[color] = icon_pixmap("refresh", color, 16, 1.8)
        return self._pm[color]

    def paintEvent(self, e):
        p = QtGui.QPainter(self)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        p.setRenderHint(QtGui.QPainter.SmoothPixmapTransform)
        hot = self.underMouse()
        p.setPen(QtGui.QPen(QtGui.QColor(BORDER3 if hot else BORDER2), 1))
        p.setBrush(QtGui.QColor(SURF2))
        p.drawEllipse(QtCore.QRectF(0.5, 0.5, self.width() - 1, self.height() - 1))
        showing_ok = not self.spinning and time.time() < self.ok_until
        color = GREEN if showing_ok else ACCENT if self.spinning else TEXT if hot else SOFT
        p.translate(self.width() / 2.0, self.height() / 2.0)
        if self.spinning:
            p.rotate(self.angle)
        p.drawPixmap(QtCore.QRectF(-8, -8, 16, 16), self._pixmap(color), QtCore.QRectF(self._pixmap(color).rect()))
        p.end()


class Switch(QtWidgets.QAbstractButton):
    """Interruptor de encendido (se comporta como una casilla)."""

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setCheckable(True)
        self.setCursor(QtCore.Qt.PointingHandCursor)
        self.setFixedSize(38, 22)
        self.setFocusPolicy(QtCore.Qt.TabFocus)

    def sizeHint(self):
        return QtCore.QSize(38, 22)

    def paintEvent(self, e):
        p = QtGui.QPainter(self)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        on = self.isChecked()
        p.setPen(QtCore.Qt.NoPen)
        p.setBrush(QtGui.QColor(ACCENT if on else BORDER3))
        p.drawRoundedRect(QtCore.QRectF(0, 0, 38, 22), 11, 11)
        p.setBrush(QtGui.QColor("#FFFFFF"))
        p.drawEllipse(QtCore.QRectF(19 if on else 3, 3, 16, 16))
        p.end()


class StateIcon(QtWidgets.QWidget):
    """Reloj (en cola), carita que gira (generando), carita quieta (listo) o triste en rojo (error)."""

    def __init__(self, size=18, quiet=False, run_period=1.4, parent=None):
        super().__init__(parent)
        self.setFixedSize(size, size)
        self.state = "idle"
        self.quiet = quiet
        self.run_period = run_period
        self._t0 = time.time()
        self._timer = QtCore.QTimer(self)
        self._timer.setInterval(33)
        self._timer.timeout.connect(self.update)

    def set_state(self, state):
        if state == self.state:
            return
        self.state = state
        if state in ("queue", "run"):
            self._t0 = time.time()
            self._timer.start()
        else:
            self._timer.stop()
        self.update()

    def hideEvent(self, e):
        self._timer.stop()
        super().hideEvent(e)

    def showEvent(self, e):
        if self.state in ("queue", "run"):
            self._timer.start()
        super().showEvent(e)

    def paintEvent(self, e):
        if self.state == "idle":
            return
        p = QtGui.QPainter(self)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        p.scale(self.width() / 24.0, self.height() / 24.0)
        el = time.time() - self._t0
        width = 1.8 if self.quiet else 1.9
        if self.state == "queue":
            color = QtGui.QColor(MUTED if self.quiet else TEXT)
            if self.quiet:
                p.setOpacity(0.8)
            pen = QtGui.QPen(color, width)
            pen.setCapStyle(QtCore.Qt.RoundCap)
            p.setPen(pen)
            p.setBrush(QtCore.Qt.NoBrush)
            p.drawEllipse(QtCore.QPointF(12, 12), 9, 9)
            p.drawLine(QtCore.QPointF(12, 12), QtCore.QPointF(12, 8.2))
            p.translate(12, 12)
            p.rotate((el / 2.4) * 360.0 % 360.0)
            p.drawLine(QtCore.QPointF(0, 0), QtCore.QPointF(3.6, 0))
            p.end()
            return
        sad = self.state == "error"
        color = QtGui.QColor(RED if sad else ACCENT)
        if self.state == "run":
            if self.quiet:
                p.setOpacity(0.75)
            p.translate(12, 12)
            p.rotate((el / self.run_period) * 360.0 % 360.0)
            p.translate(-12, -12)
        pen = QtGui.QPen(color, width)
        pen.setCapStyle(QtCore.Qt.RoundCap)
        p.setPen(pen)
        p.setBrush(QtCore.Qt.NoBrush)
        p.drawEllipse(QtCore.QPointF(12, 12), 9, 9)
        p.setBrush(color)
        p.drawEllipse(QtCore.QPointF(9, 10), 0.6, 0.6)
        p.drawEllipse(QtCore.QPointF(15, 10), 0.6, 0.6)
        p.setBrush(QtCore.Qt.NoBrush)
        mouth = QtGui.QPainterPath()
        if sad:
            mouth.moveTo(8.5, 16.2)
            mouth.cubicTo(10.4, 13.9, 13.6, 13.9, 15.5, 16.2)
        else:
            mouth.moveTo(8.5, 14)
            mouth.cubicTo(10.4, 16.3, 13.6, 16.3, 15.5, 14)
        p.drawPath(mouth)
        p.end()


class Card(QtWidgets.QFrame):
    """Tarjeta numerada con título; se pliega al tocar el encabezado."""

    def __init__(self, num, title, collapsible=True, chevron=True, opened=True, parent=None):
        super().__init__(parent)
        self.setObjectName("card")
        self.collapsible = collapsible
        self.opened = opened
        self.allowed = True
        lay = QtWidgets.QVBoxLayout(self)
        lay.setContentsMargins(0, 0, 0, 0)
        lay.setSpacing(0)
        self.head = ClickRow() if collapsible else QtWidgets.QWidget()
        hl = QtWidgets.QHBoxLayout(self.head)
        hl.setContentsMargins(14, 12, 14, 12)
        hl.setSpacing(10)
        n = QtWidgets.QLabel(num)
        n.setObjectName("cardnum")
        t = QtWidgets.QLabel(title)
        t.setObjectName("cardtitle")
        hl.addWidget(n)
        hl.addWidget(t)
        hl.addStretch(1)
        self.head_lay = hl
        self.chev = None
        if collapsible and chevron:
            self.chev = QtWidgets.QLabel()
            self.chev.setFixedSize(14, 14)
            hl.addWidget(self.chev)
        if collapsible:
            self.head.clicked.connect(self.toggle)
        lay.addWidget(self.head)
        self.body = QtWidgets.QWidget()
        self.body_lay = QtWidgets.QVBoxLayout(self.body)
        self.body_lay.setContentsMargins(14, 0, 14, 14)
        self.body_lay.setSpacing(9)
        lay.addWidget(self.body)
        self._apply()

    def add_head(self, w):
        pos = self.head_lay.count() - (1 if self.chev is not None else 0)
        self.head_lay.insertWidget(pos, w)

    def toggle(self):
        self.set_open(not self.opened)

    def set_open(self, on):
        self.opened = bool(on)
        self._apply()

    def set_allowed(self, on):
        self.allowed = bool(on)
        self._apply()

    def _apply(self):
        self.body.setVisible(self.opened and self.allowed)
        if self.chev is not None:
            self.chev.setPixmap(icon_pixmap("up" if self.opened else "down", MUTED, 14, 2))


# --------------------------------------------------------------------------
# Visor antes / después
# --------------------------------------------------------------------------
class CompareView(QtWidgets.QWidget):
    """Visor: muestra la imagen base, el render o los dos con una barra para comparar."""
    doubleClicked = QtCore.Signal()

    def __init__(self, parent=None, placeholder="Aquí aparecerá tu render", radius=14):
        super().__init__(parent)
        self.before = QtGui.QPixmap()
        self.after = QtGui.QPixmap()
        self.split = 0.5
        self.mode = "compare"
        self.radius = radius
        self.placeholder = placeholder
        self.sub_placeholder = ""
        self._cache = {}
        self._drag = False
        self.overlays = []
        self.setMinimumSize(320, 200)
        self.setMouseTracking(True)

    def set_images(self, before, after):
        self.before = before if isinstance(before, QtGui.QPixmap) else QtGui.QPixmap(before or "")
        self.after = after if isinstance(after, QtGui.QPixmap) else QtGui.QPixmap(after or "")
        self._cache.clear()
        self.split = 0.5
        self.update()
        self.layout_overlays()

    def has_images(self):
        return not self.after.isNull()

    def both(self):
        return not self.before.isNull() and not self.after.isNull()

    def set_mode(self, mode):
        self.mode = mode
        self.update()

    def shown_mode(self):
        if self.both():
            return self.mode
        return "after" if not self.after.isNull() else ("before" if not self.before.isNull() else "none")

    def _target(self):
        ref = self.after if not self.after.isNull() else self.before
        r = self.rect()
        if ref.isNull():
            return r
        s = ref.size()
        s.scale(r.size(), QtCore.Qt.KeepAspectRatio)
        return QtCore.QRect(r.x() + (r.width() - s.width()) // 2, r.y() + (r.height() - s.height()) // 2,
                            s.width(), s.height())

    def _scaled(self, key, pm, size):
        k = (key, size.width(), size.height())
        if k not in self._cache:
            self._cache[k] = pm.scaled(size, QtCore.Qt.IgnoreAspectRatio, QtCore.Qt.SmoothTransformation)
        return self._cache[k]

    def resizeEvent(self, e):
        self._cache.clear()
        super().resizeEvent(e)
        self.layout_overlays()

    def layout_overlays(self):
        t = self._target()
        bottom = t.bottom() - 16
        for w in self.overlays:
            if w.isHidden():
                continue
            hint = w.sizeHint().width()
            width = int(max(w.minimumWidth(), min(max(hint, 300), t.width() * 0.8, t.width() - 32)))
            if w.property("anchorLeft"):
                width = int(max(280, min(470, t.width() - 32)))
            h = w.heightForWidth(width)
            if h <= 0:
                h = w.sizeHint().height()
            x = t.left() + 16 if w.property("anchorLeft") else t.center().x() - width / 2
            w.setGeometry(int(x), int(max(t.top() + 8, bottom - h)), width, int(h))
            w.raise_()

    def _pill(self, p, text, x, y, right=False):
        f = QtGui.QFont(self.font())
        f.setPixelSize(12)
        f.setWeight(QtGui.QFont.Medium)
        p.setFont(f)
        w = p.fontMetrics().horizontalAdvance(text) + 20
        r = QtCore.QRectF(x - w if right else x, y - 22, w, 22)
        p.setPen(QtCore.Qt.NoPen)
        p.setBrush(QtGui.QColor(14, 15, 18, 184))
        p.drawRoundedRect(r, 11, 11)
        p.setPen(QtGui.QColor(TEXT))
        p.drawText(r, QtCore.Qt.AlignCenter, text)

    def paintEvent(self, e):
        p = QtGui.QPainter(self)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        p.setRenderHint(QtGui.QPainter.SmoothPixmapTransform)
        mode = self.shown_mode()
        if mode == "none":
            c = self.rect().center()
            p.setOpacity(0.18)
            p.drawPixmap(QtCore.QRect(c.x() - 28, c.y() - 58, 56, 56), logo_pixmap(56, MUTED))
            p.setOpacity(1)
            f = QtGui.QFont(self.font())
            f.setPixelSize(14)
            p.setFont(f)
            p.setPen(QtGui.QColor(MUTED))
            p.drawText(QtCore.QRect(0, c.y() + 6, self.width(), 22), QtCore.Qt.AlignCenter, self.placeholder)
            if self.sub_placeholder:
                f.setPixelSize(12)
                p.setFont(f)
                p.setPen(QtGui.QColor(DIM))
                p.drawText(QtCore.QRect(0, c.y() + 30, self.width(), 20), QtCore.Qt.AlignCenter, self.sub_placeholder)
            return
        t = self._target()
        clip = QtGui.QPainterPath()
        clip.addRoundedRect(QtCore.QRectF(t), self.radius, self.radius)
        p.setClipPath(clip)
        p.fillRect(t, QtGui.QColor("#000000"))
        if mode == "before":
            p.drawPixmap(t, self._scaled("b", self.before, t.size()))
        elif mode == "after":
            p.drawPixmap(t, self._scaled("a", self.after, t.size()))
        else:
            x = t.x() + int(t.width() * self.split)
            p.drawPixmap(t, self._scaled("b", self.before, t.size()))
            p.save()
            p.setClipRect(QtCore.QRect(x, t.y(), t.right() - x + 1, t.height()), QtCore.Qt.IntersectClip)
            p.drawPixmap(t, self._scaled("a", self.after, t.size()))
            p.restore()
            p.fillRect(QtCore.QRectF(x - 1, t.top(), 2, t.height()), QtGui.QColor(ACCENT))
            cy = t.center().y()
            p.setPen(QtCore.Qt.NoPen)
            p.setBrush(QtGui.QColor(ACCENT))
            p.drawEllipse(QtCore.QPointF(x, cy), 17, 17)
            pen = QtGui.QPen(QtGui.QColor(BG), 2.0)
            pen.setCapStyle(QtCore.Qt.RoundCap)
            pen.setJoinStyle(QtCore.Qt.RoundJoin)
            p.setPen(pen)
            for sx in (-1, 1):
                path = QtGui.QPainterPath(QtCore.QPointF(x + sx * 1.5, cy - 4.5))
                path.lineTo(x + sx * 6, cy)
                path.lineTo(x + sx * 1.5, cy + 4.5)
                p.drawPath(path)
        if self.both():
            if mode == "compare":
                self._pill(p, "Antes", t.left() + 14, t.bottom() - 14)
                self._pill(p, "Después", t.right() - 14, t.bottom() - 14, right=True)
            else:
                self._pill(p, "Antes" if mode == "before" else "Después", t.left() + 14, t.bottom() - 14)
        p.end()

    def _move(self, e):
        t = self._target()
        if t.width() > 0:
            self.split = min(1.0, max(0.0, (_ev_pos(e).x() - t.x()) / float(t.width())))
            self.update()

    def mousePressEvent(self, e):
        if e.button() == QtCore.Qt.LeftButton and self.shown_mode() == "compare":
            self._drag = True
            self._move(e)

    def mouseMoveEvent(self, e):
        self.setCursor(QtCore.Qt.SplitHCursor if self.shown_mode() == "compare" else QtCore.Qt.ArrowCursor)
        if self._drag and e.buttons() & QtCore.Qt.LeftButton:
            self._move(e)

    def mouseReleaseEvent(self, e):
        self._drag = False

    def mouseDoubleClickEvent(self, e):
        self.doubleClicked.emit()


class CompareDialog(QtWidgets.QDialog):
    """Comparador en pantalla completa."""

    def __init__(self, before, after, title, parent=None):
        super().__init__(parent)
        ensure_brand()
        self.setObjectName("refineDialog")
        self.setStyleSheet(STYLE)
        self.setWindowTitle("Comparar · " + title)
        self.setWindowIcon(app_icon())
        self.setWindowFlags(self.windowFlags() | QtCore.Qt.WindowMaximizeButtonHint)
        lay = QtWidgets.QVBoxLayout(self)
        lay.setContentsMargins(18, 14, 18, 12)
        self.view = CompareView(self)
        self.view.set_images(before, after)
        lay.addWidget(self.view, 1)
        hint = QtWidgets.QLabel("Arrastra la barra para comparar la imagen base (izquierda) con el render (derecha) · Esc para cerrar")
        hint.setObjectName("hint")
        lay.addWidget(hint)
        self.resize(1280, 800)


# --------------------------------------------------------------------------
# Cuenta
# --------------------------------------------------------------------------
class AccountPage(QtWidgets.QWidget):
    """Conecta la cuenta de RunningHub: API key + Workflow ID del flujo en tu workspace."""
    KEY_RE = re.compile(r"^[A-Za-z0-9_\-]{20,80}$")
    saved = QtCore.Signal()

    def __init__(self, cfg, panel=None):
        super().__init__(panel)
        self.setObjectName("page")
        self.panel = panel
        self.cfg = dict(cfg)
        self.connected = False
        outer = QtWidgets.QVBoxLayout(self)
        outer.setContentsMargins(0, 0, 0, 0)
        scroll = QtWidgets.QScrollArea()
        scroll.setWidgetResizable(True)
        scroll.setFrameShape(QtWidgets.QFrame.NoFrame)
        scroll.setHorizontalScrollBarPolicy(QtCore.Qt.ScrollBarAlwaysOff)
        body = QtWidgets.QWidget()
        body.setObjectName("scrollBody")
        scroll.setWidget(body)
        outer.addWidget(scroll)
        lay = QtWidgets.QVBoxLayout(body)
        lay.setContentsMargins(14, 14, 14, 14)
        lay.setSpacing(10)

        title = QtWidgets.QLabel("Cuenta de RunningHub")
        title.setObjectName("pagetitle")
        lay.addWidget(title)
        intro = QtWidgets.QLabel("Solo se hace una vez y sirve en 3ds Max, SketchUp y Revit. Tus créditos siguen en "
                                 "RunningHub: el plugin solo usa tu API key para enviar los renders.")
        intro.setObjectName("hint")
        intro.setWordWrap(True)
        lay.addWidget(intro)
        links = QtWidgets.QWidget()
        fl = FlowLayout(links, spacing=14)
        for text, key in (("Abrir RunningHub", "site_url"), ("Ver mi API key", "api_key_url"),
                          ("Abrir mi workspace", "workspace_url")):
            b = QtWidgets.QPushButton(text)
            b.setObjectName("link")
            b.setCursor(QtCore.Qt.PointingHandCursor)
            b.clicked.connect(lambda _=False, k=key: open_url(self.cfg.get(k) or self.cfg.get("site_url", "")))
            fl.addWidget(b)
        lay.addWidget(links)

        lay.addSpacing(4)
        lbl = QtWidgets.QLabel("API key")
        lbl.setObjectName("soft")
        lay.addWidget(lbl)
        row = QtWidgets.QHBoxLayout()
        row.setSpacing(6)
        self.key = QtWidgets.QLineEdit(self.cfg.get("api_key", ""))
        self.key.setEchoMode(QtWidgets.QLineEdit.Password)
        self.key.setPlaceholderText("Pega tu API key de RunningHub")
        b_paste = QtWidgets.QPushButton("Pegar")
        b_paste.setObjectName("secondary")
        b_paste.clicked.connect(lambda: self._take_clipboard(force=True))
        self.b_eye = QtWidgets.QToolButton()
        self.b_eye.setObjectName("small")
        self.b_eye.setCheckable(True)
        self.b_eye.setIcon(make_icon("eye", SOFT, 16, on=ACCENT))
        self.b_eye.setToolTip("Mostrar u ocultar la clave")
        self.b_eye.toggled.connect(lambda on: self.key.setEchoMode(
            QtWidgets.QLineEdit.Normal if on else QtWidgets.QLineEdit.Password))
        row.addWidget(self.key, 1)
        row.addWidget(b_paste)
        row.addWidget(self.b_eye)
        lay.addLayout(row)

        lbl = QtWidgets.QLabel("Workflow ID")
        lbl.setObjectName("soft")
        lay.addWidget(lbl)
        roww = QtWidgets.QHBoxLayout()
        roww.setSpacing(6)
        self.workflow = QtWidgets.QLineEdit(self.cfg.get("workflow_id", ""))
        self.workflow.setPlaceholderText("ID o dirección …/workflow/2114…")
        b_paste_wf = QtWidgets.QPushButton("Pegar")
        b_paste_wf.setObjectName("secondary")
        b_paste_wf.clicked.connect(lambda: self.workflow.setText(
            parse_workflow_id(QtWidgets.QApplication.clipboard().text())))
        roww.addWidget(self.workflow, 1)
        roww.addWidget(b_paste_wf)
        lay.addLayout(roww)
        how = QtWidgets.QLabel("Sube <i>Refine AI.ken Contextos API.json</i> a tu workspace, pulsa <b>Guardar</b> y "
                               "córrelo <b>una vez</b> desde la web. Luego copia la dirección de la página y pégala aquí.")
        how.setObjectName("hint")
        how.setWordWrap(True)
        lay.addWidget(how)
        self.b_flow = QtWidgets.QPushButton("Guardar el flujo (.json) en…")
        self.b_flow.setObjectName("secondary")
        self.b_flow.setToolTip("Copia el flujo que trae el plugin para subirlo a RunningHub")
        self.b_flow.clicked.connect(self._export_flow)
        self.b_flow.setVisible(bool(bundled_flow_path()))
        lay.addWidget(self.b_flow)

        lbl = QtWidgets.QLabel("Servidor")
        lbl.setObjectName("soft")
        lay.addWidget(lbl)
        self.server = QtWidgets.QComboBox()
        self.server.setEditable(True)
        self.server.addItems(["https://www.runninghub.ai", "https://www.runninghub.cn"])
        self.server.setCurrentText(self.cfg.get("base_url", DEFAULT_CONFIG["base_url"]))
        lay.addWidget(self.server)

        lay.addSpacing(4)
        self.b_ok = QtWidgets.QPushButton("Verificar y guardar")
        self.b_ok.setObjectName("primary")
        self.b_ok.clicked.connect(self.verify)
        lay.addWidget(self.b_ok)
        self.msg = QtWidgets.QLabel("")
        self.msg.setObjectName("hint")
        self.msg.setWordWrap(True)
        self.msg.setTextFormat(QtCore.Qt.RichText)
        lay.addWidget(self.msg)
        more = QtWidgets.QHBoxLayout()
        more.setSpacing(18)
        self.b_billing = QtWidgets.QPushButton("Ver consumo")
        self.b_adv = QtWidgets.QPushButton("Ajustes avanzados…")
        for b in (self.b_billing, self.b_adv):
            b.setObjectName("link")
            b.setCursor(QtCore.Qt.PointingHandCursor)
            more.addWidget(b)
        more.addStretch(1)
        self.b_billing.clicked.connect(lambda: open_url(self.cfg.get("billing_url", "") or self.cfg.get("site_url", "")))
        lay.addLayout(more)
        lay.addStretch(1)
        self._show_state()

    def load(self, cfg):
        self.cfg = dict(cfg)
        self.key.setText(self.cfg.get("api_key", ""))
        self.workflow.setText(self.cfg.get("workflow_id", ""))
        self.server.setCurrentText(self.cfg.get("base_url", DEFAULT_CONFIG["base_url"]))
        self._show_state()

    def _show_state(self):
        if not self.cfg.get("api_key"):
            self.msg.setText(dot(RED, "Sin cuenta conectada"))
        elif not self.cfg.get("workflow_id") and not self.cfg.get("app_id"):
            self.msg.setText(dot("#E0B050", "Cuenta conectada · falta el Workflow ID de tu flujo"))
        else:
            self.msg.setText(dot(GREEN, "Conectada · sirve en los tres programas"))

    def _export_flow(self):
        src = bundled_flow_path()
        if not src:
            return self.msg.setText("No encuentro el flujo dentro del plugin.")
        dest, _ = QtWidgets.QFileDialog.getSaveFileName(
            self, "Guardar flujo", os.path.join(os.path.expanduser("~"), "Desktop", os.path.basename(src)),
            "Flujo de ComfyUI (*.json)")
        if dest:
            import shutil
            shutil.copyfile(src, dest)
            self.msg.setText("Flujo guardado en: " + dest)

    def _take_clipboard(self, force=False):
        text = (QtWidgets.QApplication.clipboard().text() or "").strip()
        if text and (force or self.KEY_RE.match(text)) and text != self.key.text().strip():
            if self.KEY_RE.match(text):
                self.key.setText(text)
                self.msg.setText("API key pegada desde el portapapeles. Pulsa «Verificar y guardar».")
            elif force:
                self.msg.setText("Lo que hay en el portapapeles no parece una API key.")

    def result_config(self):
        c = dict(self.cfg)
        c["api_key"] = self.key.text().strip()
        c["workflow_id"] = parse_workflow_id(self.workflow.text())
        c["base_url"] = self.server.currentText().strip() or DEFAULT_CONFIG["base_url"]
        return c

    def verify(self):
        c = self.result_config()
        if not c["api_key"]:
            return self.msg.setText("Pega primero tu API key.")
        if not c["workflow_id"]:
            self.workflow.setFocus()
        save_config(c)
        self.cfg = c
        self.connected = True
        QtWidgets.QApplication.setOverrideCursor(QtCore.Qt.WaitCursor)
        try:
            data = RunningHubClient(c["api_key"], c["base_url"]).account_status()
            extra = coins_text(data)
            color, text = GREEN, "<b>Cuenta conectada</b>" + (" · %s" % extra if extra else "")
            if not c["workflow_id"]:
                color, text = "#E0B050", text + ".<br>Falta el Workflow ID de tu flujo."
            else:
                try:
                    ids = RunningHubClient(c["api_key"], c["base_url"]).workflow_node_ids(c["workflow_id"])
                except (RHError, ValueError, TypeError):
                    ids = None
                if ids and not {str(c["node_image"]), str(c["node_prompt"])} <= ids:
                    color, text = "#E0B050", text + ".<br>Ese Workflow ID no parece el flujo de Refine AI.ken."
                elif ids and str(c.get("node_site")) not in ids:
                    color, text = "#E0B050", text + ".<br>Ese flujo es una versión anterior (sin foto del lugar). Sube el flujo nuevo."
                elif ids:
                    text += " · flujo encontrado. Ya puedes generar."
                else:
                    text += ". Ya puedes generar."
            self.msg.setText(dot(color, text))
        except RHError as e:
            self.msg.setText(dot("#E0B050", "Clave guardada, pero no se pudieron leer los créditos (%s). "
                                            "Haz un render de prueba en 1K para confirmar." % e))
        finally:
            QtWidgets.QApplication.restoreOverrideCursor()
        self.b_ok.setText("Verificar de nuevo")
        self.saved.emit()


class SettingsDialog(QtWidgets.QDialog):
    def __init__(self, cfg, parent=None):
        super().__init__(parent)
        ensure_brand()
        self.setObjectName("refineDialog")
        self.setStyleSheet(STYLE)
        self.setWindowTitle("Ajustes avanzados · %s" % APP_NAME)
        self.cfg = dict(cfg)
        form = QtWidgets.QFormLayout(self)
        form.setContentsMargins(18, 16, 18, 14)
        form.setSpacing(8)

        self.api_key = QtWidgets.QLineEdit(cfg["api_key"])
        self.api_key.setEchoMode(QtWidgets.QLineEdit.Password)
        self.app = QtWidgets.QLineEdit(cfg.get("app_id", ""))
        self.app.setPlaceholderText("vacío = usar el Workflow ID (recomendado)")
        self.app.setToolTip("Opcional: ID de una AI App publicada (runninghub.ai/ai-detail/<ID>). "
                            "Déjalo vacío para usar tu propio flujo por Workflow ID.")
        self.workflow = QtWidgets.QLineEdit(cfg["workflow_id"])
        self.workflow.setPlaceholderText("ID o dirección …/workflow/2114…")
        self.base_url = QtWidgets.QComboBox()
        self.base_url.setEditable(True)
        self.base_url.addItems(["https://www.runninghub.ai", "https://www.runninghub.cn"])
        self.base_url.setCurrentText(cfg["base_url"])
        self.base_prompt = QtWidgets.QPlainTextEdit(cfg["base_prompt"])
        self.base_prompt.setFixedHeight(54)
        self.api_url = QtWidgets.QLineEdit(cfg["api_key_url"])
        self.out_dir = QtWidgets.QLineEdit(cfg["output_dir"])
        self.out_dir.setPlaceholderText("vacío = carpeta 'Refine_AI_Renders' junto a la escena")

        form.addRow("API key:", self.api_key)
        form.addRow("Workflow ID:", self.workflow)
        form.addRow("AI App ID (opcional):", self.app)
        form.addRow("Servidor:", self.base_url)
        form.addRow("Prompt base:", self.base_prompt)
        form.addRow("Página de API key:", self.api_url)
        form.addRow("Carpeta de salida:", self.out_dir)

        adv = QtWidgets.QGroupBox("IDs de nodos del flujo (solo si cambias el flujo)")
        g = QtWidgets.QFormLayout(adv)
        self.nodes = {}
        for key, label in (("node_image", "Imagen (LoadImage)"), ("node_prompt", "Prompt (CLIPTextEncode)"),
                           ("node_scale", "Escala (PrimitiveFloat)"), ("node_save", "Guardar (SaveImage)"),
                           ("node_seed", "Semilla Klein (KSampler)"), ("node_seed_refine", "Semilla Z-Image (KSamplerAdv.)"),
                           ("node_site", "Foto del lugar (LoadImage)"),
                           ("cproxy_full_value", "Corona Proxy: valor malla completa"),
                           ("vrayproxy_full_value", "V-Ray Proxy: valor malla completa"),
                           ("scale_1k", "Valor escala 1K"), ("scale_2k", "Valor escala 2K"),
                           ("scale_4k", "Valor escala 4K")):
            w = QtWidgets.QLineEdit(str(cfg.get(key, DEFAULT_CONFIG.get(key, ""))))
            w.setMaximumWidth(120)
            self.nodes[key] = w
            g.addRow(label + ":", w)
        form.addRow(adv)

        btns = QtWidgets.QDialogButtonBox(QtWidgets.QDialogButtonBox.Save | QtWidgets.QDialogButtonBox.Cancel)
        btns.accepted.connect(self.accept)
        btns.rejected.connect(self.reject)
        form.addRow(btns)
        self.resize(560, 0)

    def result_config(self):
        c = dict(self.cfg)
        c["api_key"] = self.api_key.text().strip()
        c["app_id"] = self.app.text().strip()
        c["workflow_id"] = parse_workflow_id(self.workflow.text())
        c["base_url"] = self.base_url.currentText().strip()
        c["base_prompt"] = self.base_prompt.toPlainText().strip()
        c["api_key_url"] = self.api_url.text().strip() or DEFAULT_CONFIG["api_key_url"]
        c["output_dir"] = self.out_dir.text().strip()
        for k, w in self.nodes.items():
            c[k] = w.text().strip()
        return c


# --------------------------------------------------------------------------
# Historial
# --------------------------------------------------------------------------
def history_title(r):
    if r.get("seed"):
        parts = ["%s · v%s" % (r.get("res", "?"), r["seed"])]
    else:
        parts = ["%s%s" % (r.get("res", "?"), " · web" if r.get("via") == "web" else "")]
    ctx = r.get("context")
    if ctx and ctx != "ninguno":
        parts.append(CTX_NAMES.get(ctx, str(ctx).capitalize()))
    if r.get("hour") not in (None, ""):
        try:
            parts.append("%02d:00" % int(r["hour"]))
        except (TypeError, ValueError):
            pass
    return " · ".join(parts)


def history_meta(r):
    when = r.get("time") or ""
    try:
        d = datetime.datetime.fromisoformat(when[:19])
        months = ("ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic")
        when = "%d %s %02d:%02d" % (d.day, months[d.month - 1], d.hour, d.minute)
    except (ValueError, TypeError):
        when = when[:16].replace("T", " ")
    parts = [when, r.get("app") or "3ds Max"]
    if cost_text(r):
        parts.append(cost_text(r))
    if r.get("via") == "web":
        parts.append("web · créditos gratis")
    return " · ".join(p for p in parts if p)


class HistoryPage(QtWidgets.QWidget):
    """Historial de generaciones (compartido entre programas); la elegida se ve en el visor."""

    def __init__(self, panel):
        super().__init__(panel)
        self.setObjectName("page")
        self.panel = panel
        self.items = []
        self.current = None
        lay = QtWidgets.QVBoxLayout(self)
        lay.setContentsMargins(14, 14, 14, 14)
        lay.setSpacing(8)
        title = QtWidgets.QLabel("Historial")
        title.setObjectName("pagetitle")
        lay.addWidget(title)
        self.lbl_count = QtWidgets.QLabel()
        self.lbl_count.setObjectName("hint")
        self.lbl_count.setWordWrap(True)
        lay.addWidget(self.lbl_count)
        self.listw = QtWidgets.QListWidget()
        self.listw.setObjectName("hist")
        self.listw.setIconSize(QtCore.QSize(96, 60))
        self.listw.setVerticalScrollMode(QtWidgets.QAbstractItemView.ScrollPerPixel)
        self.listw.setHorizontalScrollBarPolicy(QtCore.Qt.ScrollBarAlwaysOff)
        self.listw.currentRowChanged.connect(self._select)
        lay.addWidget(self.listw, 1)
        row = QtWidgets.QHBoxLayout()
        row.setSpacing(6)
        self.b_seed = QtWidgets.QPushButton("Usar variación")
        self.b_base = QtWidgets.QPushButton("Reusar base")
        self.b_del = QtWidgets.QPushButton("Quitar")
        self.b_seed.setToolTip("Fija este número de variación en «Crear»")
        self.b_base.setToolTip("Usa la imagen base de esta generación")
        self.b_del.setToolTip("Lo quita del historial (no borra los archivos)")
        for b in (self.b_seed, self.b_base, self.b_del):
            b.setObjectName("ghost")
            row.addWidget(b)
        row.addStretch(1)
        self.b_seed.clicked.connect(self._use_seed)
        self.b_base.clicked.connect(self._use_base)
        self.b_del.clicked.connect(self._remove)
        lay.addLayout(row)

    def reload(self):
        self.items = [r for r in load_history() if os.path.isfile(r.get("result", ""))]
        self.listw.blockSignals(True)
        self.listw.clear()
        for r in self.items:
            it = QtWidgets.QListWidgetItem(QtGui.QIcon(cover_pixmap(r["result"], 96, 60, 6)),
                                           "%s\n%s" % (history_title(r), history_meta(r)))
            it.setToolTip(r.get("prompt", ""))
            self.listw.addItem(it)
        self.listw.blockSignals(False)
        self.lbl_count.setText(("%d generaciones · compartido entre 3ds Max, SketchUp y Revit" % len(self.items))
                               if self.items else "Todavía no hay generaciones.")
        self.listw.setCurrentRow(0 if self.items else -1)
        if not self.items:
            self._select(-1)

    def _buttons(self):
        for b in (self.b_seed, self.b_base, self.b_del):
            b.setEnabled(self.current is not None)

    def _select(self, row):
        self.current = self.items[row] if 0 <= row < len(self.items) else None
        self._buttons()
        if self.current:
            self.panel.show_record(self.current)

    def _use_seed(self):
        if self.current and self.current.get("seed"):
            self.panel.keep_seed(int(self.current["seed"]))

    def _use_base(self):
        if self.current and os.path.isfile(self.current.get("base", "")):
            self.panel.use_base_image(self.current["base"])

    def _remove(self):
        if self.current:
            remove_history(self.current["result"])
            self.reload()


# --------------------------------------------------------------------------
# Carta solar
# --------------------------------------------------------------------------
class SunDial(QtWidgets.QWidget):
    """Arco del sol: arrastra para elegir la hora. De noche aparece la luna."""
    hourChanged = QtCore.Signal(int)
    VB_W, VB_H = 320.0, 112.0

    def __init__(self, parent=None):
        super().__init__(parent)
        self.hour = 10
        self.active = True
        self.setMinimumHeight(104)
        self.setSizePolicy(QtWidgets.QSizePolicy.Expanding, QtWidgets.QSizePolicy.Fixed)
        self.setFixedHeight(112)
        self.setCursor(QtCore.Qt.PointingHandCursor)
        self.setFocusPolicy(QtCore.Qt.StrongFocus)
        self.setToolTip("Arrastra el sol para elegir la hora (también con la rueda del ratón)")

    def set_hour(self, h):
        h = int(h) % 24
        if h != self.hour:
            self.hour = h
            self.update()
            self.hourChanged.emit(h)

    def set_active(self, on):
        self.active = bool(on)
        self.update()

    def _xf(self):
        s = min(self.width() / self.VB_W, self.height() / self.VB_H)
        return s, (self.width() - self.VB_W * s) / 2.0, (self.height() - self.VB_H * s) / 2.0

    def to_widget(self, x, y):
        s, ox, oy = self._xf()
        return QtCore.QPointF(ox + x * s, oy + y * s)

    @staticmethod
    def sun_pos(hour):
        import math
        t = (hour - 5) / 14.0 if 5 <= hour <= 19 else 0.5
        a = math.pi * (1 - t)
        return 160 + 130 * math.cos(a), 100 - 84 * math.sin(a), t

    def paintEvent(self, e):
        import math
        p = QtGui.QPainter(self)
        p.setRenderHint(QtGui.QPainter.Antialiasing)
        s, ox, oy = self._xf()
        p.translate(ox, oy)
        p.scale(s, s)
        m = moment_for_hour(self.hour)
        if not self.active:
            p.setOpacity(0.45)
        p.setPen(QtGui.QPen(QtGui.QColor(BORDER2), 1))
        p.drawLine(QtCore.QPointF(12, 100), QtCore.QPointF(308, 100))
        rect = QtCore.QRectF(30, 16, 260, 168)
        track = QtGui.QPainterPath()
        track.arcMoveTo(rect, 180)
        track.arcTo(rect, 180, -180)
        pen = QtGui.QPen(QtGui.QColor(BORDER2), 6)
        pen.setCapStyle(QtCore.Qt.RoundCap)
        p.setPen(pen)
        p.setBrush(QtCore.Qt.NoBrush)
        p.drawPath(track)
        x, y, t = self.sun_pos(self.hour)
        if m != 6:
            prog = QtGui.QPainterPath()
            prog.arcMoveTo(rect, 180)
            prog.arcTo(rect, 180, -180 * t)
            pen.setColor(QtGui.QColor(ACCENT))
            p.setPen(pen)
            p.drawPath(prog)
        f = QtGui.QFont(self.font())
        f.setPixelSize(10)
        p.setFont(f)
        p.setPen(QtGui.QColor(DIM))
        for tx, label in ((30, "5 h"), (160, "12 h"), (290, "19 h")):
            p.drawText(QtCore.QRectF(tx - 20, 102, 40, 12), QtCore.Qt.AlignCenter, label)
        p.translate(x, y)
        if m < 5:
            scale = 0.6 + 0.75 * math.sin(math.pi * min(1.0, max(0.0, t)))
            p.scale(scale, scale)
            warm = m in (0, 4)
            col = QtGui.QColor("#FF7A3D" if warm else ACCENT)
            halo = QtGui.QColor(255, 122, 61, 56) if warm else QtGui.QColor(255, 90, 31, 36)
            p.setPen(QtCore.Qt.NoPen)
            p.setBrush(halo)
            p.drawEllipse(QtCore.QPointF(0, 0), 15, 15)
            rp = QtGui.QPen(col, 1.8)
            rp.setCapStyle(QtCore.Qt.RoundCap)
            p.setPen(rp)
            for i in range(8):
                a = i * math.pi / 4
                p.drawLine(QtCore.QPointF(9.5 * math.cos(a), 9.5 * math.sin(a)),
                           QtCore.QPointF(12.5 * math.cos(a), 12.5 * math.sin(a)))
            p.setPen(QtCore.Qt.NoPen)
            p.setBrush(col)
            p.drawEllipse(QtCore.QPointF(0, 0), 6.5, 6.5)
        else:
            p.setPen(QtCore.Qt.NoPen)
            p.setBrush(QtGui.QColor(236, 237, 240, 18))
            p.drawEllipse(QtCore.QPointF(0, 0), 14, 14)
            moon = QtGui.QPainterPath()
            moon.addEllipse(QtCore.QPointF(0, 0), 8.5, 8.5)
            bite = QtGui.QPainterPath()
            bite.addEllipse(QtCore.QPointF(4.6, -3.2), 6.8, 6.8)
            p.setBrush(QtGui.QColor(TEXT))
            p.drawPath(moon.subtracted(bite))
        p.end()

    def pick_at(self, wx, wy):
        """Elige la hora para un punto del widget."""
        import math
        if not self.active:
            return
        s, ox, oy = self._xf()
        x, y = (wx - ox) / s, (wy - oy) / s
        a = math.atan2(100 - y, (x - 160) / (130 / 84.0))
        h = (21 if x > 160 else 4) if a < 0 else int(round(5 + (1 - a / math.pi) * 14))
        self.set_hour(max(0, min(23, h)))

    def _pick(self, e):
        pos = _ev_pos(e)
        self.pick_at(pos.x(), pos.y())

    def mousePressEvent(self, e):
        self._pick(e)

    def mouseMoveEvent(self, e):
        if e.buttons() & QtCore.Qt.LeftButton:
            self._pick(e)

    def wheelEvent(self, e):
        if self.active:
            self.set_hour(self.hour + (1 if e.angleDelta().y() > 0 else -1))

    def keyPressEvent(self, e):
        if self.active and e.key() in (QtCore.Qt.Key_Right, QtCore.Qt.Key_Up):
            return self.set_hour(self.hour + 1)
        if self.active and e.key() in (QtCore.Qt.Key_Left, QtCore.Qt.Key_Down):
            return self.set_hour(self.hour - 1)
        super().keyPressEvent(e)


def view_label():
    """Nombre corto de la vista activa de 3ds Max (cámara o tipo de vista)."""
    if not IN_MAX:
        return ""
    try:
        cam = rt.viewport.getCamera()
        if cam is not None:
            return str(cam.name)
        names = {"view_persp_user": "Perspectiva", "view_iso_user": "Ortográfica", "view_top": "Superior",
                 "view_bottom": "Inferior", "view_front": "Frontal", "view_back": "Posterior",
                 "view_left": "Izquierda", "view_right": "Derecha"}
        kind = str(rt.viewport.getType()).lstrip("#")
        return names.get(kind, kind.replace("view_", "").capitalize())
    except Exception:
        return ""


# --------------------------------------------------------------------------
# Ventana principal
# --------------------------------------------------------------------------
class RefinePanel(QtWidgets.QDialog):
    def __init__(self, parent=None):
        super().__init__(parent)
        ensure_brand()
        self.setObjectName("refinePanel")
        self.setWindowTitle("%s  v%s %s" % (APP_NAME, VERSION, CHANNEL))
        self.setWindowFlags(self.windowFlags() | QtCore.Qt.Tool | QtCore.Qt.WindowMaximizeButtonHint)
        self.setWindowIcon(app_icon())
        self.setStyleSheet(STYLE)
        self.setAcceptDrops(True)
        self.cfg = load_config()
        self.job = None
        self.result_path = None
        self.before_path = None
        self.last_seed = None
        self._acct = None
        self.coins = None
        self._acct_time = None
        self._acct_last = 0.0
        self.tasks_running = 0
        self.coins_before = None
        self._pending_cost = None   # (resolución, reintentos) mientras se mide el costo del último render
        self.capture_path = None    # última captura del viewport (se reutiliza hasta tomar otra)
        self.capture_time = None
        self.base_override = None
        self.context = "ninguno"
        self._phase = None
        self._busy = False
        self.tmp_dir = os.path.join(CONFIG_DIR, "tmp")
        os.makedirs(self.tmp_dir, exist_ok=True)
        self._build()
        self._restore_ui()
        self._refresh_prompt()
        self._update_source()
        self._update_seed_mode()
        self.refresh_account()
        # el saldo cambia en la web (recargas, otros renders): se vuelve a leer cada 2 minutos
        self._acct_timer = QtCore.QTimer(self)
        self._acct_timer.setInterval(120000)
        self._acct_timer.timeout.connect(lambda: self.refresh_account() if self.isVisible() and not self.isMinimized() else None)
        self._acct_timer.start()

    # ---------- construcción ----------
    def _build(self):
        root = QtWidgets.QVBoxLayout(self)
        root.setContentsMargins(0, 0, 0, 0)
        root.setSpacing(0)
        root.addWidget(self._build_header())
        body = QtWidgets.QHBoxLayout()
        body.setContentsMargins(0, 0, 0, 0)
        body.setSpacing(0)
        side = QtWidgets.QFrame()
        side.setObjectName("side")
        side.setFixedWidth(376)
        sl = QtWidgets.QVBoxLayout(side)
        sl.setContentsMargins(0, 0, 0, 0)
        self.pages = QtWidgets.QStackedWidget()
        sl.addWidget(self.pages)
        self.pages.addWidget(self._build_create())
        self.history_page = HistoryPage(self)
        self.pages.addWidget(self.history_page)
        self.account_page = AccountPage(self.cfg, self)
        self.account_page.saved.connect(self._on_account_saved)
        self.account_page.b_adv.clicked.connect(self.open_settings)
        self.pages.addWidget(self.account_page)
        body.addWidget(side)
        body.addWidget(self._build_viewer(), 1)
        root.addLayout(body, 1)
        sc = QtGui.QShortcut(QtGui.QKeySequence.Paste, self) if hasattr(QtGui, "QShortcut") \
            else QtWidgets.QShortcut(QtGui.QKeySequence.Paste, self)
        sc.setContext(QtCore.Qt.WidgetWithChildrenShortcut)
        sc.activated.connect(lambda: self.paste_image(quiet=True))
        self._tick = QtCore.QTimer(self)
        self._tick.setInterval(1000)
        self._tick.timeout.connect(self._tick_phase)
        self.setMinimumSize(920, 640)
        self.resize(1220, 800)
        self._load_last_result()

    def _build_header(self):
        hdr = QtWidgets.QFrame()
        hdr.setObjectName("header")
        hl = QtWidgets.QHBoxLayout(hdr)
        hl.setContentsMargins(20, 12, 16, 12)
        hl.setSpacing(12)
        logo = QtWidgets.QLabel()
        logo.setPixmap(logo_pixmap(26))
        logo.setFixedSize(26, 26)
        name = QtWidgets.QLabel('Refine AI<span style="font-size:12px; color:%s; font-family:\'%s\';">.ken</span>'
                                % (DIM, BODY_FONT))
        name.setObjectName("brand")
        name.setTextFormat(QtCore.Qt.RichText)
        beta = QtWidgets.QLabel(CHANNEL)
        beta.setObjectName("beta")
        beta.setToolTip("Versión en prueba: puede tener errores. Cuéntanos si algo falla.")
        slash = QtWidgets.QLabel("/")
        slash.setObjectName("slash")
        self.lbl_scene = QtWidgets.QLabel()
        self.lbl_scene.setObjectName("scene")
        self.lbl_scene.setMaximumWidth(320)
        for w in (logo, name, beta, slash, self.lbl_scene):
            hl.addWidget(w)
        hl.addStretch(1)
        self.lbl_account = ClickLabel()
        self.lbl_account.setObjectName("coins")
        self.lbl_account.setTextFormat(QtCore.Qt.RichText)
        self.lbl_account.setCursor(QtCore.Qt.PointingHandCursor)
        self.lbl_account.clicked.connect(self._account_clicked)
        hl.addWidget(self.lbl_account)
        hl.addSpacing(2)
        self.btn_reload = ReloadButton()
        self.btn_reload.clicked.connect(lambda: self._account_clicked())
        hl.addWidget(self.btn_reload)
        hl.addSpacing(4)
        self.tab_group = QtWidgets.QButtonGroup(self)
        self.tabs = {}
        for key, label in (("crear", "Crear"), ("historial", "Historial"), ("cuenta", "Cuenta")):
            b = QtWidgets.QPushButton(label)
            b.setObjectName("tab")
            b.setCheckable(True)
            b.setCursor(QtCore.Qt.PointingHandCursor)
            b.clicked.connect(lambda _=False, k=key: self.show_tab(k))
            self.tab_group.addButton(b)
            self.tabs[key] = b
            hl.addWidget(b)
        self.tabs["crear"].setChecked(True)
        self._update_scene_label()
        return hdr

    def _build_create(self):
        page = QtWidgets.QWidget()
        page.setObjectName("page")
        pl = QtWidgets.QVBoxLayout(page)
        pl.setContentsMargins(0, 0, 0, 0)
        pl.setSpacing(0)
        scroll = QtWidgets.QScrollArea()
        scroll.setWidgetResizable(True)
        scroll.setFrameShape(QtWidgets.QFrame.NoFrame)
        scroll.setHorizontalScrollBarPolicy(QtCore.Qt.ScrollBarAlwaysOff)
        inner = QtWidgets.QWidget()
        inner.setObjectName("scrollBody")
        scroll.setWidget(inner)
        lay = QtWidgets.QVBoxLayout(inner)
        lay.setContentsMargins(14, 14, 10, 14)
        lay.setSpacing(10)

        # 01 · Imagen base
        self.card_base = Card("01", "Imagen base", opened=False)
        self.thumb = QtWidgets.QLabel()
        self.thumb.setFixedSize(40, 26)
        self.thumb.setToolTip("Imagen base que se enviará")
        self.lbl_src = QtWidgets.QLabel()
        self.lbl_src.setObjectName("cardsum")
        self.card_base.add_head(self.thumb)
        self.card_base.add_head(self.lbl_src)
        b = self.card_base.body_lay
        self.rb_view = QtWidgets.QRadioButton("Vista activa de 3ds Max")
        self.rb_file = QtWidgets.QRadioButton("Imagen propia (archivo o Ctrl+V)")
        self.rb_view.setChecked(IN_MAX)
        self.rb_file.setChecked(not IN_MAX)
        self.rb_view.setEnabled(IN_MAX)
        self.rb_view.toggled.connect(self._update_source)
        opts = QtWidgets.QGridLayout()
        opts.setContentsMargins(24, 0, 0, 0)
        opts.setHorizontalSpacing(10)
        opts.setVerticalSpacing(7)
        self.chk_shadow = QtWidgets.QCheckBox("Sin sombras")
        self.chk_clean = QtWidgets.QCheckBox("Sin íconos")
        self.chk_light = QtWidgets.QCheckBox("Luz por defecto")
        self.chk_proxy = QtWidgets.QCheckBox("Proxies completos")
        self.chk_clean.setToolTip("Oculta la grilla, las etiquetas [Perspective][Standard]… y el ViewCube")
        self.chk_shadow.setToolTip("Apaga sombras y oclusión del viewport solo durante la captura")
        self.chk_light.setToolTip("Usa la luz por defecto del viewport. Actívalo si el techo u otras zonas siguen oscuras sin sombras")
        self.chk_proxy.setToolTip("Corona/V-Ray Proxy se muestran como malla completa en vez de nube de puntos o caja")
        for chk, key in ((self.chk_clean, "clean_overlays"), (self.chk_shadow, "capture_no_shadows"),
                         (self.chk_light, "capture_default_light"), (self.chk_proxy, "capture_proxies")):
            chk.setObjectName("opt")
            chk.setChecked(bool(self.cfg.get(key, DEFAULT_CONFIG.get(key, True))))
        opts.addWidget(self.chk_shadow, 0, 0)
        opts.addWidget(self.chk_clean, 0, 1)
        opts.addWidget(self.chk_light, 1, 0)
        opts.addWidget(self.chk_proxy, 1, 1)
        row = QtWidgets.QHBoxLayout()
        row.setContentsMargins(24, 0, 0, 0)
        row.setSpacing(6)
        self.file_edit = QtWidgets.QLineEdit()
        self.file_edit.setPlaceholderText("Elige un PNG o JPG…")
        self.file_edit.textChanged.connect(self._update_thumb)
        self.btn_browse = QtWidgets.QToolButton()
        self.btn_browse.setObjectName("small")
        self.btn_browse.setIcon(make_icon("folder", SOFT, 16))
        self.btn_browse.setToolTip("Elegir imagen")
        self.btn_browse.clicked.connect(self.browse)
        row.addWidget(self.file_edit, 1)
        row.addWidget(self.btn_browse)
        b.addWidget(self.rb_view)
        b.addLayout(opts)
        b.addWidget(self.rb_file)
        b.addLayout(row)
        lay.addWidget(self.card_base)

        # 02 · Entorno
        self.card_ctx = Card("02", "Entorno")
        self.lbl_ctx = QtWidgets.QLabel()
        self.lbl_ctx.setObjectName("cardsum")
        self.card_ctx.add_head(self.lbl_ctx)
        # apagado: no se agrega vista ni entorno (con la hora también apagada queda solo el prompt base)
        self.chk_ctx = Switch()
        self.chk_ctx.setChecked(True)
        self.chk_ctx.setToolTip("Apagado: no se agrega entorno ni vista de cámara. "
                                "Con «Luz y hora» también apagada, queda solo el prompt base")
        self.chk_ctx.toggled.connect(self._update_ctx_on)
        self.card_ctx.add_head(self.chk_ctx)
        b = self.card_ctx.body_lay
        grid = QtWidgets.QGridLayout()
        grid.setSpacing(6)
        self.ctx_group = QtWidgets.QButtonGroup(self)
        self.ctx_buttons = {}
        # tipo de vista: el entorno se describe distinto si la cámara está a la altura de una persona o es un dron
        vrow = QtWidgets.QHBoxLayout()
        vrow.setSpacing(8)
        vl = QtWidgets.QLabel("Vista de la cámara")
        vl.setObjectName("webStep")
        vrow.addWidget(vl, 1)
        vseg = QtWidgets.QFrame()
        vseg.setObjectName("seg")
        vsl = QtWidgets.QHBoxLayout(vseg)
        vsl.setContentsMargins(2, 2, 2, 2)
        vsl.setSpacing(2)
        self.cam_group = QtWidgets.QButtonGroup(self)
        self.cam_buttons = {}
        for key, label, tip in (("pie", "A pie", "A pie · cámara a la altura de una persona"),
                                ("elevada", "Elevada", "Elevada · cámara alta (piso alto, poste): se ve el horizonte"),
                                ("dron", "Dron", "Dron · vista aérea: el entorno se ve desde arriba")):
            btn = QtWidgets.QPushButton()
            btn.setObjectName("pill")
            btn.setIcon(make_icon("cam_" + key, SOFT, 17, on=BG))
            btn.setIconSize(QtCore.QSize(17, 17))
            btn.setFixedWidth(40)
            btn.setAccessibleName(label)
            btn.setCheckable(True)
            btn.setToolTip(tip)
            btn.setCursor(QtCore.Qt.PointingHandCursor)
            btn.toggled.connect(lambda on: on and self._refresh_prompt())
            self.cam_group.addButton(btn)
            vsl.addWidget(btn)
            self.cam_buttons[key] = btn
        self.cam_buttons["pie"].setChecked(True)
        vrow.addWidget(vseg)
        b.addLayout(vrow)
        for i, (key, label, prompt, _aerial) in enumerate(CONTEXTS):
            t = QtWidgets.QToolButton()
            t.setObjectName("tile")
            t.setText(CTX_NAMES.get(key, label))
            t.setIcon(make_icon(key, SOFT, 20, on=ACCENT))
            t.setIconSize(QtCore.QSize(20, 20))
            t.setToolButtonStyle(QtCore.Qt.ToolButtonTextUnderIcon)
            t.setCheckable(True)
            t.setCursor(QtCore.Qt.PointingHandCursor)
            t.setSizePolicy(QtWidgets.QSizePolicy.Expanding, QtWidgets.QSizePolicy.Fixed)
            t.setToolTip(prompt)
            t.toggled.connect(lambda on, k=key: on and self._set_context(k))
            self.ctx_group.addButton(t)
            grid.addWidget(t, i // 4, i % 4)
            self.ctx_buttons[key] = t
        self.ctx_buttons["ninguno"].setChecked(True)
        b.addLayout(grid)
        self.chk_site = QtWidgets.QCheckBox("Usar una foto real del lugar")
        self.chk_site.setToolTip("Pon el edificio en el terreno de una foto del sitio: mismo suelo, vegetación y entorno.")
        self.chk_site.toggled.connect(self._update_site)
        b.addWidget(self.chk_site)
        self.site_box = QtWidgets.QFrame()
        self.site_box.setObjectName("dashed")
        sr = QtWidgets.QHBoxLayout(self.site_box)
        sr.setContentsMargins(8, 8, 8, 8)
        sr.setSpacing(8)
        self.site_thumb = QtWidgets.QLabel()
        self.site_thumb.setFixedSize(44, 30)
        self.lbl_site = QtWidgets.QLabel()
        self.lbl_site.setObjectName("soft")
        self.lbl_site.setMinimumWidth(10)
        self.site_edit = QtWidgets.QLineEdit()      # guarda la ruta; se muestra solo el nombre
        self.site_edit.setVisible(False)
        self.site_edit.textChanged.connect(self._update_site)
        self.btn_site = QtWidgets.QPushButton("Elegir")
        self.btn_site.setObjectName("ghost")
        self.btn_site.clicked.connect(self.browse_site)
        self.btn_site_paste = QtWidgets.QToolButton()
        self.btn_site_paste.setObjectName("small")
        self.btn_site_paste.setIcon(make_icon("paste", SOFT, 16))
        self.btn_site_paste.setToolTip("Pegar foto del lugar copiada")
        self.btn_site_paste.clicked.connect(self.paste_site)
        sr.addWidget(self.site_thumb)
        sr.addWidget(self.lbl_site, 1)
        sr.addWidget(self.site_edit)
        sr.addWidget(self.btn_site)
        sr.addWidget(self.btn_site_paste)
        b.addWidget(self.site_box)
        lay.addWidget(self.card_ctx)

        # 03 · Luz y hora
        self.card_hour = Card("03", "Luz y hora", chevron=False)
        self.chk_hour = Switch()
        self.chk_hour.setToolTip("Apagado: se mantiene la luz y el cielo de la imagen base")
        self.chk_hour.toggled.connect(self._update_hour)
        self.card_hour.add_head(self.chk_hour)
        b = self.card_hour.body_lay
        crow = QtWidgets.QHBoxLayout()
        crow.setSpacing(10)
        self.lbl_clock = QtWidgets.QLabel("10:00")
        self.lbl_clock.setObjectName("clock")
        self.lbl_moment = QtWidgets.QLabel()
        self.lbl_moment.setObjectName("moment")
        crow.addWidget(self.lbl_clock, 0, QtCore.Qt.AlignBottom)
        crow.addWidget(self.lbl_moment, 0, QtCore.Qt.AlignBottom)
        crow.addStretch(1)
        b.addLayout(crow)
        self.dial = SunDial(self)
        self.hour_slider = QtWidgets.QSlider(QtCore.Qt.Horizontal)   # respaldo (oculto) para atajos y pruebas
        self.hour_slider.setRange(0, 23)
        self.hour_slider.setValue(self.dial.hour)
        self.hour_slider.setVisible(False)
        self.hour_slider.valueChanged.connect(self.dial.set_hour)
        self.dial.hourChanged.connect(self.hour_slider.setValue)
        self.dial.hourChanged.connect(self._on_hour)
        b.addWidget(self.dial)
        b.addWidget(self.hour_slider)
        chips = QtWidgets.QWidget()
        flow = FlowLayout(chips, spacing=5)
        self.chip_group = QtWidgets.QButtonGroup(self)
        self.moment_chips = []
        for i, mo in enumerate(MOMENTS):
            c = QtWidgets.QPushButton(mo[3])
            c.setObjectName("chip")
            c.setCheckable(True)
            c.setCursor(QtCore.Qt.PointingHandCursor)
            c.clicked.connect(lambda _=False, h=MOMENT_HOURS[i]: self.dial.set_hour(h))
            self.chip_group.addButton(c)
            flow.addWidget(c)
            self.moment_chips.append(c)
        b.addWidget(chips)
        lay.addWidget(self.card_hour)

        # 04 · Indicaciones
        self.card_prompt = Card("04", "Indicaciones")
        b = self.card_prompt.body_lay
        self.extra = QtWidgets.QLineEdit()
        self.extra.setPlaceholderText("En inglés: add trees, add people…")
        self.extra.textChanged.connect(self._refresh_prompt)
        self.lbl_final = QtWidgets.QLabel()
        self.lbl_final.setObjectName("final")
        self.lbl_final.setWordWrap(True)
        self.lbl_final.setTextInteractionFlags(QtCore.Qt.TextSelectableByMouse)
        self.lbl_final.setToolTip("Prompt que se enviará. El prompt base se cambia en Cuenta > Ajustes avanzados")
        b.addWidget(self.extra)
        b.addWidget(self.lbl_final)
        lay.addWidget(self.card_prompt)

        # 05 · Variación
        self.card_seed = Card("05", "Variación", collapsible=False)
        self.card_seed.body_lay.setContentsMargins(14, 0, 14, 12)
        seg = QtWidgets.QFrame()
        seg.setObjectName("seg")
        sgl = QtWidgets.QHBoxLayout(seg)
        sgl.setContentsMargins(2, 2, 2, 2)
        sgl.setSpacing(2)
        self.seed_group = QtWidgets.QButtonGroup(self)
        self.btn_rand = QtWidgets.QPushButton("Aleatoria")
        self.btn_fixed = QtWidgets.QPushButton("Fija")
        for btn in (self.btn_rand, self.btn_fixed):
            btn.setObjectName("pill")
            btn.setCheckable(True)
            btn.setCursor(QtCore.Qt.PointingHandCursor)
            self.seed_group.addButton(btn)
            btn.toggled.connect(self._update_seed_mode)
            sgl.addWidget(btn)
        self.btn_rand.setChecked(True)
        self.card_seed.add_head(seg)
        b = self.card_seed.body_lay
        self.fixed_box = QtWidgets.QWidget()
        fb = QtWidgets.QVBoxLayout(self.fixed_box)
        fb.setContentsMargins(0, 0, 0, 0)
        fb.setSpacing(8)
        frow = QtWidgets.QHBoxLayout()
        frow.setSpacing(8)
        lbl = QtWidgets.QLabel("Número")
        lbl.setObjectName("soft")
        self.seed_spin = QtWidgets.QSpinBox()
        self.seed_spin.setObjectName("seed")
        self.seed_spin.setRange(1, SEED_MAX)
        self.seed_spin.setValue(1)
        self.seed_spin.setButtonSymbols(QtWidgets.QAbstractSpinBox.NoButtons)
        frow.addWidget(lbl)
        frow.addWidget(self.seed_spin, 1)
        fb.addLayout(frow)
        hint = QtWidgets.QLabel("Con el mismo número y la misma imagen sale el mismo resultado: "
                                "sirve para probar cambios de prompt.")
        hint.setObjectName("hint")
        hint.setWordWrap(True)
        fb.addWidget(hint)
        self.random_box = QtWidgets.QWidget()
        rb = QtWidgets.QHBoxLayout(self.random_box)
        rb.setContentsMargins(0, 0, 0, 0)
        rb.setSpacing(8)
        self.lbl_seed_hint = QtWidgets.QLabel()
        self.lbl_seed_hint.setObjectName("hint")
        self.lbl_seed_hint.setWordWrap(True)
        self.btn_keep_seed = QtWidgets.QPushButton("Fijar la última")
        self.btn_keep_seed.setObjectName("ghostRound")
        self.btn_keep_seed.setToolTip("Repite el último resultado en el próximo render (útil para probar cambios de prompt)")
        self.btn_keep_seed.clicked.connect(lambda: self.keep_seed())
        rb.addWidget(self.lbl_seed_hint, 1)
        rb.addWidget(self.btn_keep_seed)
        b.addWidget(self.fixed_box)
        b.addWidget(self.random_box)
        lay.addWidget(self.card_seed)
        lay.addStretch(1)
        pl.addWidget(scroll, 1)

        # pie: resolución + generar
        foot = QtWidgets.QFrame()
        foot.setObjectName("footer")
        fl = QtWidgets.QVBoxLayout(foot)
        fl.setContentsMargins(14, 14, 14, 12)
        fl.setSpacing(10)
        rs = QtWidgets.QFrame()
        rs.setObjectName("resseg")
        rl = QtWidgets.QHBoxLayout(rs)
        rl.setContentsMargins(3, 3, 3, 3)
        rl.setSpacing(4)
        self.res_group = QtWidgets.QButtonGroup(self)
        self.res_buttons = {}
        for tag, tip in (("1K", "Rápido y económico"), ("2K", "Equilibrio calidad / costo"),
                         ("4K", "Máximo detalle: tarda más y cuesta más créditos")):
            r = QtWidgets.QPushButton(tag)
            r.setObjectName("res")
            r.setCheckable(True)
            r.setCursor(QtCore.Qt.PointingHandCursor)
            r.setToolTip(tip)
            self.res_group.addButton(r)
            rl.addWidget(r)
            r.toggled.connect(lambda *_: self._render_account())
            self.res_buttons[tag] = r
        self.res_buttons["2K"].setChecked(True)
        fl.addWidget(rs)
        self.btn_go = QtWidgets.QPushButton("Generar render")
        self.btn_go.setObjectName("go")
        self.btn_go.setCursor(QtCore.Qt.PointingHandCursor)
        self.btn_go.clicked.connect(self._go_clicked)
        fl.addWidget(self.btn_go)
        self.btn_web = QtWidgets.QPushButton(WEB_BUTTON_TEXT)
        self.btn_web.setObjectName("webBtn")
        self.btn_web.setCursor(QtCore.Qt.PointingHandCursor)
        self.btn_web.setToolTip("Con la API solo se gastan créditos pagados. En la web de RunningHub también sirven los gratuitos:\n"
                                "el panel copia la imagen y el prompt, abre tu flujo y trae el render cuando lo descargas.")
        self.btn_web.clicked.connect(lambda: self.cancel_web() if self._web else self.start_web())
        fl.addWidget(self.btn_web)
        self.lbl_go_hint = QtWidgets.QLabel()
        self.lbl_go_hint.setObjectName("hint")
        self.lbl_go_hint.setAlignment(QtCore.Qt.AlignCenter)
        fl.addWidget(self.lbl_go_hint)
        pl.addWidget(foot)
        return page

    def _round(self, icon, tip, slot):
        b = QtWidgets.QToolButton()
        b.setObjectName("round")
        b.setIcon(make_icon(icon, TEXT, 18))
        b.setIconSize(QtCore.QSize(18, 18))
        b.setToolTip(tip)
        b.setCursor(QtCore.Qt.PointingHandCursor)
        b.clicked.connect(slot)
        return b

    def _build_viewer(self):
        v = QtWidgets.QFrame()
        v.setObjectName("viewer")
        vl = QtWidgets.QVBoxLayout(v)
        vl.setContentsMargins(22, 18, 22, 14)
        vl.setSpacing(12)
        top = QtWidgets.QHBoxLayout()
        top.setSpacing(8)
        seg = QtWidgets.QFrame()
        seg.setObjectName("vseg")
        sl = QtWidgets.QHBoxLayout(seg)
        sl.setContentsMargins(3, 3, 3, 3)
        sl.setSpacing(2)
        self.view_group = QtWidgets.QButtonGroup(self)
        self.view_buttons = {}
        for key, label in (("compare", "Comparar"), ("before", "Antes"), ("after", "Después")):
            b = QtWidgets.QPushButton(label)
            b.setObjectName("vpill")
            b.setCheckable(True)
            b.setCursor(QtCore.Qt.PointingHandCursor)
            b.clicked.connect(lambda _=False, k=key: self._set_view(k))
            self.view_group.addButton(b)
            sl.addWidget(b)
            self.view_buttons[key] = b
        self.view_buttons["compare"].setChecked(True)
        top.addWidget(seg)
        top.addStretch(1)
        self.btn_test = self._round("camera", "Capturar la vista activa (no gasta créditos)", self.test_capture)
        self.btn_paste = self._round("paste", "Pegar imagen copiada (Ctrl+V)\nEj.: «Copy» en el Frame Buffer de 3ds Max o Corona",
                                     lambda: self.paste_image())
        self.btn_open = self._round("image", "Abrir el render", lambda: self.result_path and open_path(self.result_path))
        self.btn_folder = self._round("folder", "Abrir la carpeta del render",
                                      lambda: self.result_path and open_path(os.path.dirname(self.result_path)))
        self.btn_big = self._round("expand", "Comparar en pantalla completa", self.open_compare)
        self.btn_test.setEnabled(IN_MAX)
        for b in (self.btn_test, self.btn_paste, self.btn_open, self.btn_folder, self.btn_big):
            top.addWidget(b)
        vl.addLayout(top)

        self.compare = CompareView(self)
        self.compare.sub_placeholder = "Captura la vista o pega una imagen para empezar"
        self.compare.doubleClicked.connect(self.open_compare)
        self.compare.setContextMenuPolicy(QtCore.Qt.CustomContextMenu)
        self.compare.customContextMenuRequested.connect(self._viewer_menu)
        vl.addWidget(self.compare, 1)

        # aviso discreto mientras se genera
        self.busy_box = QtWidgets.QFrame(self.compare)
        self.busy_box.setObjectName("busy")
        self.busy_box.setMinimumWidth(300)
        bl = QtWidgets.QHBoxLayout(self.busy_box)
        bl.setContentsMargins(14, 9, 14, 9)
        bl.setSpacing(10)
        self.busy_icon = StateIcon(18, quiet=True, run_period=3.0)
        bl.addWidget(self.busy_icon, 0, QtCore.Qt.AlignVCenter)
        col = QtWidgets.QVBoxLayout()
        col.setSpacing(7)
        trow = QtWidgets.QHBoxLayout()
        trow.setSpacing(16)
        self.lbl_phase = QtWidgets.QLabel("")
        self.lbl_phase.setObjectName("bannerTitle")
        self.lbl_phase_time = QtWidgets.QLabel("")
        self.lbl_phase_time.setObjectName("bannerTime")
        trow.addWidget(self.lbl_phase)
        trow.addStretch(1)
        trow.addWidget(self.lbl_phase_time)
        col.addLayout(trow)
        self.bar = QtWidgets.QProgressBar()
        self.bar.setObjectName("thin")
        self.bar.setTextVisible(False)
        self.bar.setRange(0, 100)
        col.addWidget(self.bar)
        self.lbl_phase_text = QtWidgets.QLabel("")
        self.lbl_phase_text.setObjectName("bannerText")
        self.lbl_phase_text.setWordWrap(True)
        col.addWidget(self.lbl_phase_text)
        bl.addLayout(col, 1)
        self.busy_box.hide()

        self.err_box = QtWidgets.QFrame(self.compare)
        self.err_box.setObjectName("errcard")
        self.err_box.setMinimumWidth(420)
        el = QtWidgets.QHBoxLayout(self.err_box)
        el.setContentsMargins(16, 12, 10, 12)
        el.setSpacing(14)
        self.err_icon = StateIcon(34)
        self.err_icon.set_state("error")
        el.addWidget(self.err_icon, 0, QtCore.Qt.AlignVCenter)
        ecol = QtWidgets.QVBoxLayout()
        ecol.setSpacing(3)
        et = QtWidgets.QLabel("No se pudo generar")
        et.setObjectName("errTitle")
        self.lbl_err = QtWidgets.QLabel("")
        self.lbl_err.setObjectName("errText")
        self.lbl_err.setWordWrap(True)
        self.lbl_err.setTextInteractionFlags(QtCore.Qt.TextSelectableByMouse)
        ecol.addWidget(et)
        ecol.addWidget(self.lbl_err)
        self.btn_err_copy = QtWidgets.QPushButton("Copiar detalle")
        self.btn_err_copy.setObjectName("link")
        self.btn_err_copy.setCursor(QtCore.Qt.PointingHandCursor)
        self.btn_err_copy.setToolTip("Copia el detalle técnico del error para enviarlo")
        self.btn_err_copy.clicked.connect(self._copy_error)
        ecol.addWidget(self.btn_err_copy, 0, QtCore.Qt.AlignLeft)
        el.addLayout(ecol, 1)
        x = QtWidgets.QToolButton()
        x.setObjectName("xbtn")
        x.setIcon(make_icon("close", "#E6C2C2", 16))
        x.setToolTip("Cerrar")
        x.clicked.connect(self._hide_error)
        el.addWidget(x, 0, QtCore.Qt.AlignTop)
        self.err_box.hide()
        self._build_web_box()
        self.compare.overlays = [self.busy_box, self.err_box, self.web_box]

        srow = QtWidgets.QHBoxLayout()
        srow.setSpacing(8)
        self.state_icon = StateIcon(18)
        self.status = QtWidgets.QLabel("Listo.")
        self.status.setObjectName("status")
        self.status.setWordWrap(True)
        self.status.setTextInteractionFlags(QtCore.Qt.TextSelectableByMouse)
        self.status.setSizePolicy(QtWidgets.QSizePolicy.Ignored, QtWidgets.QSizePolicy.Preferred)
        self.lbl_seed_used = QtWidgets.QLabel("")
        self.lbl_seed_used.setObjectName("meta")
        self.lbl_cost = QtWidgets.QLabel("")
        self.lbl_cost.setObjectName("meta")
        srow.addWidget(self.state_icon)
        srow.addWidget(self.status, 1)
        srow.addWidget(self.lbl_seed_used)
        srow.addWidget(self.lbl_cost)
        vl.addLayout(srow)
        return v

    # ---------- estado guardado ----------
    def _restore_ui(self):
        ui = self.cfg.get("ui") or {}
        if ui.get("res") in self.res_buttons:
            self.res_buttons[ui["res"]].setChecked(True)
        if ui.get("seed_mode") == "fixed":
            self.btn_fixed.setChecked(True)
        try:
            self.seed_spin.setValue(int(ui.get("seed", 1)))
        except (TypeError, ValueError):
            pass
        self.extra.setText(ui.get("extra", ""))
        if ui.get("context") in self.ctx_buttons:
            self.ctx_buttons[ui["context"]].setChecked(True)
        if ui.get("view") in self.cam_buttons:
            self.cam_buttons[ui["view"]].setChecked(True)
        self.site_edit.setText(ui.get("site_file", ""))
        self.chk_site.setChecked(bool(ui.get("site_on")) and os.path.isfile(ui.get("site_file", "")))
        try:
            self.dial.set_hour(int(ui.get("hour", 10)))
        except (TypeError, ValueError):
            pass
        self.chk_hour.setChecked(bool(ui.get("hour_on")))
        self.chk_ctx.setChecked(ui.get("ctx_on", True) is not False)
        opened = ui.get("open") or {}
        for key, card in (("base", self.card_base), ("ctx", self.card_ctx), ("hour", self.card_hour),
                          ("prompt", self.card_prompt)):
            if key in opened:
                card.set_open(bool(opened[key]))
        self._update_site()
        self._update_hour()
        self._on_hour(self.dial.hour)
        if ui.get("file"):
            self.file_edit.setText(ui["file"])
        if ui.get("source") == "file" or not IN_MAX:
            self.rb_file.setChecked(True)
        cap = os.path.join(self.tmp_dir, "refine_capture.png")
        if os.path.isfile(cap):
            self.capture_path = cap
            self.capture_time = datetime.datetime.fromtimestamp(os.path.getmtime(cap))

    def _save_ui(self):
        self.cfg["ui"] = {
            "res": self._res_tag(),
            "seed_mode": "fixed" if self.btn_fixed.isChecked() else "random",
            "seed": self.seed_spin.value(),
            "extra": self.extra.text(),
            "source": "file" if self.rb_file.isChecked() else "viewport",
            "file": self.file_edit.text().strip(),
            "context": self.context,
            "view": self.camera_view,
            "site_on": self.chk_site.isChecked(),
            "site_file": self.site_edit.text().strip(),
            "hour_on": self.chk_hour.isChecked(),
            "ctx_on": self.chk_ctx.isChecked(),
            "hour": self.dial.hour,
            "open": {"base": self.card_base.opened, "ctx": self.card_ctx.opened,
                     "hour": self.card_hour.opened, "prompt": self.card_prompt.opened},
        }
        self.cfg["clean_overlays"] = self.chk_clean.isChecked()
        self.cfg["capture_no_shadows"] = self.chk_shadow.isChecked()
        self.cfg["capture_default_light"] = self.chk_light.isChecked()
        self.cfg["capture_proxies"] = self.chk_proxy.isChecked()
        try:
            save_config(self.cfg)
        except OSError:
            pass

    # ---------- pestañas ----------
    def show_tab(self, key):
        idx = {"crear": 0, "historial": 1, "cuenta": 2}[key]
        self.tabs[key].setChecked(True)
        self.pages.setCurrentIndex(idx)
        if key == "historial":
            self.history_page.reload()
        elif key == "cuenta":
            self.account_page.load(self.cfg)

    def _account_clicked(self):
        if not self.cfg.get("api_key"):
            return self.show_tab("cuenta")
        self.refresh_account(manual=True)

    def _on_account_saved(self):
        self.cfg = load_config()
        self.refresh_account()

    def _update_scene_label(self):
        _, scene = scene_info()
        view = view_label()
        self.lbl_scene.setText(scene + (" · " + view if view else ""))

    # ---------- eventos ----------
    def site_photo_on(self):
        return self.context_on() and self.chk_site.isChecked() and os.path.isfile(self.site_edit.text().strip())

    def context_on(self):
        return self.chk_ctx.isChecked() if hasattr(self, "chk_ctx") else True

    def current_hour(self):
        return self.dial.hour if self.chk_hour.isChecked() else None

    @property
    def camera_view(self):
        for key, btn in getattr(self, "cam_buttons", {}).items():
            if btn.isChecked():
                return key
        return "pie"

    def current_prompt(self):
        return scene_prompt(self.cfg["base_prompt"], self.context, self.site_photo_on(),
                            self.current_hour(), self.extra.text(), self.camera_view, self.context_on())

    def _refresh_prompt(self, *args):
        if not hasattr(self, "lbl_final"):   # todavía se está construyendo el panel
            return
        self.lbl_final.setText(self.current_prompt())

    def _set_context(self, key):
        self.context = key
        self._update_ctx_summary()
        self._refresh_prompt()

    def _update_ctx_summary(self):
        if hasattr(self, "lbl_ctx") and hasattr(self, "site_edit"):
            if not self.context_on():
                return self.lbl_ctx.setText("Sin entorno")
            self.lbl_ctx.setText(("Foto del lugar" if self.site_photo_on() else CTX_NAMES.get(self.context, ""))
                                 + {"dron": " · Dron", "elevada": " · Elevada"}.get(self.camera_view, ""))

    def _update_ctx_on(self, *args):
        self.card_ctx.set_allowed(self.context_on())
        self._update_ctx_summary()
        self._refresh_prompt()

    def _update_site(self, *args):
        if not hasattr(self, "site_box"):
            return
        on = self.chk_site.isChecked()
        path = self.site_edit.text().strip()
        self.site_box.setVisible(on)
        for b in self.ctx_buttons.values():
            b.setEnabled(not (on and os.path.isfile(path)))
        pm = cover_pixmap(path, 44, 30, 4) if os.path.isfile(path) else QtGui.QPixmap()
        self.site_thumb.setPixmap(pm)
        self.site_thumb.setStyleSheet("" if not pm.isNull() else "background:#2B3A2B; border-radius:4px;")
        self.lbl_site.setText(self.lbl_site.fontMetrics().elidedText(
            os.path.basename(path) if path else "Elige o pega una foto", QtCore.Qt.ElideMiddle, 120))
        self.lbl_site.setToolTip(path)
        self._update_ctx_summary()
        self._refresh_prompt()

    def browse_site(self):
        path, _ = QtWidgets.QFileDialog.getOpenFileName(self, "Foto del lugar", "",
                                                        "Imágenes (*.png *.jpg *.jpeg *.webp)")
        if path:
            self.site_edit.setText(path)
            self.chk_site.setChecked(True)

    def _update_hour(self, *args):
        if not hasattr(self, "dial"):
            return
        on = self.chk_hour.isChecked()
        self.dial.set_active(on)
        self.hour_slider.setEnabled(on)
        self.card_hour.set_allowed(on)
        self._refresh_prompt()

    def _on_hour(self, h):
        m = moment_for_hour(h)
        self.lbl_clock.setText("%02d:00" % h)
        self.lbl_moment.setText(MOMENTS[m][3])
        self.moment_chips[m].setChecked(True)
        self._refresh_prompt()

    def _update_source(self, *args):
        use_file = self.rb_file.isChecked()
        self.file_edit.setEnabled(use_file)
        self.btn_browse.setEnabled(use_file)
        for w in (self.chk_clean, self.chk_shadow, self.chk_light, self.chk_proxy):
            w.setEnabled(not use_file and IN_MAX)
        self.btn_test.setEnabled(IN_MAX and not self._busy)
        self.lbl_src.setText("Imagen propia" if use_file else "Vista activa")
        self._update_thumb()

    def _show_thumb(self, path):
        pm = cover_pixmap(path, 40, 26, 4)
        if pm.isNull():
            return False
        self.thumb.setPixmap(pm)
        return True

    def _update_thumb(self, *args):
        path = self.file_edit.text().strip()
        if self.rb_file.isChecked() and os.path.isfile(path) and self._show_thumb(path):
            self.thumb.setToolTip(path)
            return
        if self.rb_view.isChecked() and self.capture_path and os.path.isfile(self.capture_path) \
                and self._show_thumb(self.capture_path):
            when = self.capture_time.strftime("%H:%M") if self.capture_time else ""
            self.thumb.setToolTip("Captura de las %s · se usará al generar. Vuelve a capturar si cambias la vista." % when)
            return
        self.thumb.setPixmap(QtGui.QPixmap())
        self.thumb.setToolTip("Se capturará la vista al generar" if self.rb_view.isChecked() else "Sin imagen")

    def show_base(self, path):
        """Muestra una imagen base en el visor (hasta que llegue el próximo render)."""
        self.compare.set_images(path, None)
        self._sync_view()
        self.state_icon.set_state("idle")
        self._hide_error()

    def _clipboard_image(self, prefix):
        """Guarda la imagen del portapapeles como PNG. Acepta imagen copiada o un archivo copiado."""
        cb = QtWidgets.QApplication.clipboard()
        md = cb.mimeData()
        if md is not None and md.hasUrls():
            for u in md.urls():
                p = u.toLocalFile()
                if p and os.path.splitext(p)[1].lower() in (".png", ".jpg", ".jpeg", ".webp", ".bmp", ".tif", ".tiff"):
                    if os.path.isfile(p):
                        return p
        img = cb.image()
        if img.isNull():
            return None
        folder = os.path.join(self.tmp_dir, "pegadas")
        os.makedirs(folder, exist_ok=True)
        old = sorted(f for f in os.listdir(folder) if f.endswith(".png"))
        for f in old[:-19]:          # guarda solo las últimas 20
            try:
                os.remove(os.path.join(folder, f))
            except OSError:
                pass
        path = os.path.join(folder, "%s_%s.png" % (prefix, datetime.datetime.now().strftime("%Y%m%d_%H%M%S_%f")[:-3]))
        if img.hasAlphaChannel():   # el VFB puede copiar con transparencia: fondo negro como el render
            img = img.convertToFormat(QtGui.QImage.Format_RGB32)
        return path if img.save(path, "PNG") else None

    def _use_file(self, path, note):
        self.rb_file.setChecked(True)
        self.file_edit.setText(path)
        self._update_source()
        if not self._busy:
            self.show_base(path)
        img = QtGui.QImage(path)
        self.set_status("%s: %d × %d px. Se usará como imagen base." % (note, img.width(), img.height()))

    def paste_image(self, quiet=False):
        path = self._clipboard_image("pegada")
        if not path:
            if not quiet:
                self.set_status("No hay ninguna imagen copiada. En el Frame Buffer de 3ds Max usa «Copy» y vuelve a pegar.")
            return False
        self._use_file(path, "Imagen pegada")
        return True

    def paste_site(self):
        path = self._clipboard_image("lugar")
        if not path:
            return self.set_status("No hay ninguna imagen copiada para la foto del lugar.")
        self.site_edit.setText(path)
        self.chk_site.setChecked(True)
        self.set_status("Foto del lugar pegada.")

    def browse(self):
        path, _ = QtWidgets.QFileDialog.getOpenFileName(self, "Elegir imagen base", "",
                                                        "Imágenes (*.png *.jpg *.jpeg *.webp)")
        if path:
            self._use_file(path, "Imagen elegida")

    def use_base_image(self, path):
        """Usa una imagen (p. ej. la base de una generación anterior) como imagen base."""
        self.rb_file.setChecked(True)
        self.file_edit.setText(path)
        self._update_source()
        self.set_status("Imagen base cargada desde el historial.")

    def dragEnterEvent(self, e):
        md = e.mimeData()
        if md.hasUrls() and any(os.path.splitext(u.toLocalFile())[1].lower() in (".png", ".jpg", ".jpeg", ".webp")
                                for u in md.urls()):
            e.acceptProposedAction()

    def dropEvent(self, e):
        for u in e.mimeData().urls():
            p = u.toLocalFile()
            if os.path.splitext(p)[1].lower() in (".png", ".jpg", ".jpeg", ".webp") and os.path.isfile(p):
                self._use_file(p, "Imagen soltada")
                break

    def open_settings(self):
        dlg = SettingsDialog(self.cfg, self)
        run = getattr(dlg, "exec", None) or dlg.exec_
        if run():
            self.cfg = dlg.result_config()
            save_config(self.cfg)
            self.account_page.load(self.cfg)
            self._refresh_prompt()
            self.refresh_account()
            self.set_status("Ajustes guardados.")

    def open_account(self):
        """Lleva a la pestaña Cuenta. Devuelve si ya hay una API key guardada."""
        self.show_tab("cuenta")
        return bool(self.cfg.get("api_key"))

    def _res_tag(self):
        for tag, b in self.res_buttons.items():
            if b.isChecked():
                return tag
        return "2K"

    def _render_account(self):
        if not hasattr(self, "lbl_account"):
            return
        self._update_go_hint()
        if not self.cfg.get("api_key"):
            self.lbl_account.setText(dot(RED, "Conectar cuenta"))
            self.lbl_account.setToolTip("Conecta tu cuenta de RunningHub")
            return
        self.lbl_account.setToolTip("Créditos de RunningHub" + (" · actualizado a las %s" % self._acct_time if self._acct_time else "")
                                    + " · clic para actualizar")
        if self.coins is None:
            return self.lbl_account.setText(dot(GREEN, '<span style="color:%s;">Cuenta conectada</span>' % MUTED))
        tag = self._res_tag()
        cost = avg_cost(self.cfg, tag)
        color, tail = GREEN, " " + CREDIT_UNIT
        if cost:
            n = int(self.coins // cost)
            color = RED if n < 1 else ("#E0B050" if n < 3 else GREEN)
            tail += " · ≈ %d en %s" % (n, tag)
        if self.tasks_running:
            tail += " · %d en curso" % self.tasks_running
        self.lbl_account.setText(dot(color, '<b>%s</b><span style="color:%s;">%s</span>' % (fmt_credits(self.coins), MUTED, tail)))

    def _update_go_hint(self):
        if not hasattr(self, "lbl_go_hint"):
            return
        if self._busy:
            return self.lbl_go_hint.setText("Puedes seguir trabajando en 3ds Max")
        tag = self._res_tag()
        cost, secs = avg_cost(self.cfg, tag), avg_time(self.cfg, tag)
        parts = []
        if cost:
            parts.append("≈ %s %s" % (fmt_credits(cost), CREDIT_UNIT))
        if secs:
            parts.append("~%s" % fmt_secs(secs))
        self.lbl_go_hint.setText(" · ".join(parts) if parts else "1K rápido · 2K equilibrio · 4K máximo detalle")

    def refresh_account(self, manual=False):
        """manual: el usuario pulsó actualizar (se avisa si falla)."""
        self._render_account()
        if not self.cfg.get("api_key"):
            return
        if self._acct is not None and self._acct.isRunning():
            return
        self._acct_last = time.time()
        if hasattr(self, "btn_reload"):
            self.btn_reload.set_spinning(True)
        self._acct = keep_alive(AccountCheck(self.cfg["api_key"], self.cfg["base_url"]))
        self._acct.done.connect(self._on_account)
        self._acct.failed.connect(lambda m, manual=manual: self._on_account_failed(m, manual))
        self._acct.start()

    def _on_account_failed(self, message, manual):
        if hasattr(self, "btn_reload"):
            self.btn_reload.stop(False)
        if manual and not self._busy:
            self.set_status("No se pudieron leer los créditos: %s" % message, error=True)
        self._finish_cost_check(None)

    def _on_account(self, data):
        coins = parse_credits(data)
        if coins is not None:
            self.coins = coins
        self.tasks_running = parse_int(data.get("currentTaskCounts")) or 0
        self._acct_time = datetime.datetime.now().strftime("%H:%M")
        if hasattr(self, "btn_reload"):
            self.btn_reload.stop(True)
        self._finish_cost_check(coins)
        self._render_account()

    def _finish_cost_check(self, coins):
        """Mide cuánto costó el último render comparando el saldo antes y después."""
        if not self._pending_cost:
            return
        tag, tries = self._pending_cost
        if coins is not None and self.coins_before is not None and coins < self.coins_before:
            cost = tidy_credits(self.coins_before - coins)
            hist = self.cfg.setdefault("cost_history", {}).setdefault(tag, [])
            hist.append(cost)
            del hist[:-5]
            try:
                save_config(self.cfg)
            except OSError:
                pass
            self.lbl_cost.setText("· %s %s" % (fmt_credits(cost), CREDIT_UNIT))
            self.lbl_cost.setToolTip("Costo medido de este render")
            if self.result_path:
                update_history(self.result_path, cost=cost, cost_unit=COST_UNIT_CREDITS)
            self._pending_cost = None
            self._update_go_hint()
        elif tries < 3:
            # RunningHub puede tardar unos segundos en descontar
            self._pending_cost = (tag, tries + 1)
            QtCore.QTimer.singleShot(6000, self.refresh_account)
        else:
            self._pending_cost = None
            if self.lbl_cost.text().startswith("· midiendo"):
                self.lbl_cost.setText("")

    def _update_seed_mode(self, *args):
        if not hasattr(self, "lbl_seed_hint"):   # todavía se está construyendo el panel
            return
        fixed = self.btn_fixed.isChecked()
        self.fixed_box.setVisible(fixed)
        self.random_box.setVisible(not fixed)
        self.seed_spin.setEnabled(fixed)
        self.lbl_seed_hint.setText("Cada render usa una al azar." +
                                   (" Última: %d" % self.last_seed if self.last_seed else ""))
        self.btn_keep_seed.setEnabled(bool(self.last_seed))

    def keep_seed(self, seed=None):
        seed = seed or self.last_seed
        if seed:
            self.seed_spin.setValue(int(seed))
            self.btn_fixed.setChecked(True)
            self.set_status("Variación %d fijada: el próximo render la repetirá." % int(seed))

    def set_status(self, text, error=False):
        self.status.setText(text)
        self.status.setToolTip(text if len(text) > 60 else "")
        if bool(self.status.property("error")) != error:
            self.status.setProperty("error", error)
            _repolish(self.status)

    def _set_busy(self, busy):
        self._busy = bool(busy)
        self.btn_go.setText("Cancelar" if busy else "Generar render")
        self.btn_go.setProperty("busy", busy)
        _repolish(self.btn_go)
        self.btn_test.setEnabled(not busy and IN_MAX)
        if busy:
            self._hide_error()
            self._tick.start()
        else:
            self._tick.stop()
            self.busy_box.hide()
            self._phase = None
            self._update_source()
        self._update_go_hint()

    def _go_clicked(self):
        if self._busy:
            self.cancel()
        else:
            self.generate()

    def _output_path(self, tag):
        scene_dir, scene_name = scene_info()
        docs = os.path.join(os.path.expanduser("~"), "Documents", "Refine_AI_Renders")
        candidates = [self.cfg.get("output_dir") or "", os.path.join(scene_dir, "Refine_AI_Renders") if scene_dir else "", docs,
                      os.path.join(self.tmp_dir, "renders")]
        folder = None
        for c in [c for c in candidates if c]:
            try:   # la carpeta de la escena puede estar protegida (p. ej. Program Files)
                os.makedirs(c, exist_ok=True)
                probe = os.path.join(c, ".refine_%s" % uuid.uuid4().hex[:8])
                open(probe, "w").close()
                os.remove(probe)
                folder = c
                break
            except OSError:
                continue
        if folder is None:
            raise RHError("No hay una carpeta donde guardar el render (revisa Cuenta > Ajustes avanzados > Carpeta de salida)")
        stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
        stem = os.path.join(folder, "%s_%s_%s" % (scene_name, tag, stamp))
        # dos renders en el mismo segundo no se pisan (ni su imagen base ni su flujo)
        s, i = stem, 2
        while os.path.exists(s + ".png") or os.path.exists(s + "_flujo.json") or os.path.exists(s + "_base.png"):
            s, i = "%s_%d" % (stem, i), i + 1
        return s + ".png"

    def _capture(self):
        self.set_status("Capturando la vista…")
        QtWidgets.QApplication.processEvents()
        c = self.cfg
        path, self.capture_note = capture_viewport(
            os.path.join(self.tmp_dir, "refine_capture.png"),
            clean=self.chk_clean.isChecked(), no_shadows=self.chk_shadow.isChecked(),
            default_light=self.chk_light.isChecked(), proxies=self.chk_proxy.isChecked(),
            cproxy_value=c.get("cproxy_full_value", 3), vray_value=c.get("vrayproxy_full_value", 4))
        return path

    def test_capture(self):
        try:
            path = self._capture()
        except RHError as e:
            return self.set_status(str(e), error=True)
        self.capture_path = path
        self.capture_time = datetime.datetime.now()
        if not self.rb_view.isChecked() and self.rb_view.isEnabled():
            self.rb_view.setChecked(True)
        self._update_thumb()
        self._update_scene_label()
        self.show_base(path)
        img = QtGui.QImage(path)
        note = getattr(self, "capture_note", "")
        self.set_status("Captura lista · %d × %d px · %s%s" % (img.width(), img.height(),
                        self.capture_time.strftime("%H:%M"), (" (%s)" % note) if note else ""))

    def generate(self):
        c = self.cfg
        if not c["api_key"]:
            self.set_status("Conecta tu cuenta de RunningHub para empezar.")
            if not self.open_account():
                return
        if not self.cfg.get("app_id") and not self.cfg.get("workflow_id"):
            self.set_status("Falta el Workflow ID de tu flujo: sube «Refine AI.ken Contextos API.json» a tu "
                            "workspace de RunningHub y pega su ID en Cuenta.")
            self.open_account()
            if not self.cfg.get("workflow_id"):
                return
        try:
            if self.rb_view.isChecked():
                if not (self.capture_path and os.path.isfile(self.capture_path)):
                    self.capture_path = self._capture()
                    self.capture_time = datetime.datetime.now()
                src = self.capture_path
            else:
                src = self.file_edit.text().strip()
                if not os.path.isfile(src):
                    return self.set_status("Elige una imagen válida.")
            src = shrink_if_needed(src, self.tmp_dir)
            site_real = self.site_photo_on()
            if self.context_on() and self.chk_site.isChecked() and not site_real:
                return self.set_status("Elige la foto del lugar o desmarca «Usar una foto real del lugar».")
            site = shrink_if_needed(self.site_edit.text().strip(), self.tmp_dir) if site_real \
                else no_site_image(self.tmp_dir)
        except RHError as e:
            return self.set_status(str(e), error=True)
        self._update_thumb()
        self._save_ui()

        cost = avg_cost(self.cfg, self._res_tag())
        if self.coins is not None and cost and self.coins < cost:
            msg = ("Te quedan %s créditos y un render %s cuesta unos %s. Puede que no alcance.\n¿Generar de todos modos?"
                   % (fmt_credits(self.coins), self._res_tag(), fmt_credits(cost)))
            ans = QtWidgets.QMessageBox.question(self, "Pocos créditos", msg)
            if ans != QtWidgets.QMessageBox.Yes:
                return self.set_status("Cancelado. Puedes recargar créditos en RunningHub.")

        tag = self._res_tag()
        scale = self.cfg.get("scale_" + tag.lower(), DEFAULT_CONFIG["scale_" + tag.lower()])
        seed = self.seed_spin.value() if self.btn_fixed.isChecked() else random.randint(1, SEED_MAX)
        self.last_seed = seed
        try:
            dest = self._output_path("%s_v%d" % (tag, seed))
        except RHError as e:
            return self.set_status(str(e), error=True)

        # guarda la imagen base junto al resultado (para comparar después)
        self.before_path = os.path.splitext(dest)[0] + "_base.png"
        if not QtGui.QImage(src).save(self.before_path, "PNG"):
            self.before_path = src

        self._job_tag = tag
        self._job_prompt = self.current_prompt()
        self._job_scene = {"context": "foto" if site_real else self.context if self.context_on() else "ninguno",
                           "hour": self.current_hour()}
        self.job = keep_alive(RenderJob(dict(self.cfg), src, self._job_prompt, scale, dest, seed,
                                        site_path=site, site_real=site_real))
        self.job.progress.connect(self.set_status)
        self.job.phase.connect(self._on_phase)
        self.job.finished_ok.connect(self._on_done)
        self.job.failed.connect(self._on_fail)
        self.compare.set_images(self.before_path, None)
        self._sync_view()
        self.lbl_seed_used.setText("")
        self.lbl_cost.setText("")
        self._show_banner("prep", "Enviando a RunningHub", "Subiendo la imagen…", 2)
        self.state_icon.set_state("queue")
        self._set_busy(True)
        self._update_seed_mode()
        self.job.start()

    # ---------- generar en la web (créditos gratis, vista previa sin marca) ----------
    def _build_web_box(self):
        self._web = None
        self._own_clip_until = 0.0
        self._web_timer = QtCore.QTimer(self)
        self._web_timer.setInterval(1200)
        self._web_timer.timeout.connect(self._poll_web)
        QtWidgets.QApplication.clipboard().dataChanged.connect(self._on_clipboard)
        b = self.web_box = QtWidgets.QFrame(self.compare)
        b.setObjectName("webcard")
        b.setProperty("anchorLeft", True)
        v = QtWidgets.QVBoxLayout(b)
        v.setContentsMargins(14, 10, 12, 14)
        v.setSpacing(8)
        head = QtWidgets.QHBoxLayout()
        n = QtWidgets.QLabel("WEB")
        n.setObjectName("cardnum")
        t = QtWidgets.QLabel("Créditos gratis en RunningHub")
        t.setObjectName("cardtitle")
        x = QtWidgets.QToolButton()
        x.setObjectName("small")
        x.setIcon(make_icon("close", SOFT, 12))
        x.setToolTip("Cancelar")
        x.clicked.connect(self.cancel_web)
        head.addWidget(n)
        head.addSpacing(6)
        head.addWidget(t, 1)
        head.addWidget(x)
        v.addLayout(head)
        self.lbl_web_intro = QtWidgets.QLabel("")
        self.lbl_web_intro.setObjectName("webWait")
        self.lbl_web_intro.setWordWrap(True)
        v.addWidget(self.lbl_web_intro)
        self._web_steps = QtWidgets.QVBoxLayout()
        self._web_steps.setSpacing(8)
        v.addLayout(self._web_steps)
        self.lbl_web_wait = QtWidgets.QLabel("")
        self.lbl_web_wait.setObjectName("webWait")
        self.lbl_web_wait.setWordWrap(True)
        v.addWidget(self.lbl_web_wait)
        acts = QtWidgets.QHBoxLayout()
        acts.setSpacing(6)
        self._web_acts = []
        for label, slot in (("Abrir RunningHub", lambda: open_url(web_url(self.cfg))),
                            ("Elegir el render…", self._pick_web_result), ("Cancelar", self.cancel_web)):
            bt = QtWidgets.QPushButton(label)
            bt.setObjectName("ghost")
            bt.setCursor(QtCore.Qt.PointingHandCursor)
            bt.clicked.connect(slot)
            acts.addWidget(bt)
            self._web_acts.append(bt)
        acts.addStretch(1)
        v.addLayout(acts)
        b.hide()

    def _clear_web_steps(self):
        lay = self._web_steps
        while lay.count():
            it = lay.takeAt(0)
            sub = it.layout()
            if sub is not None:
                while sub.count():
                    si = sub.takeAt(0)
                    if si.widget():
                        si.widget().deleteLater()
            if it.widget():
                it.widget().deleteLater()

    def _fill_web_steps(self):
        self._clear_web_steps()
        w = self._web
        ready = w.get("ready")
        for bt in self._web_acts[:2]:
            bt.setVisible(bool(ready))
        if not ready:
            self.lbl_web_intro.setText("Preparando tu flujo: subiendo la imagen a tu espacio de RunningHub (no gasta créditos)…")
            self.lbl_web_wait.setText("")
            self.lbl_web_wait.hide()
            return
        self.lbl_web_intro.setText("Con la API solo se gastan créditos pagados; en la web también sirven los gratuitos. "
                                   "En la pestaña de RunningHub que se abrió:")
        drag = DragFileButton("Arrastrar flujo", w["flow"])
        drag.setToolTip("Arrastra este botón hasta el lienzo de RunningHub")
        steps = [("Arrastra el flujo listo al lienzo de RunningHub" + (" (ya trae tu imagen, prompt, hora y escala)." if w["uploaded"] else "."),
                  [drag, ("Mostrar archivo", lambda: show_in_folder(self._web["flow"]))])]
        if not w["uploaded"]:
            steps.append(("Haz clic en el nodo «IMAGEN» y pulsa Ctrl+V.",
                          [("Copiar imagen", lambda: self._web_copy_image(self._web["src"], "Imagen copiada: pégala en el nodo «IMAGEN»."))]))
            if w["site_real"]:
                steps.append(("Haz clic en «FOTO DEL LUGAR» y pega la foto.",
                              [("Copiar foto", lambda: self._web_copy_image(self._web["site"], "Foto del lugar copiada: pégala en «FOTO DEL LUGAR»."))]))
        steps.append(("Pulsa Run.", []))
        steps.append(("En el nodo naranja «SIN MARCA»: clic derecho > Open Image y, en la pestaña que se abre, clic derecho > Copiar imagen (o Guardar imagen). La traigo sola al comparador.", []))
        for i, (text, buttons) in enumerate(steps, 1):
            row = QtWidgets.QHBoxLayout()
            row.setSpacing(8)
            lb = QtWidgets.QLabel("%d. %s" % (i, text))
            lb.setObjectName("webStep")
            lb.setWordWrap(True)
            row.addWidget(lb, 1)
            for spec in buttons:
                if isinstance(spec, QtWidgets.QWidget):
                    bt = spec
                else:
                    bt = QtWidgets.QPushButton(spec[0])
                    bt.clicked.connect(spec[1])
                bt.setObjectName("ghost")
                bt.setCursor(QtCore.Qt.PointingHandCursor)
                row.addWidget(bt, 0, QtCore.Qt.AlignVCenter)
            self._web_steps.addLayout(row)
        self.lbl_web_wait.setText(dot("#E0B050", "Esperando el render (Descargas o portapapeles)…"))
        self.lbl_web_wait.show()

    def _web_copy_image(self, path, ok):
        self._own_clip_until = time.time() + 2.0   # lo que copia el panel no cuenta como resultado
        if copy_image_to_clipboard(path):
            self.set_status(ok)
        else:
            self.set_status("No se pudo copiar la imagen: %s" % os.path.basename(path), error=True)

    def start_web(self):
        if self._busy:
            return self.set_status("Espera a que termine el render en curso.")
        if not str(self.cfg.get("workflow_id") or "").strip():
            self.set_status("Falta el Workflow ID de tu flujo: sube «Refine AI.ken Contextos API.json» a tu "
                            "workspace de RunningHub y pega su ID en Cuenta.")
            self.open_account()
            return
        try:
            if self.rb_view.isChecked():
                if not (self.capture_path and os.path.isfile(self.capture_path)):
                    self.capture_path = self._capture()
                    self.capture_time = datetime.datetime.now()
                src = self.capture_path
            else:
                src = self.file_edit.text().strip()
                if not os.path.isfile(src):
                    return self.set_status("Elige una imagen válida.")
            site_real = self.site_photo_on()
            if self.context_on() and self.chk_site.isChecked() and not site_real:
                return self.set_status("Elige la foto del lugar o desmarca «Usar una foto real del lugar».")
            tag = self._res_tag()
            dest = self._output_path("%s_web" % tag)
        except RHError as e:
            return self.set_status(str(e), error=True)
        self._update_thumb()
        self._save_ui()
        self.before_path = os.path.splitext(dest)[0] + "_base.png"
        if not QtGui.QImage(src).save(self.before_path, "PNG"):
            self.before_path = src
        seed = self.seed_spin.value() if self.btn_fixed.isChecked() else random.randint(1, SEED_MAX)
        self.last_seed = seed
        self._web = {"src": src, "site": self.site_edit.text().strip() if site_real else None, "site_real": site_real,
                     "tag": tag, "dest": dest, "prompt": self.current_prompt(), "seed": seed, "started": time.time(),
                     "scale": self.cfg.get("scale_" + tag.lower(), DEFAULT_CONFIG["scale_" + tag.lower()]),
                     "scene": {"context": "foto" if site_real else self.context if self.context_on() else "ninguno", "hour": self.current_hour()},
                     "flow": os.path.splitext(dest)[0] + "_flujo.json", "ready": False, "uploaded": False,
                     "watcher": DownloadWatcher(downloads_dir())}
        self.result_path = None
        self._hide_error()
        self.compare.set_images(self.before_path, None)
        self._sync_view()
        self.lbl_seed_used.setText("")
        self.lbl_cost.setText("")
        self._fill_web_steps()
        self.web_box.show()
        self.compare.layout_overlays()
        self.btn_web.setText("Cancelar (web)")
        self.btn_web.setProperty("on", True)
        _repolish(self.btn_web)
        self.btn_go.setEnabled(False)
        self.state_icon.set_state("queue")
        self.set_status("Preparando tu flujo para RunningHub…")
        w = self._web
        if not self.cfg.get("api_key"):
            return self._finish_web_prepare(w, None, None, "sin cuenta conectada")
        try:
            up = shrink_if_needed(src, self.tmp_dir)
            site = shrink_if_needed(w["site"], self.tmp_dir) if site_real else no_site_image(self.tmp_dir)
        except RHError as e:
            return self._finish_web_prepare(w, None, None, str(e))
        th = keep_alive(WebUpload(self.cfg["api_key"], self.cfg["base_url"], up, site))
        th.done.connect(lambda a, b, w=w: self._finish_web_prepare(w, a, b, None))
        th.failed.connect(lambda m, w=w: self._finish_web_prepare(w, None, None, m))
        th.start()

    def _finish_web_prepare(self, w, image, site_name, note):
        if self._web is not w:
            return
        tpl = asset_path("Refine AI.ken Web.json") or asset_path("Refine AI.ken Contextos API.json")
        try:
            if not tpl:
                raise RHError("No encuentro el flujo de Refine AI.ken: reinstala el plugin.")
            flow = build_web_flow(tpl, self.cfg, w["prompt"], w["scale"], w["seed"], image, site_name)
            with open(w["flow"], "w", encoding="utf-8") as f:
                json.dump(flow, f, ensure_ascii=False)
        except (RHError, OSError, ValueError) as e:
            self._end_web()
            self.state_icon.set_state("error")
            return self.set_status("No se pudo preparar el flujo: %s" % e, error=True)
        w["uploaded"] = bool(image and site_name)
        w["ready"] = True
        log_event("Web: flujo listo %s · %s" % (w["flow"], ("imágenes %s, %s" % (image, site_name)) if w["uploaded"]
                                                   else "sin subir imágenes (%s)" % note))
        if w["uploaded"]:
            self.set_status("Flujo listo · arrástralo a RunningHub y pulsa Run.")
        else:
            self._web_copy_image(w["src"], "Flujo listo · la imagen va con Ctrl+V (no se pudo subir: %s)." % note)
        self._fill_web_steps()
        self.compare.layout_overlays()
        QtCore.QTimer.singleShot(0, self.compare.layout_overlays)
        show_in_folder(w["flow"])
        open_url(web_url(self.cfg))
        self._web_timer.start()

    def _end_web(self):
        self._web_timer.stop()
        self._web = None
        self.web_box.hide()
        self._clear_web_steps()
        self.btn_web.setText(WEB_BUTTON_TEXT)
        self.btn_web.setProperty("on", False)
        _repolish(self.btn_web)
        self.btn_go.setEnabled(True)

    def cancel_web(self):
        if not self._web:
            return
        self._end_web()
        self.state_icon.set_state("idle")
        self.set_status("Generación en la web cancelada.")

    def _poll_web(self):
        if not self._web:
            return self._web_timer.stop()
        if not self._web.get("ready"):
            return
        f = self._web["watcher"].poll()
        if f:
            self.import_web_result(f)

    def _on_clipboard(self):
        """«Copiar imagen» en la vista previa de RunningHub."""
        w = self._web
        if not w or not w.get("ready") or time.time() < self._own_clip_until:
            return
        cb = QtWidgets.QApplication.clipboard()
        md = cb.mimeData()
        if md is None or not md.hasImage():
            return
        img = cb.image()
        if img.isNull():
            return
        p = os.path.join(self.tmp_dir, "web_copiada_%s.png" % datetime.datetime.now().strftime("%H%M%S_%f"))
        if img.save(p, "PNG"):
            QtCore.QTimer.singleShot(0, lambda: self.import_web_result(p))

    def _pick_web_result(self):
        if not self._web:
            return
        f, _ = QtWidgets.QFileDialog.getOpenFileName(self, "Elegir el render descargado de RunningHub", self._web["watcher"].dir,
                                                     "Imágenes (*.png *.jpg *.jpeg *.webp)")
        if f:
            self.import_web_result(f)

    def import_web_result(self, path):
        w = self._web
        if not w:
            return
        ext = os.path.splitext(path)[1].lower() or ".png"
        dest = os.path.splitext(w["dest"])[0] + ext
        try:
            import shutil
            shutil.copyfile(path, dest)
        except OSError as e:
            return self.set_status("No se pudo guardar el render: %s" % e, error=True)
        self._end_web()
        self.result_path = dest
        self.set_status("Listo · %s  ·  generado en la web de RunningHub" % os.path.basename(dest))
        self.status.setToolTip(dest)
        self.state_icon.set_state("done")
        self.compare.set_images(self.before_path, dest)
        self._sync_view()
        self._set_view("compare")
        for b in (self.btn_open, self.btn_folder):
            b.setEnabled(True)
        _, scene = scene_info()
        add_history({"time": datetime.datetime.now().isoformat(timespec="seconds"), "result": dest,
                     "base": self.before_path, "res": w["tag"], "seed": w["seed"], "prompt": w["prompt"], "scene": scene,
                     "app": "3ds Max", "via": "web", **w["scene"]})
        log_event("Web: render traído de %s" % path)
        self._show_meta(w["seed"], w["tag"])
        self.lbl_cost.setText("· web · créditos gratis")
        self.lbl_cost.setToolTip("Generado en la web de RunningHub")
        self._update_seed_mode()
        self.refresh_account()
        if self.pages.currentIndex() == 1:
            self.history_page.reload()

    def cancel(self):
        if self.job:
            self.set_status("Cancelando…")
            self.job.cancel()

    def _on_done(self, path):
        if not hasattr(self, "_job_tag"):
            self._job_tag = self._res_tag()
        self._set_busy(False)
        self.result_path = path
        note = getattr(self.job, "note", "") if self.job else ""
        self.set_status("Listo · " + os.path.basename(path) + ("  ·  " + note if note else ""))
        self.status.setToolTip(path)
        self.state_icon.set_state("done")
        self.compare.set_images(self.before_path, path)
        self._sync_view()
        self._set_view("compare")
        for b in (self.btn_open, self.btn_folder):
            b.setEnabled(True)
        self.coins_before = self.job.coins_before if self.job else None
        self.lbl_cost.setText("· midiendo costo…" if self.coins_before is not None else "")
        self._pending_cost = (self._job_tag, 0) if self.coins_before is not None else None
        q = int(getattr(self.job, "queue_secs", 0) or 0)
        r = int(getattr(self.job, "run_secs", 0) or 0)
        if r > 0:
            th = self.cfg.setdefault("time_history", {}).setdefault(self._job_tag, [])
            th.append(r)
            del th[:-5]
            try:
                save_config(self.cfg)
            except OSError:
                pass
        _, scene = scene_info()
        add_history({"time": datetime.datetime.now().isoformat(timespec="seconds"), "result": path,
                     "base": self.before_path, "res": self._job_tag, "seed": self.last_seed,
                     "prompt": getattr(self, "_job_prompt", ""), "queue": q, "run": r, "scene": scene,
                     "app": "3ds Max", **getattr(self, "_job_scene", {})})
        self._show_meta(self.last_seed, self._job_tag, r, q)
        self._update_seed_mode()
        self.refresh_account()
        if self.pages.currentIndex() == 1:
            self.history_page.reload()

    def _on_fail(self, msg):
        self._set_busy(False)
        if msg == "Cancelado":
            self.set_status("Cancelado.")
            self.state_icon.set_state("idle")
            return
        self.set_status("Error · el render no se generó", error=True)
        self.state_icon.set_state("error")
        self.lbl_err.setText(msg)
        fail = getattr(self.job, "failure", None) if self.job else None
        detail = ["Refine AI.ken %s · 3ds Max" % VERSION, msg]
        if self.job is not None and getattr(self.job, "task_id", None):
            detail.append("Tarea: %s" % self.job.task_id)
            detail.append("Nodos enviados: %s" % ", ".join(getattr(self.job, "sent_nodes", []) or []))
        if fail:
            detail.append(json.dumps(fail, ensure_ascii=False, indent=1)[:6000])
        self._err_detail = "\n".join(detail)
        self.err_box.show()
        self.compare.layout_overlays()
        self.btn_go.setText("Reintentar")

    def _copy_error(self):
        QtWidgets.QApplication.clipboard().setText(getattr(self, "_err_detail", "") or self.lbl_err.text())
        self.btn_err_copy.setText("Copiado")
        QtCore.QTimer.singleShot(2000, lambda: self.btn_err_copy.setText("Copiar detalle"))

    def _hide_error(self):
        if hasattr(self, "err_box"):
            self.err_box.hide()
            if self.btn_go.text() == "Reintentar":
                self.btn_go.setText("Generar render")

    def _show_meta(self, seed, tag, run_secs=0, queue_secs=0):
        parts = []
        if seed:
            parts.append("Variación %s" % seed)
        if tag:
            parts.append(str(tag))
        if run_secs:
            parts.append(fmt_secs(run_secs))
        self.lbl_seed_used.setText(" · ".join(parts))
        tip = ("Esperó %s en cola" % fmt_secs(queue_secs)) if queue_secs >= 5 else ""
        self.lbl_seed_used.setToolTip(tip)

    # ---------- cola / tiempos ----------
    def _show_banner(self, kind, title, text, progress=None):
        self.lbl_phase.setText(title)
        self.lbl_phase_text.setText(text)
        self.busy_icon.set_state("run" if kind == "run" else "queue")
        if progress is None:
            self.bar.setRange(0, 0)
        else:
            self.bar.setRange(0, 100)
            self.bar.setValue(int(progress))
        self.busy_box.show()
        self.compare.layout_overlays()

    def _on_phase(self, state, queue_secs, run_secs):
        if state in ("QUEUED", "WAIT_SLOT"):
            if state == "WAIT_SLOT":
                self._show_banner("queue", "Esperando turno en tu cuenta",
                                  "Tienes otra tarea en curso en RunningHub; esta se enviará cuando termine.", 4)
            else:
                self._show_banner("queue", "En cola en RunningHub", "Esperando una máquina libre. Empieza solo.", 5)
            self.busy_box.setToolTip("En horas de alta demanda las cuentas sin plan prioritario esperan turno. "
                                     "No cierres el panel: el render empieza solo.")
            self.state_icon.set_state("queue")
            self.set_status("En espera · tu render está en cola")
            self._phase = ("queue", queue_secs, time.time())
        elif state == "RUNNING":
            text = ("Esperó %s en cola." % fmt_secs(queue_secs)) if queue_secs >= 5 else "Sin espera en cola."
            self._show_banner("run", "Generando", text, 8)
            self.busy_box.setToolTip("")
            self.state_icon.set_state("run")
            self.set_status("Generando…")
            self._phase = ("run", run_secs, time.time())
        elif state == "DONE":
            self.busy_box.hide()
            self._phase = None
        self._tick_phase()

    def _tick_phase(self):
        if not self._phase:
            return
        kind, base, since = self._phase
        secs = base + (time.time() - since)
        if kind == "queue":
            self.lbl_phase_time.setText(fmt_secs(secs))
            return
        est = avg_time(self.cfg, getattr(self, "_job_tag", self._res_tag()))
        if est:
            self.lbl_phase_time.setText("%s / ~%s" % (fmt_secs(secs), fmt_secs(est)))
            self.bar.setRange(0, 100)
            self.bar.setValue(int(min(98, 8 + secs / est * 90)))
        else:
            self.lbl_phase_time.setText(fmt_secs(secs))
            self.bar.setRange(0, 0)

    # ---------- visor ----------
    def _set_view(self, mode):
        self.view_buttons[mode].setChecked(True)
        self.compare.set_mode(mode)

    def _sync_view(self):
        both = self.compare.both()
        for b in self.view_buttons.values():
            b.setEnabled(both)
        self.btn_big.setEnabled(not self.compare.after.isNull() or not self.compare.before.isNull())

    def show_record(self, r):
        """Muestra en el visor una generación del historial."""
        base = r.get("base") if os.path.isfile(r.get("base", "")) else None
        self.result_path = r["result"]
        self.before_path = base
        self.compare.set_images(base, r["result"])
        self._sync_view()
        for b in (self.btn_open, self.btn_folder):
            b.setEnabled(True)
        self._show_meta(r.get("seed"), r.get("res"), r.get("run") or 0, r.get("queue") or 0)
        self.lbl_cost.setText(("· " + cost_text(r)) if cost_text(r) else "")
        if not self._busy:
            self.state_icon.set_state("done")
            self._hide_error()
            self.set_status(os.path.basename(r["result"]))
            self.status.setToolTip(r.get("prompt", ""))

    def _load_last_result(self):
        """Al abrir el panel muestra la última generación (si sus archivos siguen ahí)."""
        self.btn_open.setEnabled(False)
        self.btn_folder.setEnabled(False)
        for r in load_history():
            if os.path.isfile(r.get("result", "")):
                self.show_record(r)
                try:
                    self.last_seed = int(r.get("seed"))
                except (TypeError, ValueError):
                    pass
                self.set_status("Última generación · " + os.path.basename(r["result"]))
                break
        self._sync_view()

    def _viewer_menu(self, pos):
        menu = QtWidgets.QMenu(self)
        has = bool(self.result_path and os.path.isfile(self.result_path))
        a_open = menu.addAction("Abrir el render")
        a_dir = menu.addAction("Abrir la carpeta")
        a_copy = menu.addAction("Copiar el render")
        a_vfb = menu.addAction("Ver en el Frame Buffer de 3ds Max") if IN_MAX else None
        menu.addSeparator()
        a_big = menu.addAction("Comparar en pantalla completa")
        for a in (a_open, a_dir, a_copy, a_vfb):
            if a is not None:
                a.setEnabled(has)
        run = getattr(menu, "exec", None) or menu.exec_
        chosen = run(self.compare.mapToGlobal(pos))
        if chosen is None:
            return
        if chosen == a_open:
            open_path(self.result_path)
        elif chosen == a_dir:
            open_path(os.path.dirname(self.result_path))
        elif chosen == a_copy:
            QtWidgets.QApplication.clipboard().setImage(QtGui.QImage(self.result_path))
            self.set_status("Render copiado al portapapeles.")
        elif a_vfb is not None and chosen == a_vfb:
            self.show_in_max()
        elif chosen == a_big:
            self.open_compare()

    def open_compare(self):
        if self.compare.before.isNull() and self.compare.after.isNull():
            return
        title = os.path.basename(self.result_path) if self.result_path else "Imagen base"
        self._cmp_dlg = CompareDialog(self.compare.before, self.compare.after, title, self)
        self._cmp_dlg.view.set_mode(self.compare.mode)
        self._cmp_dlg.showMaximized()

    def show_in_max(self):
        if IN_MAX and self.result_path:
            try:
                rt.display(rt.openBitMap(self.result_path))
            except Exception as e:
                self.set_status("No se pudo abrir en 3ds Max: %s" % e, error=True)

    def changeEvent(self, e):
        # al volver del navegador a la pestaña Cuenta, revisa si copiaste la API key
        if e.type() == QtCore.QEvent.ActivationChange and self.isActiveWindow():
            if hasattr(self, "pages") and self.pages.currentIndex() == 2:
                self.account_page._take_clipboard()
            elif hasattr(self, "lbl_scene"):
                self._update_scene_label()
            # el saldo cambia en la web (recargas, otros renders): se vuelve a leer al volver al panel
            if time.time() - self._acct_last > 30:
                self.refresh_account()
        super().changeEvent(e)

    def closeEvent(self, event):
        try:
            self._save_ui()
        except Exception:
            pass
        if self.job and self.job.isRunning():
            self.job.cancel()
            self.job.wait(3000)
        super().closeEvent(event)


# --------------------------------------------------------------------------
def show():
    import builtins
    app = QtWidgets.QApplication.instance()
    standalone = app is None
    if standalone:
        app = QtWidgets.QApplication(sys.argv)
    old = getattr(builtins, "_refine_ai_ken_panel", None)   # cierra el panel anterior si se vuelve a correr
    try:
        if old is not None:
            old.close()
    except Exception:
        try:
            old.deleteLater()
        except Exception:
            pass
    _panel = RefinePanel(max_main_window())
    builtins._refine_ai_ken_panel = _panel
    _panel.show()
    if standalone:
        app.exec() if hasattr(app, "exec") else app.exec_()
    return _panel


if __name__ == "__main__":
    show()
