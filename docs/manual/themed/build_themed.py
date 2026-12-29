# -*- coding: utf-8 -*-
"""Rebuild the film/paper-style manual from the final user-edited Word file.
Output: manual-themed.html (content pages only; no cover).
Render with Chrome -> manual-themed.pdf, then run assemble.py to prepend cover.pdf,
add bookmarks / page labels and write 使用手册-胶片风格.pdf.
"""
import html, re, shutil
from pathlib import Path
from docx import Document
from docx.table import Table
from docx.text.paragraph import Paragraph
from docx.oxml.ns import qn

WS = Path(__file__).resolve().parents[4]
SRC = WS / 'wt-hud' / '使用手册-可编辑稿.docx'
OUTDIR = Path(__file__).resolve().parent
ASSETS = OUTDIR / 'assets'
ASSETS.mkdir(exist_ok=True)

# cover rendered separately from recovered original-style PDF page 1

doc = Document(str(SRC))
body = doc.element.body
img_counter = [0]

def esc(s):
    return html.escape(s or '', quote=False)

def save_image(blip):
    rid = blip.get(qn('r:embed'))
    part = doc.part.related_parts.get(rid)
    if part is None:
        return None
    img_counter[0] += 1
    ext = Path(str(part.partname)).suffix.lower() or '.png'
    fn = f'docimg_{img_counter[0]:02d}{ext}'
    (ASSETS / fn).write_bytes(part.blob)
    return fn

def inline_text(el):
    """Paragraph text preserving line breaks (w:br)."""
    out = []
    for node in el.iter():
        tag = node.tag.split('}')[-1] if isinstance(node.tag, str) else ''
        if tag == 't' and node.text:
            out.append(node.text)
        elif tag == 'br':
            out.append('\n')
        elif tag == 'tab':
            out.append('  ')
    return ''.join(out)

def p_text(p):
    return p.text or ''

def is_code(p):
    runs = [r for r in p.runs if (r.text or '').strip()]
    if not runs:
        return False
    mon = sum(1 for r in runs if (r.font.name or '') == 'Consolas')
    return mon >= max(1, len(runs) - 1) and ('\n' in p_text(p) or len(runs) > 1 or any((r.font.name or '') == 'Consolas' for r in runs)) and len(p_text(p).strip()) > 0 and p_text(p).strip().startswith(('参考图', 'hud-', 'mfd-', 'WtHud', '0.', 'WT_', '#')) is False

def p_style(p):
    name = p.style.name if p.style is not None else ''
    return name

parts = {1: '第一部分 · 上手', 2: '第一部分 · 上手', 3: '第一部分 · 上手', 4: '第一部分 · 上手',
         5: '第二部分 · 读懂 HUD', 6: '第二部分 · 读懂 HUD', 7: '第二部分 · 读懂 HUD', 8: '第二部分 · 读懂 HUD',
         9: '第三部分 · 改造', 10: '第三部分 · 改造', 11: '第三部分 · 改造',
         12: '第四部分 · 参考', 13: '第四部分 · 参考', 14: '第四部分 · 参考', 15: '第四部分 · 参考'}

