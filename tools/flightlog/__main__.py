#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# SPDX-License-Identifier: AGPL-3.0-or-later
"""命令行入口：``python -m flightlog <日志或回放> [选项]``。

支持两种输入：

* ``wtlog-*.jsonl`` —— WtHud 自己录的飞行日志（原来的主流程）；
* ``*.wrpl`` —— War Thunder 回放，自动调用同目录 ``wrpl-acmi.exe`` 转 ACMI；
* ``*.acmi`` —— 已经转好的 ACMI，跳过转换直接解析（调试/复用）。

示例::

    # JSONL：生成 HTML（默认写到本目录 out/<日志名>.html）
    python -m flightlog ..\\..\\recordings\\wtlog-20261117-131039-jh_7a.jsonl

    # 回放：先看有哪些玩家
    python -m flightlog "D:\\Replays\\xxx.wrpl" --list

    # 回放：给指定玩家出报告（可多人，逗号或重复 --player）
    python -m flightlog xxx.wrpl --player HCN_WT --player "送塟者" --out out/replay.html

    # 只打印统计 JSON（不写 HTML）
    python -m flightlog wtlog-xxx.jsonl --summary

    # 导出 HUD MFD 面板用的机器可读 JSON（schema=1；--mfd-json 是开关，输入仍是位置参数）
    python -m flightlog --mfd-json wtlog-xxx.jsonl --out "%TEMP%\\mfd.json"
    python -m flightlog wtlog-xxx.jsonl --mfd-json         # 不给 --out 时 stdout 输出纯 JSON
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import time
from pathlib import Path
from typing import Any, Dict, List, Optional

from . import picker
from .parse import DEFAULT_GAP_SPLIT_S, LogError, analyze
from .report import (
    DEFAULT_THEME,
    THEME_KEYS,
    load_speed_limits,
    manual_speed_limits,
    write_report,
)

_TOOL_DIR = Path(__file__).resolve().parent


def _utf8_stdout() -> None:
    """Windows GBK 控制台也能打印中文/中文路径。"""
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")  # type: ignore[attr-defined]
        except Exception:
            pass


def default_out_dir() -> Path:
    return _TOOL_DIR / "out"


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="python -m flightlog",
        description=(
            "WtHud 飞行日志 / 回放分析：解析 JSONL 飞行日志或 War Thunder .wrpl 回放，"
            "生成自包含单文件 HTML 报告。"
        ),
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog=(
            "能量定义: Es = alt_m + (tas_kmh/3.6)^2 / (2*9.80665)  # 米\n"
            "回放数据说明: IAS = EAS 近似，姿态/过载由回放位置反演估算，非座舱遥测。\n"
            "默认 HTML 输出目录: " + str(default_out_dir())
        ),
    )
    parser.add_argument(
        "log",
        nargs="?",
        default=None,
        help="wtlog-*.jsonl 日志、.wrpl 回放或 .acmi 文件路径",
    )
    parser.add_argument(
        "--out",
        help="HTML 输出路径（默认 <工具目录>/out/<文件名>.html）；配合 --mfd-json 时是 JSON 输出路径",
        default=None,
    )
    parser.add_argument(
        "--mfd-json",
        dest="mfd_json",
        action="store_true",
        help=(
            "开关：把位置参数指定的输入导出成 WtHud MFD 面板用的机器可读 JSON（schema=1）；"
            "配合 --out 写文件，不给 --out 时把纯 JSON 写到 stdout（不混日志）"
        ),
    )
    parser.add_argument(
        "--surface-preview",
        action="store_true",
        help="生成实验性的「舵面 / 配平 / 指令轴」单页预览（正式报告已内置同源舵面页，"
             "这里用于单独放大查看 / 导出）；默认只画最长一段空中数据",
    )
    parser.add_argument(
        "--surface-preview-all",
        action="store_true",
        help="预览页包含地面段（默认只画空中段，避免动作被压扁）",
    )
    parser.add_argument(
        "--summary",
        action="store_true",
        help="只打印统计摘要 JSON（配合 --out 时同时写出 HTML）",
    )
    parser.add_argument("--png", default=None, help="额外输出 Pillow PNG 预览到该路径")
    parser.add_argument("--title", default=None, help="HTML 页面标题")
    parser.add_argument(
        "--profile",
        default="desktop",
        choices=("desktop", "mobile"),
        metavar="PROFILE",
        help=(
            "默认导出档位：desktop = 横版 16:9（3200×1800，默认）/ mobile = 竖版 3:4"
            "（1200×1600，只用于导出）；屏幕始终显示横版，报告内保存设置可切换"
        ),
    )
    parser.add_argument(
        "--clarity",
        default="high",
        choices=("high", "standard"),
        metavar="CLARITY",
        help=(
            "默认导出清晰度：high = 高清（基准 2×，默认）/ standard = 标准（1×，"
            "PDF 页面尺寸减半）；只影响导出，屏幕始终高清"
        ),
    )
    parser.add_argument(
        "--theme",
        default=DEFAULT_THEME,
        choices=list(THEME_KEYS),
        metavar="THEME",
        help=(
            "HTML 报告美术主题：%s（默认 %s）；只影响 HTML，--mfd-json 模式下忽略"
            % (" / ".join(THEME_KEYS), DEFAULT_THEME)
        ),
    )
    parser.add_argument(
        "--gap",
        type=float,
        default=DEFAULT_GAP_SPLIT_S,
        help="相邻样本间隔超过多少秒就切新架次（默认 %(default)s）",
    )
    parser.add_argument(
        "--vne-kmh",
        dest="vne_kmh",
        type=float,
        default=None,
        metavar="KMH",
        help=(
            "手动指定限速（Vne IAS, km/h）用于「限速预警」批注；"
            "默认自动读 aircraft-limits.json（FM 拉取表）与 airframes.json 的 vneIas"
        ),
    )
    parser.add_argument(
        "--hud-dir",
        dest="hud_dir",
        default=None,
        metavar="DIR",
        help=(
            "aircraft-limits.json / airframes.json / hud-config.json 所在目录；默认用 FlightLog.exe 同目录"
            "（开发时可用它指向 WtHud 发布目录）。离线地形也会从 <DIR>\\terrain 自动探测"
        ),
    )
    parser.add_argument(
        "--terrain-dir",
        dest="terrain_dir",
        default=None,
        metavar="DIR",
        help=(
            "离线地形根目录（含 maps\\<id>\\<id>.data + metadata.json 与 map-signatures.json）；"
            "默认自动探测 WTHUD_TERRAIN_DIR / WTHUD_DATA_DIR\\terrain / FlightLog.exe 旁的 data\\terrain。"
            "仅当日志带地图指纹且识别成功时，用它补齐缺少原生无线电高度的 ralt"
        ),
    )
    parser.add_argument(
        "--list",
        dest="list_players",
        action="store_true",
        help="只列出回放里的玩家（.wrpl / .acmi），不生成 HTML",
    )
    parser.add_argument(
        "--player",
        action="append",
        default=None,
        metavar="NAME",
        help="回放玩家名（可重复或用逗号分隔；也支持 1 起的序号）",
    )
    parser.add_argument(
        "--acmi",
        default=None,
        help="跳过转换，直接解析这个 .acmi（配合 .wrpl 名称用于报告元数据）",
    )
    parser.add_argument(
        "--wrpl-acmi",
        dest="wrpl_acmi",
        default=None,
        help="wrpl-acmi.exe 路径（默认在本工具目录 / FlightLog.exe 旁边查找）",
    )
    parser.add_argument(
        "--keep-acmi",
        dest="keep_acmi",
        type=int,
        default=3,
        metavar="N",
        help="%%TEMP%%\\WtHud\\flightlog 里保留最近几个转换产物（默认 %(default)s，0 = 用完即删）",
    )
    parser.add_argument(
        "--convert-timeout",
        dest="convert_timeout",
        type=float,
        default=900.0,
        metavar="SEC",
        help="单次 wrpl-acmi 转换超时秒数（默认 %(default)s）",
    )
    return parser


def _print_summary_line(model) -> None:
    summary = model.summary
    totals = summary["totals"]
    counts = summary["counts"]
    print(
        "架次 %d | 样本 %d | 事件 %d | 时长 %.1f s | 最大 IAS %.0f km/h | "
        "最大 G %.2f | 能量范围 %s–%s m"
        % (
            counts["flights"],
            counts["samples"],
            counts["events"],
            totals["duration_s"] or 0.0,
            totals["max_ias_kmh"] or 0.0,
            totals["max_ny_g"] or 0.0,
            "--" if totals["energy_min_m"] is None else "%.0f" % totals["energy_min_m"],
            "--" if totals["energy_max_m"] is None else "%.0f" % totals["energy_max_m"],
        )
    )


# ---------------------------------------------------------------------------
# MFD 导出模式（--mfd-json）
# ---------------------------------------------------------------------------


def _say(text: str, stream: str = "stderr") -> None:
    """安全输出一行（PyInstaller ``--noconsole`` 下 stdout/stderr 可能是 None）。"""
    handle = getattr(sys, stream, None)
    if handle is None:
        return
    try:
        handle.write(text + "\n")
        handle.flush()
    except Exception:
        pass


def _mfd_model(target: str, args):
    """读取日志/ACMI 得到 ``LogModel``（MFD 只要模型，不渲染 HTML/SVG）。"""
    from .parse import LogError, analyze
    from .replay import describe_source

    kind = describe_source(target)
    if kind == "wrpl":
        raise LogError(
            "--mfd-json 暂不支持 .wrpl 回放（需要先转 ACMI）；"
            "请给 .jsonl 日志，或把回放转成 .acmi 后再导出"
        )
    if kind == "acmi":
        from .acmi import resolve_players
        from .replay import open_acmi

        session = open_acmi(target)
        names = _split_players(args.player)
        if names:
            chosen = resolve_players(session.players, names)
        else:
            chosen = [max(session.players, key=lambda item: item.updates)]
            _say(
                "MFD: 自动选择样本最多的玩家 %s（可用 --player 指定）"
                % chosen[0].name
            )
        return session.model_for(players=chosen, gap_split_s=args.gap)
    if args.player or args.list_players:
        raise LogError(
            "--player / --list 只对回放（.wrpl / .acmi）有效；JSONL 日志里没有玩家信息"
        )
    return analyze(target, gap_split_s=args.gap,
                   terrain_dir=getattr(args, "terrain_dir", None),
                   hud_dir=getattr(args, "hud_dir", None))


def _mfd_main(args) -> int:
    """``--mfd-json``：导出 MFD JSON。

    ``--mfd-json`` 只是开关，输入仍由位置参数 ``log`` 给出：

    * 给了 ``--out`` → 写 JSON 文件，stdout 保持干净（提示只走 stderr）；
    * 没给 ``--out`` → stdout 只有纯 JSON（HUD 侧走管道时才用，不混任何日志）。
    """
    from .mfd import build_mfd_payload, dump_mfd_json, write_mfd_json
    from .parse import LogError

    target = args.log
    if not target:
        _say(
            "错误: --mfd-json 是开关，需要位置参数指定输入日志，例如："
            'FlightLog.exe --mfd-json "<log.jsonl>" --out "<out.json>"'
        )
        return 2
    if args.summary or args.png or args.list_players:
        _say("错误: --summary / --png / --list 不能和 --mfd-json 一起用")
        return 2
    if args.theme and args.theme != DEFAULT_THEME:
        _say("提示: --theme 只影响 HTML 报告，--mfd-json 模式已忽略（主题 %s）" % args.theme)

    started = time.perf_counter()
    try:
        model = _mfd_model(target, args)
        payload = build_mfd_payload(model)
    except LogError as exc:
        _say("错误: %s" % exc)
        return 2
    except Exception as exc:  # noqa: BLE001 - 自动化调用要拿到明确退出码而不是崩栈
        _say("错误: MFD 导出失败: %s" % exc)
        return 2
    elapsed = time.perf_counter() - started

    if args.out:
        try:
            written = write_mfd_json(payload, args.out)
            size_kb = os.path.getsize(written) / 1024.0
        except OSError as exc:
            _say("错误: 无法写入 %s (%s)" % (args.out, exc))
            return 2
        # 有 --out 时 stdout 保持干净（日志只走 stderr）
        _say("MFD JSON: %s (%.1f KB, %.2f s)" % (written, size_kb, elapsed))
        return 0

    text = dump_mfd_json(payload)
    handle = sys.stdout
    if handle is None:
        _say("错误: 当前程序没有 stdout（窗口模式），请用 --out 指定 JSON 输出路径")
        return 2
    try:
        handle.write(text + "\n")
        handle.flush()
    except OSError as exc:
        _say("错误: 写 stdout 失败: %s" % exc)
        return 2
    return 0


# ---------------------------------------------------------------------------
# 回放模式
# ---------------------------------------------------------------------------


def _split_players(values: Optional[List[str]]) -> List[str]:
    names: List[str] = []
    for value in values or []:
        names.extend(part.strip() for part in value.replace("，", ",").split(",") if part.strip())
    return names


def _print_replay_header(session, kind: str, stream=None) -> None:
    """打印回放/ACMI 概览；``--summary`` 时把这段改到 stderr，保证 stdout 只有 JSON。"""
    stream = stream or sys.stdout
    header = session.scan_result.header
    title = header.title or "（无标题）"
    if kind == "acmi":
        print("ACMI: %s" % Path(session.acmi_path).name, file=stream)
    else:
        print("回放: %s" % Path(session.wrpl_path).name, file=stream)
    print("  场景: %s" % title, file=stream)
    bits = []
    if header.reference_time:
        bits.append("参考时间 %s" % header.reference_time)
    if header.file_version:
        bits.append("ACMI %s" % header.file_version)
    if header.exporter:
        bits.append("导出器 %s" % header.exporter)
    if bits:
        print("  " + " · ".join(bits), file=stream)
    print(
        "  帧 %d · 对象 %d（飞机 %d）· 时长 %s"
        % (
            session.scan_result.frames,
            len(session.scan_result.objects),
            session.scan_result.air_object_count,
            _fmt_seconds(session.scan_result.duration_s),
        ),
        file=stream,
    )
    if session.converted:
        print(
            "  转换: %.2f s（%s）→ %.1f MB"
            % (
                session.convert_s,
                Path(session.converter or "wrpl-acmi.exe").name,
                os.path.getsize(session.acmi_path) / (1024.0 * 1024.0)
                if os.path.isfile(session.acmi_path)
                else 0.0,
            ),
            file=stream,
        )
    else:
        print("  转换: 复用已有 ACMI（0 s）", file=stream)
    print("  扫描: %.2f s" % session.scan_result.scan_s, file=stream)


def _fmt_seconds(value: Optional[float]) -> str:
    if value is None:
        return "--"
    total = int(round(value))
    return "%d:%02d" % (total // 60, total % 60)


def _safe_stem(stem: str) -> str:
    """默认输出文件名：把 ``#``、空格等换成 ``-``（回放名常带这些字符）。"""
    cleaned = re.sub(r"[^0-9A-Za-z\u4e00-\u9fff._-]+", "-", stem or "").strip("-._")
    return cleaned or "report"


