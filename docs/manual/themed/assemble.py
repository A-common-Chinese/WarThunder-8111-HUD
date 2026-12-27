# -*- coding: utf-8 -*-
"""Prepend the original designed cover, add bookmarks/page labels and metadata.

Input : manual-themed.pdf   (46 content pages rendered from manual-themed.html with Chrome)
        assets/cover.pdf    (original 30-page film-style cover page, recovered 14:50)
Output: 使用手册-胶片风格.pdf
Then copy it over 使用手册.pdf in Desktop / repo root / test env / docs/manual/out.
"""
from pathlib import Path
import re
import pypdf

HERE = Path(__file__).resolve().parent
SRC = HERE / "manual-themed.pdf"
COVER = HERE / "assets" / "cover.pdf"
OUT = HERE / "使用手册-胶片风格.pdf"
TITLES = [
    (1, "安装、启动与退出"), (2, "HUD 上有什么：读数、姿态与提示"), (3, "选择并切换官方风格"),
    (4, "首次试飞：先确认，再微调"), (5, "告警：先看懂，再调阈值"), (6, "构型提示：起落架、襟翼、减速板"),
    (7, "编队辅助：把僚机引导到 400 米"), (8, "MFD 设置面板"), (9, "变量页：用状态机输出驱动 HUD 单元"),
    (10, "自定义工作台：从新建工程开始"), (11, "导出：先决定给谁、带什么"),
    (12, "FlightLog：把一局飞行变成可复盘的报告"), (13, "AI / MCP：把参考图变成可编辑草稿"),
    (14, "故障排查（一）：HUD 与游戏"), (15, "附录 A：默认键位表（完整）"),
]

r = pypdf.PdfReader(str(SRC))
toc = (r.pages[0].extract_text() or "").split("\n")
pages = {}
for ln in toc:
    m = re.match(r"第\s*(\d+)\s*章\s*(.*?)\s+(\d+)\s*$", ln.strip())
    if m:
        pages[int(m.group(1))] = int(m.group(3))
assert len(pages) == 15, pages

w = pypdf.PdfWriter()
c = pypdf.PdfReader(str(COVER))
w.add_page(c.pages[0])
for p in r.pages:
    w.add_page(p)
w.add_metadata({
    "/Title": "WtHud 1.0.0 使用手册", "/Author": "WtHud (A-common-Chinese)",
    "/Subject": "WtHud 1.0.0 使用手册 · 胶片风格正式版",
    "/Keywords": "WtHud, War Thunder, 8111, HUD, 使用手册", "/Creator": "WtHud",
})
w.add_outline_item(title="封面", page_number=0)
w.add_outline_item(title="目录与使用说明", page_number=1)
for n, title in TITLES:
    w.add_outline_item(title=f"第 {n:02d} 章　{title}", page_number=pages[n])
w.set_page_label(0, 0, prefix="封面")
w.set_page_label(1, len(w.pages) - 1, style="/D", start=1)
with open(OUT, "wb") as f:
    w.write(f)
print("wrote", OUT, f"{OUT.stat().st_size/1024:.0f} KB", "pages:", len(w.pages))