blocks = []  # (kind, payload)
chapters = []  # dicts: num, label, title, part
started = False
ti = 0
for child in body.iterchildren():
    tag = child.tag.split('}')[-1]
    if tag == 'p':
        p = Paragraph(child, doc)
        st = p_style(p)
        txt = p_text(p).strip()
        if st == 'Heading 1':
            m = re.match(r'第\s*(\d+)\s*章\s*(.*)', txt)
            if not m:
                continue
            num = int(m.group(1)); title = m.group(2).strip().replace('\u3000', ' ')
            started = True
            chapters.append(dict(num=num, label=f'第 {num:02d} 章', title=title, part=parts.get(num, '')))
            blocks.append(('chapter', dict(num=num, label=f'第 {num:02d} 章', title=title, part=parts.get(num, ''))))
            continue
        if not started:
            continue
        if st == 'Heading 2':
            blocks.append(('h2', txt)); continue
        if st == 'Heading 3':
            blocks.append(('h3', txt)); continue
        # image paragraph?
        blips = child.xpath('.//a:blip')
        if blips and not txt:
            fn = save_image(blips[0])
            if fn:
                blocks.append(('figure', fn))
            continue
        if not txt:
            continue
        # shading / code / note
        fills = child.xpath('./w:pPr/w:shd/@w:fill')
        fill = (fills[0] if fills else '').upper()
        has_left = bool(child.xpath('./w:pPr/w:pBdr/w:left'))
        if fill == 'E8E2CF' or ('Consolas' in [r.font.name for r in p.runs if r.text] and '\n' in p_text(p)):
            blocks.append(('code', p_text(p))); continue
        if has_left or fill in ('EDF3E9', 'EEF0E6', 'F4EEE1', 'F1EFE6', 'F7E8E2'):
            kind = 'note'
            if fill == 'F4EEE1': kind = 'warn'
            blocks.append((kind, p_text(p))); continue
        if re.match(r'^图\s*\d', txt):
            blocks.append(('figcap', txt)); continue
        blocks.append(('p', p_text(p)))
        continue
    if tag == 'tbl':
        if not started:
            continue
        t = Table(child, doc)
        imgs = child.xpath('.//a:blip')
        if imgs:
            # gallery: columns = max images per row / cells; collect per cell
            cells = []
            for col in range(len(t.columns)):
                cimgs = []
                for ri, row in enumerate(t.rows):
                    if col >= len(row.cells):
                        continue
                    cell = row.cells[col]
                    for blip in cell._tc.xpath('.//a:blip'):
                        fn = save_image(blip)
                        if fn: cimgs.append(fn)
                # text: last non-empty text in column
                txts = []
                for row in t.rows:
                    if col < len(row.cells):
                        ct = ' '.join((row.cells[col].text or '').split())
                        if ct: txts.append(ct)
                cells.append(dict(imgs=cimgs, caption=txts[-1] if txts else ''))
            blocks.append(('gallery', cells)); continue
        rows = []
        for r in t.rows:
            rows.append([' '.join((c.text or '').split()) for c in r.cells])
        flat = ' '.join(' '.join(r) for r in rows)
        if '本章目标' in flat and '前置条件' in flat and len(rows) >= 2:
            blocks.append(('objbar', rows[:2])); continue
        blocks.append(('table', rows)); continue
    # ignore other tags

print('chapters', len(chapters), 'blocks', len(blocks), 'images', img_counter[0])

# ---------- HTML builders
def inline(s):
    """Escape then lightly format code-ish tokens & bullets."""
    s = html.escape(s)
    return s.replace('\n', '<br>')