def _print_players(session, stream=None) -> None:
    stream = stream or sys.stdout
    players = session.players
    real = sum(1 for player in players if player.has_pilot)
    print("\n玩家（共 %d 个，真人 %d 个；按样本数排序）：" % (len(players), real), file=stream)
    print(picker.format_player_table(players), file=stream)
    print(
        "提示: 用 --player NAME 选择（可多次 / 逗号分隔 / 也可用 1 起的序号）；"
        "无飞行员的 AI 对象名字带 “机型 #id”。",
        file=stream,
    )


def _replay_main(args) -> int:
    from .replay import ReplayError, describe_source, open_acmi, open_replay

    kind = describe_source(args.log)
    keep_acmi = max(0, int(args.keep_acmi))
    session = None
    try:
        if args.acmi:
            kind = "wrpl"
            session = open_replay(
                args.log,
                acmi_path=args.acmi,
                converter=args.wrpl_acmi,
                keep_acmi=keep_acmi,
                timeout_s=args.convert_timeout,
            )
        elif kind == "acmi":
            session = open_acmi(args.log)
        else:
            session = open_replay(
                args.log,
                converter=args.wrpl_acmi,
                keep_acmi=keep_acmi,
                timeout_s=args.convert_timeout,
            )

        info_stream = sys.stderr if args.summary else sys.stdout
        _print_replay_header(session, kind, stream=info_stream)
        if args.list_players:
            _print_players(session, stream=info_stream)
            return 0

        names = _split_players(args.player)
        if not names:
            if not sys.stdin.isatty():
                _print_players(session, stream=info_stream)
                print(
                    "\n错误: 非交互环境必须用 --player 指定玩家（例如 --player 1）。",
                    file=sys.stderr,
                )
                return 2
            picked = picker.prompt_players(session.players)
            if picked is None:
                print("已取消。", file=info_stream)
                return 0
            names = [session.players[index - 1].name for index in picked]

        from .acmi import resolve_players

        chosen = resolve_players(session.players, names)
        print("选择玩家: %s" % "、".join(player.name for player in chosen), file=info_stream)
        model = session.model_for(players=chosen, gap_split_s=args.gap)
        replay_meta = model.meta.get("replay") or {}
        print(
            "  解析: 扫描 %.2f s + 抽取 %.2f s · 架次 %d · 样本 %d"
            % (
                session.scan_result.scan_s,
                replay_meta.get("extract_s") or 0.0,
                len(model.flights),
                model.summary["counts"]["samples"],
            ),
            file=info_stream,
        )
    except ReplayError as exc:
        print("错误: %s" % exc, file=sys.stderr)
        return 2
    finally:
        if session is not None:
            session.cleanup(keep_acmi)

    return _finish_model(args, model, source_stem=Path(args.log).stem)


