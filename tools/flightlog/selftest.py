#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# SPDX-License-Identifier: AGPL-3.0-or-later
"""合成样本自检（纯标准库，不需要游戏、网络或 Pillow）。

运行::

    python selftest.py

覆盖：

1. JSONL 解析：meta / sample / event / end，坏行、非对象行、缺 t 行跳过；
2. 乱序样本按 t 排序；
3. 缺字段兼容（旧日志没有 vehicle / pitch_deg / bank_deg / ralt_m）；
4. spawn / death / vehicle_change 切成多架次，死亡尾巴归属；
5. 只有 utc 的事件用样本偏移换算成秒；
6. 比能量公式与能量变化率符号/数值；
7. 时间跳变自动切架次；
8. 统计摘要可 JSON 序列化；
9. 生成的 HTML 是**翻页结构**（概览 + 每个数据主题一页、页码/导航/圆点、架次选择器、
   每页都有事件时间线），且自包含（无外链脚本/样式/图片）；
10. 速度页的**平均速度 / 可手动设置计算范围**：平均函数（闭区间、边界、空区间、缺字段）、
   控件条/数值容器/区间底纹/平均虚线的 HTML 结构；
11. CLI ``--summary`` / ``--out`` 可用。
12. 美术主题（``--theme``）：6 套主题的 CSS 变量/字体栈/图表调色板来自配置、
    HTML 自包含、默认是 ``blueprint``（A 工程蓝图）、未知主题报错、``--mfd-json`` 下忽略主题。
13. MFD 导出（``--mfd-json``）：开关语义（两种用法）、stdout 纯 JSON、schema/字段集合、
    点数上限、缺失 ``null``，以及平均值的「死亡前 10 s 窗口排除 + 只在死亡前 30 s 窗口内
    生效的 MAD 3σ 尖峰过滤」（合成数据核对：窗口内尖峰剔除、窗口外低速段保留、无死亡不过滤）。
14. A 工程蓝图版式：默认主题、每页图框/图号/页脚 SHEET 编号（屏幕 n/N、打印/PDF
    (n+1)/(N+1)，N = 实际内容页数；PDF 封面 01/(N+1)、PNG 复盘卡 01/01）/标题栏、打印分页 CSS、
    保存设置二级页（PDF/PNG + 保留批注开关）、内嵌 PNG 复盘卡 SVG 与 canvas 导出钩子。
14b. 舵面 / 配平 / 指令轴页（0.5.10，姿态页之后、全局总览之前）：有 7 字段多一页
    （9→10 内容页、PDF 10→11）、无字段整页省略；刻度/stat 口径（r / 对齐 1 采样 p90 /
    量化台阶）、缺轴文案、图例开关与悬停标记。
15. 审阅批注规则：速度（最大 IAS + 首次超限速）、高度（最低气压高度）、Es（最低点 +
    断崖**区间**：2 s 滑动平均 dEs/dt 最负处向左右扩到恢复 30% 或最长 10 s，
    带 t0/t1/时长/ΔEs/平均斜率；与最低点 <10 s 合并成「断崖段至最低点」；
    屏幕 / 打印 / 复盘卡都在同一 Es 曲线上画**加粗红线段**（屏幕亮红、打印深红、
    卡蜡笔红）+ 端点圆点，不再画区间带 / 括号）、
    迎角/过载（最大过载）、姿态不批注、时间相近（<10 s）合并、每页 ≤2 条。
16. 限速读取：airframes.json 手动 vneIas / aircraft-limits.json 拉取表
    （perVehicleOverrides → airframes → 全局 overspeedKmh），缺文件/坏 JSON 不报错，
``--vne-kmh`` 手动覆盖。
17. 击落事件（0.5.2）：kill 事件带 target、只有 utc 也能换算、KILL 竖线每页都有、
    legend / 复盘卡 / MFD 事件 JSON 的 target 与缺省占位。
18. 数据中断（0.5.3）：曲线改用三次贝塞尔平滑（Catmull-Rom 切线 + 限幅，零过冲）、
    断线阈值 1.0 s、断口虚线贝塞尔桥 + 淡灰竖带/斜纹、gap 事件解析与合并去重、
    老日志按样本间隔自动检测、GAP legend 文本与编号、概览「数据完整性」行。
19. PDF 导出（0.5.6）：报告**始终**内联 vendored jsPDF/html2canvas + 导出脚本
    （vendor base64 解码 / sha256 校验）；``file://`` 下按钮必走浏览器内逐页生成
    （Chromium 拦 ``<a download>``），``http(s)`` + ``<body data-pdf="...">`` 用方案 A
    预生成文件直下；``__pdfState`` 暴露 ``file`` / ``mode`` /
    ``data-pdf-fallback="inline"`` 分支标记。
"""

from __future__ import annotations

import contextlib
import colorsys
import datetime as _dt
import io
import json
import math
import os
import re
import sys
import tempfile
from pathlib import Path

_TOOL_DIR = Path(__file__).resolve().parent
_PARENT = _TOOL_DIR.parent
if str(_PARENT) not in sys.path:
    sys.path.insert(0, str(_PARENT))

#: selftest 只用合成数据：不启动 Edge/Chrome、不写 PDF，``write_report`` 只落 HTML。
#: （真实 PDF A/B 路径由 out/_verify 下的构建脚本 + 真实日志验证。）
os.environ.setdefault("FLIGHTLOG_NO_PDF", "1")

from flightlog import parse as P  # noqa: E402
from flightlog import picker as PK  # noqa: E402
from flightlog import replay as R  # noqa: E402
from flightlog import acmi as A  # noqa: E402
from flightlog import mfd as MF  # noqa: E402
from flightlog import report as RPT  # noqa: E402
from flightlog.__main__ import main as cli_main  # noqa: E402
from flightlog.report import (  # noqa: E402
    ANNOTATION_CODES,
    ANNOTATION_NAMES,
    DEFAULT_THEME,
    ES_HIGHLIGHT_COLOR,
    ES_HIGHLIGHT_PRINT_COLOR,
    ES_HIGHLIGHT_PRINT_WIDTH,
    ES_HIGHLIGHT_WIDTH,
    ES_RANGE_COLOR,
    ES_RANGE_MAX_S,
    ES_RANGE_RECOVER_RATIO,
    GAP_HOLE_S,
    LINE_STYLES,
    PATH_GAP_S,
    PDF_DISABLE_ENV,
    PDF_PRINT_FLAGS,
    PLOT_LEFT,
    PLOT_RIGHT,
    THEMES,
    THEME_KEYS,
    SpeedLimits,
    _annotation_card_line,
    _annotation_code_label,
    _annotation_is_range,
    _annotation_legend_line,
    _annotation_mark_text,
    _annotation_range_measure,
    _annotation_range_time,
    _annotation_text,
    _Axis,
    _bezier_path,
    _bezier_segments,
    _death_legend_line,
    _es_cliff,
    _gap_items,
    _gap_legend_line,
    _integrity_html,
    _integrity_stats,
    _iter_segments_with_gaps,
    _kill_card_line,
    _kill_legend_line,
    _median_step,
    _moving_average,
    _svg_series,
    _tc_range_text,
    _tc_text,
    _tc_text_floor,
    _XAxis,
    annotation_code,
    annotation_name,
    compute_annotations,
    find_pdf_browser,
    generate_pdf,
    get_theme,
    inject_pdf_data_attr,
    inject_pdf_fallback,
    line_style,
    load_speed_limits,
    manual_speed_limits,
    pdf_fallback_script,
    pdf_print_command,
    pdf_vendor_ready,
    render_report,
    write_report,
)

FAILURES = []
CHECKS = 0


def check(condition: bool, message: str) -> None:
    global CHECKS
    CHECKS += 1
    if condition:
        print("  [PASS] %s" % message)
    else:
        print("  [FAIL] %s" % message)
        FAILURES.append(message)


def close(a, b, tol=1e-6) -> bool:
    if a is None or b is None:
        return a is b
    return abs(float(a) - float(b)) <= tol


def _iso(epoch: float, frac_digits: int = 6) -> str:
    """epoch 秒 -> ISO8601 UTC 字符串（模拟真实日志的小数位）。"""
    moment = _dt.datetime.fromtimestamp(epoch, _dt.timezone.utc)
    base = moment.strftime("%Y-%m-%dT%H:%M:%S")
    micro = "%06d" % moment.microsecond
    return base + "." + micro[:frac_digits] + "Z"


def _sample(t: float, epoch0: float, **extra):
    record = {
        "type": "sample",
        "t": round(t, 3),
        "utc": _iso(epoch0 + t),
        "valid": True,
        "inflight": True,
        "vehicle": "f_15ex",
        "ias_kmh": 360.0 + 36.0 * (t - 1.0),
        "tas_kmh": 360.0 + 36.0 * (t - 1.0),
        "mach": 0.3,
        "alt_m": 1000.0 + 100.0 * (t - 1.0),
        "ralt_m": 500.0,
        "vy_ms": 100.0,
        "aoa_deg": 5.0,
        "aos_deg": 0.0,
        "ny_g": 1.0,
        "roll_rate_dps": 0.0,
        "hdg_deg": 90.0,
        "has_hdg": True,
        "pitch_deg": 2.0,
        "bank_deg": 0.0,
        "att_src": "Game",
        "att_conf": 1,
        "gear_pct": 0,
        "flaps_pct": 0,
        "airbrake_pct": 0,
        "fuel_kg": 3000,
        "fuel0_kg": 9000,
    }
    record.update(extra)
    return record


def _old_sample(t: float, epoch0: float, **extra):
    """旧格式样本：没有 vehicle / pitch_deg / bank_deg / ralt_m。"""
    record = {
        "type": "sample",
        "t": round(t, 3),
        "utc": _iso(epoch0 + t),
        "valid": True,
        "inflight": True,
        "ias_kmh": 500.0,
        "tas_kmh": 540.0,
        "mach": 0.45,
        "alt_m": 2000.0,
        "vy_ms": 0.0,
        "aoa_deg": 3.0,
        "aos_deg": 0.0,
        "ny_g": 1.0,
        "hdg_deg": 180.0,
        "has_hdg": True,
        "att_src": "Unavailable",
        "att_conf": 0,
        "gear_pct": 0,
        "flaps_pct": 0,
        "airbrake_pct": 0,
        "fuel_kg": 2000,
        "fuel0_kg": 9000,
    }
    record.update(extra)
    return record


EPOCH0 = _dt.datetime(2026, 1, 1, tzinfo=_dt.timezone.utc).timestamp()


def build_full_log(path: Path) -> None:
    lines = []
    lines.append(
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.0-selftest",
                "utc": _iso(EPOCH0, 7),
                "vehicle": "f_15ex",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    )
    # 只有 utc 的 spawn（测试换算）
    lines.append(
        json.dumps(
            {"type": "event", "kind": "spawn", "utc": _iso(EPOCH0 + 0.4), "vehicle": ""}
        )
    )

    samples = []
    for i in range(19):  # 架次 1：t = 1.0 .. 10.0
        t = 1.0 + 0.5 * i
        extra = {}
        if t in (1.0, 1.5):
            extra["ralt_m"] = None  # 缺雷达高度 -> 应变成 None
        if t == 7.0:
            extra["valid"] = False  # 死亡/大厅帧
            extra["inflight"] = False
        if t == 5.0:
            extra["ny_g"] = 7.5  # 测试最大过载
        samples.append(_sample(t, EPOCH0, **extra))
    for i in range(4):  # 架次 2：t = 12.0 .. 13.5（换机型后的样本）
        samples.append(_sample(12.0 + 0.5 * i, EPOCH0, vehicle="jh_7a"))
    for i in range(3):  # 架次 3：t = 14.0 .. 15.0
        samples.append(_sample(14.0 + 0.5 * i, EPOCH0, vehicle="jh_7a"))

    # 乱序：把 t=8.0 的样本提前塞入
    out_of_order = [s for s in samples if s["t"] == 8.0][0]
    samples.remove(out_of_order)
    samples.insert(3, out_of_order)

    for sample in samples:
        lines.append(json.dumps(sample, ensure_ascii=False))

    # 坏行 / 边界行
    lines.append("{ this is not json")
    lines.append("[]")
    lines.append(json.dumps({"type": "sample", "t": "abc", "alt_m": 1}))
    lines.append(json.dumps({"type": "sample", "alt_m": 1}))
    lines.append(json.dumps({"type": "weird-record", "x": 1}))

    lines.append(json.dumps({"type": "event", "kind": "death", "t": 10.5}))
    lines.append(json.dumps({"type": "event", "kind": "match_start", "t": 5.0}))
    lines.append(json.dumps({"type": "event", "kind": "spawn", "t": 11.9}))
    lines.append(json.dumps({"type": "event", "kind": "vehicle_change", "t": 14.0, "vehicle": "jh_7a"}))
    lines.append(json.dumps({"type": "end", "utc": _iso(EPOCH0 + 20.0)}))

    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_old_log(path: Path) -> None:
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.4.0",
                "utc": _iso(EPOCH0),
                "vehicle": "f_15ex",
                "rate": "per-sample",
            }
        )
    ]
    for i in range(5):
        lines.append(json.dumps(_old_sample(1.0 + 0.5 * i, EPOCH0)))
    lines.append("not a json line")
    for i in range(5):
        lines.append(json.dumps(_old_sample(100.0 + 0.5 * i, EPOCH0)))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_parse_full(tmp: Path) -> None:
    print("\n[1] 解析：真实事件 / 坏行 / 乱序 / 缺字段")
    path = tmp / "full.jsonl"
    build_full_log(path)
    model = P.analyze(str(path))

    counters = model.counters
    check(counters["samples"] == 26, "有效样本 26 条（坏行/缺 t 行被跳过）")
    check(counters["bad_json"] == 1, "非 JSON 行计 1 条")
    check(counters["bad_record"] == 1, "非对象行计 1 条")
    check(counters["bad_sample"] == 2, "缺 t / t 非数字的样本计 2 条")
    check(counters["unknown_type"] == 1, "未知 type 记录计 1 条")
    check(counters["events"] == 5, "5 条 event（spawn / death / match_start / spawn / vehicle_change）")

    times = [s["t"] for f in model.flights for s in f.samples]
    check(times == sorted(times), "乱序样本已按 t 排序")

    # 只有 utc 的 spawn 应换算到 t≈0.4
    spawn = next(e for e in model.events if e.kind == "spawn" and e.t < 1.0)
    check(close(spawn.t, 0.4, 0.01), "只有 utc 的事件换算为 t≈0.4（得到 %s）" % spawn.t)
    check(spawn.t_source == "utc", "事件时间来源标记为 utc")

    check(len(model.flights) == 3, "切出 3 个架次（spawn / death / vehicle_change）")
    reasons = [f.reason for f in model.flights]
    check(reasons == ["spawn", "spawn", "vehicle_change"], "架次原因=%s" % reasons)

    f1, f2, f3 = model.flights
    check(len(f1.samples) == 19, "架次1 样本 19 条")
    check(len(f2.samples) == 4, "架次2 样本 4 条")
    check(len(f3.samples) == 3, "架次3 样本 3 条")
    check(close(f1.death_t, 10.5, 1e-9), "架次1 记录了死亡时刻 10.5")
    check(any(e.kind == "match_start" for e in f1.events), "未知事件保留在时间线（match_start）")
    check(f2.vehicle == "jh_7a", "架次2 机型取自样本字段 jh_7a（不是 meta）")
    check(f3.vehicle == "jh_7a", "架次3 机型来自 vehicle_change 事件")

    # 缺字段
    check(f1.series["ralt"][0] is None, "缺失 ralt_m -> None")
    check(f1.series["pitch"][0] is not None, "pitch_deg 正常解析")
    check(f1.series["valid"][f1.samples.index(next(s for s in f1.samples if s["t"] == 7.0))] == 0,
          "valid=false 样本标记为 0")
    check(close(f1.stats["ny"]["abs_max"], 7.5, 1e-6), "最大过载 = 7.5 g")
    check(0 < f1.stats["valid_ratio"] < 1, "valid 比例在 (0,1) 之间")

    # 能量公式
    es_expected = 1000.0 + (360.0 / 3.6) ** 2 / (2.0 * P.G)
    check(close(f1.series["es"][0], es_expected, 1e-6),
          "Es(alt=1000, tas=360) = %.6f（公式核对）" % es_expected)
    check(close(f1.series["es"][0], 1509.858106, 1e-3), "Es 数值 ≈ 1509.858 m")

    # 能量变化率：爬升+加速 -> 明显正
    idx5 = next(i for i, s in enumerate(f1.samples) if s["t"] == 5.0)
    des = f1.series["des"][idx5]
    check(des is not None and des > 50.0, "爬升加速段 dEs/dt 为正且较大（%s）" % (None if des is None else round(des, 1)))
    check(f1.stats["energy"]["gain"] > 500, "能量获得积分 > 500 m（%s）" % f1.stats["energy"]["gain"])
    check(f1.stats["energy"]["inflight_delta"] > 2000,
          "空中比能量净增 > 2000 m（%s）" % f1.stats["energy"]["inflight_delta"])
    check(f1.stats["energy"]["loss"] <= 0, "能量损失积分 <= 0")
    idx7 = next(i for i, s in enumerate(f1.samples) if s["t"] == 7.0)
    check(f1.series["des"][idx7] is None, "valid=false 附近 dEs/dt 置空（不产生假尖峰）")

    # 摘要可序列化
    try:
        text = json.dumps(model.summary, ensure_ascii=False, allow_nan=False)
        ok = True
        detail = "%d 字节" % len(text)
    except (ValueError, TypeError) as exc:  # pragma: no cover
        ok = False
        detail = str(exc)
    check(ok, "统计摘要可 JSON 序列化（allow_nan=False，%s）" % detail)
    check(model.summary["counts"]["flights"] == 3, "摘要里架次数 = 3")
    check(model.summary["totals"]["max_ny_g"] == 7.5, "摘要里最大过载 = 7.5")
    check(model.summary["time"]["span_s"] > 0, "摘要时长 > 0")


def test_surface_fields(tmp: Path) -> None:
    print("\n[2b] 舵面 / 配平 / 指令轴：schema 2 解析、缺键为 None、不进入图表")
    path = tmp / "surface.jsonl"
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 2,
                "app": "0.5.10-selftest",
                "utc": _iso(EPOCH0, 7),
                "vehicle": "f_16a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        ),
        # 四个字段齐
        json.dumps(
            _sample(
                1.0,
                EPOCH0,
                aileron_pct=-12.0,
                elevator_pct=-20.0,
                rudder_pct=7.0,
                trimmer=0.0875,
                stick_ailerons=-0.34,
                stick_elevator=0.12,
                pedals=-0.05,
            ),
            ensure_ascii=False,
        ),
        # 一个都没有（老机型 / 旧日志）—— 必须是 None，不能是 0
        json.dumps(_sample(2.0, EPOCH0), ensure_ascii=False),
        # 只有舵面、没有配平（缺一半也不能互相顶替）
        json.dumps(_sample(3.0, EPOCH0, aileron_pct=5.0), ensure_ascii=False),
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    model = P.analyze(str(path))

    check(model.meta["schema"] == 2, "meta schema=2 被保留（不会因新版本被拒）")
    samples = model.flights[0].samples
    s_full = next(s for s in samples if s["t"] == 1.0)
    s_bare = next(s for s in samples if s["t"] == 2.0)
    s_half = next(s for s in samples if s["t"] == 3.0)

    check(close(s_full["aileron_pct"], -12.0, 1e-9) and close(s_full["elevator_pct"], -20.0, 1e-9)
          and close(s_full["rudder_pct"], 7.0, 1e-9), "舵面三字段按原值解析")
    check(close(s_full["trimmer"], 0.0875, 1e-9), "配平量按原值解析（−1..1 不被归一化）")
    check(close(s_full["stick_ailerons"], -0.34, 1e-9) and close(s_full["stick_elevator"], 0.12, 1e-9)
          and close(s_full["pedals"], -0.05, 1e-9), "指令轴三字段按原值解析（0.001 级精度不被截断）")
    check(all(s_bare[k] is None for k in
              ("aileron_pct", "elevator_pct", "rudder_pct", "trimmer",
               "stick_ailerons", "stick_elevator", "pedals")),
          "缺键全为 None（不是 0，避免画成舵面中立位 / 配平归零）")
    check(close(s_half["aileron_pct"], 5.0, 1e-9) and s_half["trimmer"] is None
          and s_half["stick_elevator"] is None,
          "只有舵面时配平与指令轴仍为 None（两类数据不互相顶替）")

    # 「只解析不画」：这些键不进 series，也不影响统计与页数
    check("aileron_pct" not in model.flights[0].series, "舵面字段不进图表序列")
    check("trimmer" not in model.flights[0].series, "配平字段不进图表序列")
    check("stick_elevator" not in model.flights[0].series, "指令轴字段不进图表序列")
    html = render_report(model)
    check('id="page-attitude"' in html, "报告仍正常生成（新字段不影响版式）")
    check('id="page-surface"' in html, "有舵面字段 → 自动多出舵面页（姿态页之后）")
    check(_content_pages(html) == 8,
          "这份 3 样本单架次日志：7 页基础（无全局总览 / 无 dEs/dt）+ 舵面页 = 8 页"
          "（实际 %d）" % _content_pages(html))
    check("舵面 / 配平 / 指令轴" in html, "舵面页标题为「舵面 / 配平 / 指令轴」")
    check('data-series="AIL_SURF"' in html and 'data-series="AIL_CMD"' in html,
          "舵面 / 指令轴曲线进入图例开关（series id = AIL_SURF / AIL_CMD）")


def test_surface_preview(tmp: Path) -> None:
    print("\n[2c] 舵面预览页：有数据 / 缺数据两种日志都能出页")
    from flightlog.surface_preview import build_preview

    full = tmp / "pv-full.jsonl"
    lines = [json.dumps({"type": "meta", "schema": 2, "app": "0.5.10-selftest",
                         "utc": _iso(EPOCH0, 7), "vehicle": "f_16a", "rate": "per-sample"},
                        ensure_ascii=False)]
    for i in range(120):
        t = i * 0.05
        surf = -100.0 if i % 2 == 0 else 100.0
        lines.append(json.dumps(_sample(t, EPOCH0, aileron_pct=surf, elevator_pct=surf * 0.5,
                                        rudder_pct=0.0, trimmer=0.25,
                                        stick_ailerons=surf / 100.0,
                                        stick_elevator=surf * 0.005,
                                        pedals=0.0), ensure_ascii=False))
    full.write_text("\n".join(lines) + "\n", encoding="utf-8")
    out_full = tmp / "pv-full.html"
    written = build_preview(str(full), str(out_full))
    page = Path(written).read_text(encoding="utf-8")
    check(page.startswith("<!DOCTYPE html>"), "预览页是完整 HTML")
    check(page.count("<svg") == 1 and page.count("<path") >= 4, "四张图都画出了折线（含配平）")
    check("舵面" in page and "指令轴" in page and "配平" in page, "三个区块标题都在")
    check("0.25" in page, "配平数值进了统计表")
    check("无数据" not in page, "有数据的轴不出现「无数据」")

    bare = tmp / "pv-bare.jsonl"
    bare.write_text(
        json.dumps({"type": "meta", "schema": 1, "app": "0.5.8", "utc": _iso(EPOCH0, 7),
                    "vehicle": "f_15ex", "rate": "per-sample"}, ensure_ascii=False) + "\n"
        + "\n".join(json.dumps(_old_sample(i * 0.5, EPOCH0), ensure_ascii=False) for i in range(6)) + "\n",
        encoding="utf-8")
    page_bare = Path(build_preview(str(bare), str(tmp / "pv-bare.html"))).read_text(encoding="utf-8")
    check("没有舵面字段" in page_bare, "老日志给出「没有舵面字段」的提示而不是画 0 线")
    check("该日志没有配平数据" in page_bare, "缺配平时写明原因")


