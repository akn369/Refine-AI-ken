# -*- coding: utf-8 -*-
"""
Refine AI.ken · botón con icono en la barra de herramientas de 3ds Max.

Lo carga refine_ai_ken_post.ms cuando la interfaz de 3ds Max ya está lista.
Crea una barra pequeña «Refine AI.ken» (como las de V-Ray o Corona) con un botón
que abre el panel. Recuerda dónde la dejaste y si la ocultaste.
"""
import os
import json

try:
    from PySide6 import QtCore, QtGui, QtWidgets
except ImportError:
    from PySide2 import QtCore, QtGui, QtWidgets

from pymxs import runtime as rt

NAME = "RefineAIkenToolbar"
TITLE = "Refine AI.ken"
HERE = os.path.dirname(os.path.abspath(__file__))
STATE_PATH = os.path.join(os.path.expanduser("~"), ".refine_ai_ken", "toolbar.json")
AREAS = {"top": QtCore.Qt.TopToolBarArea, "left": QtCore.Qt.LeftToolBarArea,
         "right": QtCore.Qt.RightToolBarArea, "bottom": QtCore.Qt.BottomToolBarArea}


def _main_window():
    try:
        import qtmax
        return qtmax.GetQMaxMainWindow()
    except Exception:
        return None


def make_icon():
    icon = QtGui.QIcon()
    folder = os.path.join(HERE, "icons", "Light", "RefineAIken")
    for size in (16, 24, 30, 32, 36, 48, 64):
        path = os.path.join(folder, "refine_ai_ken_%d.png" % size)
        if os.path.isfile(path):
            icon.addFile(path, QtCore.QSize(size, size))
    return icon


def open_panel():
    try:
        rt.macros.run("Refine AI.ken", "Refine_AI_ken")
    except Exception:
        rt.python.ExecuteFile(os.path.join(HERE, "Refine_AI_ken.py"))


def _load_state():
    try:
        with open(STATE_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        return data if isinstance(data, dict) else {}
    except (OSError, ValueError):
        return {}


def save_state():
    """Guarda dónde está la barra (lo llama 3ds Max al cerrarse)."""
    mw = _main_window()
    tb = mw.findChild(QtWidgets.QToolBar, NAME) if mw is not None else None
    if tb is None:
        return
    area = mw.toolBarArea(tb)
    name = next((k for k, v in AREAS.items() if v == area), "top")
    state = {"area": name, "visible": tb.isVisible()}
    try:
        os.makedirs(os.path.dirname(STATE_PATH), exist_ok=True)
        with open(STATE_PATH, "w", encoding="utf-8") as f:
            json.dump(state, f)
    except OSError:
        pass


def _icon_size(mw, tb):
    for other in mw.findChildren(QtWidgets.QToolBar):
        if other is not tb and other.isVisible() and other.iconSize().height() > 0:
            return other.iconSize()
    return QtCore.QSize(24, 24)


def install(force_show=False):
    """Crea (una sola vez) la barra con el botón de Refine AI.ken."""
    mw = _main_window()
    if mw is None:
        return None
    tb = mw.findChild(QtWidgets.QToolBar, NAME)
    state = _load_state()
    if tb is None:
        tb = QtWidgets.QToolBar(TITLE, mw)
        tb.setObjectName(NAME)
        tb.setToolTip(TITLE)
        tb.setIconSize(_icon_size(mw, tb))
        act = tb.addAction(make_icon(), TITLE)
        act.setObjectName("RefineAIkenAction")
        act.setToolTip("Refine AI.ken · render con IA desde la vista activa")
        act.setStatusTip("Abre el panel de Refine AI.ken")
        act.triggered.connect(open_panel)
        mw.addToolBar(AREAS.get(state.get("area"), QtCore.Qt.TopToolBarArea), tb)
    if force_show or state.get("visible", True):
        tb.show()
    else:
        tb.hide()
    try:
        rt.callbacks.removeScripts(id=rt.Name("refineAIkenToolbar"))
        rt.callbacks.addScript(rt.Name("preSystemShutdown"),
                               'refineAIken_py "import refine_ai_ken_toolbar as t; t.save_state()"',
                               id=rt.Name("refineAIkenToolbar"))
    except Exception:
        pass
    return tb