def _speed_limits(args):
    """读限速表（``--vne-kmh`` 优先，否则 aircraft-limits.json / airframes.vneIas）。"""
    if getattr(args, "vne_kmh", None) is not None:
        limits = manual_speed_limits(args.vne_kmh)
    else:
        limits = load_speed_limits(getattr(args, "hud_dir", None))
    for note in limits.notes:
        print("限速读取: %s" % note, file=sys.stderr)
    return limits


def _profile_label(profile: str, clarity: str) -> str:
    """导出档位 / 清晰度的中文说明（打印状态行用）。"""
    profile_text = (
        "横版 16:9 3200×1800" if profile != "mobile" else "竖版 3:4 1200×1600"
    )
    clarity_text = "高清 2×" if clarity != "standard" else "标准 1×（页面尺寸减半）"
    return "%s · %s" % (profile_text, clarity_text)


def _print_pdf_status(status) -> None:
    """打印 PDF 导出方式：A 预生成（http 直下）/ B 浏览器内生成（file:// 必走）/ 退回打印。"""
    if not status:
        return
    mode = status.get("mode")
    profile = str(status.get("profile") or "desktop")
    clarity = str(status.get("clarity") or "high")
    extra = _profile_label(profile, clarity)
    if mode == "prebuilt":
        browser = os.path.basename(str(status.get("browser") or "browser"))
        print("PDF : %s（%s headless 预生成；默认档位 %s）"
              % (status.get("pdf"), browser, extra))
        print("      报告内页眉「保存」可切横版 / 竖版与高清 / 标准，B 路径按所选档位逐页渲染。")
    elif mode == "inline":
        print("PDF : 浏览器内生成（未找到 Edge/Chrome；报告已内联 jsPDF + html2canvas；"
              "默认档位 %s）" % extra)
    elif mode == "print":
        print("PDF : 浏览器打印（离线 PDF 组件不可用；默认档位 %s）" % extra)
    elif status.get("error"):
        print("PDF : 未生成（%s）" % status.get("error"))


