# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 A-common-Chinese
# This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

"""Tk window icon for FlightLog (helmet + clipboard artwork).

The .ico is also passed to PyInstaller --icon, so Explorer / taskbar use the same
artwork. In a one-file build the files live under ``sys._MEIPASS/flightlog/assets``;
when run from source they live under ``tools/flightlog/assets``.
"""
from __future__ import annotations

import sys
from pathlib import Path

_ICO = "flightlog.ico"
_PNG = "flightlog.png"


def _asset_dir() -> Path | None:
    bases: list[Path] = []
    meipass = getattr(sys, "_MEIPASS", None)
    if meipass:
        bases.append(Path(meipass))
    bases.append(Path(__file__).resolve().parent)
    for base in bases:
        for rel in ("flightlog/assets", "assets"):
            p = base / rel
            if (p / _ICO).exists():
                return p
    return None


def apply(root) -> None:
    """Best-effort: set the Tk window/taskbar icon; never break startup if Tk or assets differ."""
    try:
        folder = _asset_dir()
        if folder is None:
            return
        ico = folder / _ICO
        try:
            # Set for the current window and as the default for future Toplevels
            # (Tk on Windows treats the two forms slightly differently).
            try:
                root.iconbitmap(str(ico))
            except Exception:
                pass
            root.iconbitmap(default=str(ico))
            return
        except Exception:
            pass
        png = folder / _PNG
        if png.exists():
            try:
                tk = __import__("tkinter")
                root.iconphoto(True, tk.PhotoImage(file=str(png)))
            except Exception:
                pass
    except Exception:
        pass