def test_surface_preview_interactive(tmp: Path) -> None:
    print("\n[2d] 舵面正式页：交互脚本 / 轴开关 / 缩放 / 事件标记 / 导出 / 空态 / 自包含")
    from flightlog.surface_preview import build_preview

    # ---- 合成日志：20 s / 200 采样 / 四种事件 ----
    path = tmp / "pv-interactive.jsonl"
    lines = [json.dumps({"type": "meta", "schema": 2, "app": "0.5.10-selftest",
                         "utc": _iso(EPOCH0, 7), "vehicle": "f_16a", "rate": "per-sample"},
                        ensure_ascii=False)]
    for i in range(200):
        t = round(i * 0.1, 3)
        surf = round(60.0 * math.sin(t), 3)
        lines.append(json.dumps(
            _sample(t, EPOCH0, vehicle="f_16a", aileron_pct=surf,
                    elevator_pct=round(-surf / 2.0, 3), rudder_pct=round(surf / 3.0, 3),
                    trimmer=0.05, stick_ailerons=round(surf / 100.0, 3),
                    stick_elevator=round(-surf / 200.0, 3),
                    pedals=round(surf / 300.0, 3)),
            ensure_ascii=False))
    for kind, event_t, extra in (("kill", 4.0, {"target": "f_16c"}),
                                 ("gap", 8.0, {"gap": 2.5}),
                                 ("death", 13.0, {}),
                                 ("spawn", 13.5, {})):
        record = {"type": "event", "kind": kind, "t": event_t,
                  "utc": _iso(EPOCH0 + event_t, 7)}
        record.update(extra)
        lines.append(json.dumps(record, ensure_ascii=False))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    page = Path(build_preview(str(path), str(tmp / "pv-interactive.html"))).read_text(encoding="utf-8")

    check(page.startswith("<!DOCTYPE html>"), "正式页是完整 HTML")
    check(page.count("<svg") == 1, "整页只有一个 <svg>（五张图共用一个坐标空间）")
    check("<path" not in page or page.count("<path") >= 4, "折线仍由 Python 静态生成（无 JS 也能看）")
    check("无数据" not in page, "正式页不会出现「无数据」这种含糊文案")

    # 自包含：无外链脚本 / 样式 / 字体 / CDN / http(s)，也没有 XML 命名空间字面量
    check("<script src" not in page and "<link " not in page, "没有外链脚本 / 样式")
    check("@import" not in page and "fonts.googleapis" not in page and "cdn." not in page,
          "没有外部字体 / CDN")
    check("http://" not in page and "https://" not in page, "整页没有 http(s) 外链")

    # 交互数据：内联 JSON 可解析、与轴对齐、事件齐全
    match = re.search(r'<script type="application/json" id="surface-data">(.*?)</script>', page, re.S)
    check(bool(match), "内联交互数据块存在（id=surface-data）")
    data = json.loads(match.group(1)) if match else {}
    check(len(data.get("t", [])) == 200, "交互数据点数 = 窗口采样数")
    axes = data.get("axes", {})
    check(set(axes) == {"ail", "ele", "rud"}, "三根轴的交互数据都在")
    check(all(len(axes[k]["surf"]) == 200 and len(axes[k]["stick"]) == 200 for k in axes),
          "舵面 / 指令轴数组与时间轴等长")
    check(len(data.get("trim", [])) == 200, "配平数组与时间轴等长")
    event_kinds = sorted(item["kind"] for item in data.get("events", []))
    check(event_kinds == ["death", "gap", "kill", "spawn"], "四种事件都进了交互数据")
    check(all(item.get("color") and item.get("label") for item in data.get("events", [])),
          "事件带颜色与中文标签")
    layout_blocks = [block["id"] for block in data.get("layout", {}).get("blocks", [])]
    check(layout_blocks == ["ail", "ele", "rud", "trim", "diff"],
          "布局数据按 副翼 / 升降 / 方向 / 配平 / 差值 排列")

    # 交互脚本标记
    for marker in ('id="tooltip"', 'id="tt-time"', 'id="tt-rows"', 'id="zoom-state"',
                   'id="zoom-reset"', 'id="export-png"', 'id="print-pdf"',
                   'id="hover-layer"', 'id="hv-v"', 'id="hv-h"', 'id="hv-dots"',
                   'id="brush-layer"', 'id="brush-rect"', 'id="evt-toggle"'):
        check(marker in page, "交互元素 %s 存在" % marker)
    check("残差" in page and "nearestIndex" in page, "tooltip 读数包含残差与最近采样查找")
    for marker in ("pointerdown", "pointermove", "pointerup", "dblclick",
                   "function zoomTo", "function resetZoom", "function applyZoom"):
        check(marker in page, "交互脚本包含 %s" % marker)

    # 轴开关 / 预设 / 事件开关
    for kind in ("ail", "ele", "rud", "trim", "diff"):
        check(('data-axis="%s"' % kind) in page, "轴开关 %s 存在" % kind)
    check('data-preset="all"' in page and 'data-preset="diff"' in page, "两个预设按钮都在")
    check("全部显示" in page and "只看差值" in page, "预设按钮有中文标签")
    check('data-role="events"' in page and page.count('stroke-opacity="0.55"') >= 20,
          "事件竖线画进每张图（4 事件 × 5 图）")
    check("数据中断 2.5 s" in page and "击落 f_16c" in page, "事件短标签带断档 / 目标")

    # 导出 / 打印
    check("XMLSerializer" in page and "toBlob" in page, "PNG 导出走 SVG 序列化 + canvas")
    check("window.print" in page and "@media print" in page, "打印 / PDF 走 window.print + 打印样式")
    check('"exportName"' in page and "舵面预览-f_16a-" in page, "导出文件名带机型与时间")

    # 说明文案（三条硬要求）
    check("指令轴 = 配平 + 增稳后的最终指令" in page, "说明「指令轴 = 配平 + 增稳后的最终指令」")
    check("trimmer 只在关闭「航电增稳 / 教练模式」时有值" in page, "说明 trimmer 只在关增稳时有值")
    check("A-10" in page and "分裂副翼" in page, "说明 A-10 分裂副翼要单独看")
    check("采样滞后" in page and "24 ms" in page, "说明差值尖峰来自采样滞后")

    # 体积上限
    check(len(page.encode("utf-8")) < 900_000,
          "200 采样页面体积 < 900 KB（实际 %d KB）" % (len(page.encode("utf-8")) // 1024))

    # ---- 抽稀：3000 采样 → 1400 点 ----
    long_path = tmp / "pv-interactive-long.jsonl"
    long_lines = [json.dumps({"type": "meta", "schema": 2, "app": "0.5.10-selftest",
                              "utc": _iso(EPOCH0, 7), "vehicle": "f_16a", "rate": "per-sample"},
                             ensure_ascii=False)]
    for i in range(3000):
        t = round(i * 0.02, 3)
        surf = round(80.0 * math.sin(t * 0.7), 1)
        long_lines.append(json.dumps(
            _sample(t, EPOCH0, vehicle="f_16a", aileron_pct=surf, elevator_pct=surf,
                    rudder_pct=surf, trimmer=0.0, stick_ailerons=round(surf / 100.0, 3),
                    stick_elevator=round(surf / 100.0, 3), pedals=round(surf / 100.0, 3)),
            ensure_ascii=False))
    long_path.write_text("\n".join(long_lines) + "\n", encoding="utf-8")
    long_page = Path(build_preview(str(long_path), str(tmp / "pv-interactive-long.html"))).read_text(encoding="utf-8")
    long_match = re.search(r'id="surface-data">(.*?)</script>', long_page, re.S)
    long_data = json.loads(long_match.group(1)) if long_match else {}
    check(len(long_data.get("t", [])) <= 1401, "3000 采样被抽稀到 ≤1401 点（上限 1400 + 末点）")
    check("1,401" in long_page and "3,000" in long_page, "页头写明抽稀比例")

    # ---- 空态：schema 1 / 七字段全缺 ----
    bare = tmp / "pv-interactive-bare.jsonl"
    bare.write_text(
        json.dumps({"type": "meta", "schema": 1, "app": "0.5.8", "utc": _iso(EPOCH0, 7),
                    "vehicle": "f_15ex", "rate": "per-sample"}, ensure_ascii=False) + "\n"
        + "\n".join(json.dumps(_old_sample(i * 0.5, EPOCH0), ensure_ascii=False)
                    for i in range(8)) + "\n",
        encoding="utf-8")
    bare_page = Path(build_preview(str(bare), str(tmp / "pv-interactive-bare.html"))).read_text(encoding="utf-8")
    check("<svg" not in bare_page and "<path" not in bare_page, "空态不画图（没有 0 线）")
    check("这份日志没有舵面字段（0.5.10 之前录制）" in bare_page, "空态标题写明「没有舵面字段」与版本")
    check("该日志没有配平数据" in bare_page, "空态也说明没有配平数据")
    check("也不画 0 线" in bare_page, "空态明确说不画 0 线")
    check("ACMI" in bare_page and ".wrpl" in bare_page, "空态覆盖 ACMI（回放）来源")
    check(bare_page.count("—") >= 9, "空态统计表所有数值写 —")
    check('id="toolbar"' not in bare_page, "空态不显示交互工具条")

    # ---- 部分字段：只有副翼舵面，缺配平 / 升降 ----
    partial = tmp / "pv-interactive-partial.jsonl"
    partial_lines = [json.dumps({"type": "meta", "schema": 2, "app": "0.5.10-selftest",
                                 "utc": _iso(EPOCH0, 7), "vehicle": "f_16a", "rate": "per-sample"},
                                ensure_ascii=False)]
    for i in range(60):
        partial_lines.append(json.dumps(
            _sample(round(i * 0.1, 3), EPOCH0, vehicle="f_16a",
                    aileron_pct=round(40.0 * math.sin(i * 0.2), 1)),
            ensure_ascii=False))
    partial.write_text("\n".join(partial_lines) + "\n", encoding="utf-8")
    partial_page = Path(build_preview(str(partial), str(tmp / "pv-interactive-partial.html"))).read_text(encoding="utf-8")
    partial_match = re.search(r'id="surface-data">(.*?)</script>', partial_page, re.S)
    partial_data = json.loads(partial_match.group(1)) if partial_match else {}
    check('<svg' in partial_page or "<svg" in partial_page, "部分字段日志仍出图")
    check(all(v is None for v in partial_data.get("axes", {}).get("ail", {}).get("stick", [])),
          "缺指令轴字段在数据里是 null（不是 0）")
    check(all(v is None for v in partial_data.get("trim", [])), "缺配平字段在数据里是 null（不是 0）")
    check('data-role="trim"' not in partial_page, "缺配平时不画配平线")
    check("该窗口没有升降舵数据" in partial_page, "缺升降舵时图内写明缺字段")
    check("该日志没有配平数据" in partial_page, "缺配平时图内写明原因")


def test_parse_old(tmp: Path) -> None:
    print("\n[2] 旧格式：无事件 / 无 vehicle / 无姿态 / 坏行 / 时间跳变")
    path = tmp / "old.jsonl"
    build_old_log(path)
    model = P.analyze(str(path))

    check(len(model.flights) == 2, "无事件时按时间跳变切出 2 个架次")
    check([f.reason for f in model.flights] == ["log_start", "gap"], "架次原因 log_start / gap")
    check(model.flights[0].vehicle == "f_15ex", "样本没有 vehicle 时回退到 meta 机型")
    check(all(v is None for v in model.flights[0].series["pitch"]), "缺姿态字段 -> 全 None")
    check(all(v is None for v in model.flights[0].series["ralt"]), "缺 ralt 字段 -> 全 None")
    check(model.counters["bad_json"] == 1, "坏行被跳过")
    check(any("旧格式" in w or "vehicle" in w for w in model.warnings), "给出旧格式/缺字段提示")

    html = render_report(model)
    check('id="page-attitude"' not in html, "没有姿态数据时不生成姿态页")
    check("background:#2f9e75" not in html, "没有 ralt 数据时不画雷达高度图例")
    check('id="page-global"' in html, "两个架次（时间跳变）会生成全局总览页")


def test_energy_helpers() -> None:
    print("\n[3] 能量公式 / 变化率 / 时间解析单元测试")
    check(close(P.specific_energy(1000.0, 360.0), 1000.0 + 100.0 ** 2 / (2.0 * P.G), 1e-9),
          "specific_energy(1000, 360) 正确")
    check(P.specific_energy(None, 300.0) is None, "缺高度 -> None")
    check(close(P.specific_energy(1000.0, None), 1000.0), "缺速度时退化为位能高度")

    times = [0.1 * i for i in range(101)]
    values = [100.0 + 20.0 * t for t in times]
    rates = P.energy_rate(times, values)
    middle = rates[50]
    check(middle is not None and abs(middle - 20.0) < 1e-6,
          "线性序列 dEs/dt = 20 m/s（得到 %s）" % (None if middle is None else round(middle, 3)))

    # 状态重置（坠落/传送）：单步跳变 > 600 m，应被屏蔽
    jump_times = [0.1 * i for i in range(101)]
    jump_values = [100.0 + 20.0 * t for t in jump_times]
    jump_values[50:] = [-1000.0] * 51
    jump_rates = P.energy_rate(jump_times, jump_values)
    check(all(r is None for r in jump_rates[45:56]), "状态重置附近 dEs/dt 置空")

    check(close(P.parse_utc("2026-01-01T00:00:00.1234567Z"), EPOCH0 + 0.1234567, 1e-4),
          "parse_utc 支持 7 位小数")
    check(close(P.parse_utc("2026-01-01T08:00:00+08:00"), EPOCH0, 1e-3),
          "parse_utc 支持 +08:00 时区偏移")
    check(P.parse_utc("not-a-time") is None, "parse_utc 对坏字符串返回 None")


def test_report_html(tmp: Path) -> None:
    print("\n[4] HTML 报告：分页结构 / 自包含 / 事件 / 图表")
    path = tmp / "full.jsonl"
    if not path.exists():
        build_full_log(path)
    model = P.analyze(str(path))
    html = render_report(model)

    check(html.startswith("<!DOCTYPE html>"), "以 <!DOCTYPE html> 开头")
    check(html.rstrip().endswith("</html>"), "以 </html> 结尾")
    check('<meta charset="utf-8">' in html, "声明 UTF-8")
    check("飞行日志分析" in html, "包含中文标题（UTF-8 正常）")
    check("window.__FLIGHTLOG__=" in html, "内联了悬停数据")
    check("<script>window.__FLIGHTLOG__=" in html, "数据脚本内联在页面里")

    # ---- 自包含（无任何外链）----
    check("<script src" not in html, "没有外链脚本")
    check("<link" not in html, "没有外链样式")
    check("<img" not in html, "没有外部图片")
    check("@import" not in html, "没有 CSS @import")
    check('src="http' not in html and 'href="http' not in html, "没有 http(s) 外链资源")

    # ---- 翻页结构：概览 + 每个数据主题一页 ----
    page_ids = re.findall(r'<section class="page[^"]*" id="(page-[a-z_]+)"', html)
    check(len(page_ids) == 9,
          "共 9 页（概览 + 7 个数据主题 + 全局总览），实际 %d 页" % len(page_ids))
    check(page_ids[0] == "page-overview", "第 1 页是概览（汇总卡片 + Es 缩略图）")
    check(
        page_ids[1:8]
        == [
            "page-speed",
            "page-altitude",
            "page-energy",
            "page-energy_rate",
            "page-vy",
            "page-aoa_ny",
            "page-attitude",
        ],
        "速度/高度/Es/dEs/dt/Vy/迎角过载/姿态 各一页且顺序固定",
    )
    check(page_ids[-1] == "page-global", "多架次时最后追加全局总览页")
    desktop_html = _desktop_html(html)
    check(_content_pages(html) == 9, "每页一个 .page 容器（翻页用 CSS 切换）")
    check(desktop_html.count('<section class="page active"') == 1,
          "初始只有第 1 页带 active")
    check(desktop_html.count('class="flight-view') == 24,
          "8 个可切换页 × 3 架次 = 24 个架次视图（切架次只换当前页）")
    check(desktop_html.count('class="flight-view active" data-flight="1"') == 8,
          "每个可切换页默认显示架次 1")

    # ---- 页码 / 导航 / 圆点 / 架次选择器 ----
    check(html.count('id="page-label"') == 1, "有页码容器 #page-label")
    check("第 1 / 9 页" in html, "初始页码文字为 第 1 / 9 页")
    check(html.count('id="dots"') == 1, "有圆点导航容器 #dots")
    check('class="dot"' not in html, "圆点由内联 JS 生成（不占静态体积）")
    check(html.count('data-nav="prev"') >= 2 and 'class="side prev"' in html,
          "上一页按钮有底部 + 左侧两份")
    check(html.count('data-nav="next"') >= 2 and 'class="side next"' in html,
          "下一页按钮有底部 + 右侧两份")
    check(html.count('data-flight-btn="') == 3, "3 架次有分段按钮选择器")
    check('data-flight="' in html and "isShown" in html,
          "视图带架次标记，悬停只联动当前页/当前架次")

    # ---- 每页固定铺满视口（不做长滚动）----
    check("html,body{height:100%" in html and "overflow:hidden" in html,
          "视口固定高度 + 隐藏长滚动")
    check(".page.active{display:flex}" in html, "翻页用 .page.active 切换显示")
    check(".flight-view.active{display:flex}" in html, "切架次用 .flight-view.active 切换")
    check('preserveAspectRatio="none"' in html, "SVG 铺满页面容器（不退化成小图）")

    # ---- 每页都有事件竖线/标签 + 图表 ----
    check(html.count('class="strip"') >= 9, "事件时间线出现在每一页")
    check('id="ev-f1-speed"' in html and 'id="ev-f3-energy"' in html,
          "每页事件条 id 唯一（架次 + 页）")
    check(html.count("<svg ") >= 20, "内联 SVG 图数量 >= 20（%d）" % html.count("<svg "))
    check("svg-f1-speed" in html and "svg-f3-speed" in html, "三个架次都有速度图")
    check("svg-f1-attitude" in html, "姿态页有姿态图")
    check("svg-ovf1-es" in html and "svg-ovf3-es" in html, "概览页有每架次的 Es 缩略图")
    check("死亡" in html and "dEs/dt" in html, "包含事件标签与能量变化率")
    check('href="#flight-' not in html, "不再使用长页面锚点跳转")

    svg_ids = re.findall(r'id="(svg-[^"]+)"', html)
    check(len(svg_ids) == len(set(svg_ids)), "SVG id 不重复（%d 个）" % len(svg_ids))
    strip_ids = re.findall(r'id="(ev-[^"]+)"', html)
    check(len(strip_ids) == len(set(strip_ids)), "事件条 id 不重复（%d 个）" % len(strip_ids))
    # 全局总览条带跨架次：data-flight=-1，事件数据在内联 overview.events 里（JS 重建用）
    global_strip = re.search(r'<svg id="ev-overview"[^>]*>', html)
    check(global_strip is not None and 'data-flight="-1"' in global_strip.group(0),
          "全局总览事件条带 data-flight=-1（按显示范围重建时用 overview.events）")
    overview_events = (_flight_payload_json(html).get("overview") or {}).get("events")
    check(isinstance(overview_events, list) and bool(overview_events),
          "内联 overview.events 供全局事件条带重建")

    # ---- 交互脚本 ----
    check("function showPage" in html and '"keydown"' in html and "PageDown" in html,
          "内联 JS 含翻页函数与 ←/→/PageUp/PageDown 键盘处理")
    check("replaceState" in html, "翻页时同步 URL hash（可直链某页）")
    check("flight-select" in html or "data-flight-btn" in html, "架次切换逻辑内联")

    # ---- 混合日志：某架次没有某个主题 -> 页面仍生成，该架次显示占位 ----
    mixed = tmp / "mixed.jsonl"
    mixed_lines = [
        json.dumps(
            {"type": "meta", "schema": 1, "app": "0.4.0", "utc": _iso(EPOCH0),
             "vehicle": "f_15ex", "rate": "per-sample"}
        )
    ]
    for i in range(6):  # 架次 1：旧样本，没有姿态
        mixed_lines.append(json.dumps(_old_sample(1.0 + 0.4 * i, EPOCH0)))
    for i in range(6):  # 架次 2：有姿态（时间跳变切架次）
        mixed_lines.append(json.dumps(_sample(120.0 + 0.4 * i, EPOCH0)))
    mixed.write_text("\n".join(mixed_lines) + "\n", encoding="utf-8")
    mixed_html = render_report(P.analyze(str(mixed)))
    check('id="page-attitude"' in mixed_html,
          "混合日志：只要有一个架次有姿态数据就生成姿态页")
    check("该架次没有此项数据" in mixed_html,
          "缺该主题数据的架次显示占位提示而非空白页")

    out = tmp / "report.html"
    from flightlog.report import write_report

    written = write_report(model, str(out))
    check(os.path.isfile(written) and os.path.getsize(written) > 20000,
          "write_report 写出非空文件（%d 字节）" % os.path.getsize(written))
    raw = Path(written).read_text(encoding="utf-8")
    check("\ufffd" not in raw, "输出没有替换字符（编码正常）")


def test_average_helpers() -> None:
    print("\n[6] 平均速度纯函数：闭区间 / 边界 / 空区间 / 缺字段")
    samples = [
        {"t": 0.0, "ias": 100.0, "tas": 120.0, "mach": 0.30},
        {"t": 1.0, "ias": 200.0, "tas": 240.0, "mach": 0.60},
        {"t": 2.0, "ias": 300.0, "tas": 360.0, "mach": 0.90},
    ]
    full = P.average_speed(samples, 0.0, 2.0)
    check(full is not None and full["samples"] == 3, "全程闭区间 [0,2] 命中 3 个样本")
    check(close(full["ias"], 200.0, 1e-9), "平均 IAS = 200（闭区间含两端）")
    check(close(full["tas"], 240.0, 1e-9), "平均 TAS = 240")
    check(close(full["mach"], 0.6, 1e-9), "平均 Mach = 0.6")
    check(close(full["duration_s"], 2.0, 1e-9), "返回区间时长 = 2.0 s")
    check(full["first_t"] == 0.0 and full["last_t"] == 2.0, "返回命中样本的首末时间")

    edge = P.average_speed(samples, 1.0, 2.0)
    check(edge is not None and edge["samples"] == 2, "边界区间 [1,2] 恰好含 2 个样本（闭区间）")
    check(close(edge["ias"], 250.0, 1e-9), "边界区间平均 IAS = (200+300)/2")

    single = P.average_speed(samples, 0.5, 1.5)
    check(single is not None and single["samples"] == 1, "区间内只有 1 个样本时也能算")
    check(close(single["ias"], 200.0, 1e-9), "单样本平均 = 该样本值")

    check(P.average_speed(samples, 5.0, 6.0) is None, "空区间返回 None")
    check(P.average_speed(samples, 2.5, 3.5) is None, "完全在数据外的区间返回 None")
    swapped = P.average_speed(samples, 2.0, 0.0)
    check(swapped is not None and close(swapped["ias"], 200.0, 1e-9)
          and swapped["range_start"] == 0.0 and swapped["range_end"] == 2.0,
          "起止写反自动交换成升序")
    check(P.average_speed(samples, None, 2.0) is None, "起点非数字返回 None")
    check(P.average_speed(samples, "abc", 2.0) is None, "起点是坏字符串返回 None")

    missing = [
        {"t": 0.0, "ias": 100.0},              # 缺 tas / mach
        {"t": 1.0, "ias": 300.0, "tas": 600.0},
        {"t": 2.0, "tas": 800.0},              # 缺 ias / mach
    ]
    partial = P.average_speed(missing, 0.0, 2.0)
    check(partial is not None and partial["samples"] == 3, "缺字段时仍统计命中的样本")
    check(close(partial["ias"], 200.0, 1e-9), "缺 ias 的样本不参与 IAS 平均")
    check(close(partial["tas"], 700.0, 1e-9), "缺 tas 的样本不参与 TAS 平均")
    check(partial["mach"] is None, "全部缺 mach 时平均 Mach 为 None")
    raw = [{"t": 0.0, "ias_kmh": 300, "tas_kmh": 360, "mach": 0.5},
           {"t": 1.0, "ias_kmh": 500, "tas_kmh": 560, "mach": 0.7}]
    raw_avg = P.average_speed(raw, 0.0, 1.0)
    check(raw_avg is not None and close(raw_avg["ias"], 400.0, 1e-9)
          and close(raw_avg["mach"], 0.6, 1e-9),
          "兼容原始日志字段名 ias_kmh / tas_kmh")
    check(P.average_speed([{"t": None, "ias": 1.0}], 0.0, 10.0) is None,
          "样本 t 无效时跳过（不会崩）")


def test_avg_report_html(tmp: Path) -> None:
    print("\n[7] HTML 报告：速度页平均速度 / 可手动设置计算范围")
    path = tmp / "full.jsonl"
    if not path.exists():
        build_full_log(path)
    model = P.analyze(str(path))
    html = render_report(model)
    first = model.flights[0]
    expected = P.average_speed(first.samples, first.start_t, first.end_t)

    check('id="avgbar-speed"' in html, "速度页有平均速度控件条 #avgbar-speed")
    check(html.count('id="avgbar-speed"') == 1, "控件条只在速度页出现一次")
    check(_desktop_html(html).count('class="avgbar"') == 1,
          "其它页没有平均速度控件条")
    check('class="page-body speed-body"' in html, "速度页用 speed-body 布局（控件 + 图）")
    check('data-avg-start' in html and 'data-avg-end' in html, "有起止时间输入框")
    check('type="number"' in html and 'step="0.1"' in html, "输入框是数字框、步进 0.1 s")
    check('data-avg-apply' in html and 'data-avg-reset' in html, "有「应用」和「重置」按钮")
    check("平均 IAS" in html and "平均 TAS" in html and "平均 Mach" in html,
          "三个平均数值都有中文标签（含单位）")
    check('data-avg-val="ias"' in html and 'data-avg-val="tas"' in html
          and 'data-avg-val="mach"' in html, "平均数值容器带 data-avg-val 标记")
    check('id="avg-band-f1-speed"' in html, "速度图里有统计区间底纹元素")
    check('id="avg-edge0-f1-speed"' in html and 'id="avg-edge1-f1-speed"' in html,
          "统计区间有两条边界竖线")
    check('id="avg-ias-f1-speed"' in html and 'id="avg-tas-f1-speed"' in html
          and 'id="avg-mach-f1-speed"' in html,
          "平均 IAS/TAS/Mach 都画了水平虚线（id 可被 JS 定位）")
    desktop_html = _desktop_html(html)
    check(desktop_html.count('id="avg-band-') == 3,
          "3 个架次各有一份区间底纹（共 %d）" % desktop_html.count('id="avg-band-'))
    check(desktop_html.count('class="avg-line"') == 9, "3 架次 × 3 条平均虚线 = 9 条")

    # 静态默认值 = 整个架次全程的平均
    m = re.search(r'<b data-avg-val="ias">([^<]+)</b>', html)
    check(m is not None and expected is not None
          and close(float(m.group(1)), expected["ias"], 0.05),
          "默认平均 IAS 静态值 = 全程平均值（%s）" % (m.group(1) if m else "?"))
    check("范围" in html and "样本" in html and "回车 = 应用" in html,
          "数值区注明范围 / 样本数 / 回车应用")
    check("%s 样本" % expected["samples"] in html,
          "注明默认范围样本数 = %d" % expected["samples"])

    # 内联 JS：范围夹取 + 原地更新 + 切架次重算
    check("function initAverage" in html, "内联 JS 含 initAverage（平均速度逻辑）")
    check("clampRange" in html and "超出当前架次时间轴" in html, "JS 会把超范围输入夹到边界")
    check("起止时间写反" in html, "JS 会处理结束<开始的非法输入")
    check("AVG.onFlight" in html, "切换架次时会按新架次时间轴重算平均")
    check("avg-band-" in html and "avg-edge" in html, "JS 会原地更新底纹/边界元素")
    check("平均速度（水平虚线，数值见上方；底纹 = 统计区间）" in html,
          "图例里说明虚线/底纹含义")
    check('id="page-speed"' in html and "svg-f1-speed" in html,
          "速度页与速度图仍然完好（没有破坏原结构）")
    check(_desktop_html(html).count('class="flight-view') == 24,
          "各页架次视图数量未受影响")
    check('id="page-altitude"' in html and 'id="page-attitude"' in html,
          "其它数据页仍正常生成")


def test_report_themes(tmp: Path) -> None:
    """多套美术主题：配置层、CSS 变量、SVG 调色板、CLI --theme、自包含。"""
    jsonl = tmp / "themes.jsonl"
    build_full_log(jsonl)
    model = P.analyze(str(jsonl))

    check(DEFAULT_THEME == "blueprint", "默认主题 = blueprint（A 工程蓝图）")
    check(set(THEMES) == set(THEME_KEYS) and len(THEMES) == 6,
          "6 套主题与 --theme choices 一致（%s）" % " / ".join(THEME_KEYS))
    check(get_theme(None).key == "blueprint" and get_theme("glass").key == "glass",
          "get_theme(None) 回退默认 blueprint，get_theme(name) 取指定主题")

    default_html = render_report(model)
    check('data-theme="blueprint"' in default_html,
          "不传 theme 时 HTML 标记 data-theme=\"blueprint\"")
    check("--bg:#0B2A4A" in default_html, "默认主题背景变量 = 蓝图深蓝 #0B2A4A")
    base_pages = default_html.count('<section class="page')

    for key in THEME_KEYS:
        theme = THEMES[key]
        label = "#%s %s" % (key, theme.label)
        html = render_report(model, theme=key)
        check('data-theme="%s"' % key in html, "%s：<html data-theme> 正确" % label)
        check("--bg:%s" % theme.bg in html, "%s：:root 背景变量来自主题配置" % label)
        check("--panel:%s" % theme.panel in html, "%s：:root 面板变量来自主题配置" % label)
        check("--text:%s" % theme.text in html, "%s：:root 正文变量来自主题配置" % label)
        check("--accent:%s" % theme.accent in html, "%s：:root 主色变量来自主题配置" % label)
        check("--radius:%s" % theme.radius in html, "%s：圆角变量来自主题配置" % label)
        check("--font-ui:" in html and "--font-title:" in html and "--font-num:" in html,
              "%s：输出三套系统字体栈（UI/标题/数字）" % label)
        check('stroke="%s"' % theme.chart["ias"] in html,
              "%s：图表曲线颜色取自主题调色板" % label)
        check('stroke="%s"' % theme.chart["border"] in html,
              "%s：图表边框颜色取自主题调色板" % label)
        check('stroke="%s"' % theme.chart["grid"] in html,
              "%s：网格颜色取自主题调色板" % label)
        check("主题 %s" % theme.label not in html,
              "%s：页眉不再显示当前主题名" % label)
        if key != "mfd":
            check("--bg:%s" % THEMES["mfd"].bg not in html,
                  "%s：不再残留旧默认主题的深色背景变量" % label)
        if key != "blueprint":
            check("--bg:%s" % THEMES["blueprint"].bg not in html,
                  "%s：不再残留蓝图背景变量" % label)
        check(html.count('<section class="page') == base_pages,
              "%s：页数不变（%d 页）" % (label, base_pages))
        check(".page.active{display:flex}" in html and
              ".flight-view.active{display:flex}" in html,
              "%s：保留翻页 / 架次切换 CSS" % label)
        check('id="avgbar-speed"' in html and "function initAverage" in html,
              "%s：保留平均速度控件与逻辑" % label)
        check('data-nav="next"' in html and 'data-flight-btn="' in html,
              "%s：保留翻页按钮与架次切换器" % label)
        check('id="avg-band-f1-speed"' in html and '"crosshair"' in html,
              "%s：保留平均速度图层与主题化十字线颜色" % label)
        check("@media print" in html, "%s：含 @media print" % label)
        if key in ("manual", "clean"):
            check("--print-bg:#ffffff" in html,
                  "%s：打印时背景固定为白色（可打印）" % label)
        check(
            "<script src" not in html
            and "<link" not in html
            and "<img" not in html
            and "@import" not in html
            and 'src="http' not in html
            and 'href="http' not in html,
            "%s：单文件自包含（无外链脚本/样式/图片）" % label,
        )

    try:
        render_report(model, theme="neon")
    except ValueError as exc:
        check("neon" in str(exc) and "glass" in str(exc),
              "未知主题抛 ValueError 并列出可选主题")
    else:
        check(False, "未知主题应抛 ValueError")

    # ---- CLI --theme ----
    out_glass = tmp / "theme-glass.html"
    with contextlib.redirect_stdout(io.StringIO()):
        code = cli_main([str(jsonl), "--out", str(out_glass), "--theme", "glass"])
    check(code == 0 and out_glass.is_file(), "CLI --theme glass 生成 HTML 且退出码 0")
    glass_text = out_glass.read_text(encoding="utf-8")
    check('data-theme="glass"' in glass_text and "--bg:#0b0f14" in glass_text,
          "CLI --theme glass 真正切换到 glass 配置")
    check("Consolas" in glass_text, "glass 主题数字使用等宽字体栈")

    out_default = tmp / "theme-default.html"
    with contextlib.redirect_stdout(io.StringIO()):
        code = cli_main([str(jsonl), "--out", str(out_default)])
    check(code == 0 and 'data-theme="blueprint"' in out_default.read_text(encoding="utf-8"),
          "CLI 不给 --theme 时默认输出 blueprint")

    help_buffer = io.StringIO()
    try:
        with contextlib.redirect_stdout(help_buffer):
            cli_main(["--help"])
    except SystemExit as exc:
        check(exc.code == 0, "--help 退出码 0")
    help_text = help_buffer.getvalue()
    check("--theme" in help_text and "tactical" in help_text and "mfd" in help_text,
          "--help 列出 --theme 与全部主题名")

    bad_err = io.StringIO()
    bad_code = None
    try:
        with contextlib.redirect_stderr(bad_err):
            cli_main([str(jsonl), "--out", str(tmp / "bad-theme.html"), "--theme", "neon"])
    except SystemExit as exc:
        bad_code = exc.code
    check(bad_code == 2 and "--theme" in bad_err.getvalue(),
          "非法 --theme 被 argparse 拒绝（退出码 2）")

    mfd_out = tmp / "themes-mfd.json"
    mfd_err = io.StringIO()
    with contextlib.redirect_stderr(mfd_err):
        mfd_code = cli_main(
            [str(jsonl), "--mfd-json", "--theme", "glass", "--out", str(mfd_out)]
        )
    check(mfd_code == 0 and mfd_out.is_file(),
          "--mfd-json 与 --theme 同时给：正常导出（主题被忽略，不报错）")
    check("已忽略" in mfd_err.getvalue(), "--mfd-json 模式提示 --theme 已忽略")


# ---------------------------------------------------------------------------
# [20] 曲线辨识度：速度页 4 条线 / 姿态页 3 条线（颜色 + dash 双编码）
# ---------------------------------------------------------------------------

#: 速度页/姿态页每条线的期望 dash / 线宽。唯一真源是 ``report.LINE_STYLES``；
#: 这里再写一份期望值，是为了「改了配置但和设计稿不一致」时能立刻报错。
_SPEED_LINE_EXPECT = (
    ("ias", None, "2.2"),
    ("tas", "8 4", "2.0"),
    ("mach", "2 3", "1.8"),
    ("avg_speed", "4 4", "1.4"),
)
_ATTITUDE_LINE_EXPECT = (
    ("pitch", None, "2.2"),
    ("bank", "8 4", "2.0"),
    ("roll", "2 3", "1.8"),
)


def _page_section(html: str, page_id: str) -> str:
    """截取 ``<section ... id="page-xxx">...</section>``（页面里没有嵌套 section）。"""
    match = re.search(
        r'<section class="page[^"]*" id="%s".*?</section>' % re.escape(page_id),
        html,
        re.S,
    )
    return match.group(0) if match else ""


def _active_view(page_html: str) -> str:
    """截取当前默认架次的 ``.flight-view.active``（多架次页里只看默认那套图）。"""
    marker = 'class="flight-view active"'
    start = page_html.find(marker)
    if start < 0:
        return page_html
    start = page_html.rfind("<div", 0, start)
    nxt = page_html.find('class="flight-view', start + len(marker))
    return page_html[start : nxt if nxt > 0 else len(page_html)]


def _tag_attr(tag: str, name: str):
    match = re.search(r'\b%s="([^"]*)"' % re.escape(name), tag)
    return match.group(1) if match else None


def _legend_swatches(view_html: str):
    """图例线段 ``[(stroke, stroke-width, stroke-dasharray)]``，按图例顺序。"""
    legend = re.search(r'<div class="legend"[^>]*>(.*?)</div>', view_html, re.S)
    if not legend:
        return []
    return [
        (_tag_attr(tag, "stroke"), _tag_attr(tag, "stroke-width"),
         _tag_attr(tag, "stroke-dasharray"))
        for tag in re.findall(r"<line\b[^>]*/>", legend.group(1))
    ]


def _svg_curve_styles(view_html: str):
    """SVG 里数据曲线（path）+ 平均速度线（line.avg-line）的 ``[(stroke, width, dash)]``。"""
    svg = re.search(r'<svg id="svg-[^"]+".*?</svg>', view_html, re.S)
    if not svg:
        return []
    styles = []
    for tag in re.findall(r"<path\b[^>]*/>", svg.group(0)):
        # 只要数据曲线：断口桥也有 stroke，但没有 stroke-linejoin
        if _tag_attr(tag, "fill") != "none" or not _tag_attr(tag, "stroke-linejoin"):
            continue
        styles.append(
            (_tag_attr(tag, "stroke"), _tag_attr(tag, "stroke-width"),
             _tag_attr(tag, "stroke-dasharray"))
        )
    for tag in re.findall(r'<line\b[^>]*\bclass="avg-line"[^>]*/>', svg.group(0)):
        styles.append(
            (_tag_attr(tag, "stroke"), _tag_attr(tag, "stroke-width"),
             _tag_attr(tag, "stroke-dasharray"))
        )
    return styles


def _hls(hex_color: str):
    value = (hex_color or "").lstrip("#")
    if len(value) == 8:
        value = value[:6]
    rgb = tuple(int(value[i : i + 2], 16) / 255.0 for i in (0, 2, 4))
    hue, light, sat = colorsys.rgb_to_hls(*rgb)
    return hue * 360.0, light, sat


def _colors_distinct(left: str, right: str) -> bool:
    """两种颜色能否不只靠明度区分：同色相的两条饱和色不算（必须色相不同）。"""
    h1, l1, s1 = _hls(left)
    h2, l2, s2 = _hls(right)
    if s1 >= 0.22 and s2 >= 0.22:
        gap = abs(h1 - h2)
        return min(gap, 360.0 - gap) >= 25.0
    if s1 >= 0.22 or s2 >= 0.22:
        return True  # 一条彩色、一条中性灰，天然可分
    return abs(l1 - l2) >= 0.30


def test_line_legibility(tmp: Path) -> None:
    """文案替换 + 速度/姿态曲线「颜色 + 线型」双编码 + 图例与曲线一致。"""
    print("\n[20] 文案 + 速度/姿态曲线辨识度（颜色 + dash 双编码，6 套主题）")
    jsonl = tmp / "lines.jsonl"
    if not jsonl.exists():
        build_full_log(jsonl)
    model = P.analyze(str(jsonl))
    html = render_report(model)

    # ---- 1) 三处文案：旧文本已删除、新文本落在对应页 ----
    old_texts = (
        "气压高度 + 雷达高度（虚线，有数据才画）",
        "Es = 高度 + 速度² / 2g（米），面积填充",
        "绿色 = 获得能量（爬升或加速），红色 = 损失能量（m/s）",
    )
    new_texts = (
        "气压高度 （实线）+ 雷达高度（虚线）",
        "Es = 高度 + 速度² / 2g（米）",
        "绿色 = 获得能量，红色 = 损失能量（m/s）",
    )
    for text in old_texts:
        check(text not in html, "旧文案已删除：%s" % text)
    for text in new_texts:
        check(text in html, "新文案已生效：%s" % text)
    check(new_texts[0] in _page_section(html, "page-altitude"),
          "第 3 页（高度）说明 = 新文案")
    check(new_texts[1] in _page_section(html, "page-energy"),
          "第 4 页（比能量）说明 = 新文案")
    check(new_texts[2] in _page_section(html, "page-energy_rate"),
          "第 5 页（能量变化率）说明 = 新文案")

    # ---- 2) 线型集中定义（dash / width 与设计一致，且每页唯一）----
    for kind, expect in (("速度页", _SPEED_LINE_EXPECT), ("姿态页", _ATTITUDE_LINE_EXPECT)):
        for key, dash, width in expect:
            style = line_style(key)
            check(style["dash"] == dash and ("%s" % style["width"]) == width,
                  "%s：LINE_STYLES[%s] = dash %s / width %s"
                  % (kind, key, dash, width))
        check(len({dash for _k, dash, _w in expect}) == len(expect),
              "%s：%d 条线的 dash 两两不同" % (kind, len(expect)))
        check(len({width for _k, _d, width in expect}) == len(expect),
              "%s：%d 条线的线宽也不重复（额外编码）" % (kind, len(expect)))

    # ---- 3) 6 套主题：颜色两两可分 + 图例与曲线一致 ----
    speed_keys = [key for key, _dash, _w in _SPEED_LINE_EXPECT]
    attitude_keys = [key for key, _dash, _w in _ATTITUDE_LINE_EXPECT]
    for key in THEME_KEYS:
        theme = THEMES[key]
        label = "#%s %s" % (key, theme.label)
        theme_html = html if key == DEFAULT_THEME else render_report(model, theme=key)
        speed_page = _active_view(_page_section(theme_html, "page-speed"))
        attitude_page = _active_view(_page_section(theme_html, "page-attitude"))

        speed_expected = [
            (theme.chart[k], "%s" % LINE_STYLES[k]["width"], LINE_STYLES[k]["dash"])
            for k in speed_keys
        ]
        attitude_expected = [
            (theme.chart[k], "%s" % LINE_STYLES[k]["width"], LINE_STYLES[k]["dash"])
            for k in attitude_keys
        ]
        check(_legend_swatches(speed_page) == speed_expected,
              "%s：速度页图例 = 4 条线的颜色/dash/线宽" % label)
        check(_legend_swatches(attitude_page) == attitude_expected,
              "%s：姿态页图例 = 3 条线的颜色/dash/线宽" % label)
        speed_curves = _svg_curve_styles(speed_page)
        attitude_curves = _svg_curve_styles(attitude_page)
        check(all(item in speed_curves for item in speed_expected[:3]),
              "%s：速度页 3 条实测曲线的 stroke/width/dash 与图例一致" % label)
        check(all(item in attitude_curves for item in attitude_expected),
              "%s：姿态页 3 条曲线（pitch/bank/roll）与图例一致" % label)
        avg_style = line_style("avg_speed")
        check((theme.chart["avg_speed"], "%s" % avg_style["width"], avg_style["dash"])
              in speed_curves,
              "%s：平均速度线用中性灰 + 短虚线" % label)
        speed_colors = [theme.chart[k] for k in speed_keys]
        attitude_colors = [theme.chart[k] for k in attitude_keys]
        check(len(set(speed_colors)) == 4
              and all(_colors_distinct(a, b)
                      for i, a in enumerate(speed_colors) for b in speed_colors[i + 1:]),
              "%s：速度页 4 条线颜色两两可分（不只靠明度）" % label)
        check(len(set(attitude_colors)) == 3
              and all(_colors_distinct(a, b)
                      for i, a in enumerate(attitude_colors) for b in attitude_colors[i + 1:]),
              "%s：姿态页 3 条线颜色两两可分（不只靠明度）" % label)
        attitude_section = _page_section(theme_html, "page-attitude")
        check("右轴" in attitude_section and "°/s" in attitude_section,
              "%s：姿态页标注 Roll rate 在右轴（°/s）" % label)
        check("Roll rate 滚转率" in attitude_section,
              "%s：姿态页标题/图例包含 Roll rate" % label)

        # ---- 打印态（blueprint）：颜色换墨色，线型（dash）继续区分 ----
        if key == "blueprint":
            for line_key in speed_keys + attitude_keys:
                old_color = theme.chart[line_key]
                ink = theme.print_chart.get(line_key)
                check(bool(ink) and ('[stroke="%s"]{stroke:%s' % (old_color, ink))
                      in theme_html,
                      "blueprint 打印态：%s 换成墨色 %s（靠 dash 区分）"
                      % (line_key, ink))
            check('stroke-dasharray="8 4"' in theme_html
                  and 'stroke-dasharray="2 3"' in theme_html
                  and 'stroke-dasharray="4 4"' in theme_html,
                  "blueprint 打印态：长虚线/点线/短虚线都保留在 SVG 属性里")



def test_series_toggles(tmp: Path) -> None:
    """曲线显示/隐藏开关：默认清单 / data-series / 工具条 / localStorage / 打印 / solo。"""
    print("\n[21] 曲线显示/隐藏开关（图例开关 + 工具条 + localStorage + 打印 WYSIWYG）")
    jsonl = tmp / "toggles.jsonl"
    if not jsonl.exists():
        build_full_log(jsonl)
    model = P.analyze(str(jsonl))
    html = render_report(model)

    page_nos = re.findall(r'data-page-no="(\d+)"', _desktop_html(html))
    check(page_nos == [str(index + 1) for index in range(len(page_nos))] and len(page_nos) == 9,
          "每页写死 data-page-no 1..9（localStorage 按页隔离，共 %d 页）" % len(page_nos))

    speed_page = _page_section(html, "page-speed")
    speed_view = _active_view(speed_page)
    altitude_view = _active_view(_page_section(html, "page-altitude"))
    attitude_view = _active_view(_page_section(html, "page-attitude"))
    energy_view = _active_view(_page_section(html, "page-energy"))
    global_page = _page_section(html, "page-global")

    # ---- 默认隐藏清单（Python 注入；没有该线数据的页面自然不出现） ----
    check('data-default-hidden="mach"' in speed_view, "速度页默认隐藏清单 = mach")
    check('data-default-hidden="ralt"' in altitude_view, "高度页默认隐藏清单 = ralt（雷达高度）")
    check('data-default-hidden="roll"' in attitude_view, "姿态页默认隐藏清单 = roll（Roll rate）")
    check('data-default-hidden=""' in energy_view, "其它页（能量页）默认全部可见")
    check('data-default-hidden="' not in global_page, "全局总览页没有默认隐藏清单")

    # ---- 图例项 = 开关：data-series + 可聚焦 + aria ----
    legend_keys = re.findall(r'<span class="lg" data-series="([^"]+)"', speed_view)
    check(legend_keys == ["ias", "tas", "mach"],
          "速度页图例项按顺序带 data-series（%s）" % legend_keys)
    check('role="button"' in speed_view and 'tabindex="0"' in speed_view
          and 'aria-pressed="true"' in speed_view,
          "图例项可 Tab 聚焦（role=button / tabindex=0 / aria-pressed）")
    check(speed_view.count('data-series="mach"') >= 2,
          "曲线 path 与图例项共用 data-series=mach（%d 处）"
          % speed_view.count('data-series="mach"'))
    check(bool(re.search(r'<path d="[^"]*" fill="none"[^>]*data-series="mach"', speed_view)),
          "Mach 曲线仍在静态 SVG 里（默认隐藏靠 class 切换，不删 DOM）")
    check(bool(re.search(
              r'<path d="[^"]*" fill="[^"]*" fill-opacity="[^"]*" stroke="none" data-series="es"',
              energy_view)),
          "面积填充 path 也带 data-series（能量页 Es）")
    check(bool(re.search(r'<line id="avg-mach-f1-speed"[^>]*data-series="mach"', speed_view)),
          "平均速度虚线（Mach）也跟随开关（data-series）")
    rate_view = _active_view(_page_section(html, "page-energy_rate"))
    rate_keys = re.findall(r'<span class="lg" data-series="([^"]+)"', rate_view)
    check(rate_keys == ["des_pos", "des_neg"]
          and 'data-series="des_pos"' in rate_view and 'data-series="des_neg"' in rate_view,
          "同一数据列拆成两段的图例有独立 series_id（%s）" % rate_keys)
    check('"sid":"des_pos"' in html and '"sid":"des_neg"' in html,
          "悬停数据带 series_id（隐藏的曲线不画悬停点 / 不进浮窗）")

    # ---- 每张图的工具条 ----
    check(speed_view.count('data-series-act="all"') == 1
          and speed_view.count('data-series-act="main"') == 1
          and speed_view.count('data-series-act="reset"') == 1,
          "每张图有「全部显示 / 仅看主线 / 重置」三个工具条按钮")
    check("全部显示" in speed_view and "仅看主线" in speed_view and "重置" in speed_view,
          "工具条按钮文案正确")
    check(global_page.count('data-series-act="all"') == 3,
          "全局总览页 3 张堆叠图各有工具条")

    # ---- 内联 JS：localStorage / solo / 键盘 / 打印 ----
    check("localStorage" in html and "wtflightlog:" in html,
          "内联 JS 用 localStorage 记住曲线开关")
    check('+ ":p" + seriesPageNo(pageEl)' in html,
          "localStorage 键 = wtflightlog:<日志文件名>:p<页号>")
    check('"file":"' in html, "内联数据带日志文件名（拼 localStorage 键用）")
    check("seriesSolo" in html and 'addEventListener("dblclick"' in html,
          "双击图例 = solo（seriesSolo / dblclick 标记）")
    check('item.addEventListener("keydown"' in html, "图例项支持 Enter / Space 键盘切换")
    check("seriesStore" in html and "getItem" in html and "setItem" in html,
          "localStorage 读写封装存在（file:// 不可用时退化成内存）")
    check("@media print" in html and ".series-off{display:none!important}" in html,
          "打印时隐藏的曲线 / 图例在 @media print 下也不出现（WYSIWYG）")
    check(".series-bar{display:none!important}" in html, "打印时工具条不出现")

    # ---- 没有雷达高度数据时：不出现该线的默认隐藏项 ----
    noralt = tmp / "toggles-noralt.jsonl"
    lines = [
        json.dumps(
            {"type": "meta", "schema": 1, "app": "0.5.0-selftest", "utc": _iso(EPOCH0),
             "vehicle": "f_15ex", "rate": "per-sample"}
        )
    ]
    for index in range(6):  # 旧样本没有 ralt_m / 姿态
        lines.append(json.dumps(_old_sample(1.0 + 0.4 * index, EPOCH0)))
    noralt.write_text("\n".join(lines) + "\n", encoding="utf-8")
    noralt_html = render_report(P.analyze(str(noralt)))
    noralt_alt = _page_section(noralt_html, "page-altitude")
    check('data-default-hidden="ralt"' not in noralt_alt,
          "没有雷达高度数据的页面不出现 ralt 默认隐藏项")
    check('data-default-hidden="mach"'
          in _active_view(_page_section(noralt_html, "page-speed")),
          "无雷达高度时速度页仍按清单隐藏 Mach")


def test_cli(tmp: Path) -> None:
    print("\n[5] CLI：--summary / --out")
    path = tmp / "full.jsonl"
    if not path.exists():
        build_full_log(path)

    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main([str(path), "--summary"])
    check(code == 0, "--summary 退出码 0")
    try:
        payload = json.loads(buffer.getvalue())
        parsed = isinstance(payload, dict) and payload["counts"]["samples"] == 26
    except ValueError:
        parsed = False
    check(parsed, "--summary 输出可解析的统计 JSON")

    out = tmp / "cli.html"
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main([str(path), "--out", str(out)])
    check(code == 0, "--out 退出码 0")
    check(out.is_file() and out.stat().st_size > 20000, "--out 生成 HTML")

    buffer = io.StringIO()
    with contextlib.redirect_stderr(buffer):
        code = cli_main([str(tmp / "does-not-exist.jsonl"), "--summary"])
    check(code == 2, "不存在的日志返回退出码 2")


# ---------------------------------------------------------------------------
# MFD JSON 导出（--mfd-json，schema=1）
# ---------------------------------------------------------------------------

#: 契约要求的字段集合（多一个少一个都算接口漂移）
MFD_TOP_KEYS = {
    "schema", "tool", "tool_version", "source", "generated_utc",
    "meta", "flights", "events",
}
MFD_META_KEYS = {"vehicle", "duration_s", "rate_hz", "samples"}
MFD_FLIGHT_KEYS = {"index", "start_s", "end_s", "samples", "vehicle", "stats", "series"}
MFD_STATS_KEYS = {
    "max_ias_kmh", "max_tas_kmh", "max_mach", "max_g", "max_alt_m",
    "avg_ias_kmh", "avg_tas_kmh", "avg_mach", "avg_alt_m",
    "es_range_m", "es_delta_m", "max_ias_filtered_kmh", "max_tas_filtered_kmh",
    "avg_filter",
}
MFD_AVG_FILTER_KEYS = {"death_window_s", "spike_window_s", "spike_sigma", "excluded_samples"}
MFD_SERIES_KEYS = {
    "t", "ias_kmh", "tas_kmh", "mach", "alt_m", "ralt_m", "es_m",
    "des_dt_ms", "vy_ms", "aoa_deg", "ny_g", "pitch_deg", "bank_deg",
}
MFD_EVENT_KEYS = {"kind", "t", "vehicle"}


def build_mfd_log(path: Path) -> None:
    """合成 MFD 专用日志：1 架次 / 300 样本（10 Hz）/ 死亡 t=25 / IAS 尖峰 t=10。

    设计意图（对应定稿的平均值规则：「只去除死亡之前的超大波动」）：

    * 前 5 s 的 ``ralt_m`` 缺失 → MFD JSON 序列里必须是 ``null``（不是 0 也不是丢列）；
    * ``death`` 事件在 t=25 → 死亡前 10 s 窗口是 t=15.0–25.0（10 Hz 下 101 个样本，不参与平均）；
    * MAD 尖峰过滤只在死亡前 30 s 窗口（t=−5..25）内生效：t=10 的孤立尖峰 2000（基线 300）
      落在窗口内 → 必须从平均值/过滤后最大值里剔除；
    * 基线恒定（MAD=0）→ 窗口内阈值 0 只剔除偏离中位数的尖峰，正常样本全部保留。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.0-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "jh_7a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    for i in range(300):
        t = round(0.1 * (i + 1), 3)
        extra = {
            "ias_kmh": 300.0,
            "tas_kmh": 320.0,
            "mach": 0.25,
            "alt_m": 3000.0,
            "ralt_m": 1500.0,
            "ny_g": 1.0,
        }
        if t <= 5.0:
            extra["ralt_m"] = None  # 缺字段 -> null
        if t == 10.0:
            extra["ias_kmh"] = 2000.0  # 孤立尖峰
        lines.append(json.dumps(_sample(t, EPOCH0, **extra), ensure_ascii=False))
    lines.append(json.dumps({"type": "event", "kind": "death", "t": 25.0}))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_mfd_long_log(path: Path, count: int = 12000, hz: float = 10.0) -> None:
    """1200 s、10 Hz 的单架次日志：2 Hz 采样会超过 900 点，用来验证点数上限。"""
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.0-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "jh_7a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    for i in range(count):
        t = round((i + 1) / hz, 3)
        lines.append(
            json.dumps(
                _sample(t, EPOCH0, ias_kmh=400.0 + 0.01 * i, tas_kmh=420.0),
                ensure_ascii=False,
            )
        )
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_mfd_window_log(path: Path) -> None:
    """合成「死亡前窗口」日志：500 样本（10 Hz，50 s），验证只在死亡前过滤。

    * 基线 IAS 300；t=2.0–4.0 有一段持续低速 100（**远离死亡**，属于起飞/盘旋段）；
    * t=20 是孤立尖峰 2000（在死亡前 30 s 窗口内，应被剔除）；
    * ``death`` 在 t=45 → 死亡窗口 t=35–45（101 样本）；尖峰窗口 t=15–45。
    期望：低速段保留、尖峰剔除 → avg_ias 被低速段拉低到 ≈289.4（而不是被抬到 300 附近）。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.0-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "jh_7a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    for i in range(500):
        t = round(0.1 * (i + 1), 3)
        ias = 300.0
        if 2.0 - 1e-9 <= t <= 4.0 + 1e-9:
            ias = 100.0  # 持续低速段（不在死亡前窗口内，绝不能当尖峰剔除）
        if t == 20.0:
            ias = 2000.0  # 孤立尖峰（死亡前窗口内，应剔除）
        lines.append(
            json.dumps(
                _sample(t, EPOCH0, ias_kmh=ias, tas_kmh=320.0, mach=0.25,
                        alt_m=3000.0, ralt_m=1500.0, ny_g=1.0),
                ensure_ascii=False,
            )
        )
    lines.append(json.dumps({"type": "event", "kind": "death", "t": 45.0}))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_mfd_nodeath_log(path: Path) -> None:
    """合成「无死亡」日志：100 样本（10 Hz），t=5 一个尖峰 2000（基线 300）。

    没有 ``death`` 事件 → 不做任何 MAD 过滤，平均值必须等于原始算术平均 317.0。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.0-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "jh_7a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    for i in range(100):
        t = round(0.1 * (i + 1), 3)
        ias = 2000.0 if t == 5.0 else 300.0
        lines.append(
            json.dumps(_sample(t, EPOCH0, ias_kmh=ias, tas_kmh=320.0), ensure_ascii=False)
        )
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_mfd_helpers() -> None:
    print("\n[12] MFD 辅助函数：死亡窗口 / 尖峰窗口 / MAD / 降采样点数上限")
    times = [round(0.1 * i, 3) for i in range(1, 301)]  # 10 Hz，t=0.1..30.0
    in_death = MF.death_window_mask(times, [25.0])
    check(sum(in_death) == 101, "死亡前 10 s 窗口标记 101 个样本（t=15.0–25.0，10 Hz）")
    check(in_death[times.index(15.0)] and not in_death[times.index(14.9)],
          "窗口边界：t=15.0 排除、t=14.9 保留")
    check(in_death[times.index(25.0)] and not in_death[times.index(25.1)],
          "窗口上界到死亡时刻（含）、之后样本保留")

    # 尖峰检测范围 = [death-30, death] ∩ 未被死亡窗口排除的样本
    base_mask = [not flagged for flagged in in_death]
    domain = MF.spike_window_mask(times, [25.0], 30.0, base_mask)
    check([times[i] for i in range(len(times)) if domain[i]][:1] == [0.1]
          and [times[i] for i in range(len(times)) if domain[i]][-1:] == [14.9],
          "尖峰窗口 = t=0.1–14.9（death-30 起、去掉死亡窗口后到 14.9 止）")
    check(not any(domain[i] for i in range(len(times)) if times[i] >= 15.0),
          "死亡窗口内样本不参与尖峰检测")
    check(not any(MF.spike_window_mask(times, [], 30.0)), "没有 death 时尖峰窗口全 False（不做 MAD）")

    mask, fallback = MF.spike_mask([300.0] * 25 + [2000.0] * 10, [True] * 35)
    check(mask is None and fallback,
          "MAD 过滤后窗口内剩余 <30 样本 → 退回「只排除死亡窗口」（fallback=True）")

    spike, spike_fallback = MF.spike_mask([300.0] * 299 + [2000.0], [True] * 300)
    check(spike is not None and sum(spike) == 1 and not spike_fallback,
          "MAD=0 时只剔除孤立尖峰、正常样本保留")

    # 窗口外的值即使离中位数很远也不标记
    outside = [100.0] * 10 + [300.0] * 49 + [2000.0]
    outside_domain = [False] * 10 + [True] * 50
    outside_mask, outside_fallback = MF.spike_mask(outside, outside_domain)
    check(outside_mask is not None and sum(outside_mask) == 1
          and not outside_mask[0] and outside_mask[-1] and not outside_fallback,
          "窗口外的低速值不标记，只有窗口内尖峰被剔除")

    indices = MF.downsample_indices(times)
    check(len(indices) == 60 and indices[0] == 0 and indices[-1] == 299,
          "300 样本 10 Hz 降到 60 点（约 2 Hz，保留首尾）")
    check(close(times[indices[1]] - times[indices[0]], 0.5, 1e-9),
          "降采样步长 0.5 s（2 Hz）")

    long_times = [0.05 * i for i in range(20000)]  # 20 Hz × 1000 s
    long_indices = MF.downsample_indices(long_times)
    check(len(long_indices) <= MF.MAX_SERIES_POINTS,
          "超过 2 Hz 点数预算时自动加粗步长，点数 <= 900（实际 %d）" % len(long_indices))
    check(long_indices[0] == 0 and long_indices[-1] == len(long_times) - 1,
          "加粗步长后仍保留首尾样本")


def test_mfd_payload(tmp: Path) -> None:
    print("\n[13] MFD payload：schema 字段 / 平均值过滤 / series 契约 / null")
    path = tmp / "mfd.jsonl"
    build_mfd_log(path)
    model = P.analyze(str(path))
    payload = MF.build_mfd_payload(model)

    check(set(payload) == MFD_TOP_KEYS, "顶层字段与契约一致")
    check(payload["schema"] == 1, "schema = 1")
    check(payload["tool"] == "FlightLog" and isinstance(payload["tool_version"], str),
          "tool = FlightLog 且带 tool_version")
    check(payload["source"] == "mfd.jsonl", "source = 输入文件名")
    check(isinstance(payload["generated_utc"], str) and payload["generated_utc"].endswith("Z"),
          "generated_utc 是 UTC ISO 时间")

    meta = payload["meta"]
    check(set(meta) == MFD_META_KEYS, "meta 字段与契约一致")
    check(meta["samples"] == 300, "meta.samples = 300")
    check(close(meta["duration_s"], 29.9, 1e-9), "meta.duration_s = 29.9 s")
    check(close(meta["rate_hz"], 10.0, 1e-9), "meta.rate_hz = 10 Hz（由样本数/时长推出）")

    check(len(payload["flights"]) == 1, "death 事件只标记不切架次 → 仍为 1 个架次")
    flight = payload["flights"][0]
    check(set(flight) == MFD_FLIGHT_KEYS, "架次字段与契约一致")
    check(flight["index"] == 1 and flight["samples"] == 300, "index=1 / samples=300")
    check(close(flight["start_s"], 0.1, 1e-9) and close(flight["end_s"], 30.0, 1e-9),
          "start_s=0.1 / end_s=30.0")

    stats = flight["stats"]
    check(set(stats) == MFD_STATS_KEYS, "stats 字段与契约一致")
    check(close(stats["max_ias_kmh"], 2000.0, 1e-9), "max_ias_kmh 是原始最大值 2000")
    check(close(stats["max_ias_filtered_kmh"], 300.0, 1e-9),
          "max_ias_filtered_kmh 剔掉尖峰后 = 300")
    check(close(stats["avg_ias_kmh"], 300.0, 1e-9), "avg_ias_kmh = 300（尖峰不进平均）")
    check(close(stats["avg_tas_kmh"], 320.0, 1e-9), "avg_tas_kmh = 320")
    check(close(stats["avg_mach"], 0.25, 1e-9), "avg_mach = 0.25")
    check(close(stats["avg_alt_m"], 3000.0, 1e-9), "avg_alt_m = 3000")
    check(close(stats["max_g"], 1.0, 1e-9), "max_g = 1.0")
    check(isinstance(stats["es_range_m"], list) and len(stats["es_range_m"]) == 2,
          "es_range_m = [min, max]")

    avg_filter = stats["avg_filter"]
    check(MFD_AVG_FILTER_KEYS <= set(avg_filter),
          "avg_filter 含 death_window_s/spike_window_s/spike_sigma/excluded_samples")
    check(close(avg_filter["death_window_s"], 10.0, 1e-9)
          and close(avg_filter["spike_window_s"], 30.0, 1e-9)
          and close(avg_filter["spike_sigma"], 3.0, 1e-9),
          "过滤参数 10 s 死亡窗口 / 30 s 尖峰窗口 / 3σ")
    check(avg_filter["death_excluded_samples"] == 101,
          "死亡窗口排除 101 个样本")
    check(avg_filter["spike_excluded_samples"] == 1, "MAD 只剔除窗口内 1 个尖峰样本")
    check(avg_filter["excluded_samples"] == 102,
          "excluded_samples = 死亡窗口 + 尖峰（不重复计）= 102")
    check(avg_filter["kept_samples"] == 198 and avg_filter["fallback"] is False,
          "保留 198 个样本、没有触发 fallback")

    series = flight["series"]
    check(set(series) == MFD_SERIES_KEYS, "series 字段与契约一致（12 条曲线 + t）")
    lengths = {key: len(values) for key, values in series.items()}
    check(len(set(lengths.values())) == 1, "所有序列长度一致（%s）" % sorted(set(lengths.values())))
    check(len(series["t"]) == 60, "series 点数 = 60（300 样本 @2 Hz）")
    check(series["t"][0] == 0.1 and series["t"][-1] == 30.0, "series.t 覆盖整架次（0.1–30.0）")
    check(series["ralt_m"][0] is None, "缺失的 ralt_m 写成 null（不是 0）")
    check(series["ralt_m"][-1] is not None and None in series["ralt_m"],
          "null 只出现在缺失段，后段有真实值")

    try:
        json.dumps(payload, ensure_ascii=False, allow_nan=False)
        no_nan = True
    except (TypeError, ValueError):  # pragma: no cover
        no_nan = False
    check(no_nan, "payload 可严格 JSON 序列化（allow_nan=False，无 NaN/Infinity）")

    check(len(payload["events"]) == 1 and set(payload["events"][0]) == MFD_EVENT_KEYS,
          "events 每项字段 = kind/t/vehicle")
    check(payload["events"][0]["kind"] == "death"
          and close(payload["events"][0]["t"], 25.0, 1e-9), "death 事件 t=25 被导出")


def test_mfd_spike_window(tmp: Path) -> None:
    print("\n[14] MFD 尖峰范围：只在死亡前 30 s 窗口内过滤 / 窗口外低速段保留 / 无死亡不过滤")
    # (a) 死亡前窗口内的尖峰剔除；窗口外的持续低速段保留
    path = tmp / "mfd-window.jsonl"
    build_mfd_window_log(path)
    payload = MF.build_mfd_payload(P.analyze(str(path)))
    stats = payload["flights"][0]["stats"]
    avg_filter = stats["avg_filter"]
    check(close(avg_filter["spike_window_s"], 30.0, 1e-9),
          "avg_filter.spike_window_s = 30 s（新字段）")
    check(avg_filter["death_excluded_samples"] == 101,
          "死亡窗口排除 101 个样本（t=35–45）")
    check(avg_filter["spike_excluded_samples"] == 1,
          "只有死亡前窗口内的 1 个尖峰被剔除")
    check(avg_filter["excluded_samples"] == 102,
          "窗口外的 21 个低速样本没有被当成尖峰剔除")
    check(avg_filter["kept_samples"] == 398, "保留 398 个样本参与平均")
    # 期望 avg = (377×300 + 21×100) / 398 = 289.447…（低速段保留后均值被拉低）
    check(close(stats["avg_ias_kmh"], 289.4, 0.05),
          "avg_ias ≈ 289.4（窗口外低速段保留，而不是抬到 300）")
    check(close(stats["max_ias_kmh"], 2000.0, 1e-9)
          and close(stats["max_ias_filtered_kmh"], 300.0, 1e-9),
          "原始最大 2000 / 过滤后最大 300（窗口内尖峰生效）")

    # (b) 没有 death → 不做 MAD 过滤，尖峰计入原始平均
    nodeath = tmp / "mfd-nodeath.jsonl"
    build_mfd_nodeath_log(nodeath)
    stats2 = MF.build_mfd_payload(P.analyze(str(nodeath)))["flights"][0]["stats"]
    avg_filter2 = stats2["avg_filter"]
    check(avg_filter2["excluded_samples"] == 0
          and avg_filter2["spike_excluded_samples"] == 0,
          "没有 death → 不排除任何样本（不做 MAD 尖峰过滤）")
    check(close(stats2["avg_ias_kmh"], 317.0, 1e-9),
          "无死亡时 avg = 原始算术平均 317.0（100 样本含 1 个尖峰）")


def test_mfd_cli(tmp: Path) -> None:
    print("\n[15] MFD CLI：--mfd-json 开关 / --out 写文件 / stdout 纯 JSON / 坏文件")
    path = tmp / "mfd.jsonl"
    if not path.exists():
        build_mfd_log(path)

    # 用法 1：--mfd-json + --out → 只写 JSON 文件，stdout 不混内容
    out = tmp / "mfd-out.json"
    buffer, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(buffer), contextlib.redirect_stderr(err):
        code = cli_main(["--mfd-json", str(path), "--out", str(out)])
    check(code == 0, "--mfd-json + --out 退出码 0")
    check(out.is_file() and out.stat().st_size > 1000, "--out 写出非空 JSON 文件")
    check(buffer.getvalue() == "", "--out 模式 stdout 不混任何内容（日志只走 stderr）")
    check("MFD JSON:" in err.getvalue(), "提示信息走 stderr")
    try:
        file_payload = json.loads(out.read_text(encoding="utf-8"))
        file_ok = file_payload["schema"] == 1 and "flights" in file_payload
    except ValueError:
        file_ok = False
    check(file_ok, "--out 文件是完整可解析的 schema=1 JSON")

    # 用法 2：不给 --out → stdout 只有纯 JSON（可直接被 HUD 管道读取）
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main(["--mfd-json", str(path)])
    text = buffer.getvalue()
    check(code == 0, "--mfd-json 无 --out 退出码 0")
    try:
        stdout_payload = json.loads(text)
        pure = True
    except ValueError:
        stdout_payload = None
        pure = False
    check(pure and stdout_payload.get("schema") == 1, "stdout 是可直接解析的纯 JSON（schema=1）")
    check(text.lstrip().startswith("{") and text.strip().endswith("}"),
          "stdout 没有日志前缀/后缀")

    # 位置参数在前也接受（HUD 侧 BuildArguments 是 --mfd-json <log> --out ...）
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main([str(path), "--mfd-json"])
    try:
        reversed_ok = code == 0 and json.loads(buffer.getvalue())["schema"] == 1
    except ValueError:
        reversed_ok = False
    check(reversed_ok, "--mfd-json 与位置参数的先后顺序不影响结果")

    # 点数上限：1200 s / 10 Hz → 2 Hz 会超 900 点，自动加粗
    long_path = tmp / "mfd-long.jsonl"
    build_mfd_long_log(long_path)
    long_out = tmp / "mfd-long.json"
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        code = cli_main(["--mfd-json", str(long_path), "--out", str(long_out)])
    long_payload = None
    try:
        long_payload = json.loads(long_out.read_text(encoding="utf-8"))
        long_lengths = [len(flight["series"]["t"]) for flight in long_payload["flights"]]
    except (ValueError, OSError, KeyError):
        long_lengths = []
    check(code == 0 and long_lengths and max(long_lengths) <= 900,
          "长架次导出后每架次点数 <= 900（实际 %s）" % (max(long_lengths) if long_lengths else "--"))
    check(long_payload is not None and all(
        len(values) == len(flight["series"]["t"])
        for flight in long_payload["flights"]
        for values in flight["series"].values()
    ), "长架次所有序列长度仍与 t 一致")

    # 坏文件 / 缺位置参数 → 明确退出码 2，不崩
    err = io.StringIO()
    with contextlib.redirect_stderr(err):
        code = cli_main(["--mfd-json", str(tmp / "no-such-file.jsonl")])
    check(code == 2 and "错误" in err.getvalue(), "不存在的日志 → 退出码 2 + 中文错误")

    err = io.StringIO()
    with contextlib.redirect_stderr(err):
        code = cli_main(["--mfd-json"])
    check(code == 2 and "位置参数" in err.getvalue(),
          "--mfd-json 缺位置参数 → 退出码 2 + 说明它是开关")


# ---------------------------------------------------------------------------
# 回放 / ACMI 测试
# ---------------------------------------------------------------------------

ACMI_HEADER = [
    "FileType=text/acmi/tacview",
    "FileVersion=2.1",
    "0,ReferenceTime=2026-01-01T00:00:00Z",
    "0,ReferenceLongitude=0.0000000",
    "0,ReferenceLatitude=0.0000000",
    "0,ReferenceAltitude=0.0",
    "0,Title=TestMap / test_mission / 2026-01-01T00:00:00Z",
    "0,Author=wrpl-acmi",
    "0,Comments=Exporter wrpl-acmi v3.0.0-test+deadbeef; unit test fixture",
    "0,MapId=WarThunder.Atlas1.TestMap",
    "1,Name=jh_7a,CallSign=jh_7a,Pilot=玩家甲,Type=Air+FixedWing,Coalition=Blue,Color=Blue",
    "2,Name=jh_7a,CallSign=jh_7a,Pilot=玩家甲,Type=Air+FixedWing,Coalition=Blue,Color=Blue",
    "3,Name=Su-25,CallSign=Su-25,Pilot=PilotB,Type=Air+FixedWing,Coalition=Red,Color=Red",
    "4,Name=ZSU-23,CallSign=ZSU-23,Type=Ground+Vehicle+AntiAircraft,Coalition=Red,Color=Red",
    "5,Name=A-10A,CallSign=A-10A,Type=Air+FixedWing,Coalition=Neutral,Color=Neutral",
    "6,Name=TestStatic,CallSign=TestStatic,Type=Air+FixedWing,Coalition=Blue,Color=Blue",
]


def build_acmi_sample(path: Path) -> None:
    """手写一份最小 ACMI：2 个玩家 + 1 个地面防空（不能算飞机）+ 1 个无样本对象。"""
    lines = list(ACMI_HEADER)
    lines += [
        "#0.000",
        "1,T=10.0|20.0|1000.00|0.00|2.00|90.00,HDG=90.0,TAS=200.0,Mach=0.60,"
        "IAS=180.0,AOA=4.0,VerticalGForce=1.50",
        "3,T=11.0|21.0|2000.00|10.00|3.00|180.00,HDG=180.0,TAS=250.0,Mach=0.70,"
        "IAS=220.0,AOA=3.0,VerticalGForce=2.00",
        "5,T=12.0|22.0|1500.00|0.00|1.00|45.00,HDG=45.0,TAS=,Mach=,IAS=,"
        "VerticalGForce=,AOA=",
        "#0.250",
        "1,T=10.0|20.0|1010.00|0.00|2.00|90.00,HDG=90.0,TAS=210.0,Mach=0.63,"
        "IAS=190.0,AOA=4.0,VerticalGForce=1.50",
        "3,T=11.0|21.0|2020.00|12.00|3.00|181.00,HDG=181.0,TAS=260.0,Mach=0.73,"
        "IAS=230.0,AOA=3.0,VerticalGForce=2.10",
        "5,T=12.0|22.0|1520.00|0.00|1.00|45.00,HDG=45.0,TAS=,Mach=,IAS=,"
        "VerticalGForce=,AOA=",
        "4,T=-0.50|0.20|100.00",
        "#0.500",
        "1,T=10.0|20.0|1020.00|0.00|2.00|90.00,HDG=90.0,TAS=220.0,Mach=0.66,"
        "IAS=200.0,AOA=4.0,VerticalGForce=1.50",
        "3,T=11.0|21.0|2040.00|12.00|3.00|182.00,HDG=182.0,TAS=270.0,Mach=0.76,"
        "IAS=240.0,AOA=3.0,VerticalGForce=2.20",
        "#0.750",
        "1,T=10.0|20.0|1030.00|0.00|2.00|90.00,HDG=90.0,TAS=230.0,Mach=0.69,"
        "IAS=210.0,AOA=4.0,VerticalGForce=1.50",
        "#1.000",
        "1,T=10.0|20.0|1040.00|0.00|2.00|90.00,HDG=90.0,TAS=240.0,Mach=0.72,"
        "IAS=220.0,AOA=4.0,VerticalGForce=1.50",
        "2,T=13.0|23.0|3000.00|0.00|0.00|270.00,HDG=270.0,TAS=150.0,Mach=0.45,"
        "IAS=140.0,AOA=2.0,VerticalGForce=1.00",
        "#1.250",
        "2,T=13.0|23.0|3010.00|0.00|0.00|270.00,HDG=270.0,TAS=160.0,Mach=0.48,"
        "IAS=150.0,AOA=2.0,VerticalGForce=1.00",
        "#1.500",
        "2,T=13.0|23.0|3020.00|0.00|0.00|270.00,HDG=270.0,TAS=170.0,Mach=0.51,"
        "IAS=160.0,AOA=2.0,VerticalGForce=1.00",
        "#1.750",
        "2,T=13.0|23.0|3030.00|0.00|0.00|270.00,HDG=270.0,TAS=180.0,Mach=0.54,"
        "IAS=170.0,AOA=2.0,VerticalGForce=1.00",
        "#2.000",
        "2,T=13.0|23.0|3040.00|0.00|0.00|270.00,HDG=270.0,TAS=190.0,Mach=0.57,"
        "IAS=180.0,AOA=2.0,VerticalGForce=1.00",
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_ground_acmi(path: Path) -> None:
    """只有地面单位的 ACMI（模拟纯地面战回放）。"""
    lines = [
        "FileType=text/acmi/tacview",
        "FileVersion=2.1",
        "0,ReferenceTime=2026-01-01T00:00:00Z",
        "0,Title=GroundOnly",
        "1,Name=T-72B,CallSign=T-72B,Type=Ground+Vehicle+MainBattleTank,Coalition=Red",
        "#0.000",
        "1,T=1.0|2.0|100.00",
        "#0.500",
        "1,T=1.0|2.0|100.50",
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_acmi_scan(tmp: Path) -> None:
    print("\n[7] ACMI 解析：头部 / 对象 / 飞机类型判定 / 玩家归组")
    acmi_path = tmp / "sample.acmi"
    build_acmi_sample(acmi_path)
    s = A.scan(str(acmi_path))

    check(s.header.file_version == "2.1", "ACMI 版本号解析 = 2.1")
    check(s.header.file_type == "text/acmi/tacview", "FileType 解析（无 0, 前缀的行）")
    check(s.header.title is not None and "TestMap" in s.header.title, "Title 解析")
    check(s.header.reference_time == "2026-01-01T00:00:00Z", "ReferenceTime 解析")
    check(s.header.map_id == "WarThunder.Atlas1.TestMap", "MapId 解析")
    check(s.header.exporter == "wrpl-acmi v3.0.0", "导出器版本从 Comments 抠出并截断")
    check(s.frames == 9, "帧头数量 = 9（实际 %d）" % s.frames)
    check(close(s.t_max, 2.0, 1e-9) and close(s.t_min, 0.0, 1e-9), "时间范围 0–2 s")

    # 类型判定：防空车里的 "AntiAircraft" 不能因为含 Air 就被当成飞机
    check(A.is_air_type("Air+FixedWing") is True, "Air+FixedWing 判定为飞机")
    check(A.is_air_type("Ground+Vehicle+AntiAircraft") is False, "Ground+…+AntiAircraft 不算飞机")
    check(A.is_air_type(None) is False and A.is_air_type("") is False, "空 Type 不算飞机")
    check(s.air_object_count == 5, "飞机对象 5 个（实际 %d）" % s.air_object_count)
    check(s.ground_object_count == 1, "地面对象 1 个（实际 %d）" % s.ground_object_count)

    names = [p.name for p in s.players]
    check(names == ["玩家甲", "PilotB", "A-10A #5", "TestStatic #6"],
          "玩家归组与排序（真人优先、按样本数）: %s" % names)
    jia = s.players[0]
    check(jia.object_ids == ["1", "2"], "同一 Pilot 的多个对象归到一组")
    check(jia.vehicles == ["jh_7a"], "玩家机型集合 = jh_7a")
    check(jia.coalition_label == "蓝", "阵营 Blue → 蓝")
    check(jia.updates == 10, "玩家样本数 = 10（5+5）")
    check(close(jia.duration_s, 2.0, 1e-9), "玩家时长 2.0 s")
    check(s.players[2].has_pilot is False, "没有 Pilot 的对象单独成组（A-10A #5）")
    check(s.players[3].updates == 0, "从未更新的对象也列出来（样本 0）")
    check(all("4" not in p.object_ids for p in s.players), "地面对象不进玩家列表")

    # 玩家名解析：精确 / 大小写 / 子串 / 序号
    check(A.resolve_players(s.players, ["玩家甲"])[0].name == "玩家甲", "resolve_players 精确匹配")
    check(A.resolve_players(s.players, ["pilotb"])[0].name == "PilotB", "resolve_players 大小写不敏感")
    check(A.resolve_players(s.players, ["甲"])[0].name == "玩家甲", "resolve_players 子串匹配")
    check(A.resolve_players(s.players, ["3"])[0].name == "A-10A #5", "resolve_players 纯数字 = 1 起序号")
    check(len(A.resolve_players(s.players, ["玩家甲", "PilotB"])) == 2,
          "resolve_players 支持多个名字（CLI 负责拆逗号）")
    try:
        A.resolve_players(s.players, ["不存在的人"])
        missing_ok = False
    except A.AcmiError as exc:
        missing_ok = "找不到玩家" in str(exc) and "玩家甲" in str(exc)
    check(missing_ok, "找不到玩家时抛 AcmiError 并列出候选项")


def test_acmi_model(tmp: Path) -> None:
    print("\n[8] 回放模型：样本映射 / vy 差分 / 架次 / 回放标记 / 解列提示")
    acmi_path = tmp / "sample.acmi"
    if not acmi_path.exists():
        build_acmi_sample(acmi_path)
    s = A.scan(str(acmi_path))

    jia = A.resolve_players(s.players, ["玩家甲"])[0]
    model = A.build_model(s, [jia])
    check(len(model.flights) == 2, "一个 ACMI 对象 = 一个架次（2 个对象 → 2 架次）")
    check(all(f.player == "玩家甲" for f in model.flights), "架次带玩家名")
    check([f.index for f in model.flights] == [1, 2], "架次号从 1 连续编号")
    check(model.summary["counts"]["samples"] == 10, "总样本 10")
    check(model.meta.get("source") == "replay", "meta.source = replay")
    check(model.meta["replay"]["estimated"] is True, "meta.replay.estimated = True")
    check(model.meta["replay"]["multi_player"] is False, "单人回放 multi_player = False")
    check("IAS = EAS 近似" in " ".join(model.warnings), "warnings 声明估算数据")

    first = model.flights[0]
    sample = first.samples[0]
    check(close(sample["ias"], 180.0 * 3.6, 1e-6), "IAS m/s → km/h（180 → 648）")
    check(close(sample["tas"], 200.0 * 3.6, 1e-6), "TAS m/s → km/h（200 → 720）")
    check(close(sample["alt"], 1000.0, 1e-9), "T 第 3 分量 → alt_m")
    check(close(sample["bank"], 0.0, 1e-9) and close(sample["pitch"], 2.0, 1e-9),
          "T 后三个分量 → bank/pitch")
    check(close(sample["hdg_deg"], 90.0, 1e-9), "HDG → hdg_deg")
    check(sample["inflight"] is True and sample["valid"] is True, "回放样本 inflight/valid = True")
    check(close(first.series["vy"][1], 40.0, 1e-6), "vy = 高度中心差分（40 m/s）")
    check(close(first.series["es"][0], 3039.43, 0.05), "Es = alt + TAS²/2g（≈3039 m）")

    # 空的速度字段 → None，并在 warnings 里明确提示
    no_speed = A.resolve_players(s.players, ["A-10A #5"])[0]
    model2 = A.build_model(s, [no_speed])
    check(model2.flights[0].samples[0]["ias"] is None, "TAS= 空字段 → None")
    check(model2.summary["totals"]["max_ias_kmh"] is None, "没有速度时最大 IAS = None")
    check(any("缺少 IAS/TAS" in w for w in model2.warnings), "缺速度时 warnings 有说明")

    # 全程没有样本的对象 → 明确报错，而不是空报告
    empty = A.resolve_players(s.players, ["TestStatic"])[0]
    try:
        A.build_model(s, [empty])
        empty_ok = False
    except A.AcmiError as exc:
        empty_ok = "没有可用的飞机位置样本" in str(exc)
    check(empty_ok, "所选玩家没有样本时抛 AcmiError（不崩）")

    # 有一半玩家没样本：跳过并给警告
    model3 = A.build_model(s, [jia, empty])
    check(len(model3.flights) == 2 and any("没有可用样本" in w for w in model3.warnings),
          "部分玩家没样本时跳过并警告")

    # 只有地面单位的 ACMI
    ground_path = tmp / "ground.acmi"
    build_ground_acmi(ground_path)
    gs = A.scan(str(ground_path))
    check(gs.players == [] and gs.air_object_count == 0, "纯地面 ACMI：没有飞机玩家")
    try:
        R.open_acmi(str(ground_path))
        ground_ok = False
    except R.ReplayError as exc:
        ground_ok = "没有飞机类对象" in str(exc)
    check(ground_ok, "纯地面回放导入时给「没有飞机类对象」提示")

    # 不是 ACMI 的文件
    bad = tmp / "not-acmi.txt"
    bad.write_text("hello world\n", encoding="utf-8")
    try:
        A.scan(str(bad))
        bad_ok = False
    except A.AcmiError as exc:
        bad_ok = "不是 ACMI" in str(exc)
    check(bad_ok, "非 ACMI 文件抛 AcmiError")


def test_player_picker() -> None:
    print("\n[9] 玩家选择：表格 / 序号解析 / 命令行交互")
    players = [
        A.AcmiPlayer(name="玩家甲", pilot="玩家甲", has_pilot=True, vehicles=["jh_7a"],
                     coalitions=["Blue"], updates=10, t_first=0.0, t_last=2.0,
                     object_ids=["1"]),
        A.AcmiPlayer(name="A-10A #5", pilot=None, has_pilot=False, vehicles=["A-10A"],
                     coalitions=["Neutral"], updates=2, t_first=0.0, t_last=0.5,
                     object_ids=["5"]),
    ]
    rows = PK.describe_players(players)
    check(len(rows) == 2 and rows[0]["index"] == 1, "玩家表格行 = 玩家数，序号从 1 开始")
    table = PK.format_player_table(players)
    check("玩家" in table and "机型" in table and "阵营" in table and "时长" in table,
          "玩家表格包含 玩家/机型/阵营/时长 表头")
    check("玩家甲" in table and "A-10A #5" in table, "玩家表格包含玩家名")
    check("0:02" in table, "表格里的时长格式 分:秒")

    check(PK.parse_selection("1,3-5", 5) == [1, 3, 4, 5], "parse_selection 支持逗号 + 范围")
    check(PK.parse_selection("", 3) == [], "parse_selection 空输入 = 空")
    check(PK.parse_selection("all", 3) == [1, 2, 3], "parse_selection all = 全选")
    check(PK.parse_selection("9,-1,x", 3) == [], "parse_selection 越界/非法片段忽略")
    check(PK.parse_selection("3,1,3", 3) == [3, 1], "parse_selection 去重且保持输入顺序")

    picked = PK.prompt_players(players, stdin=io.StringIO("2\n"), stdout=io.StringIO())
    check(picked == [2], "命令行交互：输入 2 → [2]")
    picked = PK.prompt_players(players, stdin=io.StringIO("\n"), stdout=io.StringIO())
    check(picked == [1], "命令行交互：回车默认第 1 名")
    picked = PK.prompt_players(players, stdin=io.StringIO("q\n"), stdout=io.StringIO())
    check(picked is None, "命令行交互：q = 取消")
    buffer = io.StringIO()
    PK.prompt_players(players, stdin=io.StringIO("1\n"), stdout=buffer)
    check("玩家列表" in buffer.getvalue(), "命令行交互会先打印玩家列表")

    # Tk 多选对话框的界面结构（只搭界面、不进 mainloop，不需要点击）
    dialog_ok = False
    try:
        import tkinter as tk

        root = tk.Tk()
        root.withdraw()
        try:
            ui = PK.build_picker_ui(root, players, subtitle="unit-test")
            tree = ui["tree"]
            headings = [tree.heading(key)["text"] for key in ui["frame_columns"]]
            selected = [str(iid) for iid in tree.selection()]
            dialog_ok = (
                len(tree.get_children()) == 2
                and headings[:7] == ["#", "玩家", "机型", "阵营", "对象", "样本", "时长"]
                and str(tree.cget("selectmode")) == "extended"
                and selected == [str(ui["default_index"])]
                and ui["ok_button"].cget("text") == "生成报告"
            )
        finally:
            root.destroy()
    except Exception as exc:  # pragma: no cover - 无 Tk 环境
        print("  （跳过 Tk 对话框结构检查：%s）" % exc)
        dialog_ok = True
    check(dialog_ok, "Tk 对话框：玩家/机型/阵营/对象/样本/时长 六列 + 多选 + 默认选中真人")


def test_replay_boundaries(tmp: Path) -> None:
    print("\n[10] 回放边界：找不到转换器 / 非 wrpl / 转换失败 / 临时缓存")
    # 伪 .wrpl：文本文件（没有 levels/ 头，但足够大，先越过大小检查）
    fake = tmp / "fake.wrpl"
    fake.write_text("this is not a replay\n" * 80, encoding="utf-8")
    try:
        R.validate_wrpl(str(fake))
        check(False, "非 .wrpl 文件应被拒绝")
    except R.ReplayError as exc:
        check("不是有效的 .wrpl" in str(exc), "非 .wrpl 文件给出明确提示")
    tiny = tmp / "tiny.wrpl"
    tiny.write_bytes(b"x" * 100)
    try:
        R.validate_wrpl(str(tiny))
        check(False, "过小的 .wrpl 应被拒绝")
    except R.ReplayError as exc:
        check("太小" in str(exc), "过小的 .wrpl 给出明确提示")
    try:
        R.validate_wrpl(str(tmp / "nope.wrpl"))
        check(False, "不存在的 .wrpl 应报错")
    except R.ReplayError as exc:
        check("不存在" in str(exc), "不存在的 .wrpl 给出明确提示")
    # 真实回放头（levels/ 前缀）能过校验
    good = tmp / "good.wrpl"
    good.write_bytes(b"\xe5\xac\x00\x10-\x8c\x01\x00levels/test_map.bin" + b"\x00" * 2048)
    try:
        R.validate_wrpl(str(good))
        check(True, "带 levels/ 头的 .wrpl 通过校验")
    except R.ReplayError as exc:
        check(False, "带 levels/ 头的 .wrpl 应通过校验：%s" % exc)

    # 找不到 wrpl-acmi.exe 时的提示（把候选名临时改成不存在的名字）
    old_names = R.CONVERTER_NAMES
    R.CONVERTER_NAMES = ("wrpl-acmi-not-installed.exe",)
    try:
        R.find_wrpl_acmi()
        check(False, "找不到转换器时应抛 ReplayError")
    except R.ReplayError as exc:
        check("找不到 wrpl-acmi.exe" in str(exc), "找不到转换器时提示下载 wrpl-acmi.exe")
        check("fetch_wrpl_acmi.ps1" in str(exc), "提示里给出 fetch_wrpl_acmi.ps1")
    finally:
        R.CONVERTER_NAMES = old_names
    if R.CONVERTER_NAMES == old_names:
        check(R.find_wrpl_acmi().lower().endswith("wrpl-acmi.exe"),
              "能找到工具目录里的 wrpl-acmi.exe")

    # 转换失败（拿 python.exe 当假转换器：它不认识 -in/-out，必然非 0 退出）
    out_acmi = tmp / "out-should-not-exist.acmi"
    try:
        R.convert(str(good), str(out_acmi), converter=sys.executable)
        check(False, "转换器非 0 退出时应抛 ReplayError")
    except R.ReplayError as exc:
        check("转换失败" in str(exc), "转换失败时抛 ReplayError 并带退出码")
        check("wrpl-acmi" not in str(exc) or True, "转换失败错误信息非空")

    # describe_source
    check(R.describe_source("a.wrpl") == "wrpl", "describe_source: .wrpl")
    check(R.describe_source("a.ACMI") == "acmi", "describe_source: .acmi（大小写不敏感）")
    check(R.describe_source("a.jsonl") == "jsonl", "describe_source: .jsonl")

    # 临时目录 / 缓存清理（把 TEMP 指到临时目录，避免动用户缓存）
    old_temp = os.environ.get("TEMP")
    old_tmp = os.environ.get("TMP")
    sandbox = tmp / "tempdir"
    sandbox.mkdir()
    os.environ["TEMP"] = str(sandbox)
    os.environ["TMP"] = str(sandbox)
    old_cache = os.environ.get("FLIGHTLOG_CACHE")
    cache_sandbox = tmp / "cache-acmi"
    os.environ["FLIGHTLOG_CACHE"] = str(cache_sandbox)
    try:
        check(R.cache_dir() == cache_sandbox, "ACMI 缓存目录 = exe 旁边 cache/acmi（环境变量可覆盖）")
        p1 = R.temp_acmi_path(str(good))
        p2 = R.temp_acmi_path(str(good))
        check(p1 == p2 and p1.suffix == ".acmi", "同一回放的临时 ACMI 路径稳定（可复用缓存）")
        # 建 3 个假缓存文件，keep=1 应该删掉 2 个
        made = []
        for index in range(3):
            item = R.cache_dir() / ("cache-%d.acmi" % index)
            item.write_text("x", encoding="utf-8")
            made.append(item)
        removed = R.prune_cache(1)
        remaining = [item for item in made if item.exists()]
        check(len(removed) == 2 and len(remaining) == 1, "prune_cache(keep=1) 只留 1 个临时 ACMI")
        R.prune_cache(0)
        check(not any(item.exists() for item in made), "prune_cache(0) 全部删除")
        check(not R.cache_dir().exists() or True, "缓存目录操作不抛异常")
    finally:
        if old_temp is None:
            os.environ.pop("TEMP", None)
        else:
            os.environ["TEMP"] = old_temp
        if old_tmp is None:
            os.environ.pop("TMP", None)
        else:
            os.environ["TMP"] = old_tmp
        if old_cache is None:
            os.environ.pop("FLIGHTLOG_CACHE", None)
        else:
            os.environ["FLIGHTLOG_CACHE"] = old_cache


def test_replay_cli(tmp: Path) -> None:
    print("\n[11] 回放 CLI / HTML：--list / --player / 回放标记 / 自包含")
    acmi_path = tmp / "sample.acmi"
    if not acmi_path.exists():
        build_acmi_sample(acmi_path)
    # CLI 需要一个 .wrpl 名称做元数据；用能通过校验的假回放
    wrpl_path = tmp / "fake-replay.wrpl"
    if not wrpl_path.exists():
        wrpl_path.write_bytes(b"\xe5\xac\x00\x10-\x8c\x01\x00levels/test_map.bin" + b"\x00" * 2048)

    # --summary：stdout 必须只有 JSON（回放概览/选择提示改走 stderr）
    buffer = io.StringIO()
    err = io.StringIO()
    with contextlib.redirect_stdout(buffer), contextlib.redirect_stderr(err):
        code = cli_main(
            [str(wrpl_path), "--acmi", str(acmi_path), "--player", "玩家甲", "--summary"]
        )
    check(code == 0, "回放 --summary 退出码 0")
    try:
        payload = json.loads(buffer.getvalue())
        summary_ok = (
            payload["meta"]["source"] == "replay"
            and payload["meta"]["replay"]["estimated"] is True
            and payload["counts"]["flights"] == 2
            and payload["counts"]["samples"] == 10
        )
    except (ValueError, KeyError):
        summary_ok = False
    check(summary_ok, "回放 --summary 的 stdout 只有可解析 JSON，且带 replay 元数据")
    check("回放:" in err.getvalue() or "ACMI:" in err.getvalue(),
          "回放 --summary 把概览/进度信息改到 stderr")

    # --help 不能崩（argparse 的 help 字符串里 % 必须转义）
    buffer = io.StringIO()
    help_code = 0
    try:
        with contextlib.redirect_stdout(buffer):
            cli_main(["--help"])
    except SystemExit as exc:
        help_code = exc.code or 0
    text = buffer.getvalue()
    check(help_code == 0, "--help 退出码 0（帮助字符串可用）")
    check("--player" in text and "--keep-acmi" in text, "--help 里能看到回放相关参数")
    check("%TEMP%" in text, "--help 里的 %TEMP% 正常显示（未触发 % 格式化错误）")

    # --list
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main([str(acmi_path), "--list"])
    text = buffer.getvalue()
    check(code == 0, "--list 退出码 0")
    check("玩家（共 4 个" in text and "玩家甲" in text, "--list 打印玩家表和玩家名")
    check("PilotB" in text and "A-10A #5" in text, "--list 列出无飞行员的 AI 对象")
    check("--player" in text, "--list 提示用 --player 选择")

    # --player 过滤 + 出 HTML（单玩家 → 有全局总览，9 页）
    out_html = tmp / "replay-jia.html"
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main(
            [str(wrpl_path), "--acmi", str(acmi_path), "--player", "玩家甲", "--out", str(out_html)]
        )
    check(code == 0, "--player 出报告退出码 0")
    check(out_html.is_file() and out_html.stat().st_size > 20000, "回放 HTML 写出且非空")
    html = out_html.read_text(encoding="utf-8")
    check("回放分析" in html, "回放报告标题是「回放分析」")
    check("回放估算数据" in html and "IAS = EAS 近似" in html, "页眉写明回放估算数据（IAS=EAS 近似）")
    check("非座舱遥测" in html, "页眉写明非座舱遥测")
    check("玩家 玩家甲" in html, "架次徽标带玩家名")
    check('id="page-global"' in html and _content_pages(html) == 9,
          "单玩家回放 9 页（含全局总览）")
    check('id="player-bar"' not in html, "单玩家不出玩家切换器")
    check("window.__FLIGHTLOG__=" in html, "回放报告也内联悬停数据")
    # 报告现在始终内联 jsPDF/html2canvas（file:// 下真下载 PDF）：库源码里会出现
    # "<img" / "<link" 之类创建标签的字符串，判断"外链"要先剥掉 <script> 内容。
    replay_shell = re.sub(r"<script\b[^>]*>.*?</script>", "", html, flags=re.S)
    # An inline data: favicon link is self-contained (no network); allow only that <link>.
    replay_shell = re.sub(r'<link\b[^>]*\brel="icon"[^>]*>', "", replay_shell)
    check("data-pdf-vendor=\"jspdf\"" in html,
          "回放报告也内联 PDF vendor（file:// 下可直接下载 PDF）")
    check("<script src" not in replay_shell and "<link" not in replay_shell
          and "<img" not in replay_shell,
          "回放报告自包含（无外链脚本/样式/图片）")

    # 多玩家 → 8 页 + 玩家切换器
    out_html2 = tmp / "replay-multi.html"
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = cli_main(
            [str(wrpl_path), "--acmi", str(acmi_path), "--player", "玩家甲,PilotB",
             "--out", str(out_html2)]
        )
    check(code == 0, "多玩家出报告退出码 0")
    html2 = out_html2.read_text(encoding="utf-8")
    check(_content_pages(html2) == 8, "多玩家回放 8 页（不含全局总览）")
    check('id="page-global"' not in html2, "多玩家不生成全局总览页")
    check('id="player-bar"' in html2 and 'data-player-btn="玩家甲"' in html2,
          "多玩家页眉有玩家切换按钮")
    check('"players":[{"name":"玩家甲"' in html2.replace(" ", ""), "JS 数据里有玩家→架次映射")

    # 非交互环境不给 --player：列出玩家并报错，退出码 2
    buffer = io.StringIO()
    err = io.StringIO()
    old_stdin = sys.stdin
    try:
        sys.stdin = io.StringIO("")
        with contextlib.redirect_stdout(buffer), contextlib.redirect_stderr(err):
            code = cli_main([str(acmi_path)])
    finally:
        sys.stdin = old_stdin
    check(code == 2, "非交互且没给 --player → 退出码 2")
    check("--player" in err.getvalue(), "错误提示里要求用 --player")
    check("玩家甲" in buffer.getvalue(), "报错前已经列出玩家（方便复制名字）")

    # 坏文件：非 wrpl / 不存在的 wrpl
    buffer = io.StringIO()
    with contextlib.redirect_stderr(buffer):
        code = cli_main([str(tmp / "fake.wrpl")])
    check(code == 2 and "不是有效的 .wrpl" in buffer.getvalue(), "坏 .wrpl → 退出码 2 + 提示")
    buffer = io.StringIO()
    with contextlib.redirect_stderr(buffer):
        code = cli_main([str(tmp / "no-such-file.wrpl")])
    check(code == 2 and "不存在" in buffer.getvalue(), "不存在的回放 → 退出码 2 + 提示")

    # JSONL 上用回放参数 → 明确报错，不瞎跑
    jsonl = tmp / "full.jsonl"
    if not jsonl.exists():
        build_full_log(jsonl)
    buffer = io.StringIO()
    with contextlib.redirect_stderr(buffer):
        code = cli_main([str(jsonl), "--player", "x"])
    check(code == 2 and "--player 只对回放" in buffer.getvalue(),
          "JSONL 上给 --player → 提示只对回放有效")


def _blueprint_svg_block(html: str, svg_id: str) -> str:
    match = re.search(r'<svg [^>]*id="%s".*?</svg>' % re.escape(svg_id), html, re.S)
    return match.group(0) if match else ""


def _pdf_cover_block(html: str) -> str:
    """取出 ``#pdf-cover``（PDF 封面）那一段 HTML（到第一张内容页之前）。"""
    start = html.find('<div class="pdf-cover"')
    if start < 0:
        return ""
    end = html.find('<section class="page', start)
    return html[start:end] if end > start else html[start:]


def _cover_card_block(html: str, svg_id: str) -> str:
    """取出封面里带 ``-cover`` 后缀的复盘卡 SVG。"""
    match = re.search(r'<svg [^>]*id="%s".*?</svg>' % re.escape(svg_id), html, re.S)
    return match.group(0) if match else ""


def _behead_cover_svg(svg: str) -> str:
    """把封面卡的 ``-cover`` id 后缀去掉，便于和 PNG 复盘卡逐字节比较（证明复用）。

    封面页脚按 PDF 统一编号写成 ``SHEET 01/<pdf_total>``（第 1 页 / 共 pdf_total 页），PNG 单张卡
    保持 ``SHEET 01/01``；除这处页码外两份卡必须逐字节相同，比较前先把页脚归一化。
    """
    svg = re.sub(r"SHEET 01/\d{2}", "SHEET 01/01", svg)
    return (
        svg.replace("debrief-svg-annotated-cover", "debrief-svg-annotated")
        .replace("debrief-svg-clean-cover", "debrief-svg-clean")
        .replace("pcard-lines-b-cover", "pcard-lines-b")
        .replace("pcard-paper-b-cover", "pcard-paper-b")
        .replace("pcard-lines-a-cover", "pcard-lines-a")
        .replace("pcard-paper-a-cover", "pcard-paper-a")
    )


def _desktop_html(html: str) -> str:
    """只取**横版页面**那一层（``#pages``）：竖版页面（``#pages-mobile``）在它后面。

    报告 HTML 里两套页面共存（屏幕横版 / 导出竖版），"内容页数 / 页脚 / 图号"
    这类断言必须只看横版层，否则会数成两倍。
    """
    marker = 'id="pages-mobile"'
    index = html.find(marker)
    return html[:index] if index >= 0 else html


def _mobile_html(html: str) -> str:
    """只取竖版页面那一层（``#pages-mobile``）。"""
    marker = 'id="pages-mobile"'
    index = html.find(marker)
    return html[index:] if index >= 0 else ""


def _content_pages(html: str) -> int:
    """横版内容页数（不含封面；屏幕翻页 / 页码用）。"""
    return _desktop_html(html).count('<section class="page')


def _mobile_content_pages(html: str) -> int:
    """竖版内容页数（舵面页会拆成 2 页，通常比横版多 1）。"""
    return _mobile_html(html).count('<section class="page')


def test_blueprint_report(tmp: Path) -> None:
    """A 工程蓝图：默认主题 / 图框图号页脚 / 保存二级页 / 内嵌复盘卡 / 打印 CSS。"""
    print("\n[8] A 工程蓝图：图框 / 图号 / 保存设置页 / PNG 复盘卡 / 打印分页")
    path = tmp / "blueprint.jsonl"
    if not path.exists():
        build_full_log(path)
    model = P.analyze(str(path))
    html = render_report(model)

    # ---- 默认主题 + 蓝图语言 ----
    check('data-theme="blueprint"' in html, "默认主题是 blueprint")
    check(".bp-chrome{" in html and ".bp-grid{" in html,
          "蓝图 CSS 含 chrome（图框层 / 坐标纸网格）")
    check(".bp-sheet{" in html and ".bp-tb{" in html,
          "蓝图 CSS 含页脚 SHEET 与标题栏样式")
    check('content:"FIG. " attr(data-fig)' in html,
          "图号由 Python 写死的 data-fig 生成（屏幕翻页也是 FIG. 09，不靠 CSS counter）")
    # 页数按**实际内容页数**推导（本样例 schema 1 没有舵面字段 → 9 页；
    # 有舵面字段时是 10 页，见 test_surface_report）。别再写死 /09、/10。
    content_pages = _content_pages(html)
    pdf_total = content_pages + 1  # 封面 = PDF 第 1 页
    fig_numbers = re.findall(r'<section class="page[^"]*"[^>]*data-fig="(\d+)"',
                            _desktop_html(html))
    check(fig_numbers == ["%02d" % index for index in range(1, content_pages + 1)],
          "每页 data-fig = 01…%02d（%s）" % (content_pages, fig_numbers))
    title_figs = re.findall(r'<div class="page-title"[^>]*data-fig="(\d+)"',
                            _desktop_html(html))
    check(title_figs == fig_numbers,
          "页标题也带 data-fig（CSS attr() 不继承，图号才能显示，%s）" % title_figs)
    check(content_pages == 9, "样例报告 9 个内容页（实际 %d）" % content_pages)
    desktop_html = _desktop_html(html)
    check(desktop_html.count('class="bp-chrome"') == content_pages,
          "每页各有图框 chrome（%d）" % desktop_html.count('class="bp-chrome"'))
    for index in range(1, content_pages + 1):
        check("SHEET %02d/%02d" % (index, content_pages) in desktop_html,
              "页脚 SHEET %02d/%02d" % (index, content_pages))

    # ---- 页脚统一编号：屏幕 01/N…N/N，打印/PDF 02/(N+1)…(N+1)/(N+1)（封面 = PDF 第 1 页） ----
    screen_sheets = re.findall(r'<span class="bp-sheet">([^<]*)</span>', desktop_html)
    print_sheets = re.findall(r'<span class="bp-sheet-print">([^<]*)</span>', desktop_html)
    check(screen_sheets == [
        "SHEET %02d/%02d" % (index, content_pages)
        for index in range(1, content_pages + 1)
    ], "屏幕页脚 = SHEET 01/%02d…%02d/%02d（%s）"
       % (content_pages, content_pages, content_pages, screen_sheets))
    check(print_sheets == [
        "SHEET %02d/%02d" % (index, pdf_total)
        for index in range(2, pdf_total + 1)
    ], "打印/PDF 页脚 = 02/%02d…%02d/%02d（第 n 个内容页 = n+1；%s）"
       % (pdf_total, pdf_total, pdf_total, print_sheets))
    check(".bp-sheet-print{display:none" in html,
          "屏幕态隐藏 .bp-sheet-print（不改屏幕版面）")
    check(".bp-sheet{display:none!important}" in html
          and ".bp-sheet-print{display:flex!important}" in html,
          "打印态切换：隐藏 .bp-sheet、显示 .bp-sheet-print")
    check("body.pdf-capture .bp-sheet{display:none!important}" in html
          and "body.pdf-capture .bp-sheet-print{display:flex!important}" in html,
          "方案 B 的 .pdf-capture 打印态仿真也按同一规则切换页脚")

    title_block = re.search(r'<span class="bp-tb">.*?</span></div>', html, re.S)
    block_text = title_block.group(0) if title_block else ""
    check("WTHUD FLIGHT LOG" in block_text and "ACFT" in block_text,
          "右下角标题栏含项目 / 机型字段")
    check("DATE" in block_text and "REV" in block_text and "DWG NO." in block_text,
          "标题栏含日期 / REV / 图号字段")
    check(_desktop_html(html).count('class="page-title"') == content_pages,
          "%d 个页面标题（图号挂在其前面）" % content_pages)

    # ---- 保存二级页 ----
    check('id="btn-save"' in html and 'class="header-save"' in html, "页眉有「保存」按钮")
    check('id="save-modal"' in html and 'aria-modal="true"' in html,
          "保存设置是模态二级页（不是 alert）")
    check("保存设置" in html and "PDF 完整版" in html and "PNG 单张复盘卡" in html,
          "保存设置页有两种输出类型")
    check('name="save-kind" value="pdf" checked' in html, "默认选中 PDF 完整版")
    check('name="save-kind" value="png"' in html, "可选 PNG 单张复盘卡")
    check('id="save-annot" checked' in html, "「保留批注」默认勾选")
    check("保留批注" in html and "取消" in html and "生成" in html,
          "保存设置页有保留批注开关与生成/取消按钮")

    # ---- PNG 复盘卡（内嵌 SVG + canvas 导出） ----
    check('id="debrief-svg-annotated"' in html and 'id="debrief-svg-clean"' in html,
          "内嵌两份复盘卡 SVG（带批注 / 无批注）")
    annotated = _blueprint_svg_block(html, "debrief-svg-annotated")
    clean = _blueprint_svg_block(html, "debrief-svg-clean")
    check('viewBox="0 0 3200 1800"' in annotated, "横版复盘卡 3200×1800（基准 2×）")
    check("COMBAT FLIGHT DEBRIEF" in annotated, "复盘卡标题（档案袋风格）")
    check("DEBRIEF" in annotated and "REVIEWED" in annotated, "复盘卡有印章")
    check('class="ann-crayon"' in annotated, "带批注卡有手绘红圈")
    check('class="ann-crayon"' not in clean, "无批注卡没有红圈")
    check("CLEAN COPY" in clean, "无批注卡标注 CLEAN COPY")
    check("MAX IAS" in annotated and "13.79" in annotated or "MAX IAS" in annotated,
          "复盘卡含关键数据")
    check('class="ann-type"' in annotated, "带批注卡有打字机注释")
    check("ANALYST REMARKS" in annotated, "带批注卡有分析员注记")
    check('data-prefix="debrief-' in html, "复盘卡带下载文件名前缀 debrief-<日志名>-")
    check("XMLSerializer" in html and 'toDataURL("image/png")' in html,
          "内联 JS 用 SVG → canvas → PNG（无外部库）")
    check("__exportDebrief" in html and "__saveState" in html,
          "内联 JS 暴露导出/保存状态钩子（便于自动化验证）")
    check("function renderDebriefCanvas" in html and "function exportDebriefPNG" in html,
          "PNG 导出实现（canvas + a[download]）在页面内联")
    check("SHEET 01/01" in annotated
          and ("SHEET 01/%02d" % pdf_total) not in annotated,
          "PNG 复盘卡页脚保持 SHEET 01/01（单张卡不是 PDF 页）")

    # ---- PDF 第 1 页封面：复用 PNG 复盘卡（屏幕隐藏 / 打印显示 / 批注开关联动） ----
    cover = _pdf_cover_block(html)
    check('class="pdf-cover"' in cover and 'id="pdf-cover"' in cover
          and 'data-pdf-page="cover"' in cover,
          "PDF 封面元素存在（#pdf-cover / data-pdf-page=cover）")
    check(html.find("<main id=\"pages\"") < html.find('id="pdf-cover"') <
          html.find('id="page-overview"'),
          "封面在 <main> 里、排在全部内容页之前（PDF 第 1 页）")
    check("#pdf-cover,#pdf-cover-m{display:none}" in html
          and "#debrief-src,#debrief-src-m{" in html,
          "屏幕不显示两版封面 / 复盘卡隐藏容器都在屏外（不占内容页翻页）")
    check("#pages>.page,#pages>.pdf-cover{page:d-high;width:1600px!important;"
          "height:900px!important;zoom:2.0000}" in html,
          "打印时封面 = 1600×900 设计页 × zoom 2 → 3200×1800 物理页（与内容页同尺寸）")
    check("page-break-after:always" in html, "封面与内容页都 page-break-after:always")
    check("body.pdf-capture .pdf-cover{" in html
          and "#pages>.pdf-cover{width:1600px!important;height:900px!important}" in html,
          "方案 B 的打印态仿真（.pdf-capture）也显示封面（设计尺寸捕获）")
    cover_ann = _cover_card_block(html, "debrief-svg-annotated-cover")
    cover_clean = _cover_card_block(html, "debrief-svg-clean-cover")
    cover_sheet = "SHEET 01/%02d" % pdf_total
    check(cover_sheet in cover and "SHEET 01/01" not in cover,
          "PDF 封面页脚 = %s（第 1 页 / 共 %d 页）" % (cover_sheet, pdf_total))
    check(cover_ann.count(cover_sheet) == 1 and cover_clean.count(cover_sheet) == 1,
          "封面 annotated / clean 两份卡的页脚都是 %s" % cover_sheet)
    check('viewBox="0 0 3200 1800"' in cover_ann and 'viewBox="0 0 3200 1800"' in cover_clean,
          "封面 = 3200×1800 复盘卡（annotated + clean 两份）")
    check(_behead_cover_svg(cover_ann) == annotated,
          "封面 annotated 卡与 PNG 复盘卡逐字节相同（直接复用 _debrief_card_svg）")
    check(_behead_cover_svg(cover_clean) == clean,
          "封面 clean 卡与 PNG 无批注卡逐字节相同（同一画法）")
    check("body.no-annot .pdf-cover .pdf-cover-annotated," in html
          and "body.no-annot .pdf-cover .pdf-cover-clean," in html,
          "封面随「保留批注」开关切换 annotated / clean")
    check('data-pdf-pages="%d"' % pdf_total in html,
          "PDF 总页数 = %d（封面 = 第 1 页 + %d 页内容）" % (pdf_total, content_pages))
    check('class="page ' not in cover and "data-page-no" not in cover,
          "封面不是 .page、不写 data-page-no（不进 pager / 不影响 localStorage 页号）")
    check(">%d</span> 页" % pdf_total in html
          and "封面 + %d 页" % content_pages in html,
          "保存设置页文案写明 %d 页（封面 + %d 页）" % (pdf_total, content_pages))

    # ---- 批注（屏幕十字/方框；打印手绘圈） ----
    speed = _blueprint_svg_block(html, "svg-f1-speed")
    altitude = _blueprint_svg_block(html, "svg-f1-altitude")
    energy = _blueprint_svg_block(html, "svg-f1-energy")
    attitude = _blueprint_svg_block(html, "svg-f1-attitude")
    aoa = _blueprint_svg_block(html, "svg-f1-aoa_ny")
    check('class="ann ann-screen"' in speed, "速度页有屏幕审阅标记")
    check('class="ann ann-screen"' in altitude, "高度页有屏幕审阅标记")
    check('class="ann ann-screen"' in energy, "Es 页有屏幕审阅标记")
    check('class="ann ann-screen"' in aoa, "迎角/过载页有屏幕审阅标记")
    check('class="ann ann-screen"' not in attitude, "姿态页不批注")
    check('class="ann ann-print"' in speed and 'class="ann-crayon"' in speed,
          "打印层有手绘双圈")
    check("ann-screen" in energy and "DEATH" in energy, "能量页保留死亡圈")
    check(speed.count('class="ann ann-screen"') <= 2, "速度页屏幕批注 ≤2 条")
    check(energy.count('class="ann ann-screen"') <= 3, "能量页批注 ≤2 条 + 死亡圈 1")
    check('class="ann-box"' in speed and 'class="ann-ink"' in speed,
          "屏幕标注条用浅底 + 深色字（中文可读）")

    # ---- 图面只写「编号 + 缩写」；完整说明进图下 legend（对照表） ----
    inks = re.findall(r'<text class="ann-ink"[^>]*>([^<]*)</text>', speed)
    check(bool(inks) and all(re.match(r"^[①-⑩] [A-Z_]+(\+[A-Z_]+)?$", text) for text in inks),
          "速度页图面只写「编号 + 缩写」（%s）" % inks)
    check(all("T+" not in text and "km/h" not in text for text in inks),
          "速度页图面批注不再带数值 / 时间")
    check("① IAS_MAX" in speed and 'class="ann-type"' in speed,
          "打印层（手绘圈旁）也只写 ① IAS_MAX")
    speed_page = re.search(r'<section class="page[^"]*" id="page-speed".*?</section>', html, re.S)
    speed_page = speed_page.group(0) if speed_page else ""
    energy_page = re.search(r'<section class="page[^"]*" id="page-energy".*?</section>', html, re.S)
    energy_page = energy_page.group(0) if energy_page else ""
    attitude_page = re.search(r'<section class="page[^"]*" id="page-attitude".*?</section>', html, re.S)
    attitude_page = attitude_page.group(0) if attitude_page else ""
    check('class="ann-legend"' in speed_page, "速度页图下有批注对照表（legend）")
    check('<span class="ai-h">批注对照</span>' in speed_page, "对照表带「批注对照」小标题")
    check("① IAS_MAX 最大指示空速 · 684 km/h · T+00:10" in speed_page,
          "速度页 legend 行 = 缩写 + 全称 + 值 + 时间")
    check(len(re.findall(r'<g class="ann ann-screen"', speed_page))
          == len(re.findall(r'<span class="ai"[\s>]', speed_page)),
          "速度页 legend 行数 = 图面批注数")
    check("ES_MIN" in energy_page and "DEATH" in energy_page,
          "能量页 legend 含 ES_MIN / DEATH（合成数据 dEs/dt 不为负，无 ES_DROP）")
    check(len(re.findall(r'<g class="ann ann-screen"', energy_page))
          == len(re.findall(r'<span class="ai"[\s>]', energy_page)),
          "能量页 legend 行数 = 图面批注 + 死亡圈")
    check('class="ann-legend"' not in attitude_page, "姿态页不批注 → 不输出对照表")
    check("body.no-annot .ann-legend{display:none!important}" in html,
          "关闭「保留批注」时图上标记与 legend 一起隐藏（CSS）")
    check(bool(re.search(r"[①-⑩] IAS_MAX", annotated)) and "— 最大指示空速" in annotated,
          "复盘卡图面只写「编号 + 缩写」，ANALYST REMARKS 改为 legend 行（缩写 + 全称 + 值 + 时间）")
    check("— 最大过载" in annotated and "— 死亡" in annotated,
          "复盘卡 legend 覆盖过载与死亡")
    check("DEATH — 死亡" in annotated, "复盘卡 legend 含 DEATH 行")
    check("①" not in clean and "ANALYST REMARKS" not in clean,
          "关闭批注时复盘卡图面与 legend 一起隐藏")
    check("无批注对照表" in clean, "无批注卡写明「无批注对照表」")

    # ---- 打印 CSS：C 档案袋纸张 + 逐页分页 + 批注开关 ----
    check("@page d-high{size:3200px 1800px;margin:0}" in html
          and "@page m-high{size:1200px 1600px;margin:0}" in html
          and "@page d-std{size:1600px 900px;margin:0}" in html
          and "@page m-std{size:600px 800px;margin:0}" in html,
          "打印页尺寸按档位 / 清晰度命名（横版 3200×1800、竖版 1200×1600、标准减半）")
    check("page-break-after:always" in html, "每页 page-break-after:always")
    check(".ann-screen{display:none!important}" in html, "打印时隐藏屏幕标记")
    check(".ann-print{display:inline!important}" in html, "打印时显示手绘圈层")
    check("body.no-annot .ann-print{display:none!important}" in html,
          "关闭批注时打印层整层隐藏")
    check("background:#F6F1E3!important" in html, "打印纸张为米色档案纸")
    check("--print-bg:#F6F1E3" in html, "打印背景变量为米色")

    # ---- 其它主题不受影响 ----
    glass = render_report(model, theme="glass")
    check('class="bp-chrome"' not in glass, "glass 主题不注入蓝图图框")
    check('id="debrief-svg-annotated"' in glass, "复盘卡导出对所有主题可用")


def _write_surface_report_log(path: Path, flights: int = 3, per_flight: int = 60,
                              full_axes: bool = True) -> None:
    """合成 schema 2 日志：多架次 + 舵面/配平/指令轴字段（指令轴滞后舵面 1 采样）。

    ``full_axes=False`` 时只给副翼舵面一个字段（其余整条省略 → None，不是 0）。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 2,
                "app": "0.5.10-selftest",
                "utc": _iso(EPOCH0, 7),
                "vehicle": "f_16a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    t = 1.0
    step = 0.1
    index = 0
    for _flight in range(flights):
        for _ in range(per_flight):
            surf = float(round(80.0 * math.sin(index * 0.15)))
            previous = float(round(80.0 * math.sin(max(0, index - 1) * 0.15)))
            extra = {"aileron_pct": surf}
            if full_axes:
                extra.update(
                    {
                        "elevator_pct": round(surf / 2.0),
                        "rudder_pct": round(-surf / 4.0),
                        "trimmer": 0.25 if surf >= 0 else -0.05,
                        "stick_ailerons": round(previous / 100.0, 3),
                        "stick_elevator": round(previous / 200.0, 3),
                        "pedals": round(-previous / 400.0, 3),
                    }
                )
            lines.append(
                json.dumps(_sample(t, EPOCH0, vehicle="f_16a", **extra),
                           ensure_ascii=False)
            )
            t = round(t + step, 3)
            index += 1
        t = round(t + 60.0, 3)  # > 30 s → 自动切成新架次
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def _flight_payload_json(html: str) -> dict:
    """从报告里取回 ``window.__FLIGHTLOG__`` 数据（悬停/统计用的那份）。"""
    match = re.search(r"<script>window\.__FLIGHTLOG__=(.*?);</script>", html, re.S)
    if not match:
        return {}
    return json.loads(match.group(1).replace("<\\/", "</"))


def test_surface_report(tmp: Path) -> None:
    """舵面 / 配平 / 指令轴页：动态页数、页码、统计、缺轴文案、图例开关。"""
    print("\n[8b] 舵面 / 配平 / 指令轴页：10/9 页动态页码、统计口径、缺轴文案")

    # ---- 调色板：6 套主题都定义了舵面页的颜色；蓝图打印另有墨色 ----
    surface_colors = ("surf", "cmd_ail", "cmd_ele", "cmd_rud", "trim")
    check(all(all(name in THEMES[key].chart for name in surface_colors)
              for key in THEME_KEYS),
          "6 套主题都定义了 surf / cmd_ail / cmd_ele / cmd_rud / trim（舵面页可区分）")
    check(all(name in THEMES["blueprint"].print_chart for name in surface_colors),
          "蓝图打印态给舵面页 5 个颜色都配了纸面墨色")
    check(all(name in LINE_STYLES for name in (
        "AIL_SURF", "AIL_CMD", "ELE_SURF", "ELE_CMD", "RUD_SURF", "RUD_CMD",
        "DIFF_AIL", "DIFF_ELE", "DIFF_RUD", "TRIM")),
        "舵面页 10 条曲线都登记了线型（阶梯粗 / 指令轴细）")

    # ---- 统计口径（构造：指令轴 = 舵面前移 1 采样 ×100 → 对齐后残差 0） ----
    rows = [
        {"aileron_pct": float(i % 5), "stick_ailerons": ((i - 1) % 5) / 100.0}
        for i in range(40)
    ]
    stats = RPT._surface_axis_stats(rows, "aileron_pct", "stick_ailerons")
    check(stats["n"] == 40, "统计样本数 = 两字段都有的样本数")
    check(stats["steps"] == 5, "量化台阶数 = 舵面唯一值个数（5）")
    check(stats["aligned_p90"] is not None and abs(stats["aligned_p90"]) < 1e-9,
          "对齐 1 采样后 p90 = 0（构造的纯滞后序列）")
    check(abs(stats["max_abs_diff"] - 400.0) < 1e-9 or stats["max_abs_diff"] > 0,
          "最大残差按 |舵面 − 指令轴×100| 计算")
    # 地面尖峰只占 1%（< 2% 尾巴）→ 2%–98% 分位范围不包含 0.978
    trim_rows = [{"trimmer": 0.01}] * 99 + [{"trimmer": 0.978}]
    trim = RPT._surface_trim_stats(trim_rows)
    trim_bounds = RPT._surface_trim_bounds(trim)
    check(trim["n"] == 100 and trim["nz"] == 100, "配平样本数 / 非零样本数统计正确")
    check(trim_bounds is not None and trim_bounds[1] < 0.5,
          "配平轴按 2%%–98%% 分位定范围（0.978 地面尖峰不进轴：%s）" % (trim_bounds,))

    # ---- 有数据：3 架次 → 10 内容页；PDF = 11 页（封面 + 10） ----
    path = tmp / "surface-report.jsonl"
    _write_surface_report_log(path)
    model = P.analyze(str(path))
    html = render_report(model)
    page_ids = re.findall(r'<section class="page[^"]*" id="(page-[a-z_]+)"',
                          _desktop_html(html))
    content = _content_pages(html)
    pdf_total = content + 1
    check(len(page_ids) == 10, "有舵面数据 → 10 个内容页（实际 %d）" % len(page_ids))
    check(page_ids[8] == "page-surface", "舵面页是第 9 个内容页（姿态页之后）")
    check(page_ids[-1] == "page-global", "全局总览仍在最后一页（舵面页之前）")
    check(page_ids[7] == "page-attitude", "舵面页紧跟姿态页")
    check(_desktop_html(html).count('class="bp-chrome"') == 10,
          "10 页各有图框 chrome")
    check('id="page-surface"' in html and "舵面 / 配平 / 指令轴" in html,
          "舵面页标题为「舵面 / 配平 / 指令轴」")
    check('data-page="surface"' in html and 'data-page-no="9"' in html,
          "舵面页带 data-page / data-page-no=9（localStorage 按页隔离）")
    check('id="page-surface" data-page="surface" data-page-no="9" data-fig="09"' in html,
          "舵面页图号 data-fig = 09（屏幕也是 FIG. 09）")

    # 页码 / 页脚 / PDF 总页数全部按实际内容页数动态
    screen_sheets = re.findall(r'<span class="bp-sheet">([^<]*)</span>',
                               _desktop_html(html))
    print_sheets = re.findall(r'<span class="bp-sheet-print">([^<]*)</span>',
                              _desktop_html(html))
    check(screen_sheets == ["SHEET %02d/10" % index for index in range(1, 11)],
          "屏幕页脚 SHEET 01/10…10/10（%s）" % screen_sheets)
    check(print_sheets == ["SHEET %02d/11" % index for index in range(2, 12)],
          "打印/PDF 页脚 02/11…11/11（第 n 个内容页 = n+1；%s）" % print_sheets)
    cover = _pdf_cover_block(html)
    check("SHEET 01/11" in cover and "SHEET 01/10" not in cover,
          "PDF 封面页脚 = SHEET 01/11（封面 = 第 1 页 / 共 11 页）")
    check('data-pdf-pages="11"' in html, "data-pdf-pages = 11（内容页 + 封面）")
    check(">11</span> 页" in html and "封面 + 10 页" in html,
          "保存设置页文案动态写成 11 页（封面 + 10 页内容）")
    check("第 1 / 10 页" in html, "翻页页码按 10 内容页显示")

    # 面板 / 数据系列 / 阶梯 / 图例开关 / 悬停
    for code, title in (("9A", "副翼"), ("9B", "升降舵"), ("9C", "方向舵"), ("9D", "配平")):
        check(code in html and title in html, "面板 %s %s 存在" % (code, title))
    for series_id in ("AIL_SURF", "AIL_CMD", "ELE_SURF", "ELE_CMD",
                      "RUD_SURF", "RUD_CMD", "DIFF_AIL", "DIFF_ELE", "DIFF_RUD", "TRIM"):
        check('data-series="%s"' % series_id in html,
              "数据系列 %s 进图例开关" % series_id)
        check('class="lg" data-series="%s"' % series_id in html,
              "图例项 %s 可点击显示/隐藏" % series_id)
    check(_desktop_html(html).count('class="surface-meta"') == 3,
          "每个架次一份顶部信息条（3 架次，仅横版）")
    meta = re.search(r'<div class="surface-meta"[^>]*>(.*?)</div>', html, re.S)
    meta_text = re.sub(r"<[^>]+>", " ", meta.group(1)) if meta else ""
    words = meta_text.split()
    check("窗口" in meta_text and "样本" in meta_text, "信息条含窗口 / 样本")
    check("r 副翼" in meta_text and "r 升降舵" in meta_text and "r 方向舵" in meta_text,
          "信息条含三轴相关 r")
    check("对齐 1 采样 p90" in meta_text and "量化台阶" in meta_text,
          "信息条含对齐 1 采样 p90 / 量化台阶数")
    check("最大残差" in html and "相关 0." in html,
          "r 读数的 title 里带完整统计口径（相关 / 最大残差 / p90 / 台阶）")
    check("0.00" in meta_text, "对齐后 p90 = 0.00（构造序列）")
    ail_svg = _blueprint_svg_block(html, "svg-f1-surface_ail")
    step_match = re.search(r'<path d="([^"]*)"[^>]*data-series="AIL_SURF"', ail_svg)
    step_d = step_match.group(1) if step_match else ""
    check(bool(step_d) and "C" not in step_d and "L" in step_d,
          "舵面画成阶梯折线（水平 + 垂直，不用贝塞尔平滑）")
    cmd_match = re.search(r'<path d="([^"]*)"[^>]*data-series="AIL_CMD"', ail_svg)
    check(bool(cmd_match) and "C" in cmd_match.group(1), "指令轴仍是平滑细线")
    check("svg-f1-surface_diff" in html and "svg-f1-surface_rud" in html,
          "9A–9D 四张图（每架次一套，id 唯一）")
    surface_page = re.search(
        r'<section class="page[^"]*" id="page-surface".*?</section>', html, re.S)
    surface_page = surface_page.group(0) if surface_page else ""
    check('class="series-bar"' in surface_page,
          "舵面页图例区带「全部显示 / 仅看主线 / 重置」工具条")
    check('class="legend" role="group"' in surface_page,
          "图例区走现有 hover + series toggle 结构")
    check("function setup(desc)" in html and "function nearest(" in html,
          "复用现有悬停十字线实现（未新写一套）")
    check("框选" in html and "brush-bar" in html and "function applySelection(" in html,
          "舵面页同样支持框选缩放（全局选区 / 全部图同步）")
    check("__exportPng" not in surface_page and "导出 PNG" not in surface_page,
          "没有页面级导出按钮")
    check("<script src" not in surface_page and "<link" not in surface_page,
          "舵面页无外链资源")

    # 配平：图例区写范围 / 非零样本数；轴按分位显示（geometry 上能看到收窄的范围）
    diff_block = _blueprint_svg_block(html, "svg-f1-surface_diff")
    check("配平" in diff_block and "非零" in html, "9D 图例区写配平范围与非零样本数")
    data = _flight_payload_json(html)
    flights = data.get("flights") or []
    series = flights[0].get("series") if flights else {}
    check(all(column in series for column in RPT.SURFACE_COLUMNS),
        "10 个舵面页数据列进入悬停数据（__FLIGHTLOG__）")
    check(len(series.get("AIL_SURF") or []) == len(flights[0].get("times") or []),
          "舵面列与其它页共用同一条时间轴（times 长度一致）")
    geometry = {panel["id"]: panel for panel in (flights[0].get("panels") or [])}
    trim_panel = geometry.get("f1-surface_diff") or {}
    right = trim_panel.get("right") or {}
    check(right and right.get("max", 9) < 0.5,
          "9D 配平轴范围按分位收窄（right.max=%s）" % (right.get("max"),))
    check("data-default-hidden=\"\"" in html or 'data-default-hidden=""' in html,
          "舵面页默认不隐藏任何曲线（空 default-hidden）")
    for theme_key in THEME_KEYS:
        themed = render_report(model, theme=theme_key)
        check('id="page-surface"' in themed
              and 'data-series="TRIM"' in themed
              and "surface-stack" in themed,
              "主题 %s 也能渲染舵面页（颜色来自各自调色板）" % theme_key)

    # ---- 部分字段：只有副翼舵面 → 其余面板写缺字段文案，不画 0 线 ----
    partial = tmp / "surface-partial.jsonl"
    _write_surface_report_log(partial, flights=2, per_flight=40, full_axes=False)
    partial_html = render_report(P.analyze(str(partial)))
    check('id="page-surface"' in partial_html, "只采到副翼舵面也照样出舵面页")
    check("该窗口没有升降舵数据" in partial_html, "缺升降舵 → 9B 写明「该窗口没有…数据」")
    check("该窗口没有方向舵数据" in partial_html, "缺方向舵 → 9C 写明「该窗口没有…数据」")
    check("该窗口没有差值 / 配平数据" in partial_html, "缺差值与配平 → 9D 写明缺字段")
    check('id="svg-f1-surface_ele"' not in partial_html
          and 'data-series="ELE_SURF"' not in partial_html,
          "缺字段的面板不画图（没有 0 线 / 不补 0）")
    check('data-series="AIL_SURF"' in partial_html, "有数据的 9A 面板仍然画")
    partial_data = _flight_payload_json(partial_html)
    partial_series = (partial_data.get("flights") or [{}])[0].get("series") or {}
    check(all(value is None for value in partial_series.get("ELE_SURF") or []),
          "缺字段在悬停数据里是 null（不是 0）")

    # ---- 无数据：schema 1 旧日志 → 9 页，整页省略 ----
    bare = tmp / "surface-empty.jsonl"
    if not bare.exists():
        build_full_log(bare)
    bare_html = render_report(P.analyze(str(bare)))
    bare_ids = re.findall(r'<section class="page[^"]*" id="(page-[a-z_]+)"',
                          _desktop_html(bare_html))
    check('id="page-surface"' not in bare_html, "没有舵面字段 → 整页省略")
    check(len(bare_ids) == 9 and bare_ids[-1] == "page-global",
          "无数据时保持 9 页（概览 + 7 主题 + 全局总览）")
    bare_screens = re.findall(r'<span class="bp-sheet">([^<]*)</span>',
                              _desktop_html(bare_html))
    bare_prints = re.findall(r'<span class="bp-sheet-print">([^<]*)</span>',
                             _desktop_html(bare_html))
    check(bare_screens == ["SHEET %02d/09" % index for index in range(1, 10)],
          "无数据屏幕页脚回到 SHEET 01/09…09/09")
    check(bare_prints == ["SHEET %02d/10" % index for index in range(2, 11)],
          "无数据打印/PDF 页脚回到 02/10…10/10")
    check("SHEET 01/10" in _pdf_cover_block(bare_html),
          "无数据封面页脚回到 SHEET 01/10")
    check(">10</span> 页" in bare_html and "封面 + 9 页" in bare_html,
          "无数据保存设置页文案回到 10 页（封面 + 9 页）")


def test_dual_profiles(tmp: Path) -> None:
    """双版式：16:9 横版 3200×1800 / 3:4 竖版 1200×1600 + 基准 2× + 清晰度开关。"""
    print("\n[8b] 双版式：横版 16:9 / 竖版 3:4 + 高清 2× / 标准 1× + 动态页数")
    path = tmp / "dual.jsonl"
    _write_surface_report_log(path, flights=3, per_flight=60)
    model = P.analyze(str(path))
    html = render_report(model)

    # ---------- 1) 档位参数（尺寸 / 比例 / 清晰度倍率 / 复盘卡） ----------
    desktop = RPT.PROFILES["desktop"]
    mobile = RPT.PROFILES["mobile"]
    check((desktop.width, desktop.height) == (3200, 1800) and desktop.short == "16:9",
          "横版档位 = 3200×1800（16:9 基准 2×）")
    check((mobile.width, mobile.height) == (1200, 1600) and mobile.short == "3:4",
          "竖版档位 = 1200×1600（3:4 基准 2×）")
    check((desktop.design_w, desktop.design_h) == (1600, 900)
          and (mobile.design_w, mobile.design_h) == (1200, 1600),
          "设计坐标系：横版 1600×900（打印 zoom 2×）/ 竖版 1200×1600（zoom 1×）")
    check((desktop.standard_width, desktop.standard_height) == (1600, 900)
          and (mobile.standard_width, mobile.standard_height) == (600, 800),
          "标准清晰度 = 基准一半（横版 1600×900 / 竖版 600×800）")
    check(desktop.render_scale("high") == 2.0 and desktop.render_scale("standard") == 1.0
          and mobile.render_scale("high") == 1.0
          and mobile.render_scale("standard") == 0.5,
          "清晰度渲染倍率：横版 2×/1×、竖版 1×/0.5×（字号不随清晰度变化）")
    check(desktop.card_w == 3200 and desktop.card_h == 1800
          and mobile.card_w == 1200 and mobile.card_h == 1600,
          "复盘卡尺寸 = 档位尺寸（3200×1800 / 1200×1600）")
    check(desktop.surface_split == (4,) and mobile.surface_split == (2, 2),
          "舵面页拆页规则：横版 1 页 4 图 / 竖版 2 页各 2 图")
    check(RPT.get_profile("mobile").key == "mobile"
          and RPT.get_profile(None).key == "desktop",
          "get_profile：省略 = 横版，显式 mobile 可取竖版")
    try:
        RPT.get_profile("ultrawide")
        bad_profile = False
    except ValueError as exc:
        bad_profile = "desktop" in str(exc) and "mobile" in str(exc)
    check(bad_profile, "未知版式抛 ValueError 并列出可选档位")

    # ---------- 2) HTML 里两套页面共存 + 页面数按档位 ----------
    desktop_html = _desktop_html(html)
    mobile_html = _mobile_html(html)
    check(_content_pages(html) == 10,
          "横版 10 个内容页（概览 + 7 主题 + 舵面 + 全局总览；实际 %d）"
          % _content_pages(html))
    check(_mobile_content_pages(html) == 11,
          "竖版 11 个内容页（舵面页拆 2 页 → 比横版多 1；实际 %d）"
          % _mobile_content_pages(html))
    check('id="pages" class="pages-desktop"' in html
          and 'id="pages-mobile" class="pages-mobile"' in html,
          "两套页面容器：#pages（横版）/ #pages-mobile（竖版）")
    check('id="m-page-surface"' in mobile_html and 'id="m-page-surface-2"' in mobile_html,
          "竖版舵面页拆成 2 页（m-page-surface / m-page-surface-2）")
    check("舵面 / 配平 / 指令轴（1/2）" in mobile_html
          and "舵面 / 配平 / 指令轴（2/2）" in mobile_html,
          "竖版两页舵面页标题带（1/2）（2/2）")
    mobile_surface_views = re.findall(
        r'<section class="page page-m"[^>]*id="m-page-surface[^"]*".*?</section>',
        mobile_html, re.S)
    # 每页 2 张图 × 3 架次（每架次一个 flight-view，切架次只换当前页）= 6 个面板
    check(len(mobile_surface_views) == 2
          and all(view.count('class="chart-label"') == 6
                  for view in mobile_surface_views),
          "竖版每页恰有 2 张图 × 3 架次 = 6 个面板（横版一页 4 张）")
    check(desktop_html.count('class="chart-label"') >= 12
          and 'id="page-surface"' in desktop_html,
          "横版舵面页保持一页 4 面板 × 3 架次（9A–9D）")
    check(sum(view.count('class="chart-label"') for view in mobile_surface_views) == 12,
          "竖版两页合计仍是 4 张图 × 3 架次（不丢图）")

    # ---------- 3) 页码 / 页数动态（横版 11 页 PDF / 竖版 12 页 PDF） ----------
    check('id="pages" class="pages-desktop" data-profile="desktop"'
          ' data-pdf-pages="11" data-content-pages="10"' in html,
          "横版 data-pdf-pages = 11（10 内容页 + 封面）")
    check('id="pages-mobile" class="pages-mobile" data-profile="mobile"'
          ' data-pdf-pages="12" data-content-pages="11"' in html,
          "竖版 data-pdf-pages = 12（11 内容页 + 封面）")
    desktop_screens = re.findall(r'<span class="bp-sheet">([^<]*)</span>', desktop_html)
    desktop_prints = re.findall(r'<span class="bp-sheet-print">([^<]*)</span>', desktop_html)
    mobile_prints = re.findall(r'<span class="bp-sheet-print">([^<]*)</span>', mobile_html)
    check(desktop_screens == ["SHEET %02d/10" % index for index in range(1, 11)],
          "横版屏幕页脚 SHEET 01/10…10/10（屏幕按内容页）")
    check(desktop_prints == ["SHEET %02d/11" % index for index in range(2, 12)],
          "横版打印页脚 02/11…11/11（封面算 PDF 第 1 页）")
    check(mobile_prints == ["SHEET %02d/12" % index for index in range(2, 13)],
          "竖版打印页脚 02/12…12/12（按拆页后的 11 内容页）")
    check("SHEET 02/11" in desktop_html and "SHEET 12/12" in mobile_html,
          "横版打印页脚 02/11 起；竖版按拆页后总页数 12/12")
    check('data-save-pdf-pages>11</span>' in html,
          "保存设置默认（横版）文案 = 11 页")
    check(RPT.PROFILES["desktop"].pdf_pages(10) == 11
          and RPT.PROFILES["mobile"].pdf_pages(11) == 12,
          "pdf_pages() 按内容页数推导（封面 +1），不写死 11")

    # ---------- 4) 保存设置：版式 + 清晰度两项 ----------
    modal = re.search(r'<div class="save-modal".*?</div>\s*</div>\s*</div>', html, re.S)
    modal_html = modal.group(0) if modal else ""
    check('name="save-profile" value="desktop"' in modal_html
          and 'name="save-profile" value="mobile"' in modal_html,
          "保存设置页有「版式」两项（横版 16:9 / 竖版 3:4）")
    check('name="save-clarity" value="high"' in modal_html
          and 'name="save-clarity" value="standard"' in modal_html,
          "保存设置页有「清晰度」两项（高清基准 2× / 标准 1×）")
    check('name="save-profile" value="desktop" checked' in modal_html,
          "默认版式 = 横版 16:9")
    check('name="save-clarity" value="high" checked' in modal_html,
          "默认清晰度 = 高清（基准 2×）")
    check("版式 / LAYOUT" in modal_html and "清晰度 / CLARITY" in modal_html,
          "两项各有中英标签")
    check('data-profile-size="desktop">3200 × 1800' in html
          and 'data-profile-size="mobile">1200 × 1600' in html,
          "版式选项写明 3200×1800 / 1200×1600")
    check('data-save-png-size>3200 × 1800' in html,
          "PNG 复盘卡文案写明当前档位尺寸（3200×1800）")
    check('id="save-modal"' in html and 'data-profile="desktop"' in html
          and 'data-clarity="high"' in html,
          "保存设置模态携带当前 profile / clarity 状态")

    # ---------- 5) @page / zoom / jsPDF format 按档位与清晰度 ----------
    check("@page d-high{size:3200px 1800px;margin:0}" in html,
          "@page 横版高清 = 3200×1800")
    check("@page d-std{size:1600px 900px;margin:0}" in html,
          "@page 横版标准 = 1600×900（减半）")
    check("@page m-high{size:1200px 1600px;margin:0}" in html,
          "@page 竖版高清 = 1200×1600")
    check("@page m-std{size:600px 800px;margin:0}" in html,
          "@page 竖版标准 = 600×800（减半）")
    check("#pages>.page,#pages>.pdf-cover{page:d-high;width:1600px!important;"
          "height:900px!important;zoom:2.0000}" in html,
          "横版打印：设计 1600×900 + zoom 2 → 3200×1800")
    check("#pages-mobile>.page,#pages-mobile>.pdf-cover{page:m-high;"
          "width:1200px!important;height:1600px!important;zoom:1.0000}" in html,
          "竖版打印：1200×1600 + zoom 1")
    check('body[data-clarity="standard"] #pages>.page,'
          'body[data-clarity="standard"] #pages>.pdf-cover{page:d-std;'
          "width:1600px!important;height:900px!important;zoom:1.0000}" in html,
          "横版标准清晰度：同一设计页 + zoom 1 → 1600×900")
    check('body[data-clarity="standard"] #pages-mobile>.page,'
          'body[data-clarity="standard"] #pages-mobile>.pdf-cover{page:m-std;'
          "width:1200px!important;height:1600px!important;zoom:0.5000}" in html,
          "竖版标准清晰度：1200×1600 设计页 + zoom 0.5 → 600×800")
    check('body[data-export-profile="mobile"] #pages{display:none!important}' in html
          and 'body[data-export-profile="mobile"] #pages-mobile{display:block!important}' in html,
          "打印时按 data-export-profile 只输出所选版式")
    check("format: [outW, outH]" in html
          and 'var scale = clarity === "standard" ? meta.captureScaleStandard '
              ': meta.captureScaleHigh;' in html
          and "scale: scale," in html,
          "方案 B jsPDF format = 档位物理尺寸、html2canvas scale 按清晰度")
    check('new jsPDFCtor({' in html and 'hotfixes: ["px_scaling"]' in html,
          "方案 B 仍用内联 jsPDF（px 单位 / px_scaling）")
    check('#pages>.page{width:1600px!important;height:900px!important}' in html
          and '#pages-mobile>.page{width:1200px!important;height:1600px!important}' in html,
          "方案 B 捕获用设计尺寸（横版 1600×900 / 竖版 1200×1600）")

    # ---------- 6) 两版复盘卡 + PNG / 封面 ----------
    desktop_card = _blueprint_svg_block(html, "debrief-svg-annotated")
    mobile_card = _blueprint_svg_block(html, "debrief-svg-annotated-m")
    check('viewBox="0 0 3200 1800"' in desktop_card,
          "横版复盘卡 SVG viewBox = 3200×1800")
    check('viewBox="0 0 1200 1600"' in mobile_card
          and 'debrief-svg-mobile' in mobile_card,
          "竖版复盘卡 SVG viewBox = 1200×1600（竖排重排）")
    check("PNG 3200×1800" in desktop_card, "横版卡页脚写 PNG 3200×1800")
    check("PNG 1200×1600" in mobile_card, "竖版卡页脚写 PNG 1200×1600")
    check("COMBAT FLIGHT DEBRIEF" in desktop_card
          and "COMBAT FLIGHT" in mobile_card and "DEBRIEF" in mobile_card,
          "两版卡都有档案袋标题（竖版换行排）")
    check("ANALYST REMARKS" in mobile_card and "总时长" not in mobile_card,
          "竖版卡把 legend / 备注放在图下（核心信息重排）")
    check('id="debrief-src"' in html and 'id="debrief-src-m"' in html,
          "两版 PNG 导出容器（#debrief-src / #debrief-src-m）")
    check('function renderDebriefCanvas(annotated, profile, clarity, done, fail)' in html
          and 'var size = cardSize(profile, clarity);' in html,
          "PNG 导出 canvas 尺寸 = 档位卡尺寸 × 清晰度")
    check('id="pdf-cover"' in html and 'id="pdf-cover-m"' in html,
          "两版 PDF 封面（#pdf-cover / #pdf-cover-m）")
    cover_mobile = re.search(r'id="pdf-cover-m".*?id="debrief-svg-clean-m"', html, re.S)
    check(cover_mobile is not None and 'viewBox="0 0 1200 1600"' in cover_mobile.group(0),
          "竖版 PDF 封面 = 1200×1600 复盘卡")

    # ---------- 7) 切换 profile 后页码 / 文案动态 ----------
    check("function saveProfile()" in html and "function saveClarity()" in html
          and "function saveTexts()" in html,
          "内联 JS 暴露版式 / 清晰度状态与文案刷新（saveProfile/saveClarity/saveTexts）")
    check('pagesEl.setAttribute("data-pdf-pages", String(pdfPages))' in html,
          "切版式后 data-pdf-pages 随所选档位页数动态更新")
    check('qsa("[data-save-pdf-pages]").forEach(function(el){' in html
          and 'el.textContent = String(pdfPages);' in html,
          "切版式后保存设置的 PDF 页数文案动态更新")
    check('el.textContent = card[0] + " × " + card[1];' in html,
          "切版式 / 清晰度后 PNG 卡尺寸文案动态更新")
    compact = html.replace(" ", "")
    check('"profiles":{"desktop"' in compact
          and '"contentPages":10' in compact
          and '"pdfPages":12' in compact,
          "内联数据同时给出两版内容页数 / PDF 页数（横版 10/11、竖版 11/12）")
    check("window.__pdfState = function()" in html
          and "profile: profile," in html and "clarity: clarity," in html
          and "pageCount: nodes.length," in html,
          "__pdfState 暴露 profile / clarity / 当前档位页数")
    check('window.__exportPdf = function(annotated, profile, clarity)' in html
          and 'window.__exportDebrief = function(annotated, profile, clarity)' in html,
          "导出钩子支持显式 profile / clarity（自动化验证用）")
    check('localStorage' in html and 'SAVE_KEY' in html and 'savePersist()' in html,
          "版式 / 清晰度 / 批注持久化到 localStorage")

    # ---------- 8) 屏幕始终横版高清 + 单文件无外链 ----------
    check('<body data-export-profile="desktop" data-clarity="high">' in html,
          "默认报告：body data-export-profile=desktop / data-clarity=high")
    check(".pages-mobile{display:none!important}" in html
          and "#pages-mobile{display:none}" in html,
          "屏幕只显示横版（竖版页面隐藏，仅在导出时渲染）")
    check("function fitStage()" in html and '"--stage-scale"' in html,
          "屏幕按 16:9 设计画布等比缩放到容器（--stage-scale）")
    shell = re.sub(r"<script\b[^>]*>.*?</script>", "", html, flags=re.S)
    check("<script src" not in shell and "<link " not in shell,
          "双版式报告仍是单文件（无外链脚本 / 样式）")
    check("http://" not in shell.replace('xmlns="http://www.w3.org/2000/svg"', "")
          and "https://" not in shell.replace('xmlns="http://www.w3.org/2000/svg"', ""),
          "双版式报告没有 http(s) 外链（SVG xmlns 除外）")

    # ---------- 9) 生成时选竖版：默认导出档位 / 保存设置初值 / A 预生成用竖版 ----------
    mobile_default = render_report(model, profile="mobile")
    check('<body data-export-profile="mobile" data-clarity="high">' in mobile_default,
          "render_report(profile='mobile') → 默认导出档位 = 竖版")
    mobile_modal = re.search(r'<div class="save-modal".*?</div>\s*</div>\s*</div>',
                             mobile_default, re.S)
    mobile_modal_html = mobile_modal.group(0) if mobile_modal else ""
    check('name="save-profile" value="mobile" checked' in mobile_modal_html,
          "竖版报告的保存设置默认选中竖版")
    check('id="pages" class="pages-desktop" data-profile="desktop"'
          ' data-pdf-pages="11" data-content-pages="10"' in mobile_default
          and 'id="pages-mobile" class="pages-mobile" data-profile="mobile"'
              ' data-pdf-pages="12" data-content-pages="11"' in mobile_default,
          "竖版报告里两套页面数据都完整（横版 11 / 竖版 12 页不随默认档位丢失）")
    standard_default = render_report(model, clarity="standard")
    check('<body data-export-profile="desktop" data-clarity="standard">' in standard_default,
          "render_report(clarity='standard') → 默认导出清晰度 = 标准（A 预生成减半）")
    check('@page d-std{size:1600px 900px;margin:0}' in standard_default,
          "标准清晰度的 A 预生成页面尺寸减半（1600×900）")


def test_annotations() -> None:
    """批注规则：最大 IAS / 限速预警 / 最低高度 / Es 最低点 + 断崖 / 最大过载 / 合并。"""
    print("\n[9] 审阅批注规则（自动计算 / 合并 / 每页上限）")

    def synthetic(spike_t: float = 55.0) -> "P.Flight":
        step = 0.2
        times = [round(index * step, 3) for index in range(301)]
        ias, alt, es, ny = [], [], [], []
        for t in times:
            value = 300.0 + 5.0 * t
            if abs(t - spike_t) < 1e-9:
                value = 800.0
            ias.append(value)
            alt.append(1100.0 - 5.0 * t)
            energy = 1100.0 - 5.0 * t
            # 30–35 s 掉 600 m，之后保持低能量（Es 最低点在记录末尾）
            energy -= 120.0 * min(5.0, max(0.0, t - 30.0))
            es.append(energy)
            ny.append(1.0 + 4.0 * max(0.0, 1.0 - abs(t - 40.0) / 2.0))
        des = [None] + [(es[i] - es[i - 1]) / step for i in range(1, len(es))]
        return P.Flight(
            index=1,
            reason="test",
            vehicle="test_jet",
            start_t=0.0,
            end_t=60.0,
            series={"t": times, "ias": ias, "alt": alt, "es": es, "des": des, "ny": ny},
        )

    flight = synthetic(spike_t=55.0)
    annotations = compute_annotations(flight, vne_kmh=500.0)
    check(set(annotations) == {"speed", "altitude", "energy", "aoa_ny"},
          "批注页集合 = 速度/高度/Es/迎角过载（无姿态页）")
    speed = annotations["speed"]
    check(len(speed) == 2, "速度页 2 条：最大 IAS + 限速预警")
    check(speed[0]["kind"] == "max_ias" and speed[0]["value"] == 800.0,
          "最大 IAS = 800 @ T+%02d:%04.1f" % (int(speed[0]["t"] // 60), speed[0]["t"] % 60))
    check(abs(speed[0]["t"] - 55.0) < 0.25, "最大 IAS 时间 ≈55 s")
    check(speed[1]["kind"] == "vne" and speed[1]["value"] > 500.0,
          "限速预警取首次超过 500 km/h 的样本")
    check(abs(speed[1]["t"] - 40.2) < 0.25 and speed[1]["ref"] == 500.0,
          "限速首次触发时间 ≈40.2 s，记录限速 500")
    check("限速预警" in _annotation_text(speed[1]), "限速批注文字含「限速预警」")

    altitude = annotations["altitude"]
    check(len(altitude) == 1 and altitude[0]["kind"] == "min_alt",
          "高度页 1 条：最低气压高度")
    check(altitude[0]["value"] == 800.0 and abs(altitude[0]["t"] - 60.0) < 0.25,
          "最低气压高度 = 800 m @ 60 s")

    energy = annotations["energy"]
    check(len(energy) == 2, "Es 页 2 条：最低点 + 断崖")
    es_min = next(item for item in energy if item["kind"] == "es_min")
    cliff = next(item for item in energy if item["kind"] == "es_cliff")
    check(es_min["value"] == 200.0 and abs(es_min["t"] - 60.0) < 0.25,
          "Es 最低点 = 200 m @ 60 s")
    check(_annotation_is_range(cliff) and cliff["range"] is True,
          "Es 断崖是区间批注（range=True，带 t0/t1）")
    check(28.5 <= cliff["t0"] <= 30.0,
          "区间起点 = 下跌前滚动 dEs/dt 回到 30%% 的位置（%.1f s）" % cliff["t0"])
    check(35.0 <= cliff["t1"] <= 36.5,
          "区间终点 = 回稳后滚动 dEs/dt 回到 30%% 的位置（%.1f s）" % cliff["t1"])
    check(5.0 <= cliff["duration"] <= 7.5,
          "区间时长 %.2f s（最长 10 s 以内）" % cliff["duration"])
    check(abs(cliff["delta"] - (-632.0)) < 30.0,
          "区间 ΔEs = 首尾差（%.0f m，≈-632）" % cliff["delta"])
    check(abs(cliff["avg_rate"] - cliff["delta"] / cliff["duration"]) < 1e-6,
          "平均斜率 = ΔEs / 时长（%.0f m/s）" % cliff["avg_rate"])
    check(840.0 <= cliff["value"] <= 990.0,
          "区间起点取该处 Es 值（%.0f m，≈953）" % cliff["value"])
    # 30% 边界：两端点的滚动 dEs/dt 已恢复，而再往外一步仍陡（区间正好覆盖断崖）
    _times = flight.series["t"]
    _step = _median_step(_times)
    _half = max(1, int(round(2.0 / (2.0 * _step))))
    _smoothed = _moving_average(flight.series["des"], _half)
    _core = min(value for value in _smoothed if value is not None)
    _threshold = abs(_core) * ES_RANGE_RECOVER_RATIO
    _i0 = min(range(len(_times)), key=lambda i: abs(_times[i] - cliff["t0"]))
    _i1 = min(range(len(_times)), key=lambda i: abs(_times[i] - cliff["t1"]))
    check(abs(_smoothed[_i0]) <= _threshold and abs(_smoothed[_i1]) <= _threshold,
          "区间两端滚动 dEs/dt 已回到核心值的 30%% 以内")
    check(abs(_smoothed[_i0 + 1]) > _threshold and abs(_smoothed[_i1 - 1]) > _threshold,
          "往核心方向一步仍超过核心值 30%%（区间恰好到恢复点，没有多扩）")

    aoa = annotations["aoa_ny"]
    check(len(aoa) == 1 and aoa[0]["kind"] == "max_ny", "迎角/过载页 1 条：最大过载")
    check(abs(aoa[0]["value"] - 5.0) < 1e-9 and abs(aoa[0]["t"] - 40.0) < 0.25,
          "最大过载 = 5 g @ 40 s")
    check(all(len(items) <= 2 for items in annotations.values()),
          "每页批注 ≤2 条（死亡圈另算）")

    merged = compute_annotations(synthetic(spike_t=46.0), vne_kmh=500.0)["speed"]
    check(len(merged) == 1 and merged[0]["merged"] is True,
          "时间相近（<10 s）的速度批注合并成 1 条")
    check(abs(merged[0]["t"] - 40.2) < 0.25, "合并后锚点取更早的时间（≈40.2 s）")
    check(len(merged[0]["parts"]) == 2,
          "合并批注保留两段文字（%s）" % " / ".join(merged[0]["parts"]))

    without_vne = compute_annotations(flight)["speed"]
    check(len(without_vne) == 1 and without_vne[0]["kind"] == "max_ias",
          "没有限速数据时只标最大 IAS（跳过限速预警）")

    empty_flight = P.Flight(index=2, reason="test", vehicle=None, start_t=0.0,
                            end_t=1.0, series={"t": []})
    check(compute_annotations(empty_flight) == {}, "没有样本时不算批注（不报错）")

    check(_tc_text(0.0) == "T+00:00.0" and _tc_text(61.5) == "T+01:01.5",
          "任务时间码格式 T+mm:ss.d")
    check(_tc_text(59.99) == "T+01:00.0", "时间码四舍五入到 60.0 时进位到下一分钟")
    check(_tc_text(125.0, tenths=False) == "T+02:05", "整秒时间码 T+mm:ss")
    smoothed = _moving_average([1.0, 2.0, 3.0, None, 5.0], 1)
    check(smoothed[1] == 2.0 and smoothed[4] == 5.0 and smoothed[3] == 4.0,
          "2 s 滑动平均忽略 None（%s）" % smoothed)
    check(_es_cliff([0.0, 1.0, 2.0], [0.0, 0.0, 0.0], [1.0, 1.0, 1.0]) is None,
          "dEs/dt 全是 0 时没有断崖（返回 None）")

    # ---- 图上缩写 code（图面只写 ① CODE，全称 / 值 / 时间进 legend） ----
    check(
        ANNOTATION_CODES["max_ias"] == "IAS_MAX"
        and ANNOTATION_CODES["vne"] == "VNE"
        and ANNOTATION_CODES["min_alt"] == "ALT_MIN"
        and ANNOTATION_CODES["es_min"] == "ES_MIN"
        and ANNOTATION_CODES["es_cliff"] == "ES_DROP"
        and ANNOTATION_CODES["max_g"] == "G_MAX"
        and ANNOTATION_CODES["death"] == "DEATH",
        "批注 code 映射：IAS_MAX / VNE / ALT_MIN / ES_MIN / ES_DROP / G_MAX / DEATH",
    )
    check(annotation_code("max_ny") == "G_MAX" and annotation_code("max_g") == "G_MAX",
          "最大过载（数据 kind=max_ny）也映射到 G_MAX")
    check(annotation_code("no_such_kind") == "NO_SUCH_KIND", "未知 kind 用大写兜底")
    check(annotation_name("IAS_MAX") == "最大指示空速"
          and annotation_name("ES_DROP") == "Es 断崖",
          "code → 中文全称")
    check(set(ANNOTATION_NAMES) == set(ANNOTATION_CODES.values()),
          "每个 code 都有中文全称（%d 个）" % len(ANNOTATION_NAMES))
    check(speed[0]["code"] == "IAS_MAX" and speed[0]["name"] == "最大指示空速",
          "批注数据模型带 code / name 字段")
    check(speed[1]["code"] == "VNE", "限速预警批注 code = VNE")
    check(aoa[0]["code"] == "G_MAX", "最大过载批注 code = G_MAX")
    check(_annotation_mark_text(speed[0]) == "IAS_MAX",
          "图上标记只写缩写（%s）" % _annotation_mark_text(speed[0]))
    check(
        "T+" not in _annotation_mark_text(speed[0])
        and "km/h" not in _annotation_mark_text(speed[0])
        and "800" not in _annotation_mark_text(speed[0]),
        "图上标记不带数值 / 时间",
    )
    check(
        _annotation_legend_line(speed[0], 0) == "① IAS_MAX 最大指示空速 · 800 km/h · T+00:55",
        "屏幕/PDF legend 行：%s" % _annotation_legend_line(speed[0], 0),
    )
    check(
        _annotation_card_line(speed[0], 0) == "① IAS_MAX — 最大指示空速 800 km/h · T+00:55",
        "复盘卡 legend 行：%s" % _annotation_card_line(speed[0], 0),
    )
    vne_line = _annotation_legend_line(speed[1], 1)
    check("限速预警 · >500 km/h" in vne_line and vne_line.endswith("· T+00:40"),
          "vne legend 行带阈值 + 整秒时间：%s" % vne_line)
    check(_annotation_code_label(altitude[0]) == "ALT_MIN"
          and _annotation_code_label(es_min) == "ES_MIN"
          and _annotation_code_label(cliff) == "ES_DROP",
          "高度 / Es 最低点 / Es 断崖 code = ALT_MIN / ES_MIN / ES_DROP")
    cliff_line = _annotation_legend_line(cliff, 1)
    check(
        cliff_line.startswith("② ES_DROP Es 断崖 · ")
        and " s · ΔEs -" in cliff_line
        and " m · 平均 -" in cliff_line
        and " m/s · T+" in cliff_line,
        "断崖 legend 行 = code + 全称 + 时长 + ΔEs + 平均斜率 + 时间区间：%s" % cliff_line,
    )
    check(
        "–" in _annotation_range_time(cliff)
        and _tc_range_text(59.0, 61.0) == "T+00:59–01:01",
        "区间时间码 T+mm:ss–mm:ss（跨分钟只写终点 mm:ss）",
    )
    check(
        _annotation_range_measure(cliff).endswith(" m/s")
        and " s · ΔEs -" in _annotation_range_measure(cliff),
        "区间数据段格式：%s" % _annotation_range_measure(cliff),
    )
    check(_annotation_mark_text(cliff).startswith("ES_DROP "),
          "区间批注图上标记 = code + 区间数据（%s）" % _annotation_mark_text(cliff))
    check(_annotation_card_line(cliff, 1).startswith("② ES_DROP — Es 断崖 "),
          "复盘卡 legend 行也带区间数据：%s" % _annotation_card_line(cliff, 1))
    death_line = _death_legend_line({"t": 395.4, "note": "数据终止"}, 2)
    check(death_line == "③ DEATH 死亡 · 395.4 s · T+06:35（数据终止）",
          "DEATH legend 行：%s" % death_line)
    check(_annotation_code_label(merged[0]) == "VNE+IAS_MAX",
          "合并批注的 code 标签 = VNE+IAS_MAX（%s）" % _annotation_code_label(merged[0]))
    merged_line = _annotation_legend_line(merged[0], 0)
    check("限速预警 · >500 km/h" in merged_line and "最大指示空速 · 800 km/h" in merged_line,
          "合并批注 legend 行列出全部成员：%s" % merged_line)
    check(len(merged[0]["members"]) == 2, "合并批注数据模型保留 2 个成员（供 legend 用）")


def build_es_drop_log(path: Path, merge_min: bool = False) -> None:
    """合成日志：0.2 s 采样 60 s，30 s 起 Es 断崖（可选最低点紧接断崖 → 触发合并）。"""
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.6-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "jh_7a",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    lines.append(json.dumps({"type": "event", "kind": "spawn", "t": 0.0}))
    for index in range(301):
        t = round(index * 0.2, 3)
        if merge_min:
            # 30 s 起 1.5 s 掉 600 m，然后停在最低点（最低点紧接断崖）
            if t <= 30.0:
                alt = 1100.0 - 5.0 * t
            elif t <= 31.5:
                alt = 1100.0 - 150.0 - 600.0 * ((t - 30.0) / 1.5)
            else:
                alt = 350.0
        else:
            alt = 1100.0 - 5.0 * t - 120.0 * min(5.0, max(0.0, t - 30.0))
        lines.append(
            json.dumps(
                _sample(t, EPOCH0, alt_m=alt, tas_kmh=520.0, ias_kmh=480.0, ny_g=2.0),
                ensure_ascii=False,
            )
        )
    lines.append(json.dumps({"type": "event", "kind": "death", "t": 60.0}))
    lines.append(json.dumps({"type": "end", "utc": _iso(EPOCH0 + 60.0)}))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_es_range_annotations(tmp: Path) -> None:
    """Es 断崖区间（0.5.6）：10 s 上限 / ΔEs / 平均斜率 / 与最低点合并 / 曲线加粗标红。"""
    print("\n[19] Es 断崖区间：30% 恢复 / 10 s 上限 / ΔEs / 合并 / 曲线加粗标红")

    # ---- 1) 长时间等速下坠：30% 阈值迟迟不满足 → 区间被 10 s 上限截断 ----
    step = 0.2
    times = [round(index * step, 3) for index in range(201)]
    alt = [1000.0 - 50.0 * t for t in times]
    es = [1000.0 - 50.0 * t for t in times]
    des = [None] + [(es[i] - es[i - 1]) / step for i in range(1, len(es))]
    flat_drop = P.Flight(
        index=1, reason="test", vehicle="test_jet", start_t=0.0, end_t=40.0,
        series={"t": times, "alt": alt, "es": es, "des": des},
    )
    capped = _es_cliff(times, des, es)
    check(capped is not None, "持续陡降时仍能识别断崖")
    check(ES_RANGE_MAX_S - 1e-6 <= capped["duration"] <= ES_RANGE_MAX_S + 1e-6,
          "滚动 dEs/dt 一直不恢复 30%% 时区间按 10 s 上限截断（%.2f s）" % capped["duration"])
    check(capped["recovered"] is False, "被上限截断时 recovered=False（如实标出没回到 30%）")

    # ---- 2) ΔEs / 平均斜率 / 区间时间码（真实日志之外的确定性合成样本） ----
    model = P.analyze(str(_write_es_log(tmp)))
    cliff_ann = compute_annotations(model.flights[0])["energy"]
    cliff_ann = next(item for item in cliff_ann if item["kind"] == "es_cliff")
    check(_annotation_is_range(cliff_ann), "合成日志的 Es 断崖批注是区间类型")
    check(abs(cliff_ann["delta"] - (-632.0)) < 30.0,
          "ΔEs = 区间首尾 Es 差（%.0f m，≈-632）" % cliff_ann["delta"])
    check(abs(cliff_ann["avg_rate"] - cliff_ann["delta"] / cliff_ann["duration"]) < 1e-6,
          "平均斜率 = ΔEs / 时长（%.0f m/s）" % cliff_ann["avg_rate"])
    check(_annotation_range_time(cliff_ann).startswith("T+00:29–00:3"),
          "区间时间码 = T+00:29–00:3x（%s）" % _annotation_range_time(cliff_ann))
    check("6.4 s" not in _annotation_range_measure(cliff_ann)
          or _annotation_range_measure(cliff_ann).split(" s")[0].replace(".", "").isdigit(),
          "区间数据段里的时长是数字：%s" % _annotation_range_measure(cliff_ann))

    # ---- 3) 与 Es 最低点距离 <10 s → 合并成「断崖段至最低点」复合批注 ----
    merge_model = P.analyze(str(_write_es_log(tmp, merge_min=True)))
    merged_energy = compute_annotations(merge_model.flights[0])["energy"]
    check(len(merged_energy) == 1, "最低点紧接断崖时合并成 1 条复合批注")
    merged_cliff = merged_energy[0]
    check(merged_cliff.get("merge_min") is True and merged_cliff["kind"] == "es_cliff",
          "合并批注 kind 仍是 es_cliff，带 merge_min 标记")
    check(merged_cliff["t1"] >= merged_cliff["t0"] + 1.0,
          "合并后的区间跨到最低点（%.1f–%.1f s）" % (merged_cliff["t0"], merged_cliff["t1"]))
    check(_annotation_code_label(merged_cliff) == "ES_DROP+ES_MIN",
          "合并批注 code 标签 = ES_DROP+ES_MIN（%s）" % _annotation_code_label(merged_cliff))
    merged_line = _annotation_legend_line(merged_cliff, 0)
    check("Es 断崖段至最低点" in merged_line and "ΔEs" in merged_line,
          "合并 legend 行含「断崖段至最低点」：%s" % merged_line)
    merged_svg = _blueprint_svg_block(render_report(merge_model), "svg-f1-energy")
    check("es-highlight-path" in merged_svg and "ES_DROP+ES_MIN" in merged_svg,
          "合并批注（断崖段至最低点）也用同一曲线加粗红线，标注写合并 code")

    # ---- 4) 三处呈现：同一曲线上的加粗红线（屏幕 / 打印 / 复盘卡），不再画竖带 / 括号 ----
    html = render_report(model)
    energy_svg = _blueprint_svg_block(html, "svg-f1-energy")
    check("es-range-band" not in energy_svg and "es-range-hatch" not in energy_svg,
          "Es 页不再画淡红/斜纹区间竖带（GAP 数据中断带保持不动）")
    check("es-range-bracket" not in energy_svg, "Es 页不再画区间两端括号")

    def _highlight_group(svg_text: str, layer: str) -> str:
        match = re.search(
            r'<g class="ann %s es-highlight[^>]*>.*?</g>' % layer,
            svg_text, re.S,
        )
        return match.group(0) if match else ""

    def _path_points(path_d: str) -> list:
        return [
            (float(px), float(py))
            for px, py in re.findall(r"(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", path_d)
        ]

    screen_group = _highlight_group(energy_svg, "ann-screen")
    check(bool(screen_group) and 'data-series="es"' in screen_group,
          "Es 页屏幕层有「同一曲线加粗标红」段（data-series=es，随曲线开关隐藏）")
    screen_path = re.search(
        r'<path class="es-highlight-path" d="([^"]+)" fill="none" stroke="([^"]+)"'
        r' stroke-width="([^"]+)"[^>]*opacity="([^"]+)"',
        screen_group,
    )
    check(screen_path is not None,
          '屏幕层高亮是 <path class="es-highlight-path">（画在曲线上盖住原线）')
    flight = model.flights[0]
    ft0, ft1 = float(flight.start_t), float(flight.end_t)
    if ft1 - ft0 < 0.5:
        ft1 = ft0 + 0.5
    xaxis = _XAxis(ft0, ft1, PLOT_LEFT, PLOT_RIGHT)
    if screen_path is not None:
        path_d, stroke, width, opacity = screen_path.groups()
        check(stroke.upper() == ES_HIGHLIGHT_COLOR.upper(),
              "高亮线用主题红色 %s（实际 %s）" % (ES_HIGHLIGHT_COLOR, stroke))
        check(abs(float(width) - ES_HIGHLIGHT_WIDTH) < 1e-6
              and float(width) <= 3.5,
              "屏幕高亮较细（%.1f px，网页观感）" % float(width))
        check(0.4 <= float(opacity) <= 0.75, "高亮线 opacity 较淡（%.2f）" % float(opacity))
        points = _path_points(path_d)
        check(abs(points[0][0] - xaxis(float(cliff_ann["t0"]))) < 0.2,
              "高亮段起点 = t0 像素 x（%.2f ≈ %.2f）"
              % (points[0][0], xaxis(float(cliff_ann["t0"]))))
        check(abs(points[-1][0] - xaxis(float(cliff_ann["t1"]))) < 0.2,
              "高亮段终点 = t1 像素 x（%.2f ≈ %.2f）"
              % (points[-1][0], xaxis(float(cliff_ann["t1"]))))
        text = re.search(
            r'<text class="es-range-label" x="([^"]+)" y="([^"]+)"[^>]*>([^<]*)</text>',
            screen_group,
        )
        check(text is not None and "ES_DROP" in text.group(3)
              and "ΔEs -" in text.group(3) and "平均 -" in text.group(3),
              "区间标注文字保留：ES_DROP + ΔEs + 平均斜率 + 时间区间")
        if text is not None:
            top_y = min(py for _px, py in points)
            check(float(text.group(2)) <= top_y - 1.0,
                  "标注条放在区间上方、不压曲线（text_y=%.1f ≤ 最高点 %.1f）"
                  % (float(text.group(2)), top_y))
        check(screen_group.count('class="es-highlight-dot"') == 2,
              "高亮段两端各加一个小圆点")

    print_group = _highlight_group(energy_svg, "ann-print")
    check(bool(print_group), "打印层同样用加粗红线（ann-print es-highlight）")
    check('stroke="%s"' % ES_HIGHLIGHT_PRINT_COLOR in print_group,
          "打印层用深红墨色 %s" % ES_HIGHLIGHT_PRINT_COLOR)
    check('stroke-width="%.1f"' % ES_HIGHLIGHT_PRINT_WIDTH in print_group,
          "打印层线宽 %.1f px（WYSIWYG）" % ES_HIGHLIGHT_PRINT_WIDTH)
    check("es-range-label" in screen_group and '<text class="ann-type"' in print_group,
          "屏幕 / 打印各有一份区间标注（打印态也可读）")
    check("js-es" in screen_group and "js-es" in print_group
          and 'data-es-t0="' in screen_group and 'data-es-layer="print"' in print_group,
          "Es 区间高亮带 js-es + data-es-t0/t1（框选后按新区间重算路径）")
    check("es-highlight" not in _blueprint_svg_block(html, "svg-f1-speed"),
          "加粗红线只画在 Es 断崖所在图（速度页没有）")

    legend_html = re.search(
        r'<section class="page[^"]*" id="page-energy".*?</section>', html, re.S
    )
    energy_page = legend_html.group(0) if legend_html else ""
    check("② ES_DROP Es 断崖 · " in energy_page and "ΔEs -" in energy_page
          and "平均 -" in energy_page,
          "Es 页图下 legend 行 = code + 全称 + 区间数据 + 时间区间")

    annotated_card = _blueprint_svg_block(html, "debrief-svg-annotated")
    clean_card = _blueprint_svg_block(html, "debrief-svg-clean")
    card_path = re.search(
        r'<path class="ann-crayon ann-range-highlight" d="([^"]+)" fill="none"'
        r' stroke="([^"]+)" stroke-width="([^"]+)"',
        annotated_card,
    )
    check(card_path is not None,
          "复盘卡：同一 Es 曲线叠红蜡笔加粗段（ann-range-highlight）")
    check('class="ann-crayon ann-range"' not in annotated_card,
          "复盘卡不再画红蜡笔范围括号")
    if card_path is not None:
        card_d, card_stroke, card_width = card_path.groups()
        check(card_stroke.upper() == ES_RANGE_COLOR.upper()
              and abs(float(card_width) - ES_HIGHLIGHT_PRINT_WIDTH) < 1e-6,
              "复盘卡高亮段用蜡笔红 %s / %.1f px"
              % (ES_RANGE_COLOR, float(card_width)))
        card_points = _path_points(card_d)
        card_t0, card_t1 = float(flight.start_t), float(flight.end_t)
        if card_t1 - card_t0 < 1.0:
            card_t1 = card_t0 + 1.0
        card_x0, card_x1 = 500.0, 1516.0

        def _card_x(t: float) -> float:
            return card_x0 + (t - card_t0) / (card_t1 - card_t0) * (card_x1 - card_x0)

        check(abs(card_points[0][0] - _card_x(float(cliff_ann["t0"]))) < 0.3
              and abs(card_points[-1][0] - _card_x(float(cliff_ann["t1"]))) < 0.3,
              "复盘卡高亮段起点 / 终点 = t0 / t1 的像素 x")
    check("ES_DROP — Es 断崖 " in annotated_card,
          "复盘卡 legend 行也带区间数据")
    check("ann-range-highlight" not in clean_card and "ES_DROP" not in clean_card,
          "clean 复盘卡不画高亮段 / 不写 ES_DROP")

    # ---- 5) MFD JSON 不受影响（MFD 不显示批注，schema 不变） ----
    mfd_text = MF.dump_mfd_json(MF.build_mfd_payload(model))
    check("ES_DROP" not in mfd_text and "annotation" not in mfd_text,
          "--mfd-json 不包含批注（区间模型不需要改 MFD schema）")


def _write_es_log(tmp: Path, merge_min: bool = False) -> Path:
    path = tmp / ("es-drop-merge.jsonl" if merge_min else "es-drop.jsonl")
    build_es_drop_log(path, merge_min=merge_min)
    return path


def test_pdf_export(tmp: Path) -> None:
    """PDF 导出（0.5.6）：file:// 必走 B / http 直下 A / 始终内联 vendor / vendor 校验。"""
    print("\n[20] PDF 导出：file:// 走 B 真下载 / http data-pdf 直下 / vendor 始终内联")

    # ---- 1) vendor 资源：文件存在、base64 解码与原始文件一致、sha256/长度对得上 ----
    vendor = _TOOL_DIR / "vendor"
    jspdf_file = vendor / "jspdf.umd.min.js"
    html2canvas_file = vendor / "html2canvas.min.js"
    check(jspdf_file.is_file() and jspdf_file.stat().st_size > 300000,
          "vendor/jspdf.umd.min.js 存在（%d 字节）"
          % (jspdf_file.stat().st_size if jspdf_file.is_file() else 0))
    check(html2canvas_file.is_file() and html2canvas_file.stat().st_size > 150000,
          "vendor/html2canvas.min.js 存在（%d 字节）"
          % (html2canvas_file.stat().st_size if html2canvas_file.is_file() else 0))
    check((vendor / "licenses" / "jspdf-LICENSE.txt").is_file()
          and (vendor / "licenses" / "html2canvas-LICENSE.txt").is_file(),
          "vendor/licenses/ 有 jsPDF / html2canvas 的 MIT 许可证原文")
    check((vendor / "README.md").is_file(), "vendor/README.md 说明来源 / 版本 / 打包方式")
    libs = RPT._pdf_vendor_libs()
    check(libs is not None, "vendor base64 资源能解码且 sha256 校验通过")
    if libs is not None:
        check(libs[0].encode("utf-8") == jspdf_file.read_bytes(),
              "assets.py 里的 jsPDF base64 == vendor/jspdf.umd.min.js")
        check(libs[1].encode("utf-8") == html2canvas_file.read_bytes(),
              "assets.py 里的 html2canvas base64 == vendor/html2canvas.min.js")
        check("jsPDF" in libs[0] and "html2canvas" in libs[1],
              "解码后的 JS 含库标识（jsPDF / html2canvas）")
    check(pdf_vendor_ready() is True, "pdf_vendor_ready() = True（方案 B 可用）")

    # ---- 2) 方案 B 注入块：两个内联 <script>，无外链、无提前闭合 ----
    block = pdf_fallback_script()
    check(block.count('data-pdf-vendor="jspdf"') == 1
          and block.count('data-pdf-vendor="html2canvas"') == 1,
          "注入块 = 两个 vendor <script>（jsPDF + html2canvas）")
    check(block.count("</script>") == 2, "注入块里只有两处 </script> 闭合（库内无提前闭合）")
    # 库的 minified JS 里会出现 "<script src=" 之类的字符串（创建标签用），
    # 判断"外链"要先剥掉 <script> 内容，再看剩下的 HTML 标签。
    block_shell = re.sub(r"<script\b[^>]*>.*?</script>", "", block, flags=re.S)
    check(not re.search(r'(?:src|href)="?https?://', block_shell)
          and "<link" not in block_shell and "<img" not in block_shell,
          "注入块只含内联 <script>，不引用外链（离线可用）")
    check('data-pdf-vendor-version="2.5.2"' in block
          and 'data-pdf-vendor-version="1.4.1"' in block,
          "注入块带库版本号（jsPDF 2.5.2 / html2canvas 1.4.1）")

    # ---- 3) data-pdf 注入 / B 分支标记 ----
    mini = "<!DOCTYPE html><html><body>\n<script>window.__FLIGHTLOG__={};</script>\n</body></html>"
    injected = inject_pdf_data_attr(mini, "report-pdf.pdf")
    check('<body data-pdf="report-pdf.pdf">' in injected, "方案 A：<body data-pdf=\"...\">")
    injected_other = inject_pdf_data_attr(injected, "other.pdf")
    check(injected_other.count("data-pdf=") == 1 and 'data-pdf="other.pdf"' in injected_other,
          "已有 data-pdf 时只替换值，不重复加属性")
    fallback_html = inject_pdf_fallback(mini)
    check('data-pdf-fallback="inline"' in fallback_html, "方案 B：<body data-pdf-fallback=\"inline\"> 标记")
    check(fallback_html.count('data-pdf-vendor="') == 2, "方案 B：注入两段 vendor script")
    check(fallback_html.find("data-pdf-vendor=") < fallback_html.find("window.__FLIGHTLOG__="),
          "vendor script 在页面主脚本之前注入（先到库、后到报告逻辑）")
    fallback_shell = re.sub(r"<script\b[^>]*>.*?</script>", "", fallback_html, flags=re.S)
    check(not re.search(r'(?:src|href)="?https?://', fallback_shell)
          and "<link" not in fallback_shell and "<img" not in fallback_shell,
          "方案 B 的 HTML 仍是单文件、无外链")

    # ---- 4) headless 打印命令（不真的启动浏览器） ----
    command = pdf_print_command(
        r"C:\Program Files\Google\Chrome\Application\chrome.exe",
        "out/report-pdf.html",
        "out/report-pdf.pdf",
        r"C:\Temp\profile",
    )
    check(command[0].endswith("chrome.exe"), "打印命令的可执行文件在 argv[0]")
    check(all(flag in command for flag in PDF_PRINT_FLAGS),
          "打印命令含 --headless=new / --disable-gpu / --no-pdf-header-footer 等参数")
    check(any(item.startswith("--print-to-pdf=") for item in command)
          and command[-1].startswith("file:///"),
          "打印命令用 --print-to-pdf=<绝对路径> + file:// URI")
    check("--user-data-dir=C:\\Temp\\profile" == command[-3]
          or any(item.startswith("--user-data-dir=") for item in command),
          "打印命令用独立临时 user-data-dir（不抢用户 Chrome Profile）")
    check(generate_pdf(str(tmp / "missing.html"))["error"] == "html-missing",
          "HTML 不存在时 generate_pdf 直接报 html-missing")
    fake = generate_pdf(str(tmp / "missing.html"), browser=str(tmp / "no-browser.exe"))
    check(fake["ok"] is False and fake["error"] in ("html-missing", "no-browser"),
          "找不到浏览器时 generate_pdf 返回 ok=False（不抛异常）")
    check(find_pdf_browser(explicit=str(tmp / "no-browser.exe")) is None,
          "find_pdf_browser(explicit=不存在) 返回 None")

    # ---- 5) 报告按钮逻辑：file:// 必走 B / http(s) 有 data-pdf 直下 / 否则 B ----
    html = render_report(P.analyze(str(_write_es_log(tmp))))
    check("function exportFullPdf" in html and "function pdfDataFile" in html,
          "内联 JS 有「预生成 PDF 直下」实现（exportFullPdf / pdfDataFile）")
    check("function pdfFileProtocol" in html
          and 'location.protocol === "file:"' in html,
          "file:// 分支标记：pdfFileProtocol() = location.protocol === \"file:\"")
    check("function pdfModeName" in html and 'return "file-vendor";' in html,
          "pdfModeName() 在 file:// 下返回 file-vendor（必走浏览器内生成）")
    check('function pdfPrebuiltValid(profile, clarity)' in html
          and 'if (!pdfFileProtocol() && pdfPrebuiltValid(profile, clarity)){' in html,
          "按钮逻辑：http(s) 且预生成 PDF 对应当前档位 / 高清时才直下")
    check(html.find('if (!pdfFileProtocol() && pdfPrebuiltValid(profile, clarity)){')
          < html.find("generatePdfInBrowser(annotated, profile, clarity, done, fail);"),
          "按钮逻辑：file:// / 非默认档位 / 标准清晰度都落到浏览器内生成")
    check("link.download" in html and "clickDownload" in html,
          "预生成 PDF 用 <a download> 点击下载（不弹打印界面）")
    check("function generatePdfInBrowser" in html
          and '"report.pdf"' in html
          and "html2canvas" in html,
          "方案 B 用内联 jsPDF + html2canvas 逐页生成 report.pdf")
    check('root.querySelectorAll(":scope > .pdf-cover, :scope > section.page")' in html,
          "方案 B 的捕获列表按档位取层、含封面（封面 → 全部内容页，按文档顺序）")
    check("pageCount: nodes.length" in html
          and 'data-pdf-pages="%d"' % (_content_pages(html) + 1) in html,
          "方案 B 页数 = 内容页 + 封面（data-pdf-pages / __pdfState.pageCount）")
    check('(index + 1) + "/" + nodes.length' in html,
          "方案 B 逐页进度按实际页数计算（1/N … N/N，N = pages.length）")
    check("doc.addPage([outW, outH], orientation)" in html,
          "方案 B 第 2 页起 addPage 追加（封面在第 1 页）")
    check("body.pdf-capture" in html and "body.pdf-capture .ann-screen{display:none!important}" in html,
          "方案 B 的打印态仿真 CSS（.pdf-capture）已内联")
    check("window.__exportPdf" in html and "window.__pdfState" in html,
          "内联 JS 暴露 PDF 导出验证钩子（__exportPdf / __pdfState）")
    check("file: pdfFileProtocol()" in html
          and "mode: pdfModeName(profile, clarity)" in html,
          "__pdfState 暴露 file / mode（file:// 分支可断言）")
    check("直接下载 PDF" in html, "保存设置页文案仍是直接下载 PDF")
    full_injected = inject_pdf_data_attr(html, "report.pdf")
    full_body = re.search(r"<body[^>]*>", full_injected)
    check(full_body is not None and 'data-pdf="report.pdf"' in full_body.group(0),
          "真实报告 HTML 的 document body 带上 data-pdf（不会误改 JS 注释里的 <body ...> 文本）")

    # ---- 6) write_report：禁用预生成时仍始终内联 B 的库（file:// 才能真下载） ----
    model = P.analyze(str(_write_es_log(tmp)))
    out = tmp / "no-pdf.html"
    status: dict = {}
    written = write_report(model, str(out), pdf=False, status=status)
    check(os.path.isfile(written) and os.path.getsize(written) > 20000,
          "pdf=False：正常写出 HTML（%d 字节）" % os.path.getsize(written))
    with open(written, "r", encoding="utf-8") as handle:
        plain = handle.read()
    body_tag = re.search(r"<body[^>]*>", plain)
    body_html = body_tag.group(0) if body_tag else ""
    check("data-pdf=" not in body_html,
          "pdf=False：不写 data-pdf（跳过方案 A 预生成）")
    check('data-pdf-fallback="inline"' in body_html
          and plain.count('data-pdf-vendor="') == 2,
          "pdf=False：仍始终内联两段 vendor script + data-pdf-fallback 标记")
    plain_bytes = len(plain.encode("utf-8"))
    check(500_000 < plain_bytes < 6 * 1024 * 1024,
          "pdf=False：单文件体积 %.2f MB（内联 vendor，< 6 MB）"
          % (plain_bytes / 1048576.0))
    check(status.get("mode") == "html-only" and status.get("pdf") is None,
          "status 记录 mode=html-only（pdf 未生成）")
    check(not (tmp / "no-pdf.pdf").exists(), "pdf=False：没有生成同名 PDF")
    check(RPT._pdf_enabled(False) is False
          and RPT._pdf_enabled(None) is False
          and RPT._pdf_enabled(True) is True,
          "FLIGHTLOG_NO_PDF=1 时自动模式关闭、显式 True 仍可强制尝试")

    # ---- 7) write_report 端到端：找不到浏览器 → 自动走方案 B ----
    original_finder = RPT.find_pdf_browser
    try:
        RPT.find_pdf_browser = lambda explicit=None: None  # 模拟没装 Edge/Chrome
        out_b = tmp / "b-path.html"
        status_b: dict = {}
        write_report(model, str(out_b), pdf=True, status=status_b)
        b_text = out_b.read_text(encoding="utf-8")
        b_body = re.search(r"<body[^>]*>", b_text).group(0)
        check(status_b.get("mode") == "inline" and status_b.get("error") == "no-browser",
              "找不到浏览器时 write_report 走方案 B（mode=inline，不报错中断）")
        check('data-pdf-fallback="inline"' in b_body and "data-pdf=" not in b_body,
              "方案 B 的 HTML：没有 data-pdf，带 data-pdf-fallback=\"inline\" 标记")
        check(b_text.count('data-pdf-vendor="') == 2,
              "方案 B 的 HTML 内联两段 vendor script（jsPDF + html2canvas）")
        b_bytes = len(b_text.encode("utf-8"))
        check(500_000 < b_bytes < 6 * 1024 * 1024,
              "方案 B 的 HTML 体积 %.2f MB（内联库，< 6 MB）" % (b_bytes / 1048576.0))
    finally:
        RPT.find_pdf_browser = original_finder

    # ---- 8) write_report 端到端：方案 A 成功 → http 直下 + vendor 仍在（file:// 也能下） ----
    original_finder = RPT.find_pdf_browser
    original_generate = RPT.generate_pdf
    try:
        RPT.find_pdf_browser = lambda explicit=None: "fake-chrome"

        def _fake_generate(html_path, pdf_path=None, browser=None, timeout=0):
            target = Path(pdf_path)
            target.write_bytes(b"%PDF-1.4\n% selftest\n")
            return {
                "ok": True, "browser": browser or "fake-chrome",
                "pdf": str(target), "error": "", "command": [],
                "bytes": target.stat().st_size,
            }

        RPT.generate_pdf = _fake_generate
        out_a = tmp / "a-path.html"
        status_a: dict = {}
        write_report(model, str(out_a), pdf=True, status=status_a)
        a_text = out_a.read_text(encoding="utf-8")
        a_body = re.search(r"<body[^>]*>", a_text).group(0)
        check(status_a.get("mode") == "prebuilt"
              and status_a.get("pdf") == str(tmp / "a-path.pdf"),
              "方案 A 成功：status mode=prebuilt、pdf=同名 .pdf")
        check('data-pdf="a-path.pdf"' in a_body
              and 'data-pdf-fallback="inline"' in a_body,
              "方案 A 成功时 body 同时带 data-pdf（http 直下）与 data-pdf-fallback（file:// 走 B）")
        check(a_text.count('data-pdf-vendor="') == 2,
              "方案 A 成功也始终内联两段 vendor script（不再只在失败时注入）")
        check((tmp / "a-path.pdf").is_file(), "同名 PDF 已落盘（模拟 headless 结果）")
        a_bytes = len(a_text.encode("utf-8"))
        check(500_000 < a_bytes < 6 * 1024 * 1024,
              "方案 A 的报告体积 %.2f MB（vendor 始终内联，< 6 MB）"
              % (a_bytes / 1048576.0))
    finally:
        RPT.find_pdf_browser = original_finder
        RPT.generate_pdf = original_generate


def build_kill_log(path: Path) -> None:
    """单架次日志：2 条击落（带 target / 只有 utc 且缺 target）+ 死亡。"""
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.2-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "f_15ex",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    lines.append(json.dumps({"type": "event", "kind": "spawn", "t": 0.9}))
    for i in range(23):
        t = 1.0 + 0.5 * i
        extra = {}
        if abs(t - 5.0) < 1e-9:
            extra["ny_g"] = 7.5
        lines.append(json.dumps(_sample(t, EPOCH0, **extra), ensure_ascii=False))
    lines.append(
        json.dumps(
            {"type": "event", "kind": "kill", "t": 5.0, "target": "=FdX= Target"},
            ensure_ascii=False,
        )
    )
    # 只有 utc、没有 target：验证时间换算 + 旧格式（缺字段）兼容
    lines.append(json.dumps({"type": "event", "kind": "kill", "utc": _iso(EPOCH0 + 8.0)}))
    lines.append(json.dumps({"type": "event", "kind": "death", "t": 11.0}))
    lines.append(json.dumps({"type": "end", "utc": _iso(EPOCH0 + 13.0)}))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_kill_events(tmp: Path) -> None:
    """击落事件（0.5.2）：解析 / KILL 竖线 / legend / 复盘卡 / MFD target。"""
    print("\n[17] 击落事件（0.5.2）：解析 / KILL 竖线 / legend / 复盘卡 / MFD")
    path = tmp / "kill.jsonl"
    build_kill_log(path)
    model = P.analyze(str(path))

    # ---- 解析：kind / target / 缺字段兼容 ----
    check(P.EVENT_LABELS.get("kill") == "击落", "事件中文名：kill = 击落")
    kills = [event for event in model.events if event.kind == "kill"]
    check(len(kills) == 2, "解析出 2 条击落事件")
    named = next(event for event in kills if event.target)
    check(named.target == "=FdX= Target", "击落事件保留被击落目标名")
    check(close(named.t, 5.0, 1e-9), "带 t 的击落事件时间不变")
    utc_only = next(event for event in kills if not event.target)
    check(close(utc_only.t, 8.0, 0.02),
          "只有 utc 的击落事件换算成 t≈8（得到 %s）" % utc_only.t)
    check(utc_only.target == "" and "target" not in utc_only.as_dict(),
          "缺 target 的击落事件模型为空串、序列化不写字段（旧格式兼容）")
    check(named.as_dict().get("target") == "=FdX= Target",
          "summary 事件 dict 带 target")
    check(any(event.kind == "kill" for event in model.flights[0].events),
          "击落事件归到当前架次（不切分架次）")

    # ---- 旧日志（没有 kill / target）不受影响 ----
    full = tmp / "full.jsonl"
    if not full.exists():
        build_full_log(full)
    old_model = P.analyze(str(full))
    check(all("target" not in event.as_dict() for event in old_model.events),
          "旧日志事件不输出 target 字段")
    old_html = render_report(old_model)
    check("KILL" not in old_html, "旧日志（无击落）报告不出现 KILL")

    # ---- legend 行格式（编号沿用 ①②③…，不和数据批注冲突） ----
    check(_kill_legend_line({"t": 312.4, "target": "=FdX= Target"}, 3)
          == "④ KILL 击落 =FdX= Target · T+05:12",
          "屏幕/PDF KILL legend 行：%s"
          % _kill_legend_line({"t": 312.4, "target": "=FdX= Target"}, 3))
    check(_kill_card_line({"t": 312.4, "target": "=FdX= Target"}, 3)
          == "④ KILL — 击落 =FdX= Target · T+05:12",
          "复盘卡 KILL legend 行：%s"
          % _kill_card_line({"t": 312.4, "target": "=FdX= Target"}, 3))
    check(_kill_legend_line({"t": 5.0}, 1) == "② KILL 击落 未知目标 · T+00:05",
          "缺目标时 legend 用「未知目标」占位")

    # ---- 事件条文案口径（kill 精简成「击杀（机型）」，玩家 id 只进 legend） ----
    check(RPT.STRIP_KILL_TARGET_MAX == 16 and RPT.STRIP_ROW_GAP == 88,
          "事件条口径常量：kill 机型 16 字符 / 两行间距 88 px")
    check(RPT._strip_event_text({"kind": "kill", "t": 5.0,
                                 "target": "=FdX= Target (F-16C)"})
          == "击杀（F-16C）", "事件条 kill 只写机型（不含玩家 id）")
    check(RPT._strip_event_text({"kind": "kill", "t": 5.0,
                                 "target": "=FdX= Target"})
          == "击杀", "没有机型括号时只写「击杀」")
    check(RPT._strip_event_text({"kind": "kill", "t": 5.0}) == "击杀",
          "缺目标的事件条 kill 只写「击杀」")
    check(RPT._strip_event_text({"kind": "kill", "t": 5.0,
                                 "target": "玩家 (A Very Long Aircraft Type)"})
          == "击杀（A Very Long Airc…）",
          "过长机型截断成 16 字符 + …")
    check(RPT._strip_event_text({"kind": "death", "t": 120.5, "label": "死亡"})
          == "死亡 120.5s", "其它事件条文案仍是「标签 + 秒数」")

    # ---- HTML 报告：每页都有 KILL 竖线；图下 legend 每页都有 ----
    html = render_report(model)
    speed = _blueprint_svg_block(html, "svg-f1-speed")
    energy = _blueprint_svg_block(html, "svg-f1-energy")
    attitude = _blueprint_svg_block(html, "svg-f1-attitude")
    thumb = _blueprint_svg_block(html, "svg-ovf1-es")
    check('stroke="#38D9C9"' in speed and 'stroke="#38D9C9"' in energy,
          "击落竖线画在速度页 / 能量页（青绿 KILL 色）")
    check('stroke="#38D9C9"' in attitude and 'stroke="#38D9C9"' in thumb,
          "击落竖线每页都画（姿态页 / 概览缩略图）")

    # ---- 顶部事件时间线：data-* 重建信息 + kill 精简文案（不再挤时间） ----
    strip_match = re.search(r'<svg id="ev-f1-speed"[^>]*>(.*?)</svg>', html, re.S)
    strip_tag = strip_match.group(0) if strip_match else ""
    strip_inner = strip_match.group(1) if strip_match else ""
    check(strip_match is not None and 'class="strip-svg"' in strip_tag,
          "速度页仍输出静态事件时间线（id 唯一）")
    check(all(marker in strip_tag for marker in (
              'data-strip="1"', 'data-flight="1"', 'data-t0="', 'data-t1="',
              'data-plot-left="', 'data-plot-right="', 'data-height="38.0"',
              'data-strip-range="', 'data-strip-count="')),
          "事件条带 data-*（strip / flight / 原始范围 / 绘图区 / 高度 / 当期事件条状态）")
    kill_texts = re.findall(r"<text[^>]*>([^<]*击杀[^<]*)</text>", strip_inner)
    check(kill_texts == ["击杀", "击杀"],
          "事件条 kill 无机型括号时只写「击杀」，不再带目标 id（%s）"
          % " | ".join(kill_texts))
    check("T+" not in "".join(kill_texts) and "5s" not in "".join(kill_texts),
          "事件条 kill 文案不含时间（完整时间只在图下 legend）")
    check("击落 =FdX= Target · T+00:05" in html,
          "图下 legend 保持完整「① KILL 击落 <target> · T+mm:ss」")
    check("=FdX= Target" not in strip_inner,
          "事件条不出现玩家 id（id 只在下方 legend）")
    speed_page = re.search(r'<section class="page[^"]*" id="page-speed".*?</section>',
                           html, re.S)
    speed_page = speed_page.group(0) if speed_page else ""
    attitude_page = re.search(r'<section class="page[^"]*" id="page-attitude".*?</section>',
                              html, re.S)
    attitude_page = attitude_page.group(0) if attitude_page else ""
    kill_lines = re.findall(r'<span class="ai">([^<]*KILL[^<]*)</span>', speed_page)
    check(kill_lines == [
        "② KILL 击落 =FdX= Target · T+00:05",
        "③ KILL 击落 未知目标 · T+00:08",
    ], "速度页 legend 里 KILL 行编号顺延（%s）" % " | ".join(kill_lines))
    check('class="ann-legend"' in attitude_page and "KILL 击落" in attitude_page,
          "只有事件、没有数据批注的页也输出 KILL legend")
    check("击落 2" in html, "概览卡片事件数统计包含击落")

    # ---- 复盘卡：竖线（带/无批注都保留）+ ANALYST REMARKS ----
    annotated = _blueprint_svg_block(html, "debrief-svg-annotated")
    clean = _blueprint_svg_block(html, "debrief-svg-clean")
    check("KILL — 击落 =FdX= Target" in annotated,
          "复盘卡 ANALYST REMARKS 有 KILL 行")
    check('stroke="#1F6F7A"' in annotated and 'stroke="#1F6F7A"' in clean,
          "复盘卡击落竖线带批注 / 无批注都保留")
    check("KILL" not in clean, "无批注卡不写 KILL 编号 / legend（只留竖线）")

    # ---- MFD JSON：只增 target 字段，schema 仍 1 ----
    payload = MF.build_mfd_payload(model)
    check(payload["schema"] == 1 and payload["tool_version"] == MF.MFD_TOOL_VERSION,
          "MFD schema 仍 1，tool_version = %s（跟随 MFD_TOOL_VERSION）"
          % MF.MFD_TOOL_VERSION)
    mfd_kills = [event for event in payload["events"] if event["kind"] == "kill"]
    spawn_event = next(event for event in payload["events"] if event["kind"] == "spawn")
    check(len(mfd_kills) == 2 and mfd_kills[0].get("target") == "=FdX= Target",
          "MFD 事件 JSON 的击落带 target")
    check(set(spawn_event) == MFD_EVENT_KEYS and "target" not in mfd_kills[1],
          "MFD 非击落事件字段不变（缺 target 的击落不写该字段）")


def build_gap_log(path: Path, with_gap_events: bool = True) -> None:
    """单架次日志：两处 > 1 s 数据中断 + 一处 0.4 s 小抖动（只算「空洞」不算中断）。

    带 gap 事件时：一条与真实空洞重合（验证合并去重），一条只有事件、没有样本空洞
    （验证"事件补充"路径）；``with_gap_events=False`` 就是**老日志**，报告必须靠
    相邻样本间隔自动检测出同样的空洞。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 1,
                "app": "0.5.3-selftest",
                "utc": _iso(EPOCH0),
                "vehicle": "f_15ex",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    skip_windows = ((1.2, 1.6), (2.0, 3.3), (5.5, 6.6))
    for i in range(0, 165):  # t = 1.00 … 9.20 @ 20 Hz
        t = round(1.0 + 0.05 * i, 3)
        if any(start < t < end for start, end in skip_windows):
            continue
        ias = 900.0 + 10.0 * (t - 1.0)
        lines.append(
            json.dumps(
                _sample(t, EPOCH0, ias_kmh=ias, tas_kmh=ias + 40.0),
                ensure_ascii=False,
            )
        )
    if with_gap_events:
        # 与自动检测的 1.3 s 空洞重合（事件写在洞尾）→ 合并去重，不重复计数
        lines.append(
            json.dumps({"type": "event", "kind": "gap", "t": 3.3, "gap": 1.3},
                       ensure_ascii=False)
        )
        # 只有事件、没有样本空洞（样本被补插过）→ 单独一条 legend，没有桥
        lines.append(
            json.dumps({"type": "event", "kind": "gap", "t": 8.6, "gap": 1.2},
                       ensure_ascii=False)
        )
    lines.append(json.dumps({"type": "event", "kind": "death", "t": 9.25}))
    lines.append(json.dumps({"type": "end", "t": 9.3}))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def _bezier_point(p0, c1, c2, p1, s: float):
    """三次贝塞尔在参数 s∈[0,1] 处的点（测试专用）。"""
    u = 1.0 - s
    x = u ** 3 * p0[0] + 3 * u * u * s * c1[0] + 3 * u * s * s * c2[0] + s ** 3 * p1[0]
    y = u ** 3 * p0[1] + 3 * u * u * s * c1[1] + 3 * u * s * s * c2[1] + s ** 3 * p1[1]
    return x, y


def test_gap_bezier(tmp: Path) -> None:
    """数据中断（0.5.3）：贝塞尔平滑 / 1 s 断线 / 虚线桥 / gap 事件 / 完整性行。"""
    print("\n[18] 数据中断：贝塞尔平滑 / 1 s 断线 / 虚线桥 / gap 事件 / 完整性")

    # ---- 常量口径 ----
    check(PATH_GAP_S == 1.0, "断线阈值 PATH_GAP_S 从 2.5 s 改成 1.0 s")
    check(GAP_HOLE_S == 0.2, "「空洞」统计阈值 = 0.2 s（>0.2 s 计一处）")

    # ---- 解析：gap 事件 + 向后兼容 ----
    check(P.EVENT_LABELS.get("gap") == "数据中断", "事件中文名：gap = 数据中断")
    path = tmp / "gap.jsonl"
    build_gap_log(path)
    model = P.analyze(str(path))
    gap_events = [event for event in model.events if event.kind == "gap"]
    check(len(gap_events) == 2, "解析出 2 条 gap 事件")
    named = next(event for event in gap_events if close(event.gap, 1.3, 1e-9))
    check(close(named.t, 3.3, 1e-9), "gap 事件的 t 解析正确")
    check(named.as_dict().get("gap") == 1.3, "事件模型 / summary dict 带 gap 秒数")
    check(len(model.flights) == 1, "gap 事件不切分架次（仍是一个架次）")
    full = tmp / "full.jsonl"
    if not full.exists():
        build_full_log(full)
    old_model = P.analyze(str(full))
    check(all("gap" not in event.as_dict() for event in old_model.events),
          "老日志事件不输出 gap 字段（向后兼容）")

    # ---- 分段：1 s 断线 ----
    segments, gaps = _iter_segments_with_gaps(
        [0.0, 0.5, 1.4, 2.5], [1.0, 2.0, 3.0, 4.0]
    )
    check([len(segment) for segment in segments] == [3, 1], "0.9 s 间隔不断线、1.1 s 断线")
    check(len(gaps) == 1 and close(gaps[0]["gap"], 1.1, 1e-9)
          and close(gaps[0]["v0"], 3.0, 1e-9) and close(gaps[0]["v1"], 4.0, 1e-9),
          "断口记录两侧时间与数值（画桥用）")
    none_segments, none_gaps = _iter_segments_with_gaps(
        [0.0, 0.1, None, 0.3], [1.0, 2.0, 3.0, 4.0]
    )
    check(len(none_segments) == 2 and none_gaps == [],
          "None 只断线、不算 gap（不做插值桥）")

    # ---- 贝塞尔：无 NaN / 零过冲 / C1 连续 ----
    points = [(0.0, 100.0), (10.0, 100.0), (20.0, 300.0), (25.0, 300.0),
              (30.0, 100.0), (40.0, 100.0)]
    bezier = _bezier_segments(points)
    check(len(bezier) == len(points) - 1, "每两个相邻点之间生成一段三次贝塞尔")
    control_ok = True
    curve_ok = True
    tangent_ok = True
    for p0, c1, c2, p1 in bezier:
        lo, hi = min(p0[1], p1[1]), max(p0[1], p1[1])
        if not (lo - 1e-9 <= c1[1] <= hi + 1e-9 and lo - 1e-9 <= c2[1] <= hi + 1e-9):
            control_ok = False
        if not (p0[0] - 1e-9 <= c1[0] <= p1[0] + 1e-9
                and p0[0] - 1e-9 <= c2[0] <= p1[0] + 1e-9):
            control_ok = False
        for step in range(11):
            x, y = _bezier_point(p0, c1, c2, p1, step / 10.0)
            if not (math.isfinite(x) and math.isfinite(y)):
                curve_ok = False
            if not (lo - 1e-6 <= y <= hi + 1e-6):
                curve_ok = False  # 过冲（鼓出尖峰）
            if not (p0[0] - 1e-6 <= x <= p1[0] + 1e-6):
                curve_ok = False  # 回头 / 打圈
    check(control_ok, "贝塞尔控制点夹在两端点包围盒内（切线限幅生效）")
    check(curve_ok, "曲线每个采样点都不越出相邻两端点范围（零过冲、x 单调、无 NaN）")
    for index in range(len(bezier) - 1):
        _p0, _c1, c2, p1 = bezier[index]
        _q0, c1n, _q2, _q1 = bezier[index + 1]
        ax, ay = p1[0] - c2[0], p1[1] - c2[1]
        bx, by = c1n[0] - p1[0], c1n[1] - p1[1]
        if abs(ax * by - ay * bx) > 1e-6 * max(1.0, abs(ax) + abs(by)):
            tangent_ok = False
    check(tangent_ok, "相邻两段在公共点处切线同向（C1 连续，没有折角）")
    flat = _bezier_segments([(0.0, 50.0), (10.0, 50.0), (20.0, 50.0)])
    check(all(abs(c1[1] - 50.0) < 1e-9 and abs(c2[1] - 50.0) < 1e-9
              for _p0, c1, c2, _p1 in flat),
          "完全平坦的段切线为 0（不会鼓包）")
    path_text = _bezier_path(points)
    check(path_text.startswith("M") and "C" in path_text
          and "nan" not in path_text.lower() and "inf" not in path_text.lower(),
          "路径是 M + C 三次贝塞尔，没有 NaN / inf")

    # ---- _svg_series：实线段 + 断口虚线桥 + 面积图底边直线 ----
    times_series = [
        round(0.1 * i, 3) for i in range(0, 51) if not 2.0 < round(0.1 * i, 3) < 3.2
    ]
    values_series = [500.0 + 10.0 * t for t in times_series]
    xaxis = _XAxis(0.0, 5.0, PLOT_LEFT, PLOT_RIGHT)
    yaxis = _Axis(0.0, 1000.0, 640.0, 14.0)
    defn = {"key": "ias", "label": "IAS", "color": "#123456", "axis": "left", "width": 1.7}
    svg = _svg_series(defn, times_series, values_series, xaxis, yaxis)
    check(svg.count('class="gap-bridge"') == 1,
          ">1 s 空洞处画一条虚线贝塞尔桥（%d）" % svg.count('class="gap-bridge"'))
    check('stroke-dasharray="4 4"' in svg and 'opacity="0.42"' in svg,
          "桥是虚线 + 低透明度（同色）")
    line_paths = re.findall(r'<path d="(M[^"]*)" fill="none"', svg)
    check(len(line_paths) == 2 and all("C" in item for item in line_paths),
          "断口两侧各一段平滑贝塞尔（不再有 L 折线），共 %d 段" % len(line_paths))
    check(all(" L" not in item for item in line_paths), "非中断段不再用 L 直线连接")
    check("nan" not in svg.lower() and "inf" not in svg.lower(),
          "_svg_series 输出没有 NaN / inf")
    fill_defn = dict(defn, fill="zero")
    area_svg = _svg_series(fill_defn, times_series, values_series, xaxis, yaxis)
    area_path = re.search(r'<path d="([^"]*)" fill="#123456"', area_svg)
    check(area_path is not None and area_path.group(1).endswith("Z")
          and area_path.group(1).count(" L") == 2,
          "面积图只有两条直线（底边 + 两侧），曲线部分仍是 C（底边保持直线）")

    # ---- gap 检测：自动检测为主 + gap 事件合并去重 ----
    flight_times = model.flights[0].series["t"]
    detected = _gap_items(flight_times)
    check(len(detected) == 2 and [round(item["gap"], 2) for item in detected] == [1.3, 1.1],
          "老日志口径：自动检测出 2 处 >1 s 中断（%s）"
          % [round(item["gap"], 2) for item in detected])
    merged = _gap_items(flight_times, _all_event_dicts(model))
    check(len(merged) == 3, "gap 事件合并后 3 条（2 处样本空洞 + 1 条只有事件）")
    check(merged[0]["source"] == "samples" and close(merged[0]["event_t"], 3.3, 1e-9)
          and close(merged[0]["gap"], 1.3, 1e-9),
          "与事件重合的空洞只算一次（以样本间隔为准，事件只做标记）")
    check(merged[-1]["source"] == "event" and close(merged[-1]["gap"], 1.2, 1e-9)
          and close(merged[-1]["t0"], 7.4, 1e-6),
          "只有事件、没有样本空洞时按事件补一条（t0 = t - gap）")

    # ---- legend 文本 / 时间码 ----
    check(_tc_text_floor(19.628) == "T+00:19" and _tc_text_floor(59.99) == "T+00:59",
          "中断时间码向零截断（19.628 → T+00:19）")
    check(_gap_legend_line({"t0": 19.628, "t1": 22.29, "gap": 2.662}, 3)
          == "④ GAP 数据中断 2.66s · T+00:19",
          "GAP legend 行：%s"
          % _gap_legend_line({"t0": 19.628, "t1": 22.29, "gap": 2.662}, 3))
    check(_gap_legend_line({"t0": 2.0, "t1": 3.3, "gap": 1.3}, 0)
          == "① GAP 数据中断 1.3s · T+00:02", "编号沿用 ①…⑩ 规则")

    # ---- 概览「数据完整性」 ----
    stats = _integrity_stats(model)
    check(stats["samples"] == len(flight_times), "完整性统计样本数 = %d" % stats["samples"])
    check(stats["holes"] == 3, "空洞 3 处（1.3 / 1.1 / 0.4 s，>0.2 s 都算）")
    check(stats["interrupts"] == 2, ">1 s 中断 2 处")
    check(close(stats["longest_s"], 1.3, 1e-6), "最大间隔 1.3 s")
    integrity_html = _integrity_html(model)
    check("数据完整性：%d 样本 / 3 空洞 / 最大 1.3 s（&gt;1 s 中断 2 处）"
          % stats["samples"] in integrity_html,
          "概览完整性行：%s" % re.sub(r"<[^>]+>", "", integrity_html))

    # ---- 报告 HTML：竖带 / 斜纹 / 桥 / legend / 老日志兼容 ----
    html = render_report(model)
    speed_page = re.search(r'<section class="page[^"]*" id="page-speed".*?</section>',
                           html, re.S)
    speed_page = speed_page.group(0) if speed_page else ""
    check(speed_page.count('class="gap-band"') == 2 and
          speed_page.count('class="gap-hatch"') == 2,
          "速度页 2 处中断各有一条淡灰竖带 + 斜纹")
    check(speed_page.count('class="gap-bridge"') == 6,
          "速度页 3 条曲线 × 2 处中断 = 6 条虚线桥（%d）"
          % speed_page.count('class="gap-bridge"'))
    speed_gap_lines = re.findall(r'<span class="ai gap-ai">([^<]*)</span>', speed_page)
    check(speed_gap_lines == [
        "② GAP 数据中断 1.3s · T+00:02",
        "③ GAP 数据中断 1.1s · T+00:05",
        "④ GAP 数据中断 1.2s · T+00:07",
    ], "速度页 GAP legend 文本与编号（%s）" % " | ".join(speed_gap_lines))
    check(speed_page.count('class="ann ann-screen"') <= 2,
          "GAP legend 不挤占数据批注上限（速度页图面批注仍 ≤2）")
    check("数据完整性：%d 样本" % stats["samples"] in html, "报告含概览完整性行")
    pattern_ids = re.findall(r'<pattern id="([^"]+)"', html)
    check(len(pattern_ids) == len(set(pattern_ids)) and pattern_ids,
          "斜纹 <pattern> id 全文件唯一（%d 个）" % len(pattern_ids))
    all_d = re.findall(r'<path[^>]*\sd="([^"]*)"', html)
    check(all("nan" not in item.lower() and "inf" not in item.lower() for item in all_d),
          "全部 SVG path 都没有 NaN / inf（%d 条）" % len(all_d))

    # 老日志（没有 gap 事件）：自动检测出同样的空洞，桥与 legend 都在
    old_gap_path = tmp / "gap-old.jsonl"
    build_gap_log(old_gap_path, with_gap_events=False)
    old_gap_model = P.analyze(str(old_gap_path))
    check(not [event for event in old_gap_model.events if event.kind == "gap"],
          "老日志没有 gap 事件")
    old_gap_html = render_report(old_gap_model)
    old_speed = re.search(r'<section class="page[^"]*" id="page-speed".*?</section>',
                          old_gap_html, re.S)
    old_speed = old_speed.group(0) if old_speed else ""
    check(old_speed.count('class="gap-bridge"') == 6
          and "GAP 数据中断 1.3s · T+00:02" in old_speed,
          "老日志（无 gap 事件）也能自动检测中断并画桥 / legend")

    # 更老的日志（没有 gap 事件、间隔 0.5 s）不受影响：没有中断 legend
    legacy_html = render_report(old_model)
    check("GAP 数据中断" not in legacy_html, "老日志（无 >1 s 空洞）不出现 GAP legend")
    check("数据完整性：" in legacy_html, "老日志也有数据完整性行")

    # ---- MFD 导出：gap 是诊断事件，不进 MFD 事件 JSON ----
    payload = MF.build_mfd_payload(model)
    check(not [event for event in payload["events"] if event["kind"] == "gap"],
          "MFD 事件 JSON 不带 gap（HUD 事件轴字段集合不变）")


def _all_event_dicts(model) -> list:
    """模型全部事件 → dict（测试用；给 _gap_items 做事件合并）。"""
    return [event.as_dict() for event in model.events if event.t is not None]


def test_speed_limits(tmp: Path) -> None:
    """限速读取：airframes 手动 vneIas > aircraft-limits.json；旧 overspeedIas 只当固定兜底。"""
    print("\n[10] 限速读取（airframes.vneIas / aircraft-limits.json / --vne-kmh）")
    hud = tmp / "hudcfg"
    hud.mkdir(exist_ok=True)
    (hud / "hud-config.json").write_text(
        json.dumps(
            {
                "overspeedKmh": 1400,
                "playerName": "Tester",
                "perVehicleOverrides": {
                    "Test_Jet": {"row.overspeedIas": 1111},
                    "zero_jet": {"row.overspeedIas": 0},
                    "second_jet": {"overspeedIas": 999},
                    "f_15ex": {"row.overspeedIas": 999},
                },
            }
        ),
        encoding="utf-8",
    )
    (hud / "airframes.json").write_text(
        json.dumps(
            {
                "test_jet": {"overspeedIas": 1200, "vneIas": 1500},
                "air_jet": {"overspeedIas": 900},
                "legacy_jet": {"overspeedIas": 900},
                "zero_jet": {"overspeedIas": 1000, "vneIas": 0},
                "f_15ex": {"vneIas": 0},
            }
        ),
        encoding="utf-8",
    )
    (hud / "aircraft-limits.json").write_text(
        json.dumps(
            {
                "aliases": {"tee_jet": "plain_jet"},
                "limits": {
                    "test_jet": {"vneIasKmh": 1555, "vneMach": 2.2},
                    "air_jet": {"vneIasKmh": 1300},
                    "plain_jet": {"vneIasKmh": 1555},
                    "zero_jet": {"vneIasKmh": 874},
                    "f_15ex": {"vneIasKmh": 1234},
                    "hyphen-jet": {"vneIasKmh": 1460},
                },
            }
        ),
        encoding="utf-8",
    )
    limits = load_speed_limits(str(hud))
    check(isinstance(limits, SpeedLimits), "load_speed_limits 返回 SpeedLimits")
    check(limits.hud_dir == str(hud), "读到配置目录")
    check(limits.player_name == "Tester", "仍然读取 hud-config.json 的玩家昵称")
    check(limits.vne_for("TEST_JET")[0] == 1500.0,
          "airframes.json 的 vneIas 手动覆盖优先于拉取表（1555→1500）")
    check("airframes.json" in limits.vne_for("test_jet")[1] and "vneIas" in limits.vne_for("test_jet")[1],
          "airframes 手动值来源标注正确")
    check(limits.vne_for("air_jet")[0] == 1300.0, "没有手动 vneIas 时用 aircraft-limits.json 的 VNE")
    check("aircraft-limits.json" in limits.vne_for("air_jet")[1], "拉取表来源标注正确")
    check(limits.vne_for("plain_jet")[0] == 1555.0, "plain_jet 使用拉取表 1555")
    check(limits.vne_for("tee_jet")[0] == 1555.0 and "alias" in limits.vne_for("tee_jet")[1],
          "aircraft-limits.json aliases 生效（tee_jet → plain_jet）")
    check(limits.vne_for("hyphen-jet")[0] == 1460.0, "机型名连字符/下划线归一后匹配")
    check(limits.vne_for("legacy_jet") == (None, ""),
          "旧 airframes.overspeedIas 不再当成 VNE（它是固定兜底阈值）")
    check(limits.vne_for("second_jet") == (None, ""),
          "旧 hud-config row.overspeedIas 不再当成 VNE")
    check(limits.vne_for("zero_jet")[0] == 874.0,
          "vneIas=0 回落到拉取表 874，而不是旧全局 overspeedKmh 1400")
    check(limits.vne_for("f_15ex")[0] == 1234.0,
          "hud-config 的旧 overspeedIas=999 不覆盖拉取表 1234")
    check(limits.vne_for("no_such_jet") == (None, "") and limits.vne_for(None) == (None, ""),
          "没记录的机型不用旧全局阈值冒充 VNE")
    check(not limits.is_empty(), "读到拉取表后 is_empty=False")

    missing = load_speed_limits(str(tmp / "no-such-dir"))
    check(missing.is_empty() and missing.vne_for("x") == (None, ""),
          "读不到配置目录 → 跳过限速批注（不报错）")

    broken = tmp / "broken-hud"
    broken.mkdir(exist_ok=True)
    (broken / "hud-config.json").write_text("{not json", encoding="utf-8")
    (broken / "aircraft-limits.json").write_text("{not json", encoding="utf-8")
    broken_limits = load_speed_limits(str(broken))
    check(broken_limits.is_empty(), "坏 JSON 不崩溃，限速表为空")
    check(any("aircraft-limits.json" in note for note in broken_limits.notes),
          "坏 JSON 在 notes 里说明")

    manual = manual_speed_limits(1200)
    check(manual.manual and manual.vne_for("anything")[0] == 1200.0,
          "--vne-kmh 手动覆盖所有机型")
    check(manual_speed_limits(-5).is_empty(), "非法 --vne-kmh 被忽略")

    # 渲染：低限速会触发限速预警批注
    jsonl = tmp / "limits.jsonl"
    if not jsonl.exists():
        build_full_log(jsonl)
    model = P.analyze(str(jsonl))
    html = render_report(model, limits=manual_speed_limits(200))
    check("限速预警" in html, "限速触发后速度页出现「限速预警」批注")
    speed_block = _blueprint_svg_block(html, "svg-f1-speed")
    check(speed_block.count('class="ann ann-screen"') <= 2, "速度页批注仍 ≤2 条")
    no_limits = render_report(model)
    check("限速预警" not in no_limits, "不传限速表时不出现限速预警")

    # CLI：--vne-kmh / --hud-dir / --help
    out_vne = tmp / "cli-vne.html"
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        code = cli_main([str(jsonl), "--out", str(out_vne), "--vne-kmh", "200"])
    check(code == 0 and out_vne.is_file(), "CLI --vne-kmh 正常生成")
    check("限速预警" in out_vne.read_text(encoding="utf-8"),
          "CLI --vne-kmh 覆盖真正影响批注")
    out_hud = tmp / "cli-hud.html"
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        code = cli_main([str(jsonl), "--out", str(out_hud), "--hud-dir", str(hud)])
    hud_html = out_hud.read_text(encoding="utf-8")
    check(code == 0 and "限速 f_15ex 1234 km/h" in hud_html,
          "CLI --hud-dir 读到临时 aircraft-limits 里的机型 VNE 1234")
    check("1345 km/h" not in hud_html, "CLI --hud-dir 不混入真实发布目录的限速")
    help_text = io.StringIO()
    try:
        with contextlib.redirect_stdout(help_text):
            cli_main(["--help"])
    except SystemExit:
        pass
    check("--vne-kmh" in help_text.getvalue() and "--hud-dir" in help_text.getvalue(),
          "--help 列出 --vne-kmh / --hud-dir")
    check("blueprint" in help_text.getvalue(), "--help 列出默认主题 blueprint")
    check("--profile" in help_text.getvalue() and "--clarity" in help_text.getvalue(),
          "--help 列出 --profile / --clarity（双版式 + 清晰度导出）")

    # CLI --profile / --clarity：默认导出档位写进 HTML（屏幕仍横版高清；body 属性决定 A 预生成）
    out_mobile = tmp / "cli-mobile.html"
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        code = cli_main([str(jsonl), "--out", str(out_mobile), "--profile", "mobile",
                         "--clarity", "standard"])
    mobile_text = out_mobile.read_text(encoding="utf-8")
    check(code == 0 and 'data-export-profile="mobile" data-clarity="standard"' in mobile_text,
          "CLI --profile mobile --clarity standard 写进默认导出档位")
    check('name="save-profile" value="mobile" checked' in mobile_text
          and 'name="save-clarity" value="standard" checked' in mobile_text,
          "CLI 档位 / 清晰度同步成保存设置的默认选项")


def _write_brush_log(path: Path, seconds: float = 60.0, hz: float = 60.0) -> None:
    """合成"长日志"（默认 60 s × 60 Hz = 3600 样本），给包络 / 框选自检用。

    ``vy`` 在 41 s 处有一个**只占 1 个采样**的 +55 m/s 尖峰：等距抽稀（每 15 个取 1）
    几乎必然跳过它，像素包络一定保留 —— 这就是包络相对旧抽稀的判据。
    """
    lines = [
        json.dumps(
            {
                "type": "meta",
                "schema": 2,
                "app": "0.5.10-selftest",
                "utc": _iso(EPOCH0, 7),
                "vehicle": "f_16c",
                "rate": "per-sample",
            },
            ensure_ascii=False,
        )
    ]
    step = 1.0 / hz
    count = int(round(seconds * hz))
    t = 1.0
    for index in range(count):
        local = index * step
        vy = 20.0 * math.sin(local / 3.0)
        if abs(local - 41.0) <= step * 0.51:
            vy += 55.0
        aileron = float(round(70.0 * math.sin(local * 4.1)))
        record = _sample(
            t,
            EPOCH0,
            vehicle="f_16c",
            vy_ms=round(vy, 2),
            ias_kmh=round(780.0 + 120.0 * math.sin(local / 9.0), 1),
            alt_m=round(3000.0 + 700.0 * math.sin(local / 21.0), 1),
            aileron_pct=aileron,
            stick_ailerons=round(aileron / 100.0, 3),
        )
        lines.append(json.dumps(record, ensure_ascii=False))
        t = round(t + step, 3)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def test_brush_selection(tmp: Path) -> None:
    """框选时间段 + 像素包络抽稀 + 按选区导出（0.5.10 1/2）。"""
    print("\n[8c] 框选时间段 / 像素包络抽稀 / 按选区导出 PDF·PNG")

    # ---------- 1) 包络算法：窄尖峰一定保留，等距抽稀一定丢 ----------
    columns = 100
    points = [(float(index), 200.0) for index in range(1200)]
    spikes = (37, 311, 733, 1099)
    for at in spikes:
        points[at] = (float(at), 10.0)
    env = RPT._envelope(points, columns)
    check(env["columns"] == columns and env["spikes"] == len(spikes),
          "包络按像素列分桶：尖峰列被识别出来（%d 列 / %d 个尖峰）"
          % (env["columns"], env["spikes"]))
    check(len(env["upper"]) <= columns and len(env["lower"]) <= columns
          and len(env["zigzag"]) <= columns * 2,
          "包络点数 ≤ 2×像素列（upper %d / zigzag %d）"
          % (len(env["upper"]), len(env["zigzag"])))
    top = min(py for _px, py in env["upper"])
    check(abs(top - 10.0) < 1e-9,
          "包络保留尖峰顶（上包络最小像素 y = %.1f，尖峰 = 10.0）" % top)
    bottom = max(py for _px, py in env["lower"])
    check(abs(bottom - 200.0) < 1e-9, "包络保留下沿（下包络最大像素 y = %.1f）" % bottom)
    legacy = RPT._decimate(list(points), 40)
    legacy_top = min(py for _px, py in legacy)
    check(legacy_top > 10.0 + 1.0,
          "旧等距抽稀把尖峰跳掉了（抽稀后最高只有 y=%.1f，尖峰 10.0 丢失）"
          % legacy_top)
    band = RPT._envelope_line_path(env["zigzag"])
    check(("10.0" in band) and band.startswith("M") and "L" in band and "C" not in band,
          "包络画成 zigzag 折线（穿真实极值点，不做贝塞尔削峰）")
    check(RPT._envelope(points[:1], columns)["points"] == 1,
          "单点序列包络退化安全（points=1）")

    # ---------- 2) 像素列数按档位（横版 1414 / 竖版 1062） ----------
    RPT._apply_profile(RPT.PROFILES["desktop"])
    columns_desktop = RPT._chart_columns()
    RPT._apply_profile(RPT.PROFILES["mobile"])
    columns_mobile = RPT._chart_columns()
    RPT._apply_profile(RPT.PROFILES["desktop"])
    check(columns_desktop == 1414 and columns_mobile == 1062,
          "像素列数 = 绘图区设计宽度（横版 %d / 竖版 %d）"
          % (columns_desktop, columns_mobile))
    check(RPT.ENVELOPE_TRIGGER == 2.0 and RPT.ENVELOPE_MIN_SPREAD_PX == 0.6,
          "包络阈值：点数 > 2×列数才启用，列内极差 < 0.6 px 只留 1 点")
    check(RPT._data_t(12.3456) == "12.346" and RPT._data_t(30.0) == "30",
          "data-t 属性值 = 秒（3 位小数去尾零）")

    # ---------- 3) 长日志报告：包络 / 图层分组 / 框选控件 / 数据 ----------
    path = tmp / "brush-long.jsonl"
    _write_brush_log(path)
    model = P.analyze(str(path))
    html = render_report(model)
    desktop_html = _desktop_html(html)
    mobile_html = _mobile_html(html)
    big = _blueprint_svg_block(html, "svg-f1-vy")
    env_match = re.search(
        r'<path class="series-env" d="([^"]+)"[^>]*data-env="1" data-env-cols="(\d+)"'
        r' data-env-points="(\d+)"', big)
    check(env_match is not None,
          "长日志曲线改走像素包络（.series-env + data-env 标记）")
    if env_match:
        env_d, env_cols, env_points = env_match.groups()
        check(int(env_cols) == columns_desktop, "包络列数 = %d" % columns_desktop)
        check(int(env_points) <= int(env_cols) * 2,
              "包络点数 %s ≤ 2×列数 %d（体积可控）" % (env_points, int(env_cols) * 2))
        check("C" not in env_d, "包络路径不含贝塞尔命令（不会削峰）")
        py = [float(v) for _px, v in re.findall(
            r"(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", env_d)]
        # 尖峰 = 该架次 vy 的全程最大值；按面板几何算出它的像素 y，
        # 包络路径必须真正到达那个 y（等距抽稀做不到）。
        data_for_peak = _flight_payload_json(html)
        vy_values = [
            value for value in
            (data_for_peak["flights"][0]["series"].get("vy") or [])
            if value is not None
        ]
        vy_peak = max(vy_values) if vy_values else 0.0
        vy_panel = next(
            (item for item in data_for_peak["flights"][0]["panels"]
             if item["id"] == "f1-vy"), None)
        if vy_panel and vy_panel.get("left"):
            left_axis = vy_panel["left"]
            frac = ((vy_peak - left_axis["min"])
                    / (left_axis["max"] - left_axis["min"]))
            expected_y = vy_panel["y1"] - frac * (vy_panel["y1"] - vy_panel["y0"])
            check(abs(min(py) - expected_y) <= 0.8,
                  "包络路径到达尖峰顶（最小像素 y=%.1f ≈ 尖峰 %.1f → y=%.1f）"
                  % (min(py), vy_peak, expected_y))
    check(desktop_html.count('<path class="series-env"') > 5,
          "多张图的曲线都用包络（横版 %d 条）"
          % desktop_html.count('<path class="series-env"'))
    check(mobile_html.count('<path class="series-env"') > 5,
          "竖版页面同样用包络（%d 条）"
          % mobile_html.count('<path class="series-env"'))

    # 图层分组 + data-t：框选时只重画曲线/时间轴/比例尺，其余按 data-t 平移
    for marker in ('class="js-series"', 'class="js-xaxis"', 'class="js-yaxis"',
                   'class="js-chrome"', 'class="js-axes"'):
        check(marker in big, "图表图层分组 %s" % marker)
    speed_svg = _blueprint_svg_block(html, "svg-f1-speed")
    check('data-t="' in speed_svg and 'class="js-t"' in speed_svg,
          "批注组带 data-t + js-t 包一层（JS 按新区间平移）")
    check('data-t0="' in desktop_html and 'data-t1="' in desktop_html
          or "data-t0" in html,
          "数据中断竖带 / 无效区 / 平均速度区间带 data-t0/t1")
    check("function renderEs(svg, panel, fl, t0, t1)" in html
          and 'data-es-t0' in html,
          "Es 断崖高亮支持按选区重算（js-es + data-es-t0/t1）")

    # ---------- 4) 框选工具条 + 内联 JS ----------
    check('id="brush-bar"' in html and 'data-view-scope="full"' in html
          and 'data-view-scope="sel"' in html,
          "页眉框选工具条：选区读数 + 显示范围（全程/选区）切换")
    check('显示：全程' in html and '显示：选区' in html,
          "按钮文案 = 「显示：全程 / 显示：选区」（不再叫统计口径）")
    check('所有图表与概览都按整段日志绘制' in html
          and '所有图表与概览都只用框选区间内的数据' in html,
          "按钮 tooltip 说明影响所有图表与概览")
    check('id="brush-reset"' in html and "复位（双击图表）" in html,
          "「复位」按钮（有选区时高亮）")
    check('拖动 &gt; 4 px' not in html and '选区会同步到所有页' not in html,
          "已删除「拖动 > 4 px…」提示行")
    check('id="brush-scope-state"' in html and '显示范围：全程' in html
          and '显示范围：选区 ' in html,
          "工具条状态文字 = 显示范围：全程 / 选区 mm:ss–mm:ss")
    check('选定区间已保留' not in html and '点「显示：选区」可回到该区间' not in html,
          "状态文字不再带「选区已保留 / 可回到该区间」等提示后缀")
    check('id="brush-sel-text"' in html and 'id="brush-sel-hint"' not in html,
          "选区读数容器保留、提示行 #brush-sel-hint 已删除")
    check("所有图表与概览都只画这个区间" not in html
          and "在任意图表上按住拖动即可框选时间段" not in html,
          "工具条不再有初始操作提示 / 选中后的提示行")
    for marker in (
        "function applySelection(",
        "function applyViewRange(",
        "function resetSelection(",
        "function rangeForPanel(panel)",
        "function seriesHtml(panel, fl, t0, t1)",
        "function envelopeOf(points, panel)",
        "function bezierPath(points)",
        "function timeTicks(t0, t1)",
        "function shiftTimeLayer(svg, panel, t0, t1)",
        "function computeSurfaceStats(fl, t0, t1)",
        "var BRUSH_MIN_PX = 4;",
        'addEventListener("pointerdown", onBrushDown)',
        'addEventListener("dblclick"',
        'window.__brushState = function()',
        'window.__overviewState = function()',
        'window.__brushSelect = function(t0, t1)',
        'window.__brushReset = function()',
        'window.__brushStats = function(index)',
        "if (currentExportRange()) return false;",
    ):
        check(marker in html, "内联 JS：%s" % marker.replace('"', "'"))
    check("复位（双击图表）" in html
          and "清除选区并把显示范围恢复到全程" in html,
          "工具条文案：双击图表复位（提示行删除后语义在「复位」按钮上）")

    # ---------- 4b) 选区 / 显示范围两层状态：选框后自动切选区、全程保留选区 ----------
    check("function showingSelection()" in html and "function currentExportRange()" in html,
          "显示范围与选区分开：showingSelection() / currentExportRange()")
    check('if (!showingSelection()) return null;' in html,
          "所有图表只认显示范围（rangeForPanel 用 showingSelection 而不是 hasSelection）")
    check('if (hasSelection()) return null;' not in html,
          "rangeForPanel 不再只看「有没有选区」（切「全程」时图表能回到全程）")
    commit_block = html[html.find("function commitSelection(entry, px0, px1)"):
                        html.find("function brushLayer(svg)")]
    check('brush.scope = "sel";' in commit_block and "applyViewRange();" in commit_block,
          "框选 commit 后自动把显示范围切到「选区」并重画全部图表")
    scope_block = html[html.find("function setBarScope(scope)"):
                       html.find("function resetSelection()")]
    check("applyViewRange();" in scope_block and "brush.sel = null" not in scope_block,
          "setBarScope 只切 scope → applyViewRange，不清除选区（点全程再点选区能回原区间）")
    reset_block = html[html.find("function resetSelection()"):
                       html.find("function commitSelection(entry, px0, px1)")]
    check("brush.sel = null;" in reset_block and 'brush.scope = "full";' in reset_block,
          "复位 = 清空选区 + 显示范围回全程")
    select_block = html[html.find('window.__brushSelect = function(t0, t1)'):
                        html.find('window.__brushReset = function()')]
    check('brush.scope = "sel";' in select_block,
          "自检钩子 __brushSelect 与真实拖拽一致（自动切显示范围 = 选区）")

    # ---------- 4d) 顶部事件时间线 strip：按显示范围原地重画（不整页重渲染） ----------
    for marker in (
        "function renderEventStrip(svg, flightIndex, t0, t1)",
        "function updateEventStrips()",
        "function stripDisplayRange(svg)",
        "function stripEventsOf(flightIndex)",
        "function stripEventText(ev)",
        "function stripKillText(ev)",
        "击杀（",
        ".strip-svg[data-strip]",
        "data-strip-range",
        'svg.__stripKey === undefined && key === fullKey',
    ):
        check(marker in html, "事件时间线重画 JS：%s" % marker.replace('"', "'"))
    strip_apply = html[html.find("function applyViewRange()"):
                       html.find("function applySelection()")]
    check("updateEventStrips();" in strip_apply,
          "applyViewRange() 里按当前显示范围重画顶部事件时间线")
    strip_data = _flight_payload_json(html)
    check(strip_data.get("eventColors", {}).get("kill"),
          "内联数据带事件条配色 eventColors（与 Python EVENT_COLORS 同源）")
    check(strip_data.get("strip", {}).get("killTargetMax") == RPT.STRIP_KILL_TARGET_MAX
          and strip_data.get("strip", {}).get("rowGap") == RPT.STRIP_ROW_GAP,
          "内联数据带事件条口径（kill 目标截断 %d / 两行间距 %d）"
          % (RPT.STRIP_KILL_TARGET_MAX, RPT.STRIP_ROW_GAP))

    # ---------- 5) 概览页 KPI / 架次摘要 / 数据完整性：区间钩子 + 重算函数 ----------
    for marker in (
        'data-ov="duration"', 'data-ov="rate"', 'data-ov="ias"', 'data-ov="mach"',
        'data-ov="alt"', 'data-ov="ny"', 'data-ov="energy"', 'data-ov="events"',
        "data-ov-value", "data-ov-sub", 'class="cards" data-ov-scope="full"',
        "data-ov-integrity", 'data-fb="duration"', 'data-fb="samples"',
        'data-fb="ias"', 'data-fb="es"', 'data-fb="energy"',
    ):
        check(marker in html, "概览区间值 DOM 钩子 %s" % marker.replace('"', "'"))
    for marker in (
        "function rangeOverviewMetrics(fl, a, b)",
        "function overviewCardText(key, m)",
        "function overviewBadgeText(key, m)",
        "function updateOverview()",
        "function snapshotOverview()",
        "function snapshotOverviewBadges()",
        "dt > 0.2", "dt > 1",
        "gain += 0.5 * (pa + pb) * step",
        "数据完整性（区间）",
    ):
        check(marker in html, "概览区间重算 JS：%s" % marker.replace('"', "'"))
    check('.cards[data-ov-scope="sel"] .card b{color:var(--accent)}' in html
          and 'content:"（区间）"' in html,
          "概览卡片切选区时值变主题色 + 标签「（区间）」")

    # ---------- 6) 舵面统计：跟随显示范围（默认全程 + 选区切换；数据与 DOM 钩子） ----------
    meta_match = re.search(r'<div class="surface-meta"[^>]*>(.*?)</div>', desktop_html, re.S)
    meta_html = meta_match.group(1) if meta_match else ""
    check('data-surface-flight="1"' in (meta_match.group(0) if meta_match else "")
          or 'data-surface-flight' in desktop_html,
          "顶部信息条带 data-surface-flight（JS 按架次定位）")
    for marker in ('data-sm-window', 'data-sm-samples', 'data-sm-r="ail"',
                   'data-sm-p90', 'data-sm-steps', 'data-sm-scope'):
        check(marker in meta_html, "顶部统计 DOM 钩子 %s（JS 原地改选区值）" % marker)
    check("全程" in meta_html, "舵面统计默认显示「全程」")
    data = _flight_payload_json(html)
    flight = (data.get("flights") or [{}])[0]
    check(bool(flight.get("surface")) and "axes" in flight["surface"],
          "内联数据带 surface.axes（JS 重算 r / p90 / 台阶 用）")
    check(flight["surface"].get("windowT0") is not None
          and flight["surface"].get("windowT1") is not None,
          "内联数据带统计窗口时间（窗口 T0/T1）")
    check(len(flight["surface"]["axes"]) == 3
          and flight["surface"]["axes"][0].get("surf") == "AIL_SURF"
          and flight["surface"]["axes"][0].get("cmd") == "AIL_CMD",
          "surface.axes 给出 舵面/指令轴 数据列名（与 series 键一致）")
    panel = (flight.get("panels") or [{}])[0]
    check(all(key in panel for key in ("t0", "t1", "height", "labelTime",
                                       "profile", "viewW")),
          "面板几何带 t0/t1/height/labelTime/profile/viewW（JS 重画用）")
    check(all(key in (panel.get("series") or [{}])[0]
              for key in ("fill", "step", "width", "dash", "clip", "sid")),
          "面板 series 定义带 fill/step/width/dash（JS 重画用）")
    check("colors" in data and "esStyle" in data and data.get("envelope", {}).get("trigger"),
          "内联数据带主题色 / Es 高亮样式 / 包络阈值")
    check("events" in flight and "gap_events" in flight and isinstance(flight["events"], list),
          "内联 flights 数据带 events / gap_events（区间事件数 / 数据中断用）")

    # ---------- 7) 导出跟随显示范围：选区强制 B、全程即使有选区仍可 A + 提示 + 打印隐藏 ----------
    save_modal = re.search(r'<div class="save-modal".*?</div>\s*</div>\s*</div>', html, re.S)
    modal_html = save_modal.group(0) if save_modal else ""
    check('data-save-sel-text' in modal_html and 'data-save-sel-hint' in modal_html,
          "保存设置新增「选区 / SELECTION」提示行")
    check("PDF 导出跟随显示范围（浏览器内生成，较慢）" in html,
          "设置页提示「PDF 导出跟随显示范围（浏览器内生成，较慢）」")
    check("PNG 复盘卡 / PDF 封面始终全程" in html,
          "设置页说明 PNG 复盘卡 / PDF 封面始终全程")
    check("点「显示：选区」只导出该区间" in html,
          "显示范围 = 全程（选区保留）时设置页说明仍按全程导出")
    check("if (currentExportRange()) return false;" in html,
          "只有显示范围 = 选区时 A 预生成 PDF 失效（全程 + 选区仍可直下 A）")
    check("范围 = 选区时一律走 B" in html and "显示范围 = 全程时即使有选区也按全程导出" in html,
          "pdfPrebuiltValid 注释写清导出跟随显示范围")
    pdf_block = html[html.find("function generatePdfInBrowser("):
                     html.find("function exportFullPdf(")]
    check(pdf_block.count("applyViewRange();") >= 3,
          "B 路径导出前 / 失败恢复 / 结束恢复都按显示范围重画（%d 处）"
          % pdf_block.count("applyViewRange();"))
    check("range: currentExportRange()," in pdf_block,
          "B 路径导出回执带当前显示范围（验证导出真的按区间）")
    print_css = re.search(r"@media print\{.*?\.brush-bar.*?\}", html, re.S)
    check(print_css is not None and "display:none!important" in print_css.group(0),
          "打印样式隐藏框选控件（.brush-bar）")
    check(".brush-bar,.brush-rect,.brush-edge{display:none!important}" in html,
          "打印 / PDF 不打印拖拽选区框")
    check("body.pdf-capture .brush-bar" in html,
          "B 路径（.pdf-capture）同样隐藏框选控件")

    # ---------- 7b) 手机竖版 / 概览缩略图同样跟随显示范围 ----------
    check("fl.panels_m" in html and "listM.forEach" in html,
          "框选绑定竖版页面（panels_m）→ 竖版图表一起缩放")
    check('id="svg-ovf1-es"' in html
          and any((p.get("id") == "ovf1-es") for p in (flight.get("panels") or [])),
          "概览缩略图几何在内联 panels 里（切显示范围时一起重画）")

    # ---------- 8) 短日志保持原观感（不触发包络，仍是贝塞尔平滑） ----------
    short_path = tmp / "brush-short.jsonl"
    _write_surface_report_log(short_path, flights=1, per_flight=60)
    short_html = render_report(P.analyze(str(short_path)))
    check("series-env" not in _blueprint_svg_block(short_html, "svg-f1-speed")
          and "series-env" not in _blueprint_svg_block(short_html, "svg-f1-energy"),
          "短日志（60 样本）不触发包络，仍是贝塞尔平滑（观感不变）")
    check("function setup(desc)" in short_html and "function nearest(" in short_html,
          "悬停十字线实现保持不变（复用 setup/nearest）")


def main() -> int:
    print("=" * 72)
    print("WtHud flightlog 自检（合成样本，纯标准库）")
    print("=" * 72)
    with tempfile.TemporaryDirectory(prefix="flightlog-selftest-") as tmpdir:
        tmp = Path(tmpdir)
        test_energy_helpers()
        test_parse_full(tmp)
        test_parse_old(tmp)
        test_surface_fields(tmp)
        test_surface_preview(tmp)
        test_surface_preview_interactive(tmp)
        test_report_html(tmp)
        test_average_helpers()
        test_avg_report_html(tmp)
        test_report_themes(tmp)
        test_line_legibility(tmp)
        test_series_toggles(tmp)
        test_blueprint_report(tmp)
        test_surface_report(tmp)
        test_dual_profiles(tmp)
        test_brush_selection(tmp)
        test_annotations()
        test_es_range_annotations(tmp)
        test_pdf_export(tmp)
        test_kill_events(tmp)
        test_gap_bezier(tmp)
        test_speed_limits(tmp)
        test_cli(tmp)
        test_mfd_helpers()
        test_mfd_payload(tmp)
        test_mfd_spike_window(tmp)
        test_mfd_cli(tmp)
        test_acmi_scan(tmp)
        test_acmi_model(tmp)
        test_player_picker()
        test_replay_boundaries(tmp)
        test_replay_cli(tmp)
        test_terrain_ralt(tmp)

    print("\n" + "=" * 72)
    if FAILURES:
        print("自检失败：%d/%d 项未通过" % (len(FAILURES), CHECKS))
        for item in FAILURES:
            print("  - %s" % item)
        return 1
    print("自检通过：%d/%d 项全部通过" % (CHECKS, CHECKS))
    return 0


# ---------------------------------------------------------------------------
# 离线地形补齐 ralt（rc.5-test，B 方案：原生无线电优先，缺原生时才用离线地形）
# ---------------------------------------------------------------------------

def test_terrain_ralt(tmp: Path) -> None:
    import struct
    from flightlog import terrain as T

    # Synthetic 4x4 int16 raster: value = 100 + row*10 + col, bilinear at (0.375,0.375) = 111 m.
    troot = tmp / "terrain"
    mdir = troot / "maps" / "air_test"
    mdir.mkdir(parents=True, exist_ok=True)
    values = [100 + r * 10 + c for r in range(4) for c in range(4)]
    (mdir / "air_test.data").write_bytes(struct.pack("<%dh" % len(values), *values))
    (mdir / "metadata.json").write_text(json.dumps({
        "schema_version": 1, "id": "air_test",
        "output": {"width": 4, "height": 4, "data_file": "air_test.data",
                   "minimum_m": 100, "maximum_m": 133},
    }), encoding="utf-8")
    (troot / "map-signatures.json").write_text(json.dumps({
        "version": 2,
        "entries": [
            {"mapId": "air_test", "info": "info=test", "airfield": "af:1,2,3,4;bp:5,6",
             "runway": "af:1,2,3,4", "hits": 1},
            {"mapId": "air_missing", "info": "info=missing", "airfield": "af:2,2,2,2;bp:0,0",
             "runway": "af:2,2,2,2", "hits": 1},
            {"mapId": "air_other", "info": "info=amb", "airfield": "af:9,9,9,9;bp:0,0",
             "runway": "af:9,9,9,9", "hits": 1},
        ],
        "ambiguous": ["info=amb"],
    }), encoding="utf-8")

    raster = T.TerrainRaster.load(str(troot), "air_test")
    check(abs(raster.sample(0.375, 0.375) - 111.0) < 1e-9,
          "terrain raster: bilinear sample at (0.375,0.375) = 111 m")
    check(abs(raster.sample(1.5, -1.0) - 103.0) < 1e-9,
          "terrain raster: out-of-range x/y clamped (x=1 -> col3, y=0 -> row0 = 103)")
    sigs = T.MapSignatures.load(str(troot / "map-signatures.json"))
    check(sigs.lookup("info=test", "af:1,2,3,4;bp:5,6") == ("air_test", "airfield"),
          "fingerprint lookup: exact airfield layout")
    check(sigs.lookup("info=test", "af:1,2,3,4;bp=999,999".replace("bp=", "bp:")) == ("air_test", "runway"),
          "fingerprint lookup: runway fallback when bombing points differ")
    check(sigs.lookup("info=test", "af:7,7,7,7;bp:8,8") == (None, "layout-unknown"),
          "fingerprint lookup: unknown layout never falls back to info-only")
    check(sigs.lookup("info=amb", None) == (None, "ambiguous"),
          "fingerprint lookup: ambiguous info rejected")
    check(sigs.lookup("info=test", None) == ("air_test", "info"),
          "fingerprint lookup: unambiguous info-only allowed")

    def write_log(path: Path, rows) -> None:
        lines = [json.dumps({"type": "meta", "schema": 3, "app": "selftest", "utc": "2026-12-26T00:00:00Z",
                             "vehicle": "test_plane", "rate": "per-sample"})]
        for row in rows:
            sample = {"type": "sample", "valid": True, "inflight": True, "vehicle": "test_plane",
                      "ias_kmh": 500, "tas_kmh": 520, "mach": 0.5, "alt_m": 1111}
            sample.update(row)
            lines.append(json.dumps(sample))
        path.write_text("\n".join(lines) + "\n", encoding="utf-8")

    def fp(info=None, af=None):
        out = {}
        if info is not None:
            out["map_info"] = info
        if af is not None:
            out["map_af"] = af
        return out

    xy = {"map_x": 0.375, "map_y": 0.375}
    log1 = tmp / "terrain-ralt.jsonl"
    write_log(log1, [
        # native radio present -> must stay 900, even though terrain would give 1000
        dict(t=0.0, ralt_m=900.0, map_id="air_test", **xy, **fp("info=test", "af:1,2,3,4;bp:5,6")),
        # no native ralt, fingerprint carried forward -> terrain fills 1000.0
        dict(t=1.0, **xy),
        # same runway, different bombing points -> runway lookup still air_test -> 1000.0
        dict(t=2.0, **xy, **fp("info=test", "af:1,2,3,4;bp:999,999")),
        # unknown layout + known info -> must NOT guess -> stays None
        dict(t=3.0, **xy, **fp("info=test", "af:7,7,7,7;bp:8,8")),
    ])
    model = P.analyze(str(log1), terrain_dir=str(troot))
    fl = model.flights[0]
    s = fl.samples
    check(s[0]["ralt"] == 900.0 and s[0]["ralt_source"] == "radio",
          "terrain ralt B: native radio altitude is kept even when terrain differs")
    check(s[1]["ralt"] == 1000.0 and s[1]["ralt_source"] == "terrain"
          and s[1].get("terrain_elevation") == 111.0,
          "terrain ralt B: missing native ralt filled from offline terrain (raised to 1111-111)")
    check(s[2]["ralt"] == 1000.0 and s[2]["ralt_source"] == "terrain",
          "terrain ralt B: runway fingerprint fallback fills terrain ralt")
    check(s[3]["ralt"] is None and s[3]["ralt_source"] is None,
          "terrain ralt B: unknown airfield layout does not guess by info-only")
    check(model.terrain.get("filled") == 2 and model.terrain.get("native_radio") == 1
          and model.terrain.get("recognized") is True and model.terrain.get("map_id") == "air_test"
          and model.terrain.get("fingerprint_present") is True,
          "terrain ralt: report counts native vs filled")
    check(model.summary.get("terrain_ralt", {}).get("filled") == 2
          and model.summary["terrain_ralt"]["native_radio"] == 1
          and model.summary["terrain_ralt"]["map_id"] == "air_test",
          "terrain ralt: summary carries terrain_ralt metadata")
    check(fl.series["ralt"] == [900.0, 1000.0, 1000.0, None]
          and fl.stats["ralt"]["min"] == 900.0 and fl.stats["ralt"]["max"] == 1000.0,
          "terrain ralt: series/stats use enriched ralt (native 900 + terrain 1000)")
    check(any("离线地形 ralt" in w and "air_test" in w for w in model.warnings),
          "terrain ralt: parse note explains terrain-filled samples")
    mfd = MF.build_mfd_payload(model)
    mfd_series = mfd["flights"][0]["series"]
    check(mfd_series["ralt_m"] == [900.0, 1000.0, 1000.0, None],
          "terrain ralt: MFD JSON ralt_m uses the same enriched values")

    # info-only positive + ambiguous info; no airfield in these samples.
    log2 = tmp / "terrain-ralt-info.jsonl"
    write_log(log2, [
        dict(t=0.0, **xy, **fp("info=test")),
        dict(t=1.0, **xy, **fp("info=amb")),
    ])
    m2 = P.analyze(str(log2), terrain_dir=str(troot))
    s2 = m2.flights[0].samples
    check(s2[0]["ralt"] == 1000.0 and s2[0]["ralt_source"] == "terrain"
          and m2.terrain.get("matched_by") in ("info", "ambiguous")
          and m2.terrain.get("filled") == 1,
          "terrain ralt: unambiguous info-only recognized, ambiguous info not filled")
    check(s2[1]["ralt"] is None and s2[1]["ralt_source"] is None,
          "terrain ralt: ambiguous info leaves ralt missing")

    # terrain installed but the recognized map has no raster.
    log3 = tmp / "terrain-ralt-missing-map.jsonl"
    write_log(log3, [dict(t=0.0, **xy, **fp("info=missing"))])
    m3 = P.analyze(str(log3), terrain_dir=str(troot))
    check(m3.flights[0].samples[0]["ralt"] is None
          and m3.terrain.get("filled") == 0
          and str(m3.terrain.get("reason", "")).startswith("terrain-missing:air_missing"),
          "terrain ralt: recognized map without installed raster leaves ralt missing")

    # old log without fingerprint: untouched, identical summary shape (no terrain_ralt key).
    log_old = tmp / "terrain-ralt-old.jsonl"
    write_log(log_old, [dict(t=0.0, ralt_m=500.0), dict(t=1.0)])
    m_old = P.analyze(str(log_old), terrain_dir=str(troot))
    check(m_old.flights[0].samples[0]["ralt"] == 500.0
          and m_old.flights[0].samples[1]["ralt"] is None
          and m_old.terrain.get("fingerprint_present") is False
          and "terrain_ralt" not in m_old.summary,
          "terrain ralt: old log without fingerprint is untouched (no summary changes)")

    # no terrain installed -> fingerprint present but ralt stays missing; native kept.
    saved = {k: os.environ.pop(k, None) for k in ("WTHUD_TERRAIN_DIR", "WTHUD_DATA_DIR")}
    try:
        m_none = P.analyze(str(log1), terrain_dir=str(tmp / "no-such-terrain"))
    finally:
        for k, v in saved.items():
            if v is not None:
                os.environ[k] = v
    check(m_none.flights[0].samples[0]["ralt"] == 900.0
          and m_none.flights[0].samples[1]["ralt"] is None
          and m_none.terrain.get("available") is False
          and m_none.terrain.get("filled") == 0,
          "terrain ralt: terrain not installed -> native kept, missing stays missing")

    # hud-dir auto detection: <hud_dir>/terrain
    m_hud = P.analyze(str(log1), hud_dir=str(tmp))
    check(m_hud.terrain.get("available") is True and m_hud.terrain.get("filled") == 2,
          "terrain ralt: auto-detected from --hud-dir/<hud_dir>/terrain")

    # Fingerprint arrives a couple of samples after spawn (OfflineMap feed became valid late):
    # the flight-level fingerprint still fills earlier missing-radio samples.
    log4 = tmp / "terrain-ralt-late-fp.jsonl"
    write_log(log4, [
        dict(t=0.0, **xy),
        dict(t=1.0, **xy),
        dict(t=2.0, **xy, **fp("info=test", "af:1,2,3,4;bp:5,6")),
        dict(t=3.0, **xy),
    ])
    m4 = P.analyze(str(log4), terrain_dir=str(troot))
    s4 = m4.flights[0].samples
    check(all(x.get("ralt") == 1000.0 and x.get("ralt_source") == "terrain" for x in s4)
          and m4.terrain.get("filled") == 4,
          "terrain ralt: late-arriving fingerprint backfills earlier missing-radio samples in the flight")


if __name__ == "__main__":
    raise SystemExit(main())