def _finish_model(args, model, source_stem: str) -> int:
    limits = _speed_limits(args)
    profile = getattr(args, "profile", "desktop") or "desktop"
    clarity = getattr(args, "clarity", "high") or "high"
    if args.summary:
        print(json.dumps(model.summary, ensure_ascii=False, indent=2))
        if args.out:
            status: Dict[str, Any] = {}
            out_path = write_report(
                model, args.out, title=args.title, theme=args.theme, limits=limits,
                status=status, profile=profile, clarity=clarity,
            )
            print("\nHTML: %s" % out_path, file=sys.stderr)
            _print_pdf_status(status)
        return 0

    if args.out:
        out_path = Path(args.out)
    else:
        out_path = default_out_dir() / (_safe_stem(source_stem) + ".html")
    status = {}
    written = write_report(
        model, str(out_path), title=args.title, theme=args.theme, limits=limits,
        status=status, profile=profile, clarity=clarity,
    )
    size_kb = os.path.getsize(written) / 1024.0
    print("HTML: %s (%.1f KB)" % (written, size_kb))
    _print_pdf_status(status)
    for item in model.flights:
        vne, source = limits.vne_for(item.vehicle)
        if vne is not None:
            print("限速: %s = %s km/h（%s）" % (item.vehicle or "未知机型",
                                                _fmt_kmh(vne), source))
    _print_summary_line(model)

    if args.png:
        _render_png(model, args.png)
    return 0