def block_html(kind, payload, idx):
    if kind == 'chapter':
        c = payload
        return (f'<section class="chapter" id="ch{c["num"]:02d}">'
                f'<div class="kick"><span class="knum">{c["label"]}</span><span class="kpart">{esc(c["part"])}</span></div>'
                f'<h1 data-run="{c["num"]:02d} · {esc(c["title"])}"><span class="chnum">{c["num"]:02d}</span>{esc(c["title"])}</h1>'
                f'<div class="rule"></div></section>')
    if kind == 'h2':
        return f'<h2>{inline(payload)}</h2>'
    if kind == 'h3':
        return f'<h3>{inline(payload)}</h3>'
    if kind == 'p':
        t = html.escape(payload)
        # bold markers like "标题。" at start? leave plain; style bullets as list-ish
        cls = 'body'
        if t.startswith('—'):
            cls = 'dash'
        return f'<p class="{cls}">{t.replace(chr(10), "<br>")}</p>'
    if kind in ('note', 'warn'):
        t = html.escape(payload)
        return f'<div class="note {"warn" if kind=="warn" else ""}">{t.replace(chr(10), "<br>")}</div>'
    if kind == 'code':
        t = html.escape(payload)
        return f'<pre class="code">{t}</pre>'
    if kind == 'figure':
        return f'<figure><img src="assets/{payload}" alt=""></figure>'
    if kind == 'figcap':
        return f'<p class="figcap">{html.escape(payload)}</p>'
    if kind == 'gallery':
        cells = payload
        n = len(cells)
        cols = 'g2' if n == 2 else ('g3' if n >= 3 else 'g1')
        h = [f'<div class="gallery {cols}">']
        for c in cells:
            h.append('<div class="gcell">')
            for fn in c['imgs']:
                h.append(f'<img src="assets/{fn}" alt="">')
            if c['caption']:
                h.append(f'<div class="gcap">{html.escape(c["caption"])}</div>')
            h.append('</div>')
        h.append('</div>')
        return ''.join(h)
    if kind == 'objbar':
        rows = payload
        h = ['<div class="objbar">']
        for i in range(min(2, len(rows[0]))):
            k = rows[0][i] if i < len(rows[0]) else ''
            v = rows[1][i] if len(rows) > 1 and i < len(rows[1]) else ''
            h.append(f'<div class="ob"><div class="obk">{html.escape(k)}</div><div class="obv">{html.escape(v)}</div></div>')
        h.append('</div>')
        return ''.join(h)
    if kind == 'table':
        rows = payload
        if not rows:
            return ''
        ncol = max(len(r) for r in rows)
        h = ['<table class="tbl"><thead><tr>']
        head = rows[0] if len(rows) > 1 else []
        for i in range(ncol):
            h.append(f'<th>{html.escape(head[i] if i < len(head) else "")}</th>')
        h.append('</tr></thead><tbody>')
        for r in rows[1:]:
            h.append('<tr>')
            for i in range(ncol):
                val = r[i] if i < len(r) else ''
                cls = ' class="first"' if i == 0 else ''
                h.append(f'<td{cls}>{html.escape(val).replace(chr(10), "<br>")}</td>')
            h.append('</tr>')
        h.append('</tbody></table>')
        return ''.join(h)
    return ''

content = ''.join(block_html(k, v, i) for i, (k, v) in enumerate(blocks))

toc_rows = []
last_part = None
for c in chapters:
    if c['part'] != last_part:
        last_part = c['part']
        toc_rows.append(f'<div class="toc-part">{esc(c["part"])}</div>')
    toc_rows.append(f'<a class="toc-row" href="#ch{c["num"]:02d}"><span class="toc-t"><b>{c["label"]}</b>　{esc(c["title"])}</span></a>')
toc_html = ''.join(toc_rows)

