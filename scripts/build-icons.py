# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 A-common-Chinese
"""Build workbench / FlightLog app icons from the supplied helmet artwork.

Sources: assets/icon-sources/workbench-source.jpg (helmet + wrench) and
         assets/icon-sources/flightlog-source.jpg (helmet + clipboard).
Replaces the plain-white background with a transparent cut-out on a blueprint-blue
rounded tile, removes the bottom-right generator watermark, and writes multi-size .ico
plus PNG previews. Run with the bundled Python (Pillow + numpy).

    python scripts/build-icons.py
"""
from __future__ import annotations

import base64
import io
import os
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "assets" / "icon-sources"
EDITOR_RES = ROOT / "src" / "WtHud.Editor" / "Resources"
FLIGHTLOG_ASSETS = ROOT / "tools" / "flightlog" / "assets"
SHOTS = ROOT / "docs" / "screenshots"

WORKBENCH_BG = ((0x0D, 0x3A, 0x79), (0x08, 0x29, 0x58))
FLIGHTLOG_BG = ((0x0C, 0x3D, 0x6E), (0x08, 0x2A, 0x50))


def remove_watermark(im: Image.Image) -> Image.Image:
    """Remove the light-grey '豆包 AI 生成' mark in the bottom-right white margin.

    Only gray/neutral mid-tones in that corner are cleared, so dark outlines, white
    clipboard paper and the actual tools are preserved.
    """
    a = np.asarray(im.convert("RGB")).astype(np.int16)
    h, w, _ = a.shape
    yy, xx = np.mgrid[0:h, 0:w]
    mx = a.max(axis=2)
    mn = a.min(axis=2)
    sat = mx - mn
    corner = (xx > int(w * 0.78)) & (yy > int(h * 0.885))
    watermark = corner & (mn > 70) & (mx < 232) & (sat < 42)
    # Slightly expand to swallow anti-aliased fringes, but never dark ink or saturated art.
    expanded = watermark.copy()
    for _ in range(2):
        e = expanded.copy()
        e[1:, :] |= expanded[:-1, :]
        e[:-1, :] |= expanded[1:, :]
        e[:, 1:] |= expanded[:, :-1]
        e[:, :-1] |= expanded[:, 1:]
        expanded = e & ~((mn < 65) | (sat > 48))
    a[expanded] = 255
    return Image.fromarray(a.astype(np.uint8), "RGB")