def _fmt_kmh(value) -> str:
    try:
        return "%.0f" % float(value)
    except (TypeError, ValueError):
        return "?"


def _render_png(model, target: str) -> None:
    try:
        from .preview_png import PreviewUnavailable, render_preview

        png_path = render_preview(model, target)
        print("PNG : %s" % png_path)
    except PreviewUnavailable as exc:
        print("跳过 PNG: %s" % exc, file=sys.stderr)
    except Exception as exc:  # pragma: no cover - 绘图失败不影响 HTML
        print("PNG 生成失败（已忽略）: %s" % exc, file=sys.stderr)


# ---------------------------------------------------------------------------
# 入口
# ---------------------------------------------------------------------------


def main(argv: Optional[List[str]] = None) -> int:
    _utf8_stdout()
    args = build_parser().parse_args(argv)

    if args.mfd_json:
        return _mfd_main(args)

    if args.surface_preview:
        from .surface_preview import build_preview

        if not args.log:
            _say('错误: --surface-preview 需要位置参数指定日志，例如：FlightLog --surface-preview "<log.jsonl>"')
            return 2
        try:
            written = build_preview(args.log, args.out, args.title,
                                    whole_log=bool(getattr(args, "surface_preview_all", False)))
        except LogError as exc:
            _say("错误: %s" % exc)
            return 2
        except Exception as exc:  # noqa: BLE001 - 预览页失败不该带崩主流程
            _say("错误: 预览页生成失败: %s" % exc)
            return 2
        _say("预览页: %s (%.1f KB)" % (written, os.path.getsize(written) / 1024.0), "stdout")
        return 0

    if not args.log:
        _say('错误: 缺少输入文件（位置参数 log；MFD 导出用 --mfd-json "<log.jsonl>"）')
        return 2

    from .replay import describe_source

    kind = describe_source(args.log)
    if kind in ("wrpl", "acmi") or args.acmi or args.list_players or args.player:
        if kind == "jsonl" and (args.list_players or args.player):
            print(
                "错误: --list / --player 只对回放（.wrpl / .acmi）有效；"
                "JSONL 日志里没有玩家信息。",
                file=sys.stderr,
            )
            return 2
        return _replay_main(args)

    try:
        model = analyze(args.log, gap_split_s=args.gap,
                        terrain_dir=getattr(args, "terrain_dir", None),
                        hud_dir=getattr(args, "hud_dir", None))
    except LogError as exc:
        print("错误: %s" % exc, file=sys.stderr)
        return 2

    return _finish_model(args, model, source_stem=Path(args.log).stem)


if __name__ == "__main__":
    raise SystemExit(main())