CSS = r'''
:root { --ink:#1C211B; --green:#2C7A49; --deep:#1F5A38; --paper:#F2EDDF; --rule:#C9C3B0; --muted:#5F6559; }
* { box-sizing: border-box; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
html, body { margin:0; padding:0; background: var(--paper); color: var(--ink); font-family: 'Noto Serif SC','Source Han Serif SC','SimSun',serif; font-size:9.9pt; line-height:1.66; }
@page {
  size: A4;
  margin: 21mm 17mm 18mm 17mm;
  background: #F2EDDF url(assets/paper-grain.png) repeat;
  @top-left { content: "WTHUD 1.0.2   /   使用手册"; font-family:'Consolas','Noto Sans SC',sans-serif; font-size:7.4pt; color:#5F6559; letter-spacing:.04em; vertical-align:bottom; padding-bottom:3mm; }
  @top-right { content: string(chapter); font-family:'Noto Serif SC',serif; font-size:7.4pt; color:#5F6559; vertical-align:bottom; padding-bottom:3mm; }
  @bottom-left { content: "WtHud 1.0.2 · 使用手册"; font-family:'Consolas','Noto Sans SC',sans-serif; font-size:7.2pt; color:#5F6559; vertical-align:top; padding-top:4mm; }
  @bottom-center { content: "— " counter(page) " —"; font-family:'Consolas',sans-serif; font-size:8pt; color:#1C211B; letter-spacing:.08em; vertical-align:top; padding-top:4mm; }
  @bottom-right { content: "2026.12"; font-family:'Consolas',sans-serif; font-size:7.2pt; color:#5F6559; vertical-align:top; padding-top:4mm; }
}
@page cover { margin: 0; background:#F2EDDF; @top-left{content:none} @top-right{content:none} @bottom-left{content:none} @bottom-center{content:none} @bottom-right{content:none} }
.cover { page: cover; width:210mm; height:297mm; margin:0; padding:0; }
.cover img { width:210mm; height:297mm; object-fit:cover; display:block; }
.tocpage { padding-top: 4mm; }
.toc-kick { font-family:'Consolas','Noto Sans SC',sans-serif; font-size:8pt; color:var(--green); letter-spacing:.14em; font-weight:700; }
.tocpage h1 { font-size: 27pt; font-weight:900; margin: 2mm 0 3mm; letter-spacing:.02em; border:0; padding:0; string-set:none; }
.tocpage h1::before { content:none; }
.toc-lead { font-size:9.6pt; color:#333A2F; margin:0 0 6mm; padding-bottom:4mm; border-bottom:1px solid var(--rule); line-height:1.75; }
.toc-part { font-family:'Consolas','Noto Sans SC',sans-serif; font-size:8.3pt; font-weight:700; color:var(--green); letter-spacing:.08em; margin: 4.2mm 0 1.2mm; }
.toc-row { display:flex; align-items:baseline; text-decoration:none; color:var(--ink); font-size:10pt; padding:1.15mm 0; border-bottom:0.4pt dotted #BDB6A2; }
.toc-row .toc-t b { font-family:'Consolas','Noto Sans SC',sans-serif; color:var(--green); font-size:8.8pt; margin-right:2px; }
.toc-row::after { content: target-counter(attr(href), page); margin-left:auto; font-family:'Consolas',sans-serif; font-size:8.6pt; color:var(--muted); }
.toc-note { margin-top:7mm; padding:3mm 4mm; background:#EAF1E7; border-left:2.4pt solid var(--green); font-size:8.8pt; color:#2B3A2F; line-height:1.65; }
.chapter { break-before: page; }
.chapter .kick { display:flex; align-items:center; gap:3mm; font-family:'Consolas','Noto Sans SC',sans-serif; font-size:8.4pt; color:var(--green); letter-spacing:.1em; font-weight:700; margin-bottom:2mm; }
.kick .knum { background:var(--green); color:#F2EDDF; padding:.6mm 2.2mm; border-radius:1px; letter-spacing:.08em; }
.kick .kpart { font-family:'Noto Serif SC',serif; letter-spacing:.08em; }
.chapter h1 { string-set: chapter attr(data-run); font-size: 27pt; font-weight:900; line-height:1.25; margin: 0 0 2.2mm; letter-spacing:.01em; color:#181D17; }
.chapter h1 .chnum { font-family:'Bahnschrift','Noto Sans SC',sans-serif; color:var(--green); font-size:19pt; vertical-align: 6pt; margin-right:4.2mm; letter-spacing:0; }
.chapter .rule { height:1.2pt; background:linear-gradient(90deg, var(--green) 0 24mm, #C9C3B0 24mm 100%); margin-bottom:4.2mm; }
h2 { font-size:15pt; font-weight:800; color:#1D3F2C; margin: 6mm 0 2.2mm; line-height:1.35; break-after: avoid; padding-left:0; }
h2::before { content:""; display:inline-block; width:3.2mm; height:3.2mm; background:var(--green); margin-right:2.6mm; transform:translateY(-.2mm); }
h3 { font-size:11.6pt; font-weight:800; color:#1C211B; margin: 4.2mm 0 1.3mm; line-height:1.4; break-after: avoid; }
h3::before { content:"▍"; color:var(--green); margin-right:1mm; }
p { margin: 0 0 2.0mm; orphans:2; widows:2; }
p.body { text-align: justify; }
p.dash { padding-left: 4.6mm; text-indent:-4.6mm; color:#2A3028; }
figure { margin: 3mm auto 1.2mm; text-align:center; break-inside: avoid; }
figure img { max-width:100%; max-height: 115mm; display:block; margin:0 auto; border: .5pt solid #B9B3A0; background:#0C0F0B; }
.figcap { text-align:center; font-size:8.4pt; color:#4E5648; margin: 0 0 3.4mm; line-height:1.55; }
.gallery { display:flex; gap: 4mm; margin: 4mm 0 2mm; break-inside: avoid; }
.gcell { flex:1; min-width:0; text-align:center; }
.gcell img { width:100%; display:block; border:.5pt solid #B9B3A0; background:#0C0F0B; }
.gcap { font-size:8pt; color:#4E5648; margin-top:1.2mm; line-height:1.45; }
.g2 .gcell img { max-height:90mm; object-fit:contain; }
.g3 .gcell img { max-height:62mm; object-fit:contain; }
.objbar { display:flex; gap:7mm; margin:2.8mm 0 4.2mm; padding:2.8mm 4mm 2.8mm; background:#EDF1E5; border-top:1.4pt solid var(--green); border-bottom:.7pt solid #A9B596; break-inside:avoid; }
.objbar .ob { flex:1; min-width:0; }
.objbar .ob:first-child { flex:1.4; }
.objk { display:flex; align-items:center; font-family:'Consolas','Noto Sans SC',sans-serif; font-size:8.6pt; font-weight:800; color:#1B5234; letter-spacing:.1em; margin-bottom:1.3mm; }
.objk::before { content:""; display:inline-block; width:2.2mm; height:2.2mm; background:var(--green); margin-right:1.9mm; }
.obv { font-size:10pt; font-weight:600; color:#181D17; line-height:1.62; }
table.tbl thead { display: table-header-group; }
table.tbl { width:100%; border-collapse:collapse; margin: 2.2mm 0 3.6mm; font-size:8.35pt; line-height:1.55; break-inside:auto; }
table.tbl th { background:#E4EADB; color:#1F5A38; text-align:left; font-weight:700; padding:1.5mm 2mm; border-bottom:1pt solid #8FA487; border-top:.6pt solid #A9A48F; font-size:8.5pt; }
table.tbl td { padding:1.4mm 2mm; border-bottom:.45pt solid #CFC9B8; vertical-align:top; color:#1C211B; }
table.tbl td.first { font-weight:700; color:#1B2A20; width: 23%; }
table.tbl tr { break-inside: avoid; }
table.tbl tbody tr:nth-child(even) td { background: rgba(228,234,219,.28); }
.note { background:#EDF3E9; border-left:2.4pt solid var(--green); padding:2.3mm 3.2mm; margin:2.6mm 0 3.4mm; font-size:9.1pt; line-height:1.62; color:#243329; break-inside:avoid; }
.note.warn { background:#F4EEE1; border-left-color:#A8752B; }
pre.code { background:#EAE4D3; border-left:2.4pt solid var(--green); padding:2.6mm 3.2mm; font-family:'Consolas','Noto Sans SC',monospace; font-size:8.2pt; line-height:1.55; white-space:pre-wrap; margin:2.6mm 0 4mm; color:#20261E; break-inside:avoid; }
'''