def cutout_background(im: Image.Image) -> Image.Image:
    """Flood-fill the edge-connected near-white background to transparency (keeps white
    highlights inside the helmet/clipboard)."""
    rgb = im.convert("RGB")
    sentinel = (255, 0, 255)
    work = rgb.copy()
    w, h = work.size
    seeds = [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]
    seeds += [(w // 2, 0), (w // 2, h - 1), (0, h // 2), (w - 1, h // 2)]
    for seed in seeds:
        if work.getpixel(seed) == sentinel:
            continue
        ImageDraw.floodfill(work, seed, sentinel, thresh=32)
    arr = np.asarray(work).astype(np.int16)
    magenta = (arr[:, :, 0] == 255) & (arr[:, :, 1] == 0) & (arr[:, :, 2] == 255)
    alpha = np.where(magenta, 0, 255).astype(np.uint8)
    # Soften a thin light fringe next to the cut line (JPEG halo).
    orig = np.asarray(rgb).astype(np.int16)
    mn = orig.min(axis=2)
    sat = orig.max(axis=2) - mn
    near_bg = np.zeros((h, w), dtype=bool)
    near_bg[1:, :] |= (alpha[:-1, :] == 0)
    near_bg[:-1, :] |= (alpha[1:, :] == 0)
    near_bg[:, 1:] |= (alpha[:, :-1] == 0)
    near_bg[:, :-1] |= (alpha[:, 1:] == 0)
    fringe = near_bg & (mn > 205) & (sat < 26)
    alpha[fringe] = 0
    rgba = np.dstack([orig.astype(np.uint8), alpha])
    out = Image.fromarray(rgba, "RGBA")
    bbox = out.getchannel("A").getbbox()
    return out.crop(bbox) if bbox else out


def rounded_mask(size: int, radius: int) -> Image.Image:
    m = Image.new("L", (size, size), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    return m


def make_tile(size: int, colors: tuple[tuple[int, int, int], tuple[int, int, int]]) -> Image.Image:
    top, bottom = colors
    grad = Image.new("RGB", (1, size))
    for y in range(size):
        t = y / max(1, size - 1)
        grad.putpixel((0, y), tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    tile = grad.resize((size, size), Image.Resampling.BICUBIC).convert("RGBA")
    # Subtle blueprint grid, echoing the workbench's BlueprintGridBrush.
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    step = size // 16
    for i in range(1, 16):
        p = i * step
        col = (111, 185, 240, 54 if i % 4 == 0 else 22)
        d.line((p, 0, p, size), fill=col, width=max(1, size // 512))
        d.line((0, p, size, p), fill=col, width=max(1, size // 512))
    layer.putalpha(ImageChops.multiply(layer.getchannel("A"), rounded_mask(size, int(size * 0.22))))
    tile = Image.alpha_composite(tile, layer)
    # Inner rim highlight + dark edge for taskbar/explorer contrast.
    rim = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    rd.rounded_rectangle((1, 1, size - 2, size - 2), radius=int(size * 0.22), outline=(141, 235, 255, 120), width=max(1, size // 256))
    rd.rounded_rectangle((0, 0, size - 1, size - 1), radius=int(size * 0.22), outline=(5, 24, 52, 255), width=max(2, size // 128))
    tile = Image.alpha_composite(tile, rim)
    tile.putalpha(ImageChops.multiply(tile.getchannel("A"), rounded_mask(size, int(size * 0.22))))
    return tile


def compose_icon(cutout: Image.Image, bg_colors, tile_size: int = 1024, margin_ratio: float = 0.075) -> Image.Image:
    tile = make_tile(tile_size, bg_colors)
    # Fit artwork in the inner tile box, preserving aspect; slight bottom bias because both
    # tools sit toward the lower edge of the helmet.
    inner = int(tile_size * (1 - margin_ratio * 2))
    aw, ah = cutout.size
    scale = min(inner / aw, inner / ah)
    nw, nh = max(1, int(aw * scale)), max(1, int(ah * scale))
    art = cutout.resize((nw, nh), Image.Resampling.LANCZOS)
    x = (tile_size - nw) // 2
    y = (tile_size - nh) // 2 + int(tile_size * 0.012)
    # Soft shadow beneath the artwork.
    shadow = Image.new("RGBA", (tile_size, tile_size), (0, 0, 0, 0))
    shadow_alpha = Image.new("L", (tile_size, tile_size), 0)
    shadow_alpha.paste(art.getchannel("A"), (x, y + int(tile_size * 0.012)))
    shadow_alpha = shadow_alpha.filter(ImageFilter.GaussianBlur(max(2, tile_size // 64)))
    shadow.putalpha(shadow_alpha.point(lambda v: int(v * 0.62)))
    shadow_rgb = Image.new("RGBA", (tile_size, tile_size), (2, 14, 34, 255))
    shadow_rgb.putalpha(shadow.getchannel("A"))
    tile = Image.alpha_composite(tile, shadow_rgb)
    layer = Image.new("RGBA", (tile_size, tile_size), (0, 0, 0, 0))
    layer.paste(art, (x, y), art)
    tile = Image.alpha_composite(tile, layer)
    return tile


ICO_SIZES = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]


def save_icon(master: Image.Image, ico_path: Path, png_path: Path | None = None, preview_path: Path | None = None):
    ico_path.parent.mkdir(parents=True, exist_ok=True)
    master.resize((256, 256), Image.Resampling.LANCZOS).save(ico_path, format="ICO", sizes=ICO_SIZES)
    if png_path is not None:
        png_path.parent.mkdir(parents=True, exist_ok=True)
        master.resize((256, 256), Image.Resampling.LANCZOS).save(png_path, format="PNG")
    if preview_path is not None:
        preview_path.parent.mkdir(parents=True, exist_ok=True)
        master.resize((512, 512), Image.Resampling.LANCZOS).save(preview_path, format="PNG")


def main():
    for name, bg, ico, png, preview, favicon in [
        ("workbench-source.jpg", WORKBENCH_BG, EDITOR_RES / "workbench.ico", None, SHOTS / "icon-workbench.png", None),
        ("flightlog-source.jpg", FLIGHTLOG_BG, FLIGHTLOG_ASSETS / "flightlog.ico", FLIGHTLOG_ASSETS / "flightlog.png", SHOTS / "icon-flightlog.png", FLIGHTLOG_ASSETS / "flightlog-favicon.png"),
    ]:
        src = SRC / name
        print("source", src)
        im = Image.open(src).convert("RGB")
        clean = remove_watermark(im)
        cut = cutout_background(clean)
        print("  cutout", cut.size)
        master = compose_icon(cut, bg)
        save_icon(master, ico, png, preview)
        if favicon is not None:
            master.resize((64, 64), Image.Resampling.LANCZOS).save(favicon, format="PNG")
        print("  wrote", ico.relative_to(ROOT), png.relative_to(ROOT) if png else "", preview.relative_to(ROOT))


if __name__ == "__main__":
    main()