HTML = f'''<!DOCTYPE html>
<html lang="zh-CN"><head><meta charset="utf-8"><title>WtHud 1.0.2 使用手册</title>
<style>{CSS}</style></head><body>
<div class="tocpage">
<div class="toc-kick">WTHUD 1.0.2 · 使用手册 · 目录</div>
<h1>目录与使用说明</h1>
<div class="toc-lead">本手册按任务组织，不按功能清单堆叠。第一次使用请按 <b>01 → 02 → 03</b> 顺序阅读；其余章节按需查阅。<br>本手册对应 <b>WtHud 1.0.2</b>；第 08 章 MFD 与第 10 章编辑器工作台按 1.0.2 编写，可独立照做。操作步骤后给出预期结果；排障按“现象 → 先检查 → 处理”组织。</div>
{toc_html}
<div class="toc-note"><b>版本说明</b>　本手册对应 WtHud 1.0.2，修订日期 2026-12-29。界面文字、默认键位与功能开关可能随版本更新，请以实际窗口和当次发布说明为准。<br><b>适用</b>　WtHud 1.0.2 · Windows 10 / 11 x64 · 非官方工具，与 Gaijin Entertainment 无关；许可证 AGPL-3.0-or-later。</div>
</div>
<main>{content}</main>
<script src="paged.polyfill.js"></script>
</body></html>'''

(OUTDIR / 'manual-themed.html').write_text(HTML, encoding='utf-8')
print('wrote', OUTDIR / 'manual-themed.html', len(HTML))
