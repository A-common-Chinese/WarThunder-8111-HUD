#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# SPDX-License-Identifier: AGPL-3.0-or-later
"""把解析后的飞行日志渲染成一个**自包含单文件 HTML（翻页式）**。

特点：

* **翻页视图**：第 1 页是概览（汇总卡片 + 比能量缩略图），之后每个数据主题一页
  （速度 / 高度 / 比能量 Es / dEs/dt / Vy / 迎角与过载 / 姿态），多架次时最后追加
  "全局总览"页；每页固定铺满视口，不做长滚动。
* 翻页交互：底部 ``‹ 上一页`` / ``下一页 ›``、页码 ``第 3 / 8 页``、圆点导航、
  左右两侧大按钮，键盘 ←/→、PageUp/PageDown、Home/End 均可翻页；
* 多架次：页眉的架次选择器切换后，**当前页**的曲线换成该架次（事件竖线/标签保留）；
* 速度页顶部显示**平均 IAS / TAS / Mach**，起止时间可手动设置（默认整个架次），
  所选区间在图上用浅色底纹 + 边界虚线标出、平均值画成对应颜色的水平虚线；
* 图表全部用内联 SVG 在 Python 侧画好，**浏览器禁用脚本也能看到全部图**；
  曲线是**三次贝塞尔平滑**（Catmull-Rom 切线 + Fritsch–Carlson 限幅，零过冲），
  相邻样本间隔 > 1 s 的"数据中断"处实线断开、补一条虚线贝塞尔桥 + 淡灰竖带/斜纹，
  图下 legend 加 ``GAP 数据中断 2.66s · T+00:19``；概览页有「数据完整性」一行
  （样本 / 空洞 / 最大间隔 / >1 s 中断数）；
* 内联 JS 只负责"锦上添花"：翻页、架次切换、鼠标悬停十字线 + 数值浮窗；
* **曲线显示/隐藏开关**：图例项即开关（点按隐藏/显示、双击 solo 只看这一条），每张图
  图例行右侧有「全部显示 / 仅看主线 / 重置」；速度页 Mach、高度页雷达高度、姿态页
  Roll rate 默认隐藏（「仅看主线」= 恢复这份默认清单，「重置」= 清记忆 + 回默认），
  状态按「日志文件名 + 页号」存 localStorage，各页互不影响、重开保持；
  隐藏时图例变灰划掉、曲线/面积/断口桥/关联批注一起隐藏，PDF/打印只输出当前可见曲线；
* 事件（死亡 / 复活 / 换机型 / 击落）以竖线 + 标签画在每条时间轴上方，并贯穿全部图表；
  击落（``kill``，0.5.2 起）用青绿/蓝竖线，图下 legend 补一行 ``KILL 击落 <target> · T+mm:ss``；
  数据中断（``gap``，0.5.3 起日志才有）不画事件竖线，用断口虚线桥 + 竖带表示，
  legend 补 ``GAP 数据中断 <秒>s · T+mm:ss``（老日志没有 gap 事件也能按样本间隔自动检测）；
* **6 套美术主题**（``--theme blueprint|glass|manual|tactical|clean|mfd``，
  默认 ``blueprint`` = A 工程蓝图：深蓝图纸底 + 坐标纸网格 + 每页图框/图号
  （``FIG. 03 · 比能量高度``）+ 页脚 ``SHEET n/N``（屏幕）/ ``SHEET (n+1)/(N+1)``
  （打印、PDF，封面算第 1 页）
  + 右下角标题栏）；
  配色集中在 :data:`THEMES` 里，通过 CSS 变量输出，图表曲线/网格/事件线/统计卡
  全部取自同一份主题配置；
* **审阅批注**：按日志自动计算每页最多 2 条（速度页 = 最大 IAS + 限速预警；高度页 =
  最低气压高度；Es 页 = Es 最低点 + 2 s 滑动平均 dEs/dt 最负的断崖**区间**；迎角/过载页 =
  最大过载；姿态页不批注；死亡/坠毁竖线每页保留，只在概览/能量页加圈；
  击落竖线每页保留、legend 每页补 KILL 行，不进数据批注）。
  屏幕 = 红色十字/方框 + 浅色标注条；打印/PDF = 手绘双圈 + 打字机短注；
  Es 断崖区间不用竖带/括号，而是在同一 Es 曲线上叠一条**加粗红线**（屏幕亮红、
  打印深红、复盘卡蜡笔红），标注条放区间上方；时间相近（<10 s）的批注自动合并；
* **保存二级页**：页眉「保存」→「保存设置」模态：PDF 完整版 / PNG 单张复盘卡、
  保留批注开关。PNG 复盘卡 = 生成报告时 Python 画好的内嵌 SVG（档案袋风格），
  JS 序列化 SVG → canvas → PNG 下载；PDF 完整版 = **封面（第 1 页，直接复用 PNG
  复盘卡 SVG，与「保留批注」开关联动）+ N 页内容**（N 由实际内容页数决定：``file://`` 下用内联
  jsPDF + html2canvas 逐页渲染后真下载（Chromium 会拦 ``<a download>``），
  http(s) 下优先下载 headless 预生成的同名 PDF；封面只在打印/PDF 里出现，
  屏幕不显示、不进翻页 pager、不影响 localStorage 页号；
* **双版式（0.5.10 内）**：同一份单文件 HTML 里同时渲染 **横版 16:9（3200×1800，基准 2×）**
  与 **竖版 3:4（1200×1600）** 两套页面 —— 屏幕按横版 16:9 设计画布等比缩放到窗口，
  竖版页面默认隐藏、只在导出时启用。保存设置页新增「版式」与「清晰度」两项：
  横版 / 竖版 × 高清（基准 2×）/ 标准（1×，物理尺寸减半）；页数 / 页码 / 页脚 /
  PDF 进度 / 保存设置文案全部按「当前版式内容页数 + 封面」动态（横版 10 内容页 = 11 页
  PDF，竖版把舵面页拆成 2 页 → 11 内容页 = 12 页 PDF；无舵面数据各少 1 页）。
  PNG 复盘卡也分两版（横版 3200×1800 / 竖版 1200×1600，竖版按标题 / 字段 / 主图 /
  legend / 备注重排）；清晰度同样作用于 PNG（标准 = 半分辨率）。
* **框选时间段（0.5.10 1/2）**：在**任意一张图**上按住拖动 > 4 px 即进入框选（半透明
  选区矩形），松手后把该时间区间同步到**所有页 / 所有图**（含舵面页 4 面板、竖版
  3:4 页面、概览缩略图、概览 KPI / 数据完整性 / 架次摘要），并**自动把显示范围切到
  「选区」**；双击任意图复位到全程（同时清空选区）；翻页 / 切架次后选区保持。
  页眉工具条显示「已选 mm:ss–mm:ss · 共 X s」并高亮「复位」；
  ``Esc`` 也能复位。拖拽与悬停十字线互不冲突（阈值以下算悬停）。
  **不做**双滑块（后续再说）。
* **像素包络抽稀**：长日志不再"等距每 N 个样本取一个"（尖峰会被跳掉、噪声混叠成
  实心块），改为**按屏幕像素列取 min/max 包络**（每列最多 2 点，列内极差 < 0.6 px
  只留 1 点），画成上下交错的 zigzag 折线 —— 峰谷一定保留，点数 ≤ 2×像素宽。
  框选缩放后内联 JS 用同一套包络按新区间重新分桶，放大后细节变多、缩小也不糊。
  舵面页的灰阶梯 / 指令轴细线、差值面板同样适用；图例 / 批注 / 打印墨色规则不变。
* **显示范围（全程 / 选区）**：页眉工具条的「显示：全程 / 显示：选区」不是只切顶部统计，
  而是**整份报告的视图范围** —— 切换后所有图表、概览 KPI（时长 / 采样率 / 最大 IAS /
  最大 G / 比能量范围 / 事件数）、架次摘要、数据完整性（区间内样本 / 空洞 / 中断）与
  舵面页统计一起重画。两者状态分开：切回「全程」时选区**仍然保留**（顶部继续显示
  「已选 mm:ss–mm:ss」），再点「显示：选区」回到原区间；「复位 / 双击」才清除选区。
  概览 KPI 的区间值用当前活动架次的原始样本在区间内重算（标签加「（区间）」后缀）。
* **导出跟随显示范围**：保存设置里的 PDF / PNG 走当前显示范围 —— 显示范围 = 选区时
  PDF 的每页只画区间（时间轴 / 网格 / 标注 / 概览 KPI 全部按区间；封面与 PNG 复盘卡
  **始终全程**）；显示范围 = 全程时即使保留着选区也按全程导出。
  A 预生成 PDF 是静态文件，**只有显示范围 = 选区时强制走 B**（浏览器内逐页
  html2canvas + jsPDF，较慢，设置页会提示）；全程视图下 http 仍可直下预生成 PDF。
* 不依赖任何外部资源（无 CDN / 图片 / 外链脚本），离线双击即看。

坐标/面板配置集中在文件开头的常量里；配色与字体栈见 ``THEMES``。
"""

from __future__ import annotations

import base64
import bisect
import hashlib
import html
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple

from .parse import EVENT_LABELS, Flight, LogModel, average_speed

try:  # 离线 PDF 回退（方案 B）的 base64 资源；缺失时报告退化为 HTML 打印
    from .vendor import assets as _PDF_VENDOR
except Exception:  # pragma: no cover - 只在裁剪过的发行包里发生
    _PDF_VENDOR = None

# ---------------------------------------------------------------------------
# 版式与配色
# ---------------------------------------------------------------------------

#: 清晰度档位（保存设置里的「清晰度」）：
#:
#: * ``high`` = 基准 2×（默认）：横版 3200×1800、竖版 1200×1600；
#: * ``standard`` = 1×：横版 1600×900、竖版 600×800。
#:
#: 「标准」只用于导出（屏幕始终高清）；字号 / 版式不随清晰度变化 —— 变的只是
#: 导出时按 ``physical / design`` 乘的渲染倍率（A 打印 = ``zoom``，B = html2canvas
#: ``scale`` + jsPDF 页面尺寸，PNG = canvas 尺寸）。
CLARITY_HIGH = "high"
CLARITY_STANDARD = "standard"
CLARITY_KEYS: Tuple[str, ...] = (CLARITY_HIGH, CLARITY_STANDARD)
CLARITY_LABELS: Dict[str, str] = {
    CLARITY_HIGH: "高清（基准 2×）",
    CLARITY_STANDARD: "标准（1×）",
}


@dataclass(frozen=True)
class PageProfile:
    """一个页面档位（横版 / 竖版）的全部版式参数。

    尺寸分两层：

    * ``width`` / ``height`` —— **高清物理像素**（基准 2×）。PNG 复盘卡、PDF 页面
      尺寸、``@page`` 都用它；
    * ``design_w`` / ``design_h`` —— **版式设计坐标系**（CSS 布局单位）。同一份 CSS
      同时服务两个档位：打印时按 ``zoom = width / design_w`` 放大到物理像素，
      所以字号 / 图例 / 边框在画布上的相对大小不随清晰度变化。

    SVG 图表用 ``view_w`` 作为 viewBox 宽度：竖版把 viewBox 宽度调小（1200），
    图表文字在 1200 宽的页面上相对更大（"竖版字号放大"），图表高度按页面可用
    高度单独配比，避免 ``preserveAspectRatio="none"`` 把文字拉变形。
    """

    key: str
    #: 保存设置里的显示名，如「横版 16:9（电脑）」
    label: str
    #: 比例短标签，如 "16:9"
    short: str
    #: 高清物理像素（基准 2×）
    width: int
    height: int
    #: 版式设计坐标系（CSS 布局单位；打印按 zoom 放大到物理像素）
    design_w: int
    design_h: int
    #: SVG viewBox 宽度与左右边距（viewBox 单位）
    view_w: float
    margin_l: float
    margin_r: float
    #: 各类图表的 viewBox 高度（按页面实际可用高度配比）
    page_chart_h: float
    thumb_chart_h: float
    global_chart_h: float
    surface_chart_h: float
    #: 舵面页拆页规则：每页放几张图（横版 1 页 4 张；竖版 2 页 × 2 张）
    surface_split: Tuple[int, ...]
    #: 复盘卡 / PDF 封面尺寸
    card_w: int
    card_h: int
    #: 图例换行更积极（竖版页面窄）
    legend_column: bool
    #: 页脚 bottom（设计 px）
    footer_bottom: float
    #: DOM id 前缀 —— 同一份 HTML 里两版共存，图表 / 页面 id 必须唯一
    id_prefix: str
    page_id_prefix: str
    #: 复盘卡 SVG id 后缀（PNG 两份卡 / PDF 封面两版互不撞 id）
    card_suffix: str

    @property
    def render_scale_high(self) -> float:
        """高清：设计坐标 → 物理像素的倍率。"""
        return self.width / float(self.design_w)

    @property
    def standard_width(self) -> int:
        return int(round(self.width / 2.0))

    @property
    def standard_height(self) -> int:
        return int(round(self.height / 2.0))

    def render_scale(self, clarity: str = CLARITY_HIGH) -> float:
        """清晰度 → 渲染倍率（设计坐标 → 物理像素）。"""
        if clarity == CLARITY_STANDARD:
            return self.standard_width / float(self.design_w)
        return self.render_scale_high

    def physical_size(self, clarity: str = CLARITY_HIGH) -> Tuple[int, int]:
        """清晰度 → 物理像素尺寸（PNG / PDF 页面）。"""
        if clarity == CLARITY_STANDARD:
            return self.standard_width, self.standard_height
        return self.width, self.height

    def pdf_pages(self, content_pages: int) -> int:
        """PDF 总页数 = 封面（1）+ 内容页。"""
        return int(content_pages) + 1


#: 两个版式档位。屏幕 / 默认导出 = ``desktop``（横版 16:9）；``mobile``（竖版
#: 3:4）只用于导出（保存设置里选竖版时）。
PROFILES: Dict[str, PageProfile] = {
    "desktop": PageProfile(
        key="desktop",
        label="横版 16:9（电脑）",
        short="16:9",
        width=3200,
        height=1800,
        design_w=1600,
        design_h=900,
        view_w=1500.0,
        margin_l=78.0,
        margin_r=96.0,
        page_chart_h=730.0,
        thumb_chart_h=620.0,
        global_chart_h=215.0,
        surface_chart_h=165.0,
        surface_split=(4,),
        card_w=3200,
        card_h=1800,
        legend_column=False,
        footer_bottom=14.0,
        id_prefix="",
        page_id_prefix="",
        card_suffix="-cover",
    ),
    "mobile": PageProfile(
        key="mobile",
        label="竖版 3:4（手机）",
        short="3:4",
        width=1200,
        height=1600,
        design_w=1200,
        design_h=1600,
        view_w=1200.0,
        margin_l=62.0,
        margin_r=76.0,
        page_chart_h=1490.0,
        thumb_chart_h=1200.0,
        global_chart_h=450.0,
        surface_chart_h=620.0,
        surface_split=(2, 2),
        card_w=1200,
        card_h=1600,
        legend_column=True,
        footer_bottom=18.0,
        id_prefix="m",
        page_id_prefix="m-",
        card_suffix="-cover-m",
    ),
}

#: 默认档位 = 横版 16:9（屏幕浏览 + 横版 PDF/PNG）。
DEFAULT_PROFILE_KEY = "desktop"
PROFILE_KEYS: Tuple[str, ...] = ("desktop", "mobile")

#: 当前渲染档位（由 :func:`_apply_profile` 切换；单进程渲染，不做并发保护）。
ACTIVE_PROFILE: PageProfile = PROFILES[DEFAULT_PROFILE_KEY]

#: SVG 内部坐标系宽度。页面用 preserveAspectRatio="none" 铺满容器，
#: 因此这个值只决定"文字/线宽在多少 viewBox 单位里多大"，不决定实际像素。
VIEW_W = ACTIVE_PROFILE.view_w
MARGIN_L = ACTIVE_PROFILE.margin_l
MARGIN_R = ACTIVE_PROFILE.margin_r
PLOT_LEFT = MARGIN_L
PLOT_RIGHT = VIEW_W - MARGIN_R
PLOT_W = PLOT_RIGHT - PLOT_LEFT
PAD_TOP = 14.0
PAD_BOTTOM = 26.0

#: 单页图表的 viewBox 高度（页面铺满时按容器比例拉伸）
PAGE_CHART_H = ACTIVE_PROFILE.page_chart_h
#: 概览页比能量缩略图的 viewBox 高度
THUMB_CHART_H = ACTIVE_PROFILE.thumb_chart_h
#: 全局总览页每张堆叠图的高度
GLOBAL_CHART_H = ACTIVE_PROFILE.global_chart_h
#: 舵面页每张堆叠图的高度
SURFACE_CHART_H = ACTIVE_PROFILE.surface_chart_h

#: 单条曲线最多画多少个点（超过就等距抽稀；悬停数据仍是全量）。
#: 0.5.10 起真正的降采样改用**像素包络**（见 :func:`_envelope`）：这个常量只剩
#: 兼容意义（复盘卡 / ES 高亮段等仍按它限点数），报告曲线不再按它等距抽稀。
MAX_SVG_POINTS = 1800
#: 全局总览抽稀目标点数
MAX_OVERVIEW_POINTS = 2600

#: 像素包络抽稀：每"屏幕像素列"保留该列内样本的最小值 / 最大值（峰谷不丢）。
#: 列数 = 绘图区在设计坐标下的宽度（横版 ≈ 1414 px、竖版 ≈ 1062 px），
#: 因为 SVG 用 ``preserveAspectRatio="none"`` 铺满容器，1 个 viewBox 单位 ≈ 1 个
#: 设计像素（横版 viewBox 1500 / 设计 1600，乘 1600/1500）。
ENVELOPE_MIN_SPREAD_PX = 0.6
#: 点数超过「像素列数 × 该倍率」才启用包络（低于它点没丢，仍画贝塞尔平滑）。
ENVELOPE_TRIGGER = 2.0
#: 仅供 A/B 截图证据：``FLIGHTLOG_LEGACY_DECIMATE=1`` 时退回 0.5.10 之前的
#: "按 :data:`MAX_SVG_POINTS` 等距抽稀"（用同一份日志对照，证明包络不丢峰谷）。
#: 正常生成报告不设置，行为与旧版一致。
LEGACY_DECIMATE = str(os.environ.get("FLIGHTLOG_LEGACY_DECIMATE", "")).strip().lower() in (
    "1", "true", "yes", "on",
)
#: 序列在两条曲线之间断开的时间阈值（秒）：相邻样本间隔 > 1 s 视为一次**数据中断**，
#: 实线断开、改画虚线贝塞尔桥（8111 轮询卡顿时录制样本会出现这种空洞）。
PATH_GAP_S = 1.0
#: 概览「数据完整性」里"空洞"的判定阈值（秒）：相邻样本间隔 > 0.2 s 计一处。
#: 用户实测 220101 文件（104 s / 2088 样本）按这个口径正好 43 处。
GAP_HOLE_S = 0.2
#: 超过这个跨度的空洞不再当"轮询卡顿"：达到架次切分阈值（DEFAULT_GAP_SPLIT_S = 30 s）
#: 说明是换局 / 长时间暂停，画插值桥反而误导，保持断开（也不进 legend）。
GAP_BRIDGE_MAX_S = 30.0
#: gap 事件与自动检测空洞的时间容差（秒），用于合并去重。
GAP_MERGE_S = 1.5
#: 中断的表现参数：虚线贝塞尔桥 / 淡灰竖带 / 斜纹
GAP_BRIDGE_OPACITY = 0.42
GAP_BRIDGE_WIDTH = 1.35
GAP_BAND_OPACITY = 0.06
GAP_HATCH_OPACITY = 0.38

#: 默认主题 = A 工程蓝图（用户选定的形态）。
DEFAULT_THEME = "blueprint"


def _alpha(color: str, suffix: str) -> str:
    """给 ``#RRGGBB`` 追加 alpha（``#RRGGBBAA``）；其它写法原样返回。"""
    if len(color) == 7 and color.startswith("#"):
        return color + suffix
    return color


# ---------------------------------------------------------------------------
# 审阅批注参数
# ---------------------------------------------------------------------------

#: 同一页上两条批注的时间差小于该值（秒）时合并成一条。
ANNOTATION_MERGE_S = 10.0
#: 每页最多几条批注（合并后仍受此上限约束）。
ANNOTATION_MAX_PER_PAGE = 2
#: Es 断崖：dEs/dt 的滑动平均窗口（秒）。
ANNOTATION_SMOOTH_S = 2.0
#: Es 断崖区间：向左右扩展，直到滚动 dEs/dt 回到「核心最负值的这个比例」以内。
#: 0.30 = 核心值的 30%（即 ``abs(rate) <= abs(core_rate) * 0.30`` 时停）。
ES_RANGE_RECOVER_RATIO = 0.30
#: Es 断崖区间的最长时长（秒）；30% 阈值迟迟不满足时按这个上限截断。
ES_RANGE_MAX_S = 10.0
#: Es 断崖区间与 Es 最低点距离小于该值（秒）时合并成「断崖段至最低点」复合批注。
ES_RANGE_MERGE_MIN_S = 10.0
#: 区间批注的表现色（复盘卡红蜡笔，与批注圈同色）。
ES_RANGE_COLOR = "#B0362A"
#: 屏幕层「曲线加粗标红」的红色（比蜡笔红更亮，压在 Es 曲线上仍能看清）。
ES_HIGHLIGHT_COLOR = "#FF7A6B"
#: 打印 / PDF 层的深红墨色（打印态不发光，用深红更接近红笔）。
ES_HIGHLIGHT_PRINT_COLOR = "#8E2A24"
#: 加粗高亮线的线宽（px，带 ``vector-effect: non-scaling-stroke``）。
ES_HIGHLIGHT_WIDTH = 2.6
#: 打印 / 复盘卡的线宽（略细一点，避免盖住打字机标注）。
ES_HIGHLIGHT_PRINT_WIDTH = 4.2
#: 高亮线不透明度（盖住原曲线但仍透出一点走向）。
ES_HIGHLIGHT_OPACITY = 0.62
#: 端点小圆点半径（px）。
ES_HIGHLIGHT_DOT_R = 2.0

# ---------------------------------------------------------------------------
# PDF 导出：方案 A = 本机 Edge/Chrome headless 预生成 PDF；方案 B = 浏览器内联库
# ---------------------------------------------------------------------------
#
# A（http 场景首选）：写完 HTML 后找本机 Chrome/Edge，跑
#   --headless=new --disable-gpu --no-pdf-header-footer --print-to-pdf=<同名>.pdf <html>
# 成功就把 PDF 的相对文件名写进 ``<body data-pdf="...">``。
#
# B（file:// 场景必须）：Chromium 在 ``file://`` 页面里会拦截 ``<a download>``
# （没有常规 origin，等于跨源），只能打开 PDF 查看器、不能真下载。所以报告**始终**
# 内联 jsPDF + html2canvas（见 ``vendor/``）：按钮在 ``location.protocol === "file:"``
# 时一律走 B，逐页渲染 N 页（封面 + N−1 页内容）后 ``doc.save("report.pdf")``
# 真下载；http/https 场景有 ``data-pdf`` 才直接用预生成文件，没有也退 B。

#: 环境变量：显式指定浏览器可执行文件（排在最优先；便于测试/便携环境）。
PDF_BROWSER_ENV = "FLIGHTLOG_PDF_BROWSER"
#: 环境变量：设为 1 时完全跳过 PDF 预生成（selftest / 只需 HTML 的场景）。
PDF_DISABLE_ENV = "FLIGHTLOG_NO_PDF"
#: headless 打印超时（秒）。慢机器 / 冷启动 Edge 可能 10~20 s。
PDF_PRINT_TIMEOUT_S = 180.0
#: headless 打印参数（顺序固定，便于 selftest 断言）。
PDF_PRINT_FLAGS = (
    "--headless=new",
    "--disable-gpu",
    "--no-pdf-header-footer",
    "--no-first-run",
    "--no-default-browser-check",
    "--disable-extensions",
    "--disable-background-networking",
)
#: 本机常见浏览器路径（%ProgramFiles% 等由 ``_browser_paths`` 展开）。
#: Chrome 放前面：本机实测 Chrome headless 打印 ~3 s，Edge 冷启动可达 8~15 s。
PDF_BROWSER_CANDIDATES = (
    (r"%ProgramFiles%\Google\Chrome\Application\chrome.exe", "chrome"),
    (r"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe", "chrome"),
    (r"%LOCALAPPDATA%\Google\Chrome\Application\chrome.exe", "chrome"),
    (r"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe", "edge"),
    (r"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe", "edge"),
    (r"%LOCALAPPDATA%\Microsoft\Edge\Application\msedge.exe", "edge"),
)


#: 蓝图主题的结构样式（网格 / 图框 / 图号 / 页脚 / 标题栏 / 保存设置页）。
BLUEPRINT_CSS = """
/* ===== A 工程蓝图：深蓝图纸 / 坐标纸网格 / 图框 / 图号 / 标题栏 ===== */
body{
  background:
    radial-gradient(ellipse at 50% 38%,#0e365e 0%,#0B2A4A 46%,#061c33 100%) fixed;
}
header{
  background:linear-gradient(180deg,#0c3054,#092646);
  border-bottom:1.5px solid #8fc6e8b3;
  box-shadow:inset 0 -1px 0 #8fc6e82e;
  padding:10px 26px 8px;
}
header h1{font-family:var(--font-title);font-size:21px;font-weight:700;letter-spacing:1.8px}
header h1::before{
  content:"WT-FL · ";font-family:var(--font-num);font-size:11px;font-weight:400;
  letter-spacing:.2em;color:var(--muted);vertical-align:middle;margin-right:6px;
}
.subline{font-family:var(--font-num);letter-spacing:.05em;font-size:11.5px}
.subline code{background:#0e3a63;border:1px solid #8fc6e84d;letter-spacing:.04em}
.flights .flabel{font-family:var(--font-num);letter-spacing:.14em}
.fbtn,.fselect{border-radius:var(--radius-xs)}
.fbtn{font-family:var(--font-num);letter-spacing:.08em;background:#0e3557;
  border-color:#8fc6e873;color:#cfe6f8}
.fbtn:hover{border-color:#e6f4ff;color:#fff;background:#14476f}
.fbtn.active{background:#F2EBD8;border-color:#f2ebd8;color:#0a2540;font-weight:700}
.header-save{background:#F2EBD8;color:#0A2540;border-color:#F2EBD8;font-weight:700;
  letter-spacing:.18em;padding:4px 18px}
.header-save:hover{background:#fff;border-color:#fff;color:#0A2540}
.page{padding:32px 34px 46px}
.page::before{content:"";position:absolute;inset:10px;border:1.4px solid #8fc6e8b3;
  pointer-events:none;z-index:0}
.page::after{content:"";position:absolute;inset:15px;border:.6px solid #8fc6e880;
  pointer-events:none;z-index:0}
.page>*{position:relative;z-index:1}
.page-head{border-bottom:1px solid #8fc6e84d;padding-bottom:4px;align-items:baseline}
.page-title{font-family:var(--font-title);font-size:18px;font-weight:700;letter-spacing:1.2px}
.page-title::before{content:"FIG. " attr(data-fig) " · ";
  font-family:var(--font-num);font-weight:400;font-size:12.5px;letter-spacing:.1em;
  color:var(--muted)}
.page-sub{font-family:var(--font-num);font-size:11.5px;letter-spacing:.05em}
.page-right{font-family:var(--font-num);font-size:11.5px;letter-spacing:.08em}
/* 图号由 Python 按真实页序写成 data-fig（attr()），不用 CSS counter：
   屏幕翻页时其它页 display:none，Chrome 不给不渲染的元素计数（会永远 FIG. 01）。 */
.chart-wrap{border:1px solid #8fc6e84d;background:linear-gradient(180deg,#0a2744,#0b2a4a)}
.chart-svg text{letter-spacing:.07em}
.card,.avgbar{background:#0c2e50;border-color:#8fc6e859;border-radius:var(--radius-sm)}
.card .k,.card span{font-family:var(--font-num);letter-spacing:.08em}
.card b{font-family:var(--font-num)}
.badges span{background:#0d3357;border-color:#8fc6e859;font-family:var(--font-num);
  letter-spacing:.06em}
.legend{font-family:var(--font-num);letter-spacing:.05em}
.pager{background:#08213a;border-top:1px solid #8fc6e859}
.pbtn{font-family:var(--font-num);letter-spacing:.08em;background:#0d3357;
  border-color:#8fc6e873}
.pbtn:hover:not(:disabled){background:#14476f;border-color:#e6f4ff}
.dot.active{background:#e6f4ff;box-shadow:0 0 0 3px #8fc6e83d}
.hint,.side{font-family:var(--font-num)}
.side{background:#0a2744e6;border-color:#8fc6e859}
/* chrome：坐标纸网格 / 注册标记 / 页脚 / 右下角标题栏 */
.bp-chrome{position:absolute;inset:0;pointer-events:none;z-index:0}
.bp-grid{position:absolute;inset:0;
  background:
    repeating-linear-gradient(0deg,transparent 0 19px,#8fc6e80e 19px 20px),
    repeating-linear-gradient(90deg,transparent 0 19px,#8fc6e80e 19px 20px),
    repeating-linear-gradient(0deg,transparent 0 99px,#8fc6e81a 99px 100px),
    repeating-linear-gradient(90deg,transparent 0 99px,#8fc6e81a 99px 100px)}
.bp-reg{position:absolute;width:17px;height:17px;opacity:.85}
.bp-reg::before,.bp-reg::after{content:"";position:absolute;background:#8fc6e8}
.bp-reg::before{left:0;top:8px;width:17px;height:1px}
.bp-reg::after{left:8px;top:0;width:1px;height:17px}
.bp-reg.tl{left:24px;top:12px}.bp-reg.tr{right:24px;top:12px}
.bp-reg.bl{left:24px;bottom:24px}.bp-reg.br{right:24px;bottom:24px}
.bp-foot{position:absolute;left:34px;right:30px;bottom:14px;height:24px;
  display:flex;align-items:stretch;justify-content:space-between;gap:10px;
  font-family:var(--font-num);font-size:9px;letter-spacing:.16em;color:var(--muted)}
.bp-sheet{display:flex;align-items:center;border:1px solid #8fc6e859;padding:0 9px;
  color:#cfe6f8;white-space:nowrap}
/* 打印/PDF 专用页脚：统一编号 (n+1)/(N+1)（PDF 第 1 页是封面）。屏幕隐藏，
   只在 @media print 与方案 B 的 body.pdf-capture 里显示（见 BLUEPRINT_PRINT_CSS）。 */
.bp-sheet-print{display:none;align-items:center;border:1px solid #8fc6e859;padding:0 9px;
  color:#cfe6f8;white-space:nowrap}
.bp-tb{display:flex;border:1px solid #8fc6e859;background:#08213a8c}
.bp-tb span{display:flex;flex-direction:column;justify-content:center;gap:1px;padding:1px 9px;
  border-left:1px solid #8fc6e84d;min-width:0}
.bp-tb span:first-child{border-left:0}
.bp-tb em{font-style:normal;font-size:7px;letter-spacing:.18em;color:#7fa8c8}
.bp-tb b{font-weight:400;font-size:9.5px;letter-spacing:.1em;color:#e6f4ff;white-space:nowrap}
/* 保存设置（二级页 / 模态）——颜色由蓝图主题接管 */
.save-dialog{background:linear-gradient(180deg,#0e3358,#0a2744);border:1.4px solid #8fc6e8b3;
  box-shadow:0 0 0 6px #02101f66,0 30px 70px #000a;color:#e6f4ff}
.save-head{border-bottom-color:#8fc6e859}
.save-head b{font-family:var(--font-title);letter-spacing:2px}
.save-head span{color:#9cc8e6}
.save-group{border-color:#8fc6e84d;background:#0a274466}
.save-label{color:#9cc8e6}
.save-opt{border-color:#8fc6e84d}
.save-opt i,.save-check i{color:#9cc8e6}
.save-foot{border-top-color:#8fc6e859}
.save-dialog .save-btn.ghost{background:transparent;color:#cfe6f8;border-color:#8fc6e873}
.save-dialog .save-btn.ghost:hover{border-color:#e6f4ff;color:#fff;background:#14476f}
"""

#: 蓝图主题的打印样式：白/米底档案纸 + 图号/页脚 + 手绘红圈 + 逐页分页。
BLUEPRINT_PRINT_CSS = """
/* ===== 打印 / PDF：C 档案袋纸张风格（白/米底 + 图号 + 页脚 + 手绘圈注） ===== */
/* 页面尺寸（@page / width / height / zoom）由 _print_page_css() 按档位与清晰度生成，
   这里只管纸张颜色 / 页脚 / 墨色。 */
html,body{height:auto!important;overflow:visible!important;background:#fff!important}
body{
  background:#fff!important;color:#2B2418!important;
  -webkit-print-color-adjust:exact;print-color-adjust:exact;
}
.app{height:auto;display:block}
header{display:none!important}
main{position:static;display:block;min-height:0}
.page{
  position:relative!important;inset:auto!important;display:flex!important;
  flex-direction:column;overflow:hidden;background:#F6F1E3!important;color:#2B2418!important;
  border:0!important;
}
.page:last-child{page-break-after:auto;break-after:auto}
.page::before{border-color:#8A734C!important}
.page::after{border-color:#B7A483!important}
.pager,.side,.hint,.header-save,.save-btn,.save-modal,#debrief-src,#tip{display:none!important}
.nav-hint{display:none!important}
html{
  --bg:#F6F1E3;--panel:#FBF7EC;--panel2:#F2EBD8;--line:#B7A483;--line-strong:#8A734C;
  --text:#2B2418;--muted:#6B5B41;--muted2:#6B5B41;--accent:#8E2A24;--accent2:#8A5A2B;
  --danger:#A8322B;--ok:#2F6B3A;--header-bg:#F6F1E3;--header-border:#8A734C;
  --subline-code-bg:#F2EBD8;--btn-bg:#F2EBD8;--btn-fg:#4A3D2A;--btn-border:#B7A483;
  --btn-active-bg:#E8DCC0;--btn-active-fg:#2B2418;--chip-bg:#F2EBD8;--chip-border:#B7A483;
  --chip-fg:#6B5B41;--chip-b:#2B2418;--card-bg:#FBF7EC;--card-border:#B7A483;
  --note-bg:#F2EBD8;--note-border:#B7A483;--note-fg:#3A3023;--note-b:#2B2418;
  --badge-bg:#FBF7EC;--badge-fg:#4A3D2A;--legend-fg:#4A3D2A;--chart-label-fg:#2B2418;
  --input-bg:#FBF7EC;--avg-btn-bg:#8E2A24;--avg-btn-border:#6B211D;--avg-btn-fg:#fff;
  --avg-btn-hover-bg:#6B211D;--ghost-fg:#4A3D2A;--avg-msg:#8E2A24;--avg-msg-warn:#A8322B;
  --warn-bg:#F7ECD6;--warn-border:#C8A86A;--warn-fg:#6B431C;--pager-bg:#F6F1E3;
  --dot:#C9BFa8;--dot-hover:#8A7A63;--dot-ring:#8E2A2433;--hint-fg:#8A8578;
  --side-bg:#FBF7EC;--side-fg:#3A3023;--side-hover-bg:#F2EBD8;
  --ann-box:#F2EBD8;--ann-ink:#8E2A24;--ann-mark:#B0362A;
}
.bp-grid{background:
  repeating-linear-gradient(0deg,transparent 0 19px,#8A734C1f 19px 20px),
  repeating-linear-gradient(90deg,transparent 0 19px,#8A734C1f 19px 20px),
  repeating-linear-gradient(0deg,transparent 0 99px,#8A734C2e 99px 100px),
  repeating-linear-gradient(90deg,transparent 0 99px,#8A734C2e 99px 100px)!important}
.bp-foot{color:#6B5B41!important}
.bp-sheet{border-color:#B7A483!important;color:#2B2418!important}
.bp-sheet-print{border-color:#B7A483!important;color:#2B2418!important}
/* 页脚统一编号：屏幕 .bp-sheet 写 n/N（和屏幕翻页一致）；打印 / PDF 换成
   .bp-sheet-print 的 (n+1)/(N+1) —— 第 1 页是封面，所以内容页从 02/(N+1) 起。
   N = 实际内容页数（9 或 10），由 Python 侧按 len(pages) 写死到每页页脚。
   规则同时进 @media print（方案 A）与 body.pdf-capture（方案 B）。 */
.bp-sheet{display:none!important}
.bp-sheet-print{display:flex!important}
.bp-tb{border-color:#B7A483!important;background:#FBF7EC!important}
.bp-tb span{border-color:#B7A483!important}
.bp-tb em{color:#8A734C!important}
.bp-tb b{color:#2B2418!important}
.bp-reg::before,.bp-reg::after{background:#8A734C!important}
.page-head{border-bottom-color:#B7A483!important}
.page-title::before{color:#8A734C!important}
.chart-wrap{background:#FBF7EC!important;border-color:#B7A483!important}
.card,.avgbar{background:#FBF7EC!important;border-color:#B7A483!important}
.badges span{background:#FBF7EC!important;border-color:#B7A483!important;color:#4A3D2A!important}
.legend,.page-sub,.page-right{color:#5C4F3A!important}
/* 舵面页（第 9 个内容页）：这些元素用 var(--panel/--muted/--) 取色，而打印态的
   html 变量覆盖优先级低于 :root，所以这里显式钉成纸面墨色（否则屏幕上浅蓝的字
   打印在米色纸上几乎看不见）。 */
.surface-meta,.surface-stack .legend,.surface-stack .surface-hint,
.surface-stack .trim-note,.surface-note{color:#5C4F3A!important}
.surface-meta .sm-chip{background:#FBF7EC!important;border-color:#B7A483!important;
  color:#5C4F3A!important}
.surface-meta .sm-chip b,.surface-stack .chart-label{color:#2B2418!important}
.surface-stack .chart-label span{color:#5C4F3A!important}
.surface-stack .legend[role="group"]{color:#4A3D2A!important}
.surface-note{border-top-color:#B7A483!important}
.surface-empty{color:#6B5B41!important;border-color:#B7A483!important}
/* 「解析提示」/「数据完整性」用主题变量取色（:root 的优先级高于打印态的 html{}），
   纸面上会变成深底浅字 / 浅灰字；打印态显式钉成纸面墨色。 */
.warn{background:#F7ECD6!important;border-color:#C8A86A!important;color:#6B431C!important}
.integrity{color:#5C4F3A!important}
.integrity b,.warn b{color:#2B2418!important}
.legend .lg i{filter:grayscale(1) brightness(.55)}
.lg i.dashed{background-image:linear-gradient(90deg,#2B2418 0 60%,transparent 60% 100%)!important}
.avgbar .avg-k,.avgbar .avg-meta,.avgbar .avg-title{color:#5C4F3A!important}
.avgbar .avg-title b{color:#2B2418!important}
.avg-ctl{display:none!important}
/* 批注：屏幕层藏起来，只留手绘圈 + 打字机短注；图下批注对照表（legend）保留 */
.ann-screen{display:none!important}
.ann-print{display:inline!important}
body.no-annot .ann-print{display:none!important}
body.no-annot .ann-legend{display:none!important}
.ann-legend{color:#5C4F3A!important;border-top-color:#B7A483!important;font-size:12px!important}
.ann-legend .ai-h{color:#8A734C!important}
"""


@dataclass(frozen=True)
class Theme:
    """一套美术主题的完整配置。

    字段分三组：

    * **基础色板**：背景 / 面板 / 正文 / 次要文字 / 主色 / 辅色 / 告警 / 成功 / 分隔线；
    * **字体与形状**：中文字体栈、标题字体栈、数字等宽栈、圆角；
    * **图表调色板**：``chart`` 里的每个键都会写进模块级 :data:`COLORS`
      （曲线、网格、事件线、平均速度区间都从这里取色，不再散落硬编码）。

    其余细碎的 UI 颜色放在 ``css``（键名就是 CSS 变量名，不带 ``--``），
    ``extra_css`` / ``print_css`` 追加主题专属的纹理与打印样式。
    """

    key: str
    label: str
    desc: str
    mode: str
    bg: str
    panel: str
    panel2: str
    text: str
    muted: str
    accent: str
    accent2: str
    danger: str
    ok: str
    line: str
    #: 图表调色板（键名会同步到模块级 ``COLORS``）
    chart: Dict[str, str]
    font_ui: str
    font_title: str
    font_num: str
    radius: str
    radius_sm: str
    radius_xs: str
    pill: str
    #: 额外 CSS 变量（键名不带 ``--``）
    css: Dict[str, str] = field(default_factory=dict)
    #: 主题专属结构样式（纸纹 / 噪点 / 阴影 / 衬线标题……）
    extra_css: str = ""
    #: 主题专属打印覆盖（浅色主题在这里把背景钉成白色）
    print_css: str = ""
    #: 打印时的 SVG 颜色替换（暗色主题 → 纸上的墨色；只作用于 ``stroke``/``fill``
    #: 属性值，屏幕样式不受影响）。键 = ``chart`` 的键，值 = 打印色。
    print_chart: Dict[str, str] = field(default_factory=dict)


THEMES: Dict[str, Theme] = {
    # ------------------------------------------------------------------
    # 1) mfd：保留原有的深色 MFD 绿色荧光风格（对照组，默认主题）
    # ------------------------------------------------------------------
    "mfd": Theme(
        key="mfd",
        label="MFD 荧光",
        desc="深色座舱 MFD：冷蓝底 + 荧光绿/琥珀曲线，保留旧版观感。",
        mode="dark",
        bg="#0a0e13",
        panel="#0f151d",
        panel2="#121a24",
        text="#dde6f0",
        muted="#8ea1b4",
        accent="#4aa3ff",
        accent2="#ffb347",
        danger="#ff5c5c",
        ok="#4ade80",
        line="#1e2a36",
        chart={
            "ias": "#4aa3ff",
            "tas": "#ffb347",
            "mach": "#d97bff",
            "avg_speed": "#93a4b8",
            "alt": "#46d39a",
            "ralt": "#2f9e75",
            "es": "#ffd166",
            "des_pos": "#48d597",
            "des_neg": "#ff6b6b",
            "vy": "#7dd3fc",
            "aoa": "#f472b6",
            "ny": "#fbbf24",
            "pitch": "#60a5fa",
            "bank": "#ffb347",
            "roll": "#ff5c5c",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴 / 配平
            "surf": "#c3d2e1",
            "cmd_ail": "#4aa3ff",
            "cmd_ele": "#ffb347",
            "cmd_rud": "#4ade80",
            "trim": "#ffd166",
            "death": "#ff5c5c",
            "spawn": "#4ade80",
            "vehicle_change": "#60a5fa",
            "kill": "#2fd4c0",
            "other": "#93a4b8",
            "grid": "#ffffff12",
            "grid_zero": "#ffffff2a",
            "axis": "#8fa1b3",
            "border": "#ffffff14",
            "avg_band": "#6ea8ff",
            "avg_edge": "#9dc4ff",
            "invalid": "#9aa7b8",
            "death_region": "#ff5c5c",
            "vline": "#cbd5e1",
            "gap": "#94a7bd",
            "crosshair": "#e6eef7",
            "crosshair_stroke": "#0a0e13",
        },
        font_ui=(
            '"Segoe UI","Microsoft YaHei","PingFang SC","Hiragino Sans GB",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_title=(
            '"Segoe UI","Microsoft YaHei","PingFang SC","Hiragino Sans GB",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_num=(
            '"Segoe UI","Microsoft YaHei","PingFang SC","Hiragino Sans GB",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        radius="10px",
        radius_sm="8px",
        radius_xs="6px",
        pill="999px",
        css={
            "header-bg": "linear-gradient(180deg,#0d141c,#0a0e13)",
            "subline-code-bg": "#16202b",
            "btn-fg": "#c3d2e1",
            "btn-hover-fg": "#ffffff",
            "btn-active-bg": "#12324f",
            "btn-active-fg": "#ffffff",
            "replay-fg": "#ffd79b",
            "replay-b": "#ffcf7a",
            "note-bg": "#1b2735",
            "note-border": "#2f4a66",
            "note-fg": "#bcd6ee",
            "note-b": "#e6f1ff",
            "pchip-bg": "#131c26",
            "pchip-fg": "#9fb4c8",
            "pchip-b": "#dbe7f3",
            "badge-bg": "#141d27",
            "badge-fg": "#bfcedd",
            "legend-fg": "#b8c7d6",
            "chart-label-fg": "#cfdcea",
            "input-bg": "#121a24",
            "avg-btn-bg": "#16406b",
            "avg-btn-border": "#2b6aa8",
            "avg-btn-fg": "#ffffff",
            "avg-btn-hover-bg": "#1b4f84",
            "ghost-fg": "#c3d2e1",
            "avg-msg": "#ffd79b",
            "avg-msg-warn": "#ffb4a8",
            "warn-bg": "#2c2113",
            "warn-border": "#6a4a1c",
            "warn-fg": "#ffd79b",
            "pager-bg": "#0b1118",
            "dot": "#2b3c4f",
            "dot-hover": "#5b7a99",
            "dot-ring": "#4aa3ff2e",
            "hint-fg": "#6d7f92",
            "side-bg": "#0d151ef2",
            "side-fg": "#bcd0e4",
            "side-hover-bg": "#12324f",
            "tip-bg": "#080c11f2",
            "tip-border": "#2e4054",
            "tip-shadow": "0 10px 30px #00000066",
            "dash-fg": "#ffffff",
            "avgdash-fg": "#cbd5e1",
            "avg-dash": "#6d7f92",
            "color-scheme": "dark",
            "print-bg": "#0a0e13",
            "print-fg": "#dde6f0",
            "print-header-bg": "#0a0e13",
        },
    ),
    # ------------------------------------------------------------------
    # 2) glass：玻璃座舱 EFIS（深底青蓝 + 琥珀辅色 + 细青网格 + 等宽数字）
    # ------------------------------------------------------------------
    "glass": Theme(
        key="glass",
        label="玻璃座舱 EFIS",
        desc="深空底 + 青蓝主色 + 琥珀告警色，细青网格、6px 圆角、等宽数字。",
        mode="dark",
        bg="#0b0f14",
        panel="#121a22",
        panel2="#0e1620",
        text="#e6edf3",
        muted="#9fb4c4",
        accent="#4cc9f0",
        accent2="#ffb703",
        danger="#ef476f",
        ok="#43d9ad",
        line="#1d3440",
        chart={
            "ias": "#4cc9f0",
            "tas": "#ffb703",
            "mach": "#c77dff",
            "avg_speed": "#8aa4b2",
            "alt": "#43d9ad",
            "ralt": "#2a9d8f",
            "es": "#ffd166",
            "des_pos": "#57e389",
            "des_neg": "#ef476f",
            "vy": "#72efdd",
            "aoa": "#ff9ebb",
            "ny": "#f9c74f",
            "pitch": "#8ecae6",
            "bank": "#ffb703",
            "roll": "#ef476f",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴 / 配平
            "surf": "#c9d6de",
            "cmd_ail": "#4cc9f0",
            "cmd_ele": "#ffb703",
            "cmd_rud": "#43d9ad",
            "trim": "#ffd166",
            "death": "#ef476f",
            "spawn": "#70e4a0",
            "vehicle_change": "#4cc9f0",
            "kill": "#22d3ee",
            "other": "#8aa4b2",
            "grid": "#4cc9f01a",
            "grid_zero": "#4cc9f040",
            "axis": "#7fa6b5",
            "border": "#4cc9f02e",
            "avg_band": "#4cc9f0",
            "avg_edge": "#a8e6ff",
            "invalid": "#6c8ea0",
            "death_region": "#ef476f",
            "vline": "#a7c6d4",
            "gap": "#8fa8ba",
            "crosshair": "#e6edf3",
            "crosshair_stroke": "#0b0f14",
        },
        font_ui=(
            '"Segoe UI","Microsoft YaHei UI","Bahnschrift","DIN Alternate",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_title='"Bahnschrift","Segoe UI","Microsoft YaHei UI","Noto Sans CJK SC",sans-serif',
        font_num='Consolas,"Cascadia Mono","SF Mono","Roboto Mono",monospace',
        radius="6px",
        radius_sm="4px",
        radius_xs="4px",
        pill="999px",
        css={
            "header-bg": "linear-gradient(180deg,#101a22,#0b0f14)",
            "subline-code-bg": "#0e1620",
            "btn-fg": "#cfe3ec",
            "btn-hover-fg": "#ffffff",
            "btn-active-bg": "#0e3a4a",
            "btn-active-fg": "#e6f9ff",
            "replay-fg": "#ffcf6b",
            "replay-b": "#ffd98c",
            "note-bg": "#0e1a24",
            "note-border": "#2a4c5c",
            "note-fg": "#cfe3ec",
            "note-b": "#e6edf3",
            "pchip-bg": "#0f1a23",
            "pchip-fg": "#9fb4c4",
            "pchip-b": "#e6edf3",
            "badge-bg": "#0f1a23",
            "badge-fg": "#b7c9d6",
            "legend-fg": "#b7c9d6",
            "chart-label-fg": "#e6edf3",
            "input-bg": "#0e1620",
            "avg-btn-bg": "#0e3a4a",
            "avg-btn-border": "#2a6f86",
            "avg-btn-fg": "#dff6ff",
            "avg-btn-hover-bg": "#12506a",
            "ghost-fg": "#cfe3ec",
            "avg-msg": "#ffcf6b",
            "avg-msg-warn": "#ff9aa5",
            "warn-bg": "#1a1206",
            "warn-border": "#7a5a00",
            "warn-fg": "#ffcf6b",
            "pager-bg": "#080c10",
            "dot": "#1e3c48",
            "dot-hover": "#4cc9f0",
            "dot-ring": "#4cc9f03d",
            "hint-fg": "#6f8794",
            "side-bg": "#0b1218f2",
            "side-fg": "#cfe3ec",
            "side-hover-bg": "#0e3a4a",
            "tip-bg": "#050a0ef2",
            "tip-border": "#2a4c5c",
            "tip-shadow": "0 10px 30px #00000080",
            "dash-fg": "#e6edf3",
            "avgdash-fg": "#9fb4c4",
            "avg-dash": "#6f8794",
            "color-scheme": "dark",
            "print-bg": "#0b0f14",
            "print-fg": "#e6edf3",
            "print-header-bg": "#0b0f14",
            "chart-bg": "radial-gradient(120% 90% at 50% 0%,#4cc9f00d,transparent 62%)",
        },
        extra_css="""
header{box-shadow:inset 0 -1px 0 #4cc9f03d}
.page-head{border-bottom:1px solid #4cc9f024;padding-bottom:3px}
header h1,.page-title{letter-spacing:1.2px;font-weight:600}
.card{border-left:2px solid var(--accent);box-shadow:inset 0 1px 0 #ffffff0a}
.avgbar{box-shadow:inset 0 1px 0 #ffffff0a}
.legend .lg i{box-shadow:0 0 6px #4cc9f033}
.badges span{border-color:#4cc9f02e}
.pager{box-shadow:0 -1px 0 #4cc9f01a}
""",
    ),
    # ------------------------------------------------------------------
    # 3) manual：军机维护手册（暖纸底 + 墨色 + 橙强调 + 衬线标题 + 纸纹）
    # ------------------------------------------------------------------
    "manual": Theme(
        key="manual",
        label="军机维护手册",
        desc="暖纸底、墨色正文、衬线标题、橙色强调，细横线与图号页脚，可打印。",
        mode="light",
        bg="#f4f1e8",
        panel="#faf7ee",
        panel2="#efeade",
        text="#1c1c1c",
        muted="#5c574b",
        accent="#c8551a",
        accent2="#8a5a2b",
        danger="#a31d1d",
        ok="#2f6b3a",
        line="#d9d2c0",
        chart={
            "ias": "#1c1c1c",
            "tas": "#c8551a",
            "mach": "#6a3fa0",
            "avg_speed": "#8a8578",
            "alt": "#2f4a3a",
            "ralt": "#6b7f63",
            "es": "#c8551a",
            "des_pos": "#3c6e47",
            "des_neg": "#a31d1d",
            "vy": "#2b4e66",
            "aoa": "#7a3e5c",
            "ny": "#8a5a2b",
            "pitch": "#1f4fa8",
            "bank": "#b5651d",
            "roll": "#a3193f",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴 / 配平
            "surf": "#3f3a30",
            "cmd_ail": "#1f4fa8",
            "cmd_ele": "#b5651d",
            "cmd_rud": "#2f6b3a",
            "trim": "#8a5a2b",
            "death": "#a31d1d",
            "spawn": "#2f6b3a",
            "vehicle_change": "#2b4e66",
            "kill": "#1f6f7a",
            "other": "#5c574b",
            "grid": "#1c1c1c1f",
            "grid_zero": "#1c1c1c33",
            "axis": "#4a453a",
            "border": "#1c1c1c26",
            "avg_band": "#c8551a",
            "avg_edge": "#e08a50",
            "invalid": "#8a8578",
            "death_region": "#a31d1d",
            "vline": "#8a7a63",
            "gap": "#9a9488",
            "crosshair": "#7a3b12",
            "crosshair_stroke": "#f4f1e8",
        },
        font_ui=(
            '"Microsoft YaHei UI","Microsoft YaHei",SimHei,"Segoe UI",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_title=(
            '"Source Han Serif SC","Source Han Serif","Noto Serif CJK SC",'
            'SimSun,"Songti SC",Georgia,serif'
        ),
        font_num='Consolas,"Courier New","SimSun",monospace',
        radius="2px",
        radius_sm="2px",
        radius_xs="2px",
        pill="2px",
        css={
            "header-bg": "linear-gradient(180deg,#faf7ee,#f4f1e8)",
            "subline-code-bg": "#efeade",
            "btn-fg": "#3a352b",
            "btn-hover-fg": "#1c1c1c",
            "btn-active-bg": "#f0dccb",
            "btn-active-fg": "#8f3a10",
            "replay-fg": "#8a5a2b",
            "replay-b": "#6b431c",
            "note-bg": "#efeade",
            "note-border": "#c9bfa8",
            "note-fg": "#3a352b",
            "note-b": "#1c1c1c",
            "pchip-bg": "#efeade",
            "pchip-fg": "#5c574b",
            "pchip-b": "#1c1c1c",
            "badge-bg": "#efeade",
            "badge-fg": "#3a352b",
            "legend-fg": "#3a352b",
            "chart-label-fg": "#1c1c1c",
            "input-bg": "#faf7ee",
            "avg-btn-bg": "#c8551a",
            "avg-btn-border": "#a8440f",
            "avg-btn-fg": "#ffffff",
            "avg-btn-hover-bg": "#a8440f",
            "ghost-fg": "#3a352b",
            "avg-msg": "#a8440f",
            "avg-msg-warn": "#a31d1d",
            "warn-bg": "#f7ecd6",
            "warn-border": "#c8a86a",
            "warn-fg": "#6b431c",
            "pager-bg": "#f4f1e8",
            "dot": "#c9bfa8",
            "dot-hover": "#8a7a63",
            "dot-ring": "#c8551a33",
            "hint-fg": "#8a8578",
            "side-bg": "#faf7eef2",
            "side-fg": "#3a352b",
            "side-hover-bg": "#efeade",
            "tip-bg": "#fffdf6f7",
            "tip-border": "#c9bfa8",
            "tip-shadow": "0 8px 20px #0000001f",
            "dash-fg": "#1c1c1c",
            "avgdash-fg": "#5c574b",
            "avg-dash": "#8a8578",
            "color-scheme": "light",
            "print-bg": "#ffffff",
            "print-fg": "#111111",
            "print-header-bg": "#ffffff",
        },
        extra_css="""
body{
  background-color:#f4f1e8;
  background-image:repeating-linear-gradient(0deg,#00000004 0 1px,transparent 1px 29px),
    radial-gradient(120% 80% at 50% 0%,#ffffff66,transparent 55%);
}
header{border-bottom:3px double #1c1c1c}
header h1{font-family:var(--font-title);font-weight:600;letter-spacing:.6px}
.page-head{border-bottom:1px solid #1c1c1c;padding-bottom:3px;align-items:flex-end}
.page-title{font-family:var(--font-title);font-weight:600;letter-spacing:.4px;font-size:17px}
/* 图号同样按 Python 写死的 data-fig-n（屏幕翻页不受 display:none 影响）。 */
.page-title::before{content:"图 " attr(data-fig-n) " · ";font-family:var(--font-num);font-weight:400;
  color:var(--muted);font-size:13px}
.card{box-shadow:none;border-color:#cfc7b4;background:#faf7ee}
.card b{font-family:var(--font-num)}
.avgbar{border-color:#cfc7b4;background:#faf7ee;border-radius:2px}
.legend{color:#3a352b}
.badges span{background:#efeade;border-color:#cfc7b4}
.pager{border-top:1px solid #1c1c1c}
.hint{display:none}
.pager::before{content:"WtHud 飞行日志分析 · 维护手册版";position:absolute;left:22px;
  font-size:10.5px;color:#8a8578;letter-spacing:.6px}
.pager::after{content:"仅供技术复盘参考";position:absolute;right:16px;
  font-size:10.5px;color:#8a8578}
.tip{border-radius:2px}
.chart-wrap{border-bottom:1px solid #00000012}
""",
        print_css="""
body{background:#fff!important;background-image:none!important;color:#111!important}
header{background:#fff!important;border-bottom:2px solid #111!important}
.page{border-top:1px solid #ccc!important}
.card,.badges span,.avgbar{background:#fff!important;border-color:#bbb!important}
.pager::before,.pager::after{content:none!important}
""",
    ),
    # ------------------------------------------------------------------
    # 4) tactical：战术复盘（橄榄绿 + 卡其 + 沙色文字 + 胶片噪点 + 等宽标题）
    # ------------------------------------------------------------------
    "tactical": Theme(
        key="tactical",
        label="战术复盘",
        desc="橄榄绿底、卡其线条、沙色沙盘文字，半透明胶片图表面板 + 弱噪点，事件红调标注。",
        mode="dark",
        bg="#2f3a2a",
        panel="#37432f",
        panel2="#404d36",
        text="#e6dcc0",
        muted="#c2b797",
        accent="#c9bc9a",
        accent2="#d9a441",
        danger="#e06a5a",
        ok="#9fbf6a",
        line="#5a6748",
        chart={
            "ias": "#cfe8f2",
            "tas": "#d9a441",
            "mach": "#b9d18a",
            "avg_speed": "#a9a48a",
            "alt": "#9fbf6a",
            "ralt": "#6e8b54",
            "es": "#e0c060",
            "des_pos": "#a8c86a",
            "des_neg": "#e06a5a",
            "vy": "#a9c7c1",
            "aoa": "#d98f7a",
            "ny": "#e8b04a",
            "pitch": "#9fc0d8",
            "bank": "#e8b04a",
            "roll": "#e06a5a",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴 / 配平
            "surf": "#c9bc9a",
            "cmd_ail": "#9fc0d8",
            "cmd_ele": "#e8b04a",
            "cmd_rud": "#a8c86a",
            "trim": "#d9a441",
            "death": "#e06a5a",
            "spawn": "#d98f7a",
            "vehicle_change": "#d9a441",
            "kill": "#63b7a6",
            "other": "#c9bc9a",
            "grid": "#c9bc9a1f",
            "grid_zero": "#c9bc9a3d",
            "axis": "#c9bc9a",
            "border": "#c9bc9a2e",
            "avg_band": "#c9bc9a",
            "avg_edge": "#e6dcc0",
            "invalid": "#8a8a6f",
            "death_region": "#e06a5a",
            "vline": "#d8cba6",
            "gap": "#a9a48a",
            "crosshair": "#f0e6c8",
            "crosshair_stroke": "#2f3a2a",
        },
        font_ui='"Microsoft YaHei UI","Segoe UI","Noto Sans CJK SC",sans-serif',
        font_title='Consolas,"Cascadia Mono","Courier New","Microsoft YaHei UI",monospace',
        font_num='Consolas,"Cascadia Mono","Courier New",monospace',
        radius="3px",
        radius_sm="2px",
        radius_xs="2px",
        pill="3px",
        css={
            "header-bg": "linear-gradient(180deg,#37432f,#2f3a2a)",
            "subline-code-bg": "#404d36",
            "btn-fg": "#d8cba6",
            "btn-hover-fg": "#f2e8c8",
            "btn-active-bg": "#4a4530",
            "btn-active-fg": "#f2e8c8",
            "replay-fg": "#e8b04a",
            "replay-b": "#f0c060",
            "note-bg": "#3d4933",
            "note-border": "#6e7a54",
            "note-fg": "#e6dcc0",
            "note-b": "#f2e8c8",
            "pchip-bg": "#3a4631",
            "pchip-fg": "#b3a887",
            "pchip-b": "#f2e8c8",
            "badge-bg": "#3a4631",
            "badge-fg": "#d8cba6",
            "legend-fg": "#d8cba6",
            "chart-label-fg": "#f2e8c8",
            "input-bg": "#3a4631",
            "avg-btn-bg": "#4a4530",
            "avg-btn-border": "#8a7c4e",
            "avg-btn-fg": "#f2e8c8",
            "avg-btn-hover-bg": "#5a5338",
            "ghost-fg": "#d8cba6",
            "avg-msg": "#e8b04a",
            "avg-msg-warn": "#e06a5a",
            "warn-bg": "#463a26",
            "warn-border": "#8a6a34",
            "warn-fg": "#e8b04a",
            "pager-bg": "#2a3426",
            "dot": "#5a6748",
            "dot-hover": "#c9bc9a",
            "dot-ring": "#c9bc9a40",
            "hint-fg": "#8f8a6f",
            "side-bg": "#2f3a2af0",
            "side-fg": "#e6dcc0",
            "side-hover-bg": "#4a4530",
            "tip-bg": "#20281cef",
            "tip-border": "#6e7a54",
            "tip-shadow": "0 10px 26px #00000099",
            "dash-fg": "#f2e8c8",
            "avgdash-fg": "#d8cba6",
            "avg-dash": "#8f8a6f",
            "color-scheme": "dark",
            "print-bg": "#2f3a2a",
            "print-fg": "#e6dcc0",
            "print-header-bg": "#2f3a2a",
            "chart-bg": "rgba(233,223,190,0.045)",
            "chart-ring": "inset 0 0 0 1px #c9bc9a33",
        },
        extra_css="""
body{background-image:url("data:image/svg+xml;utf8,<svg xmlns='http://www.w3.org/2000/svg' width='140' height='140'><filter id='n'><feTurbulence type='fractalNoise' baseFrequency='0.9' numOctaves='2' stitchTiles='stitch'/><feColorMatrix type='saturate' values='0'/></filter><rect width='140' height='140' filter='url(%23n)' opacity='0.055'/></svg>")}
header{border-bottom:2px solid #c9bc9a4d;box-shadow:inset 0 -1px 0 #00000033}
header h1,.page-title{font-family:var(--font-title);letter-spacing:2px;font-weight:600}
.page-title{font-size:15px}
.page-head{border-bottom:1px dashed #c9bc9a33;padding-bottom:3px}
.card{background:rgba(201,188,154,.07);border:1px solid #c9bc9a40;border-left:2px solid #c9bc9a66}
.card b{font-family:var(--font-num);color:#f2e8c8}
.avgbar{background:rgba(201,188,154,.06)}
.badges span{background:rgba(201,188,154,.08);border-color:#c9bc9a33}
.chart-wrap{padding:2px}
.tip{border-radius:2px}
""",
        print_css="""
body{background:#2f3a2a!important;background-image:none!important}
header{background:#2f3a2a!important}
.card{background:rgba(201,188,154,.09)!important}
""",
    ),
    # ------------------------------------------------------------------
    # 5) clean：浅色分析仪表盘（白卡片 + 蓝色强调 + 阴影，可读性优先）
    # ------------------------------------------------------------------
    "clean": Theme(
        key="clean",
        label="浅色分析仪表盘",
        desc="白/浅灰卡片、蓝色强调、圆角阴影，白天看最省眼，可打印。",
        mode="light",
        bg="#f5f7fa",
        panel="#ffffff",
        panel2="#f1f4f9",
        text="#1f2937",
        muted="#6b7280",
        accent="#2563eb",
        accent2="#f59e0b",
        danger="#dc2626",
        ok="#059669",
        line="#e5e7eb",
        chart={
            "ias": "#2563eb",
            "tas": "#b45309",
            "mach": "#7c3aed",
            "avg_speed": "#6b7280",
            "alt": "#059669",
            "ralt": "#0d9488",
            "es": "#2563eb",
            "des_pos": "#16a34a",
            "des_neg": "#dc2626",
            "vy": "#0891b2",
            "aoa": "#db2777",
            "ny": "#a16207",
            "pitch": "#1d4ed8",
            "bank": "#d97706",
            "roll": "#dc2626",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴 / 配平
            "surf": "#6b7280",
            "cmd_ail": "#2563eb",
            "cmd_ele": "#ea580c",
            "cmd_rud": "#059669",
            "trim": "#b45309",
            "death": "#dc2626",
            "spawn": "#16a34a",
            "vehicle_change": "#3b82f6",
            "kill": "#0d9488",
            "other": "#6b7280",
            "grid": "#1f293714",
            "grid_zero": "#1f293733",
            "axis": "#6b7280",
            "border": "#1f29371f",
            "avg_band": "#2563eb",
            "avg_edge": "#60a5fa",
            "invalid": "#6b7280",
            "death_region": "#dc2626",
            "vline": "#64748b",
            "gap": "#9ca3af",
            "crosshair": "#1f2937",
            "crosshair_stroke": "#ffffff",
        },
        font_ui=(
            '"Segoe UI","Microsoft YaHei UI","Microsoft YaHei","PingFang SC",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_title=(
            '"Segoe UI","Microsoft YaHei UI","Microsoft YaHei","PingFang SC",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_num='"Segoe UI","Microsoft YaHei UI",sans-serif',
        radius="12px",
        radius_sm="10px",
        radius_xs="8px",
        pill="999px",
        css={
            "header-bg": "#ffffff",
            "subline-code-bg": "#f1f4f9",
            "btn-fg": "#374151",
            "btn-hover-fg": "#111827",
            "btn-active-bg": "#dbeafe",
            "btn-active-fg": "#1d4ed8",
            "replay-fg": "#b45309",
            "replay-b": "#92400e",
            "note-bg": "#f1f5ff",
            "note-border": "#bfdbfe",
            "note-fg": "#1e3a8a",
            "note-b": "#1e3a8a",
            "pchip-bg": "#f3f4f6",
            "pchip-fg": "#4b5563",
            "pchip-b": "#111827",
            "badge-bg": "#f3f4f6",
            "badge-fg": "#4b5563",
            "legend-fg": "#4b5563",
            "chart-label-fg": "#111827",
            "input-bg": "#ffffff",
            "avg-btn-bg": "#2563eb",
            "avg-btn-border": "#1d4ed8",
            "avg-btn-fg": "#ffffff",
            "avg-btn-hover-bg": "#1d4ed8",
            "ghost-fg": "#374151",
            "avg-msg": "#b45309",
            "avg-msg-warn": "#b91c1c",
            "warn-bg": "#fffbeb",
            "warn-border": "#fcd34d",
            "warn-fg": "#92400e",
            "card-bg": "#ffffff",
            "card-border": "#e5e7eb",
            "card-shadow": "0 1px 2px #0f172a0f",
            "pager-bg": "#ffffff",
            "dot": "#cbd5e1",
            "dot-hover": "#64748b",
            "dot-ring": "#2563eb26",
            "hint-fg": "#94a3b8",
            "side-bg": "#fffffff2",
            "side-fg": "#374151",
            "side-hover-bg": "#eff6ff",
            "tip-bg": "#fffffff7",
            "tip-border": "#e5e7eb",
            "tip-shadow": "0 12px 28px #0f172a26",
            "dash-fg": "#1f2937",
            "avgdash-fg": "#6b7280",
            "avg-dash": "#94a3b8",
            "color-scheme": "light",
            "print-bg": "#ffffff",
            "print-fg": "#111111",
            "print-header-bg": "#ffffff",
        },
        extra_css="""
header{box-shadow:0 1px 3px #0f172a0f}
.page-head{border-bottom:1px solid #eef2f7;padding-bottom:3px}
.card{box-shadow:var(--card-shadow)}
.avgbar{box-shadow:0 1px 2px #0f172a0d}
.pager{box-shadow:0 -1px 2px #0f172a0a}
""",
        print_css="""
body{background:#fff!important}
header{background:#fff!important}
.card,.avgbar{box-shadow:none!important}
""",
    ),
    # ------------------------------------------------------------------
    # 6) blueprint：A 工程蓝图（默认）——深蓝图纸 / 坐标纸网格 / 图框 / 图号 /
    #    页脚 SHEET n/N（屏幕）/ (n+1)/(N+1)（打印、PDF，封面算第 1 页）/ 右下角标题栏；
    #    红色审阅标记，打印为白/米底档案纸。
    # ------------------------------------------------------------------
    "blueprint": Theme(
        key="blueprint",
        label="工程蓝图",
        desc="深蓝图纸底 + 坐标纸网格 + 图框/图号/标题栏，红色审阅标记；打印为白/米底档案纸。",
        mode="dark",
        bg="#0B2A4A",
        panel="#0D3157",
        panel2="#0E3A63",
        text="#E6F4FF",
        muted="#9CC8E6",
        accent="#8FC6E8",
        accent2="#FFD166",
        danger="#FF5A3C",
        ok="#7EE0B8",
        line="#8FC6E8",
        chart={
            "ias": "#5FE3FF",
            "tas": "#FFC24A",
            "mach": "#E39BFF",
            "avg_speed": "#A9B8C4",
            "alt": "#E6F4FF",
            "ralt": "#9CC8E6",
            "es": "#8FD3FF",
            "des_pos": "#7EE0B8",
            "des_neg": "#FF8A70",
            "vy": "#A8DAFF",
            "aoa": "#FFD166",
            "ny": "#CFE9FC",
            "pitch": "#7CC7FF",
            "bank": "#FFB347",
            "roll": "#FF7AA2",
            # 舵面页（完整数据时第 9 个内容页）：舵面灰阶梯 / 三轴指令轴（蓝 / 橙 / 绿）/ 配平
            "surf": "#C7D8E6",
            "cmd_ail": "#6FA8FF",
            "cmd_ele": "#FFB347",
            "cmd_rud": "#7EE0B8",
            "trim": "#FFD166",
            "death": "#FF5A3C",
            "spawn": "#7EE0B8",
            "vehicle_change": "#8FD3FF",
            "kill": "#38D9C9",
            "other": "#9CC8E6",
            "grid": "#8FC6E81A",
            "grid_zero": "#8FC6E840",
            "axis": "#9CC8E6",
            "border": "#8FC6E866",
            "avg_band": "#8FD3FF",
            "avg_edge": "#CFE9FC",
            "invalid": "#6E93B5",
            "death_region": "#FF5A3C",
            "vline": "#CFE9FC",
            "gap": "#8FB6D4",
            "crosshair": "#E6F4FF",
            "crosshair_stroke": "#0B2A4A",
        },
        font_ui=(
            '"Microsoft YaHei UI","Microsoft YaHei","Segoe UI",'
            '"Noto Sans CJK SC",sans-serif'
        ),
        font_title=(
            '"Bahnschrift SemiCondensed","Bahnschrift","Arial Narrow",'
            '"Microsoft YaHei UI","Microsoft YaHei",sans-serif'
        ),
        font_num='Consolas,"Cascadia Mono","Courier New",monospace',
        radius="0px",
        radius_sm="0px",
        radius_xs="0px",
        pill="0px",
        css={
            "header-bg": "linear-gradient(180deg,#0c3054,#092646)",
            "header-border": "#8fc6e8b3",
            "subline-code-bg": "#0e3a63",
            "btn-fg": "#cfe6f8",
            "btn-hover-fg": "#ffffff",
            "btn-active-bg": "#F2EBD8",
            "btn-active-fg": "#0A2540",
            "replay-fg": "#FFD166",
            "replay-b": "#FFE3A3",
            "note-bg": "#0e3a63",
            "note-border": "#8fc6e859",
            "note-fg": "#d8ecfd",
            "note-b": "#ffffff",
            "pchip-bg": "#0d3357",
            "pchip-fg": "#9CC8E6",
            "pchip-b": "#E6F4FF",
            "badge-bg": "#0d3357",
            "badge-fg": "#cfe6f8",
            "legend-fg": "#cfe6f8",
            "chart-label-fg": "#E6F4FF",
            "input-bg": "#0e3a63",
            "avg-btn-bg": "#F2EBD8",
            "avg-btn-border": "#F2EBD8",
            "avg-btn-fg": "#0A2540",
            "avg-btn-hover-bg": "#ffffff",
            "ghost-fg": "#cfe6f8",
            "avg-msg": "#FFD166",
            "avg-msg-warn": "#FF8A70",
            "warn-bg": "#123a53",
            "warn-border": "#FFD166",
            "warn-fg": "#FFE3A3",
            "card-bg": "#0c2e50",
            "card-border": "#8fc6e859",
            "pager-bg": "#08213a",
            "pager-border": "#8fc6e859",
            "dot": "#25517a",
            "dot-hover": "#8fc6e8",
            "dot-ring": "#8fc6e83d",
            "hint-fg": "#7fa8c8",
            "side-bg": "#0a2744e6",
            "side-fg": "#cfe6f8",
            "side-hover-bg": "#14476f",
            "tip-bg": "#08213af7",
            "tip-border": "#8fc6e88c",
            "tip-fg": "#E6F4FF",
            "tip-strong": "#ffffff",
            "tip-shadow": "0 10px 30px #00000099",
            "dash-fg": "#E6F4FF",
            "avgdash-fg": "#9CC8E6",
            "avg-dash": "#7fa8c8",
            "color-scheme": "dark",
            "print-bg": "#F6F1E3",
            "print-fg": "#2B2418",
            "print-header-bg": "#F6F1E3",
            "ann-box": "#DCEBF5",
            "ann-ink": "#0A2540",
            "ann-mark": "#FF5A3C",
        },
        extra_css=BLUEPRINT_CSS,
        print_css=BLUEPRINT_PRINT_CSS,
        print_chart={
            "ias": "#2B2418",
            "tas": "#5C4F3A",
            "mach": "#4A3D2A",
            "avg_speed": "#8A8578",
            "alt": "#2B2418",
            "ralt": "#6B5B41",
            "es": "#3A3226",
            "des_pos": "#2F6B3A",
            "des_neg": "#A8322B",
            "vy": "#3A4A5A",
            "aoa": "#7A3E5C",
            "ny": "#3A3226",
            "pitch": "#2B4E66",
            "bank": "#7A5A2B",
            "roll": "#A8322B",
            # 舵面页（完整数据时第 9 个内容页）：打印墨色（灰阶梯 / 蓝橙绿细线 / 配平棕）
            "surf": "#5C5548",
            "cmd_ail": "#2B4E66",
            "cmd_ele": "#7A4A2B",
            "cmd_rud": "#2F6B3A",
            "trim": "#8A5A1F",
            "death": "#A8322B",
            "spawn": "#2F6B3A",
            "vehicle_change": "#2B4E66",
            "kill": "#1F6F7A",
            "other": "#6B5B41",
            "grid": "#DCD0B6",
            "grid_zero": "#C3B294",
            "axis": "#6B5B41",
            "border": "#B7A483",
            "avg_band": "#B0362A",
            "avg_edge": "#B0362A",
            "invalid": "#B7A483",
            "death_region": "#A8322B",
            "vline": "#A8967A",
            "gap": "#B7A483",
            "crosshair": "#2B2418",
        },
    ),
}

#: 主题顺序（CLI ``--theme`` 的 choices 与对比预览的顺序都按这个来）。
THEME_KEYS: Tuple[str, ...] = ("blueprint", "glass", "manual", "tactical", "clean", "mfd")

#: 当前生效主题（``render_report`` 会在渲染前应用；主题只影响颜色配置，不影响数据结构）。
ACTIVE_THEME: Theme = THEMES[DEFAULT_THEME]

#: 图表调色板（可变字典：渲染每个主题前由 :func:`_apply_theme` 原地更新）。
#: 面板配置 / SVG 在**调用时**读它，所以不需要把主题参数一路传进每个画图函数。
COLORS: Dict[str, str] = dict(THEMES[DEFAULT_THEME].chart)

EVENT_COLORS: Dict[str, str] = {
    "death": COLORS["death"],
    "spawn": COLORS["spawn"],
    "vehicle_change": COLORS["vehicle_change"],
    "kill": COLORS["kill"],
    "end": COLORS["other"],
}

#: **曲线线型（dash / width）集中定义**。这是「语义」而不是「主题」：同一页上的每条线
#: 都必须「颜色 + 线型」双编码，所以 dash/线宽对所有主题固定，颜色才在各主题的
#: ``Theme.chart`` 里分别定义（``ias`` / ``tas`` / ``mach`` / ``avg_speed`` /
#: ``pitch`` / ``bank`` / ``roll``）。
#:
#: * ``dash=None`` = 实线；其余值是 SVG ``stroke-dasharray``（单位 px）；
#: * 速度页：IAS 实线 / TAS 长虚线 / Mach 点线 / 平均速度 短虚线 + 中性灰；
#: * 姿态页：Pitch 实线（左轴）/ Bank 长虚线 / Roll rate 点线（右轴，与 Bank 共轴）；
#: * 打印态（blueprint 打印）颜色换成墨色，靠这里的 dash 继续区分。
LINE_STYLES: Dict[str, Dict[str, Any]] = {
    "ias": {"dash": None, "width": 2.2},
    "tas": {"dash": "8 4", "width": 2.0},
    "mach": {"dash": "2 3", "width": 1.8},
    "avg_speed": {"dash": "4 4", "width": 1.4},
    "pitch": {"dash": None, "width": 2.2},
    "bank": {"dash": "8 4", "width": 2.0},
    "roll": {"dash": "2 3", "width": 1.8},
    # 舵面页（完整数据时第 9 个内容页）：同一张图里"舵面粗阶梯 / 指令轴细线"靠线宽 + 阶梯双编码，
    # 颜色取主题的 surf / cmd_ail / cmd_ele / cmd_rud / trim。
    "AIL_SURF": {"dash": None, "width": 2.4},
    "ELE_SURF": {"dash": None, "width": 2.4},
    "RUD_SURF": {"dash": None, "width": 2.4},
    "AIL_CMD": {"dash": None, "width": 1.25},
    "ELE_CMD": {"dash": None, "width": 1.25},
    "RUD_CMD": {"dash": None, "width": 1.25},
    "DIFF_AIL": {"dash": None, "width": 1.35},
    "DIFF_ELE": {"dash": None, "width": 1.35},
    "DIFF_RUD": {"dash": None, "width": 1.35},
    "TRIM": {"dash": None, "width": 1.5},
}

#: ``_series()`` 里 ``dash=True`` 的旧写法等价于这个 dash（雷达高度等次要曲线）。
DEFAULT_DASH = "5 4"


def line_style(key: str) -> Dict[str, Any]:
    """取某条曲线的线型配置（dash / width）；未登记 = 实线 1.7 px。"""
    style = LINE_STYLES.get(key)
    if style is None:
        return {"dash": None, "width": 1.7}
    return {"dash": style.get("dash"), "width": style.get("width", 1.7)}


def get_theme(name: Optional[str] = None) -> Theme:
    """按名字取主题；``None`` / 空串取默认主题；未知主题抛 ``ValueError``。"""
    key = (name or "").strip().lower() or DEFAULT_THEME
    theme = THEMES.get(key)
    if theme is None:
        raise ValueError(
            "未知主题 %r；可选：%s" % (name, " / ".join(THEME_KEYS))
        )
    return theme


def _apply_theme(theme: Theme) -> Theme:
    """把主题的图表调色板写进模块级 ``COLORS`` / ``EVENT_COLORS``。

    ``report.py`` 里所有 SVG 片段都在调用时读 ``COLORS``，因此渲染入口
    （:func:`render_report`）先应用主题即可；不需要把主题对象层层传参。
    这是单进程渲染，不做并发保护。
    """
    global ACTIVE_THEME
    ACTIVE_THEME = theme
    COLORS.clear()
    COLORS.update(theme.chart)
    EVENT_COLORS.update(
        {
            "death": COLORS["death"],
            "spawn": COLORS["spawn"],
            "vehicle_change": COLORS["vehicle_change"],
            "kill": COLORS["kill"],
            "end": COLORS["other"],
        }
    )
    return theme


def get_profile(name: Optional[str] = None) -> PageProfile:
    """按名字取版式档位；``None`` / 空串 = 默认横版；未知档位抛 ``ValueError``。"""
    key = (name or "").strip().lower() or DEFAULT_PROFILE_KEY
    profile = PROFILES.get(key)
    if profile is None:
        raise ValueError(
            "未知版式 %r；可选：%s" % (name, " / ".join(PROFILE_KEYS))
        )
    return profile


def _apply_profile(profile: Optional[Any] = None) -> PageProfile:
    """把版式档位的几何参数写进模块级常量（图表 / 页面构造函数在调用时读取）。

    与 :func:`_apply_theme` 同一套做法：``render_report`` 先对每个档位调一次，
    依次渲染横版 / 竖版两套页面，不需要把档位对象层层传参。
    """
    global ACTIVE_PROFILE, VIEW_W, MARGIN_L, MARGIN_R, PLOT_LEFT, PLOT_RIGHT, PLOT_W
    global PAGE_CHART_H, THUMB_CHART_H, GLOBAL_CHART_H, SURFACE_CHART_H
    if isinstance(profile, PageProfile):
        active = profile
    else:
        active = get_profile(profile)
    ACTIVE_PROFILE = active
    VIEW_W = active.view_w
    MARGIN_L = active.margin_l
    MARGIN_R = active.margin_r
    PLOT_LEFT = MARGIN_L
    PLOT_RIGHT = VIEW_W - MARGIN_R
    PLOT_W = PLOT_RIGHT - PLOT_LEFT
    PAGE_CHART_H = active.page_chart_h
    THUMB_CHART_H = active.thumb_chart_h
    GLOBAL_CHART_H = active.global_chart_h
    SURFACE_CHART_H = active.surface_chart_h
    return active


def normalize_clarity(name: Optional[str]) -> str:
    """清晰度名归一化：``high`` / ``standard``，未知值按高清处理。"""
    key = (name or "").strip().lower()
    return CLARITY_STANDARD if key == CLARITY_STANDARD else CLARITY_HIGH


def _pid(base: str) -> str:
    """给图表 / DOM id 加当前档位前缀（横版不加，竖版加 ``m``）。

    同一份 HTML 里横版、竖版两套页面共存，图表 id（``f1-speed`` / ``mf1-speed``）
    与页面 id（``page-speed`` / ``m-page-speed``）必须互不冲突。
    """
    return "%s%s" % (ACTIVE_PROFILE.id_prefix, base)


def _page_id(base: str) -> str:
    """给页面 id 加当前档位前缀（竖版 ``m-page-speed``）。"""
    return "%s%s" % (ACTIVE_PROFILE.page_id_prefix, base)


# ---------------------------------------------------------------------------
# 限速（Vne）读取：与 HUD 告警同一套语义
# ---------------------------------------------------------------------------
#: 自动读取顺序（与 WtHud 的结构限速一致）：
#:
#: 1. ``airframes.json`` 的 per-aircraft ``vneIas``（手动机型 VNE，优先）
#: 2. ``aircraft-limits.json`` 的 ``limits[vehicle].vneIasKmh``（从 FM 表拉取的默认值）
#:
#: 旧 ``airframes.json`` 的 ``overspeedIas`` / ``overspeedMach`` 已改为**固定兜底阈值**，
#: 不再当 VNE 用；``hud-config.json`` 的 ``overspeedKmh`` 同理。需要强制覆盖时用
#: ``--vne-kmh``；都读不到时返回空 :class:`SpeedLimits`（跳过限速批注，不报错）。


def _read_json_object(path: str) -> Optional[Dict[str, Any]]:
    """读一个 JSON 对象；文件缺失 / 坏 JSON / 顶层不是对象时返回 ``None``。"""
    try:
        with open(path, "r", encoding="utf-8-sig") as fh:
            data = json.load(fh)
    except (OSError, ValueError, UnicodeError):
        return None
    return data if isinstance(data, dict) else None


def _positive_float(value: Any) -> Optional[float]:
    """``>0`` 的有限数字；其余（None / 0 / 负数 / 布尔 / 字符串）返回 ``None``。"""
    if isinstance(value, bool):
        return None
    try:
        number = float(value)
    except (TypeError, ValueError):
        return None
    if not math.isfinite(number) or number <= 0:
        return None
    return number


def _norm_vehicle(name: Any) -> str:
    """机型键归一：小写，连字符/下划线视为同一种写法（a_10c / a-10c）。"""
    return str(name or "").strip().lower().replace("-", "_")


@dataclass(frozen=True)
class SpeedLimits:
    """按机型解析出的限速（Vne IAS，km/h）与来源说明。"""

    #: 归一机型 → (限速 km/h, 来源说明)
    by_vehicle: Dict[str, Tuple[float, str]] = field(default_factory=dict)
    #: ``--vne-kmh`` 手动指定时的全局值（没有就是 ``None``；不再从 hud-config 读）
    global_vne_kmh: Optional[float] = None
    #: 读到的配置目录（诊断用）
    hud_dir: str = ""
    #: ``hud-config.json`` 里的玩家昵称（复盘卡「PILOT 飞行员」用，空则为空）
    player_name: str = ""
    #: 是否由 ``--vne-kmh`` 手动指定
    manual: bool = False
    #: 读取过程中的提示（缺文件 / 坏 JSON）
    notes: Tuple[str, ...] = ()

    def vne_for(self, vehicle: Optional[str]) -> Tuple[Optional[float], str]:
        """取某机型的限速；返回 ``(km/h, 来源)``，没有记录时 ``(None, "")``。"""
        key = _norm_vehicle(vehicle)
        if key and key in self.by_vehicle:
            return self.by_vehicle[key]
        if self.global_vne_kmh is not None:
            return self.global_vne_kmh, "--vne-kmh 手动指定"
        return None, ""

    def is_empty(self) -> bool:
        return not self.by_vehicle and self.global_vne_kmh is None


def manual_speed_limits(vne_kmh: float) -> SpeedLimits:
    """``--vne-kmh`` 手动指定：所有机型都用这个值。"""
    value = _positive_float(vne_kmh)
    if value is None:
        return SpeedLimits(notes=("--vne-kmh 不是正数，已忽略",))
    return SpeedLimits(
        global_vne_kmh=value,
        manual=True,
        notes=("--vne-kmh 手动指定 %.0f km/h" % value,),
    )


def _hud_config_candidates(hud_dir: Optional[str] = None) -> List[str]:
    """候选配置目录：参数指定 → exe 目录（冻结时）→ 本工具目录 → 其父目录。"""
    dirs: List[str] = []
    if hud_dir:
        dirs.append(hud_dir)
    if getattr(sys, "frozen", False):
        exe_dir = os.path.dirname(os.path.abspath(sys.executable))
        # Portable/test layout: WtHud writes configs under <exe>\data (portable.flag).
        if os.path.isfile(os.path.join(exe_dir, "portable.flag")):
            dirs.append(os.path.join(exe_dir, "data"))
        dirs.append(exe_dir)
    here = os.path.dirname(os.path.abspath(__file__))
    if os.path.isfile(os.path.join(os.path.dirname(here), "portable.flag")):
        dirs.append(os.path.join(os.path.dirname(here), "data"))
    dirs.append(here)
    dirs.append(os.path.dirname(here))
    out: List[str] = []
    seen = set()
    for directory in dirs:
        directory = os.path.abspath(directory)
        if directory in seen or not os.path.isdir(directory):
            continue
        seen.add(directory)
        out.append(directory)
    return out


def load_speed_limits(hud_dir: Optional[str] = None) -> SpeedLimits:
    """读与 FlightLog.exe 同目录的 ``aircraft-limits.json`` / ``airframes.json``。

    * ``aircraft-limits.json``：拉取的每机默认 VNE（``limits[key].vneIasKmh`` + aliases）；
    * ``airframes.json``：手动覆盖 ``vneIas`` 优先于默认值（``airframes`` 的旧
      ``overspeedIas`` 是固定兜底阈值，不再当 VNE 用）；
    * ``hud-config.json``：只用来取玩家昵称与诊断备注，不贡献 VNE；
    * 任何一步读不到都只是跳过（写进 ``notes``），不会抛异常。
    """
    notes: List[str] = []
    chosen = ""
    for directory in _hud_config_candidates(hud_dir):
        if any(os.path.isfile(os.path.join(directory, name))
               for name in ("hud-config.json", "airframes.json", "aircraft-limits.json")):
            chosen = directory
            break
    if not chosen:
        return SpeedLimits(notes=("未找到 hud-config.json / airframes.json / aircraft-limits.json（限速批注跳过）",))

    by_vehicle: Dict[str, Tuple[float, str]] = {}

    # 1) 拉取的表：先铺底（最低优先级）
    limits_doc = _read_json_object(os.path.join(chosen, "aircraft-limits.json"))
    if limits_doc is None:
        notes.append("aircraft-limits.json 缺失或无法解析（只用 airframes.json 手动 vneIas）")
    else:
        raw_limits = limits_doc.get("limits")
        if isinstance(raw_limits, dict):
            for vehicle, entry in raw_limits.items():
                if not isinstance(entry, dict):
                    continue
                value = _positive_float(entry.get("vneIasKmh"))
                if value is not None:
                    by_vehicle[_norm_vehicle(vehicle)] = (
                        value, "aircraft-limits.json[%s].vneIasKmh" % vehicle)
    # 2) airframes.json 手动 vneIas 覆盖拉取值
    airframes = _read_json_object(os.path.join(chosen, "airframes.json"))
    if airframes is not None:
        for vehicle, profile in airframes.items():
            if not isinstance(profile, dict):
                continue
            value = _positive_float(profile.get("vneIas"))
            if value is not None:
                by_vehicle[_norm_vehicle(vehicle)] = (
                    value, "airframes.json[%s].vneIas" % vehicle)

    # 3) 别名在覆盖之后展开，跟随目标机型最终值（包括 airframes 手动覆盖）
    raw_aliases = limits_doc.get("aliases") if isinstance(limits_doc, dict) else None
    if isinstance(raw_aliases, dict):
        for src, dst in raw_aliases.items():
            sk, dk = _norm_vehicle(src), _norm_vehicle(dst)
            if sk and sk not in by_vehicle and dk in by_vehicle:
                value, source = by_vehicle[dk]
                by_vehicle[sk] = (value, source + " (alias %s)" % dst)

    config = _read_json_object(os.path.join(chosen, "hud-config.json"))
    player_name = ""
    if config is None:
        notes.append("hud-config.json 缺失或无法解析（玩家昵称不可用；不影响 VNE）")
    else:
        player_name = str(config.get("playerName") or "").strip()

    return SpeedLimits(
        by_vehicle=by_vehicle,
        global_vne_kmh=None,
        hud_dir=chosen,
        player_name=player_name,
        notes=tuple(notes),
    )


# ---------------------------------------------------------------------------
# 审阅批注：自动计算每页要圈的点（屏幕 = 十字/方框；打印 = 手绘双圈）
# ---------------------------------------------------------------------------


def _tc_text(seconds: float, tenths: bool = True) -> str:
    """任务时间码 ``T+mm:ss.d``。"""
    value = max(0.0, float(seconds))
    minutes = int(value // 60)
    rest = value - minutes * 60
    if tenths:
        if rest >= 59.95:
            minutes += 1
            rest = 0.0
        text = "%04.1f" % rest
    else:
        whole = int(round(rest))
        if whole >= 60:
            minutes += 1
            whole -= 60
        text = "%02d" % whole
    return "T+%02d:%s" % (minutes, text)


def _tc_range_text(t0: float, t1: float) -> str:
    """区间时间码 ``T+05:50–05:53``（起点带 ``T+``，终点只写 ``mm:ss``）。

    跨分钟也清楚：``T+05:50–06:34``。
    """
    start = _tc_text(t0, tenths=False)
    end = _tc_text(t1, tenths=False)
    end_short = end[2:] if end.startswith("T+") else end
    return "%s–%s" % (start, end_short)


def _tc_text_floor(seconds: float) -> str:
    """任务时间码 ``T+mm:ss``（**向零截断**，不四舍五入）。

    中断 legend 用截断：空洞从 19.6 s 开始就写 ``T+00:19``（和用户实测对齐），
    写成 ``T+00:20`` 会让人以为空洞发生在第 20 秒整。
    """
    value = max(0.0, float(seconds))
    minutes = int(value // 60)
    rest = int(value - minutes * 60)
    if rest >= 60:
        minutes += 1
        rest -= 60
    return "T+%02d:%02d" % (minutes, rest)


def _series_max(values: Sequence[Optional[float]]) -> Tuple[int, float]:
    """``(argmax, max)``；没有有效值时 ``(-1, 0.0)``。"""
    best = -1
    best_value = 0.0
    for index, value in enumerate(values):
        if value is None:
            continue
        if best < 0 or value > best_value:
            best = index
            best_value = float(value)
    return best, best_value


def _series_min(values: Sequence[Optional[float]]) -> Tuple[int, float]:
    """``(argmin, min)``；没有有效值时 ``(-1, 0.0)``。"""
    best = -1
    best_value = 0.0
    for index, value in enumerate(values):
        if value is None:
            continue
        if best < 0 or value < best_value:
            best = index
            best_value = float(value)
    return best, best_value


def _median_step(times: Sequence[float]) -> float:
    diffs = [times[i + 1] - times[i] for i in range(len(times) - 1) if times[i + 1] > times[i]]
    if not diffs:
        return 0.0
    diffs.sort()
    return diffs[len(diffs) // 2]


def _moving_average(values: Sequence[Optional[float]], half: int) -> List[Optional[float]]:
    """居中滑动平均（窗口 ``2*half+1``），``None`` 不参与。"""
    if not values:
        return []
    half = max(1, int(half))
    prefix_sum = [0.0]
    prefix_cnt = [0]
    for value in values:
        if value is None:
            prefix_sum.append(prefix_sum[-1])
            prefix_cnt.append(prefix_cnt[-1])
        else:
            prefix_sum.append(prefix_sum[-1] + float(value))
            prefix_cnt.append(prefix_cnt[-1] + 1)
    out: List[Optional[float]] = []
    total = len(values)
    for index in range(total):
        lo = max(0, index - half)
        hi = min(total, index + half + 1)
        count = prefix_cnt[hi] - prefix_cnt[lo]
        out.append((prefix_sum[hi] - prefix_sum[lo]) / count if count else None)
    return out


def _nearest_es(es: Sequence[Optional[float]], index: int, direction: int) -> Optional[float]:
    """``index`` 处 Es 为空时向 ``direction``（+1/-1）找最近的有效值。"""
    total = len(es)
    probe = int(index)
    while 0 <= probe < total:
        value = es[probe]
        if value is not None:
            return float(value)
        probe += direction
    return None


def _es_cliff(times: Sequence[float], des: Sequence[Optional[float]],
              es: Sequence[Optional[float]]) -> Optional[Dict[str, Any]]:
    """Es 断崖**区间**：2 s 滑动平均 dEs/dt 最负处向两侧扩展到「恢复 30%」为止。

    规则（2026-11 用户确认）：

    * 核心 = 2 s 滑动平均后 dEs/dt 最负的样本（断崖最陡点，不再当批注起点）；
    * 向左右扩展，直到滚动 dEs/dt 回到不超过核心值的 30%
      （``abs(rate) <= abs(core_rate) * ES_RANGE_RECOVER_RATIO``），
      边界样本算进区间；找不到（数据到头 / 太陡太短）就停在最后一个样本；
    * 区间总时长最长 ``ES_RANGE_MAX_S``（10 s），超出时按两侧占比收缩；
    * 返回 ``t0`` / ``t1`` / ``duration`` / ``delta``（首尾 Es 差）/ ``avg_rate``
      （``delta / duration``）等字段；找不到下降段时返回 ``None``。

    ``t`` / ``value`` / ``rate`` / ``bottom_t`` 保留旧字段语义（``t`` = 区间起点，
    ``value`` = 起点 Es，``rate`` = 核心最负斜率），屏幕标记 / 复盘卡继续可用。
    """
    if len(times) < 3 or not des:
        return None
    step = _median_step(times) or 1.0
    half = max(1, int(round(ANNOTATION_SMOOTH_S / (2.0 * step))))
    smoothed = _moving_average(des, half)
    core_index = -1
    core_rate = 0.0
    for index, value in enumerate(smoothed):
        if value is None:
            continue
        if core_index < 0 or value < core_rate:
            core_index = index
            core_rate = float(value)
    if core_index < 0 or core_rate >= 0:
        return None
    threshold = abs(core_rate) * ES_RANGE_RECOVER_RATIO
    max_gap = max(4.0 * step, 0.2)  # 容忍个别丢样本，不因小缺口中断扩展
    total = len(times)

    def walk(direction: int) -> int:
        """从核心向外走到「滚动 dEs/dt 恢复 30%」的边界（含边界样本）。"""
        index = core_index
        while True:
            nxt = index + direction
            if nxt < 0 or nxt >= total:
                break
            if abs(times[nxt] - times[core_index]) > ES_RANGE_MAX_S:
                break
            if abs(times[nxt] - times[index]) > max_gap:
                break
            value = smoothed[nxt]
            if value is None:
                break
            index = nxt
            if abs(value) <= threshold:
                break
        return index

    start_index = walk(-1)
    end_index = walk(1)
    # 总时长上限 10 s：按两侧实际占比收缩（不会把核心点挤出去）。
    span = float(times[end_index]) - float(times[start_index])
    if span > ES_RANGE_MAX_S:
        left_room = float(times[core_index]) - float(times[start_index])
        right_room = float(times[end_index]) - float(times[core_index])
        total_room = max(left_room + right_room, 1e-9)
        left_keep = ES_RANGE_MAX_S * left_room / total_room
        right_keep = ES_RANGE_MAX_S * right_room / total_room
        left_limit = float(times[core_index]) - left_keep
        right_limit = float(times[core_index]) + right_keep
        while start_index < core_index and times[start_index] < left_limit:
            start_index += 1
        while end_index > core_index and times[end_index] > right_limit:
            end_index -= 1
    t0 = float(times[start_index])
    t1 = float(times[end_index])
    duration = max(0.0, t1 - t0)
    start_value = _nearest_es(es, start_index, 1)
    end_value = _nearest_es(es, end_index, -1)
    delta: Optional[float] = None
    if start_value is not None and end_value is not None:
        delta = end_value - start_value
    avg_rate: Optional[float] = None
    if delta is not None and duration > 1e-9:
        avg_rate = delta / duration
    return {
        # 旧字段（屏幕标记 / 复盘卡 / CLI 摘要兼容）
        "t": t0,
        "value": start_value,
        "rate": core_rate,
        "bottom_t": float(times[core_index]),
        # 区间字段
        "t0": t0,
        "t1": t1,
        "duration": duration,
        "delta": delta,
        "avg_rate": avg_rate,
        "start_index": start_index,
        "end_index": end_index,
        "core_index": core_index,
        "recovered": (
            smoothed[start_index] is not None
            and abs(float(smoothed[start_index])) <= threshold
            and smoothed[end_index] is not None
            and abs(float(smoothed[end_index])) <= threshold
        ),
    }


#: 图上「缩写 code」：图面只写编号 + code（``① IAS_MAX``），全称 / 数值 / 时间
#: 放到图下方的对照表（legend）里，图面不再又长又挤。
#:
#: 最大过载在批注数据里的 ``kind`` 一直是 ``max_ny``（计算规则不动），
#: 这里与 ``max_g`` 一起映射到同一个 ``G_MAX``。
ANNOTATION_CODES: Dict[str, str] = {
    "max_ias": "IAS_MAX",
    "vne": "VNE",
    "min_alt": "ALT_MIN",
    "es_min": "ES_MIN",
    "es_cliff": "ES_DROP",
    "max_g": "G_MAX",
    "max_ny": "G_MAX",
    "death": "DEATH",
    "kill": "KILL",
}

#: code → 完整中文名（legend 每行「缩写 + 全称」用）
ANNOTATION_NAMES: Dict[str, str] = {
    "IAS_MAX": "最大指示空速",
    "VNE": "限速预警",
    "ALT_MIN": "最低气压高度",
    "ES_MIN": "Es 最低点",
    "ES_DROP": "Es 断崖",
    "G_MAX": "最大过载",
    "DEATH": "死亡",
    "KILL": "击落",
}

#: 图上编号：①…⑩，第 11 条起退化成 ``(11)``。
ANNOTATION_CIRCLED = "①②③④⑤⑥⑦⑧⑨⑩"


def annotation_code(kind: Optional[str]) -> str:
    """批注 ``kind`` → 图上缩写 code；未知 kind 用大写 kind 兜底。"""
    text = str(kind or "")
    return ANNOTATION_CODES.get(text, text.upper() or "ANNOT")


def annotation_name(code: str) -> str:
    """缩写 code → 完整中文名（未知 code 返回空串，legend 直接用 code）。"""
    return ANNOTATION_NAMES.get(code, "")


def _annotation_number(index: int) -> str:
    """上图编号：①②③…（索引从 0 开始；>10 条用 ``(11)``）。"""
    if 0 <= index < len(ANNOTATION_CIRCLED):
        return ANNOTATION_CIRCLED[index]
    return "(%d)" % (int(index) + 1)


def _fmt_signed(value: Optional[float], digits: int = 0) -> str:
    """带符号整数/小数：``-3080`` / ``+5``（0 也写成 ``0``）。"""
    if value is None:
        return "—"
    return ("%+." + str(int(digits)) + "f") % float(value)


def _annotation_is_range(annotation: Dict[str, Any]) -> bool:
    """这条批注是不是**区间**批注（Es 断崖 / 断崖段至最低点）。"""
    return bool(annotation.get("range")) and annotation.get("t0") is not None \
        and annotation.get("t1") is not None


def _annotation_range_duration(annotation: Dict[str, Any]) -> float:
    return max(0.0, float(annotation["t1"]) - float(annotation["t0"]))


def _annotation_range_measure(annotation: Dict[str, Any]) -> str:
    """区间批注的数据段：``6.5 s · ΔEs -3080 m · 平均 -477 m/s``。"""
    duration = _annotation_range_duration(annotation)
    bits = ["%s s" % _fmt_number(duration, 1)]
    if annotation.get("delta") is not None:
        bits.append("ΔEs %s m" % _fmt_signed(annotation.get("delta"), 0))
    if annotation.get("avg_rate") is not None:
        bits.append("平均 %s m/s" % _fmt_signed(annotation.get("avg_rate"), 0))
    return " · ".join(bits)


def _annotation_range_time(annotation: Dict[str, Any]) -> str:
    """区间时间：``T+05:51–05:58``。"""
    return _tc_range_text(float(annotation["t0"]), float(annotation["t1"]))


def _annotation_range_name(annotation: Dict[str, Any]) -> str:
    """区间批注的中文名：断崖 / 断崖段至最低点。"""
    if annotation.get("merge_min"):
        return "Es 断崖段至最低点"
    return annotation_name("ES_DROP") or "ES_DROP"


def _annotation_range_line(annotation: Dict[str, Any]) -> str:
    """区间批注的一行完整文字（屏幕标注条 / 打印短注用，编号由调用方补）。"""
    return "%s %s · %s" % (
        _annotation_code_label(annotation),
        _annotation_range_measure(annotation),
        _annotation_range_time(annotation),
    )


def _annotation_member(annotation: Dict[str, Any]) -> Dict[str, Any]:
    """批注的一条「成员」：合并后一条批注可能对应多个 kind（每个各占 legend 一段）。"""
    member = {
        "kind": annotation.get("kind"),
        "code": annotation.get("code") or annotation_code(annotation.get("kind")),
        "value": annotation.get("value"),
        "ref": annotation.get("ref"),
        "rate": annotation.get("rate"),
        "unit": annotation.get("unit") or "",
        "decimals": int(annotation.get("decimals", 0) or 0),
        "t": float(annotation["t"]),
    }
    if _annotation_is_range(annotation):
        member["range"] = True
        member["t0"] = float(annotation["t0"])
        member["t1"] = float(annotation["t1"])
        member["duration"] = _annotation_range_duration(annotation)
        member["delta"] = annotation.get("delta")
        member["avg_rate"] = annotation.get("avg_rate")
    return member


def _annotation_part(annotation: Dict[str, Any]) -> str:
    """一条批注的完整短文字（CLI 摘要 / 数据导出用；图面改用 :func:`_annotation_mark_text`）。"""
    kind = annotation.get("kind")
    if kind == "es_cliff":
        if _annotation_is_range(annotation):
            return "%s %s" % (
                _annotation_range_name(annotation),
                _annotation_range_measure(annotation),
            )
        return "Es 断崖 %+.0f m/s" % float(annotation.get("rate") or 0.0)
    if kind == "vne":
        return "限速预警 >%s km/h" % _fmt_number(annotation.get("ref"), 0)
    digits = int(annotation.get("decimals", 0))
    unit = annotation.get("unit") or ""
    unit_text = (" " + unit) if unit else ""
    return "%s %s%s" % (
        annotation.get("title") or annotation.get("kind") or "",
        _fmt_number(annotation.get("value"), digits),
        unit_text,
    )


def _merge_page_annotations(
    annotations: Sequence[Dict[str, Any]],
) -> List[Dict[str, Any]]:
    """同一页：时间相近（<10 s）的批注合并，最后只留前 N 条。

    ``parts_override`` / ``members_override`` 用于已经算好的复合批注
    （如「Es 断崖区间 + Es 最低点」），不再按单条成员重新拆。
    """
    ordered = sorted(
        annotations, key=lambda item: (int(item.get("priority", 9)), float(item["t"]))
    )
    kept: List[Dict[str, Any]] = []
    for annotation in ordered:
        target = None
        for existing in kept:
            if abs(float(existing["t"]) - float(annotation["t"])) < ANNOTATION_MERGE_S:
                target = existing
                break
        if target is None:
            new = dict(annotation)
            override_parts = annotation.get("parts_override")
            override_members = annotation.get("members_override")
            new["parts"] = list(override_parts) if override_parts else [_annotation_part(annotation)]
            new["members"] = (
                list(override_members) if override_members else [_annotation_member(annotation)]
            )
            new["merged"] = bool(annotation.get("merged"))
            kept.append(new)
            continue
        target["merged"] = True
        if float(annotation["t"]) < float(target["t"]):
            target.update(
                t=annotation["t"],
                value=annotation.get("value"),
                series=annotation.get("series"),
                kind=annotation.get("kind"),
            )
        target["parts"].append(_annotation_part(annotation))
        target["members"].append(_annotation_member(annotation))
    # 合并批注的 legend 成员按时间排（legend 的时间取最早那条，读起来才一致）
    for item in kept:
        item["members"].sort(key=lambda member: float(member["t"]))
    return kept[:ANNOTATION_MAX_PER_PAGE]


def _annotation_members(annotation: Dict[str, Any]) -> List[Dict[str, Any]]:
    members = annotation.get("members") or []
    return list(members) if members else [_annotation_member(annotation)]


def _annotation_codes(annotation: Dict[str, Any]) -> List[str]:
    """一条批注用到的 code（合并批注按顺序去重，如 ``["IAS_MAX", "VNE"]``）。"""
    codes: List[str] = []
    for member in _annotation_members(annotation):
        code = member.get("code") or annotation_code(member.get("kind"))
        if code and code not in codes:
            codes.append(code)
    return codes or [annotation_code(annotation.get("kind"))]


def _annotation_code_label(annotation: Dict[str, Any]) -> str:
    """图面缩写标签：``IAS_MAX``，合并批注是 ``IAS_MAX+VNE``。"""
    return "+".join(_annotation_codes(annotation))


def _annotation_mark_text(annotation: Dict[str, Any]) -> str:
    """图上标记文字：普通批注只写缩写 code；区间批注写「code + 区间数据」。

    区间批注（Es 断崖）在屏幕 / 打印 / 复盘卡三处都用**区间括号**，标记里
    直接到位：``ES_DROP 6.5 s · ΔEs -3080 m · 平均 -477 m/s``（编号由渲染器补）。
    """
    if _annotation_is_range(annotation):
        return "%s %s" % (_annotation_code_label(annotation), _annotation_range_measure(annotation))
    return _annotation_code_label(annotation)


def _annotation_measure(member: Dict[str, Any]) -> str:
    """legend 里的数值段：``1215 km/h`` / ``>1345 km/h`` / ``-699 m/s``。"""
    kind = member.get("kind")
    if kind == "vne":
        return ">%s km/h" % _fmt_number(member.get("ref"), 0)
    if kind == "es_cliff":
        return "%+.0f m/s" % float(member.get("rate") or 0.0)
    digits = int(member.get("decimals", 0) or 0)
    text = _fmt_number(member.get("value"), digits)
    unit = (member.get("unit") or "").strip()
    return ("%s %s" % (text, unit)) if unit else text


def _annotation_name_value_text(annotation: Dict[str, Any], name_sep: str = " ") -> str:
    """legend 的「全称 + 数值」段；合并批注的多个成员用 `` / `` 连接。

    ``name_sep=" "`` → ``最大指示空速 1215 km/h``（复盘卡）
    ``name_sep=" · "`` → ``最大指示空速 · 1215 km/h``（屏幕 / PDF）
    """
    bits: List[str] = []
    for member in _annotation_members(annotation):
        code = member.get("code") or annotation_code(member.get("kind"))
        name = annotation_name(code) or code
        bits.append("%s%s%s" % (name, name_sep, _annotation_measure(member)))
    return " / ".join(bits)


def _annotation_legend_line(annotation: Dict[str, Any], index: int) -> str:
    """屏幕 / PDF 的 legend 一行：``① IAS_MAX 最大指示空速 · 1215 km/h · T+04:32``。

    区间批注（Es 断崖）同内容带区间数据与时间范围：
    ``② ES_DROP Es 断崖 · 6.5 s · ΔEs -3080 m · 平均 -477 m/s · T+05:51–05:58``
    """
    if _annotation_is_range(annotation):
        return "%s %s %s · %s · %s" % (
            _annotation_number(index),
            _annotation_code_label(annotation),
            _annotation_range_name(annotation),
            _annotation_range_measure(annotation),
            _annotation_range_time(annotation),
        )
    return "%s %s %s · %s" % (
        _annotation_number(index),
        _annotation_code_label(annotation),
        _annotation_name_value_text(annotation, name_sep=" · "),
        _tc_text(float(annotation["t"]), tenths=False),
    )


def _annotation_card_line(annotation: Dict[str, Any], index: int) -> str:
    """PNG 复盘卡的 legend 一行：``① IAS_MAX — 最大指示空速 1215 km/h · T+04:32``。"""
    if _annotation_is_range(annotation):
        return "%s %s — %s %s · %s" % (
            _annotation_number(index),
            _annotation_code_label(annotation),
            _annotation_range_name(annotation),
            _annotation_range_measure(annotation),
            _annotation_range_time(annotation),
        )
    return "%s %s — %s · %s" % (
        _annotation_number(index),
        _annotation_code_label(annotation),
        _annotation_name_value_text(annotation, name_sep=" "),
        _tc_text(float(annotation["t"]), tenths=False),
    )


def _death_legend_line(mark: Dict[str, Any], index: int) -> str:
    """屏幕 / PDF 的 DEATH legend 行：``③ DEATH 死亡 · 395.4 s · T+06:35（数据终止）``。"""
    moment = float(mark["t"])
    note = mark.get("note") or "数据终止"
    return "%s DEATH 死亡 · %s s · %s（%s）" % (
        _annotation_number(index),
        _fmt_number(moment, 1),
        _tc_text(moment, tenths=False),
        note,
    )


def _death_card_line(mark: Dict[str, Any], index: int) -> str:
    """PNG 复盘卡的 DEATH legend 行：``③ DEATH — 死亡 395.4 s · T+06:35（数据终止）``。"""
    moment = float(mark["t"])
    note = mark.get("note") or "数据终止"
    return "%s DEATH — 死亡 %s s · %s（%s）" % (
        _annotation_number(index),
        _fmt_number(moment, 1),
        _tc_text(moment, tenths=False),
        note,
    )


def _kill_target(mark: Dict[str, Any]) -> str:
    """击落事件的目标名；缺目标时用占位，保证 legend 一行永远能读。"""
    return str(mark.get("target") or "").strip() or "未知目标"


def _kill_legend_line(mark: Dict[str, Any], index: int) -> str:
    """屏幕 / PDF 的 KILL legend 行：``④ KILL 击落 =FdX= Target · T+05:12``。

    编号沿用事件编号规则（排在数据批注 / DEATH 之后，不和数据批注冲突）；
    竖线本身每页都画，这一行只是图下 legend 的说明。
    """
    moment = float(mark["t"])
    return "%s KILL 击落 %s · %s" % (
        _annotation_number(index),
        _kill_target(mark),
        _tc_text(moment, tenths=False),
    )


def _kill_card_line(mark: Dict[str, Any], index: int) -> str:
    """PNG 复盘卡的 KILL legend 行：``④ KILL — 击落 =FdX= Target · T+05:12``。"""
    moment = float(mark["t"])
    return "%s KILL — 击落 %s · %s" % (
        _annotation_number(index),
        _kill_target(mark),
        _tc_text(moment, tenths=False),
    )


def _event_legend_line(mark: Dict[str, Any], index: int) -> str:
    """事件 legend 行分发：``kill`` → KILL 行，其余沿用 DEATH 行（向后兼容）。"""
    if str(mark.get("kind") or "") == "kill":
        return _kill_legend_line(mark, index)
    return _death_legend_line(mark, index)


def _gap_legend_line(item: Dict[str, Any], index: int) -> str:
    """屏幕 / PDF 的 GAP legend 行：``③ GAP 数据中断 2.66s · T+00:19``。

    编号沿用事件编号规则（排在数据批注 / DEATH / KILL 之后，不占数据批注的 2 条上限）；
    时间取空洞**起点**并截断到秒，``2.66s`` 与事件条 / 概览「数据完整性」口径一致。
    """
    gap = float(item.get("gap") or 0.0)
    return "%s GAP 数据中断 %ss · %s" % (
        _annotation_number(index),
        _fmt_number(gap, 2),
        _tc_text_floor(float(item["t0"])),
    )


def _annotation_text(annotation: Dict[str, Any]) -> str:
    """屏幕标注条上的完整文字：``值 · T+mm:ss``（区间批注用区间时间）。"""
    body = " / ".join(annotation.get("parts") or [_annotation_part(annotation)])
    moment = _annotation_range_time(annotation) if _annotation_is_range(annotation) else _tc_text(float(annotation["t"]))
    return "%s · %s" % (body, moment)


def _annotation_print_text(annotation: Dict[str, Any]) -> str:
    """打印/复盘卡上的打字机短注（一行，尽量短；区间批注带区间数据）。"""
    if _annotation_is_range(annotation):
        return _annotation_range_line(annotation)
    parts = annotation.get("parts") or [_annotation_part(annotation)]
    body = parts[0]
    if len(parts) > 1:
        body += " +%d" % (len(parts) - 1)
    return "%s · %s" % (body, _tc_text(float(annotation["t"]), tenths=False))


def _first_over(values: Sequence[Optional[float]], limit: float) -> int:
    """首次 ``value > limit`` 的下标；没有返回 ``-1``。"""
    for index, value in enumerate(values):
        if value is not None and value > limit:
            return index
    return -1


def compute_annotations(
    flight: Any, vne_kmh: Optional[float] = None
) -> Dict[str, List[Dict[str, Any]]]:
    """按"批注规则表"计算一个架次每页的批注（页面键与 ``_flight_panel_specs`` 一致）。

    规则：

    * ``speed``：最大 IAS；首次 IAS 超过该机限速（限速预警）
    * ``altitude``：最低气压高度
    * ``energy``：Es 断崖**区间**（2 s 滑动平均 dEs/dt 最负处 → 向左右扩到恢复 30%
      或最长 10 s；与最低点 <10 s 时合并成「断崖段至最低点」）；Es 最低点
    * ``aoa_ny``：最大过载（Ny 正值峰值）
    * ``attitude``：不批注
    * 死亡/坠毁只在概览 / 能量页加圈（由渲染侧处理，不在这里）
    """
    series = getattr(flight, "series", None) or {}
    times = [float(t) for t in (series.get("t") or []) if t is not None]
    if len(times) < 2:
        return {}
    t0 = float(getattr(flight, "start_t", times[0]))
    t1 = float(getattr(flight, "end_t", times[-1]))
    if t1 <= t0:
        t1 = t0 + 0.5

    def values(key: str) -> List[Optional[float]]:
        raw = series.get(key) or []
        if len(raw) != len(times):
            return [None] * len(times)
        return [None if value is None else float(value) for value in raw]

    annotations: Dict[str, List[Dict[str, Any]]] = {}

    def add(page: str, **fields: Any) -> None:
        index = int(fields.pop("index"))
        if not (0 <= index < len(times)) or not (t0 - 0.05 <= times[index] <= t1 + 0.05):
            return
        annotation = {
            "page": page,
            "t": float(times[index]),
            "value": fields.pop("value", None),
        }
        annotation.update(fields)
        # 图上用的缩写 code + 中文全称（图面只写 ① CODE，全称进 legend）
        annotation["code"] = annotation_code(annotation.get("kind"))
        annotation["name"] = annotation_name(annotation["code"])
        annotations.setdefault(page, []).append(annotation)

    ias = values("ias")
    index, value = _series_max(ias)
    if index >= 0:
        add("speed", index=index, value=value, kind="max_ias", title="MAX IAS",
            series="ias", unit="km/h", decimals=0, priority=0)
    if vne_kmh is not None and vne_kmh > 0:
        crossing = _first_over(ias, float(vne_kmh))
        if crossing >= 0:
            add("speed", index=crossing, value=ias[crossing], kind="vne",
                title="限速预警", series="ias", unit="km/h", decimals=0,
                ref=float(vne_kmh), priority=1)

    alt = values("alt")
    index, value = _series_min(alt)
    if index >= 0:
        add("altitude", index=index, value=value, kind="min_alt",
            title="最低气压高度", series="alt", unit="m", decimals=0, priority=0,
            dimension=True)

    es = values("es")
    es_min_index, es_min_value = _series_min(es)
    es_min_item: Optional[Dict[str, Any]] = None
    if es_min_index >= 0:
        es_min_item = {
            "index": es_min_index,
            "value": es_min_value,
            "kind": "es_min",
            "title": "Es 最低点",
            "series": "es",
            "unit": "m",
            "decimals": 0,
            "priority": 0,
            "dimension": True,
        }
    cliff = _es_cliff(times, values("des"), es)
    cliff_item: Optional[Dict[str, Any]] = None
    if cliff is not None and cliff["value"] is not None:
        nearest = min(range(len(times)), key=lambda i: abs(times[i] - cliff["t0"]))
        cliff_item = {
            "index": nearest,
            "value": cliff["value"],
            "kind": "es_cliff",
            "title": "Es 断崖",
            "series": "es",
            "unit": "m",
            "decimals": 0,
            "rate": cliff["rate"],
            "priority": 1,
            # ---- 区间批注（0.5.6）：t0/t1 + 区间数据 ----
            "range": True,
            "t0": float(cliff["t0"]),
            "t1": float(cliff["t1"]),
            "duration": float(cliff["duration"]),
            "delta": cliff["delta"],
            "avg_rate": cliff["avg_rate"],
            "bottom_t": float(cliff["bottom_t"]),
        }
    if cliff_item is not None and es_min_item is not None:
        # 断崖区间与 Es 最低点距离 < 10 s（含最低点落在区间内）→ 合并成复合批注
        min_t = float(times[es_min_index])
        close = (cliff_item["t0"] - ES_RANGE_MERGE_MIN_S
                 <= min_t <= cliff_item["t1"] + ES_RANGE_MERGE_MIN_S)
        if close:
            merged_t0 = min(float(cliff_item["t0"]), min_t)
            merged_t1 = max(float(cliff_item["t1"]), min_t)
            start_index = cliff["start_index"] if merged_t0 >= cliff_item["t0"] else es_min_index
            start_value = _nearest_es(es, int(start_index), 1)
            if start_value is None:
                start_value = es_min_value
            end_value = es_min_value if merged_t1 >= min_t else _nearest_es(es, cliff["end_index"], -1)
            if end_value is None:
                end_value = es_min_value
            delta: Optional[float] = None
            if start_value is not None and end_value is not None:
                delta = float(end_value) - float(start_value)
            duration = max(0.0, merged_t1 - merged_t0)
            avg_rate = (delta / duration) if (delta is not None and duration > 1e-9) else None
            anchor = min(range(len(times)), key=lambda i: abs(times[i] - merged_t0))
            cliff_item.update(
                index=anchor,
                t=merged_t0,
                t0=merged_t0,
                t1=merged_t1,
                duration=duration,
                delta=delta,
                avg_rate=avg_rate,
                value=start_value,
                merge_min=True,
            )
            min_member = {
                "kind": "es_min",
                "code": "ES_MIN",
                "value": es_min_value,
                "unit": "m",
                "decimals": 0,
                "t": min_t,
            }
            cliff_item["parts_override"] = [_annotation_part(cliff_item)]
            cliff_item["members_override"] = [
                _annotation_member(cliff_item),
                _annotation_member(min_member),
            ]
            add("energy", **cliff_item)
        else:
            add("energy", **es_min_item)
            add("energy", **cliff_item)
    elif cliff_item is not None:
        if es_min_item is not None:
            add("energy", **es_min_item)
        add("energy", **cliff_item)
    elif es_min_item is not None:
        add("energy", **es_min_item)

    ny = values("ny")
    index, value = _series_max(ny)
    if index >= 0:
        add("aoa_ny", index=index, value=value, kind="max_ny", title="最大过载",
            series="ny", unit="g", decimals=2, priority=0)

    return {page: _merge_page_annotations(items) for page, items in annotations.items()}

SERIES_ROUND = {
    "t": 3,
    "mach": 2,
    "valid": 0,
    "inflight": 0,
    "es": 1,
    "des": 1,
    # 舵面页（完整数据时第 9 个内容页）：舵面 1% 整数 / 指令轴×100（0.1 级）/ 差值 / 配平（0.001 级）
    "AIL_SURF": 0,
    "ELE_SURF": 0,
    "RUD_SURF": 0,
    "AIL_CMD": 2,
    "ELE_CMD": 2,
    "RUD_CMD": 2,
    "DIFF_AIL": 1,
    "DIFF_ELE": 1,
    "DIFF_RUD": 1,
    "TRIM": 3,
}


def _series_digits(key: str) -> int:
    return SERIES_ROUND.get(key, 1)


def _round_series(values: Sequence[Optional[float]], digits: int) -> List[Optional[float]]:
    out: List[Optional[float]] = []
    for value in values:
        if value is None:
            out.append(None)
        else:
            out.append(round(float(value), digits))
    return out


# ---------------------------------------------------------------------------
# 数值 / 坐标工具
# ---------------------------------------------------------------------------


def _fmt_number(value: Optional[float], digits: int = 1) -> str:
    if value is None:
        return "—"
    text = ("%." + str(digits) + "f") % value
    if "." in text:
        text = text.rstrip("0").rstrip(".")
    return text


def _fmt_coord(value: float) -> str:
    return "%.1f" % value


def _data_t(value: Any) -> str:
    """``data-t`` / ``data-t0`` 属性值：秒，最多 3 位小数、去尾零。

    框选缩放时内联 JS 读这些属性重算像素 x（不再依赖 Python 侧的瞬时坐标），
    所以事件竖线 / 断口竖带 / 无效区 / 批注圈 / 平均速度区间都带上它。
    """
    try:
        number = float(value)
    except (TypeError, ValueError):
        return "0"
    if not math.isfinite(number):
        return "0"
    text = "%.3f" % number
    text = text.rstrip("0").rstrip(".")
    return text or "0"


def _svg_group(css_class: str, markup: str) -> str:
    """把一段 SVG 片段包成 ``<g class="...">``；空片段直接返回空串。

    图层分组是框选缩放的基础：内联 JS 只替换 ``.js-series`` / ``.js-xaxis`` /
    ``.js-chrome`` 三个组的内容，其余图层按 ``data-t`` 平移（悬停层不受影响）。
    """
    if not markup:
        return ""
    return '<g class="%s">%s</g>' % (css_class, markup)


def _nice_ticks(lo: float, hi: float, target: int = 5) -> Tuple[float, float, float, List[float]]:
    """给出一个"好看"的坐标范围与刻度。"""
    if lo is None or hi is None or not math.isfinite(lo) or not math.isfinite(hi):
        lo, hi = 0.0, 1.0
    if hi - lo < 1e-9:
        # 常数序列：围绕数值展开成以 0 为基准的可读范围
        if abs(hi) < 1e-9:
            lo, hi = -1.0, 1.0
        else:
            pad = max(abs(hi) * 0.1, 1.0)
            lo, hi = hi - pad, hi + pad
    raw = (hi - lo) / max(1, target)
    if raw <= 0:
        raw = 1.0
    mag = 10.0 ** math.floor(math.log10(raw))
    norm = raw / mag
    if norm <= 1.0:
        step = 1.0 * mag
    elif norm <= 2.0:
        step = 2.0 * mag
    elif norm <= 2.5:
        step = 2.5 * mag
    elif norm <= 5.0:
        step = 5.0 * mag
    else:
        step = 10.0 * mag
    nlo = math.floor(lo / step) * step
    nhi = math.ceil(hi / step) * step
    ticks: List[float] = []
    v = nlo
    guard = 0
    while v <= nhi + step * 1e-6 and guard < 200:
        ticks.append(round(v, 10))
        v += step
        guard += 1
    return nlo, nhi, step, ticks


def _tick_digits(step: float) -> int:
    if step >= 10:
        return 0
    if step >= 1:
        return 0
    if step >= 0.1:
        return 1
    return 2


def _time_ticks(t0: float, t1: float, target: int = 8) -> Tuple[float, List[float]]:
    """时间轴刻度：只给"整"步长（1/2/5/10/15/30/60/120... 秒）。"""
    span = max(t1 - t0, 1e-6)
    raw = span / max(2, target)
    candidates = (0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600)
    step = candidates[-1]
    for cand in candidates:
        if raw <= cand:
            step = cand
            break
    start = math.ceil(t0 / step) * step
    ticks: List[float] = []
    v = start
    while v <= t1 + 1e-9:
        ticks.append(round(v, 6))
        v += step
    return step, ticks


def _fmt_time(value: float, step: float) -> str:
    if step >= 1:
        return "%d" % round(value)
    return ("%." + str(_tick_digits(step)) + "f") % value


def _iter_segments_with_gaps(
    times: Sequence[float], values: Sequence[Optional[float]], max_gap_s: float = PATH_GAP_S
) -> Tuple[List[List[Tuple[float, float]]], List[Dict[str, float]]]:
    """把序列切成若干连续段，并返回段与段之间的**时间跳变**。

    返回 ``(segments, gaps)``：

    * ``segments`` —— ``[[(t, v), ...], ...]``，``None`` 或相邻间隔 > ``max_gap_s``
      处断开；
    * ``gaps`` —— ``[{"t0", "t1", "gap", "v0", "v1"}, ...]``，只记**时间跳变**造成的
      断口，``v0`` / ``v1`` 是断口两侧的值（画虚线贝塞尔桥用）。

    ``None`` 造成的断开不算 gap：那是坏样本 / 无效数据，用 ``invalid`` 底纹表示，
    不做插值桥（否则等于凭空编数据）。
    """
    segments: List[List[Tuple[float, float]]] = []
    gaps: List[Dict[str, float]] = []
    current: List[Tuple[float, float]] = []
    last_t: Optional[float] = None
    for t, v in zip(times, values):
        if t is None or v is None:
            if current:
                segments.append(current)
                current = []
            last_t = None
            continue
        if last_t is not None and (t - last_t) > max_gap_s:
            if current:
                prev = current[-1]
                segments.append(current)
                gaps.append(
                    {
                        "t0": float(prev[0]),
                        "t1": float(t),
                        "gap": float(t) - float(prev[0]),
                        "v0": float(prev[1]),
                        "v1": float(v),
                    }
                )
                current = []
        current.append((t, v))
        last_t = t
    if current:
        segments.append(current)
    return segments, gaps


def _iter_segments(
    times: Sequence[float], values: Sequence[Optional[float]], max_gap_s: float = PATH_GAP_S
) -> List[List[Tuple[float, float]]]:
    """兼容入口：只要连续段（内部改用 :func:`_iter_segments_with_gaps`）。"""
    return _iter_segments_with_gaps(times, values, max_gap_s)[0]


def _decimate(points: List[Tuple[float, float]], limit: int) -> List[Tuple[float, float]]:
    if len(points) <= limit:
        return points
    step = len(points) / float(limit)
    out = [points[0]]
    pos = step
    last_index = 0
    while pos < len(points) - 1:
        idx = int(round(pos))
        if idx != last_index:
            out.append(points[idx])
            last_index = idx
        pos += step
    out.append(points[-1])
    return out


def _chart_columns() -> int:
    """当前档位下一张图横向有多少"屏幕像素列"（设计坐标 px）。"""
    profile = ACTIVE_PROFILE
    return max(160, int(round(PLOT_W * (profile.design_w / float(profile.view_w)))))


def _envelope(
    points: Sequence[Tuple[float, float]],
    columns: Optional[int] = None,
) -> Dict[str, Any]:
    """像素点列 → **按屏幕像素列分桶的 min/max 包络**（等距抽稀会丢峰谷）。

    以前按「每隔 N 个样本取一个」抽稀：长日志（60 Hz × 450 s = 2.7 万样本）抽到
    1800 点后，尖峰被跳掉、噪声被混叠，画出来糊成实心块。现在按**像素列**分桶：

    * 每列取该列内所有样本的 y 最小值 / 最大值（= 上下包络），列内极差小于
      ``ENVELOPE_MIN_SPREAD_PX`` 时只留 1 个中点（平滑段不浪费点）；
    * 每列 x 用桶中心（首/末列用真实首尾 x），上下包络各自单调递增；
    * 输出点数 ≤ ``2 × columns``（目标：单页单图 ≤ 2× 像素宽点数）。

    返回 ``dict``：

    * ``upper`` / ``lower`` —— 上 / 下包络点列 ``[(x, y), ...]``（y 小的在上）；
    * ``zigzag`` —— 上下交错的一条折线（``M 上0 → 下0 → 上1 → 下1 …``）；
    * ``columns`` / ``points`` —— 实际列数 / 输出折线点数（体积预算用）；
    * ``spikes`` —— 至少一列的小值和大值都被保留（自检用：等距抽稀会丢）。
    """
    total = len(points)
    if total < 2:
        return {
            "upper": list(points),
            "lower": list(points),
            "zigzag": list(points),
            "columns": 1 if total else 0,
            "points": total,
            "spikes": 0,
        }
    cols = int(columns or _chart_columns())
    cols = max(8, min(cols, total))
    span = PLOT_RIGHT - PLOT_LEFT
    if span <= 0:
        return {
            "upper": list(points),
            "lower": list(points),
            "zigzag": list(points),
            "columns": cols,
            "points": total,
            "spikes": 0,
        }
    col_w = span / float(cols)
    # 每列：[min_y, max_y, count]
    buckets: List[Optional[List[float]]] = [None] * cols
    for x, y in points:
        index = int((x - PLOT_LEFT) / col_w)
        if index < 0:
            index = 0
        elif index >= cols:
            index = cols - 1
        bucket = buckets[index]
        if bucket is None:
            buckets[index] = [y, y, 1]
        else:
            if y < bucket[0]:
                bucket[0] = y
            if y > bucket[1]:
                bucket[1] = y
            bucket[2] += 1
    first_x = float(points[0][0])
    last_x = float(points[-1][0])
    upper: List[Tuple[float, float]] = []
    lower: List[Tuple[float, float]] = []
    zigzag: List[Tuple[float, float]] = []
    spikes = 0
    for index, bucket in enumerate(buckets):
        if bucket is None:
            continue
        lo, hi = float(bucket[0]), float(bucket[1])
        # 首 / 末列贴住绘图区左右边界，中间列用桶中心（误差 < 1 px）
        if index == 0:
            x = first_x
        elif index == cols - 1:
            x = last_x
        else:
            x = PLOT_LEFT + (index + 0.5) * col_w
        if hi - lo < ENVELOPE_MIN_SPREAD_PX:
            mid = (lo + hi) / 2.0
            upper.append((x, mid))
            lower.append((x, mid))
            zigzag.append((x, mid))
        else:
            upper.append((x, lo))
            lower.append((x, hi))
            zigzag.append((x, lo))
            zigzag.append((x, hi))
            spikes += 1
    return {
        "upper": upper,
        "lower": lower,
        "zigzag": zigzag,
        "columns": cols,
        "points": len(zigzag),
        "spikes": spikes,
    }


def _envelope_band_path(
    upper: Sequence[Tuple[float, float]],
    lower: Sequence[Tuple[float, float]],
) -> str:
    """上下包络 → 闭合填充带路径（上包络左→右，下包络右→左）。"""
    if len(upper) < 2 or len(lower) < 2:
        return ""
    parts: List[str] = ["M%s,%s" % (_fmt_coord(upper[0][0]), _fmt_coord(upper[0][1]))]
    for x, y in upper[1:]:
        parts.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(y)))
    for x, y in reversed(lower):
        parts.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(y)))
    parts.append("Z")
    return "".join(parts)


def _envelope_line_path(points: Sequence[Tuple[float, float]]) -> str:
    """包络折线（不做贝塞尔平滑：上下沿必须穿过真实极值点，平滑会削峰）。"""
    if not points:
        return ""
    parts: List[str] = ["M%s,%s" % (_fmt_coord(points[0][0]), _fmt_coord(points[0][1]))]
    for x, y in points[1:]:
        parts.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(y)))
    return "".join(parts)


# ---------------------------------------------------------------------------
# 平滑路径：Catmull-Rom 切线 + Fritsch–Carlson 限幅 → 三次贝塞尔
# ---------------------------------------------------------------------------
#
# 旧版曲线是 ``M...L...`` 折线，样本密时转折生硬、还容易看出量化锯齿。
# 现在所有"连续段"都画成穿过每个点的三次贝塞尔：
#
# 1. 切线取三点差分（= Catmull-Rom 在函数形式下的非均匀版本）：
#    ``m_i = (h_next*delta_prev + h_prev*delta_next) / (h_prev + h_next)``；
# 2. 再用 Fritsch–Carlson 单调性限幅（PCHIP 的圆约束 ``a^2 + b^2 <= 9``，
#    局部极值处切线置 0）。这一步保证**每段 y 都在两端点之间、x 单调**，
#    即曲线不会过冲（不会在尖峰外鼓包、不会回头打圈），也不改变端点值。
#
# 控制点仍是贝塞尔标准形式 ``c1 = p0 + h/3 * (1, m0)``、``c2 = p1 - h/3 * (1, m1)``，
# 所以"穿过各点"和 Catmull-Rom 一致，只是把危险的切线压回去了。


def _bezier_segments(
    points: Sequence[Tuple[float, float]],
) -> List[Tuple[Tuple[float, float], Tuple[float, float], Tuple[float, float], Tuple[float, float]]]:
    """像素点列 → ``[(p0, c1, c2, p1), ...]`` 三次贝塞尔段（无过冲，见上）。"""
    clean: List[Tuple[float, float]] = []
    for raw_x, raw_y in points:
        x = float(raw_x)
        y = float(raw_y)
        if not (math.isfinite(x) and math.isfinite(y)):
            continue
        if clean and abs(x - clean[-1][0]) < 1e-9:
            # 同一像素列（重复时间戳 / 抽稀撞车）：保留后一个值，避免 h = 0
            clean[-1] = (x, y)
        else:
            clean.append((x, y))
    n = len(clean)
    if n < 2:
        return []

    h = [clean[i + 1][0] - clean[i][0] for i in range(n - 1)]
    delta = [(clean[i + 1][1] - clean[i][1]) / h[i] for i in range(n - 1)]

    # 1) Catmull-Rom（三点差分）切线 + 局部极值处置 0（单调性要求）
    tan = [0.0] * n
    tan[0] = delta[0]
    tan[-1] = delta[-1]
    for i in range(1, n - 1):
        if delta[i - 1] * delta[i] <= 0.0:
            tan[i] = 0.0
        else:
            tan[i] = (h[i] * delta[i - 1] + h[i - 1] * delta[i]) / (h[i - 1] + h[i])

    # 2) Fritsch–Carlson 圆约束限幅（只减小切线，因此前一段的单调性不会被破坏）
    for i in range(n - 1):
        if abs(delta[i]) < 1e-12:
            tan[i] = 0.0
            tan[i + 1] = 0.0
            continue
        a = max(0.0, tan[i] / delta[i])
        b = max(0.0, tan[i + 1] / delta[i])
        norm = a * a + b * b
        if norm > 9.0:
            scale = 3.0 / math.sqrt(norm)
            tan[i] = scale * a * delta[i]
            tan[i + 1] = scale * b * delta[i]

    segments = []
    for i in range(n - 1):
        step = h[i] / 3.0
        p0 = clean[i]
        p1 = clean[i + 1]
        c1 = (p0[0] + step, p0[1] + tan[i] * step)
        c2 = (p1[0] - step, p1[1] - tan[i + 1] * step)
        segments.append((p0, c1, c2, p1))
    return segments


def _bezier_commands(
    segments: Sequence[
        Tuple[Tuple[float, float], Tuple[float, float], Tuple[float, float], Tuple[float, float]]
    ],
) -> str:
    """控制点段 → ``C x1,y1 x2,y2 x,y`` 命令串（不含起始 ``M``）。"""
    parts: List[str] = []
    for _p0, c1, c2, p1 in segments:
        parts.append(
            "C%s,%s %s,%s %s,%s"
            % (
                _fmt_coord(c1[0]),
                _fmt_coord(c1[1]),
                _fmt_coord(c2[0]),
                _fmt_coord(c2[1]),
                _fmt_coord(p1[0]),
                _fmt_coord(p1[1]),
            )
        )
    return "".join(parts)


def _bezier_path(points: Sequence[Tuple[float, float]]) -> str:
    """像素点列 → ``M...C...`` 平滑路径（局部极值/尖峰不过冲）。"""
    segments = _bezier_segments(points)
    if not segments:
        return ""
    first = segments[0][0]
    return "M%s,%s%s" % (_fmt_coord(first[0]), _fmt_coord(first[1]), _bezier_commands(segments))


def _step_path(points: Sequence[Tuple[float, float]]) -> str:
    """像素点列 → 阶梯折线（先水平后垂直）。

    舵面是 1% 量化的整数，画成阶梯才能看出"台阶"；平滑贝塞尔会把台阶抹成
    斜线，反而不像真实舵面。抽稀后的点列同样适用（水平段会跨过被抽掉的点）。
    """
    if not points:
        return ""
    out: List[str] = ["M%s,%s" % (_fmt_coord(points[0][0]), _fmt_coord(points[0][1]))]
    prev_y = points[0][1]
    for x, y in points[1:]:
        if abs(y - prev_y) > 1e-9:
            out.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(prev_y)))
            out.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(y)))
            prev_y = y
    last = points[-1]
    out.append("L%s,%s" % (_fmt_coord(last[0]), _fmt_coord(prev_y)))
    return "".join(out)


def _edge_slope_px(
    segment: Sequence[Tuple[float, float]],
    side: str,
    xaxis: Any,
    yaxis: Any,
    window_s: float = 1.0,
) -> float:
    """断口一侧的像素斜率 ``dy/dx``（用一个时间窗里的首尾点估计，抗单点噪声）。"""
    if len(segment) < 2:
        return 0.0
    if side == "end":
        t_anchor, v_anchor = segment[-1]
        t_other, v_other = segment[0]
        for t, v in segment:
            if t >= t_anchor - window_s:
                t_other, v_other = t, v
                break
    else:  # "start"
        t_anchor, v_anchor = segment[0]
        t_other, v_other = segment[-1]
        for t, v in reversed(segment):
            if t <= t_anchor + window_s:
                t_other, v_other = t, v
                break
    if abs(t_anchor - t_other) < 1e-9:
        return 0.0
    py_anchor = yaxis(v_anchor)
    py_other = yaxis(v_other)
    px_anchor = xaxis(t_anchor)
    px_other = xaxis(t_other)
    if py_anchor is None or py_other is None or abs(px_anchor - px_other) < 1e-9:
        return 0.0
    slope = (py_anchor - py_other) / (px_anchor - px_other)
    # 极端斜率（单样本跳变）没有意义，限幅到 ±8（约 83°），控制点再按端点点 y 夹紧
    return max(-8.0, min(8.0, slope))


def _gap_bridge_path(
    p0: Tuple[float, float], slope0: float, p1: Tuple[float, float], slope1: float
) -> str:
    """断口两侧点 → 一段平滑的三次贝塞尔"桥"（虚线画，表示插值 / 中断）。"""
    dx = p1[0] - p0[0]
    if dx <= 0.0:
        return ""
    step = dx / 3.0
    c1y = p0[1] + slope0 * step
    c2y = p1[1] - slope1 * step
    lo, hi = (p0[1], p1[1]) if p0[1] <= p1[1] else (p1[1], p0[1])
    # 控制点 y 夹在两端点之间 → 桥本身也不会过冲（凸包性质）
    c1y = min(max(c1y, lo), hi)
    c2y = min(max(c2y, lo), hi)
    return "M%s,%s C%s,%s %s,%s %s,%s" % (
        _fmt_coord(p0[0]),
        _fmt_coord(p0[1]),
        _fmt_coord(p0[0] + step),
        _fmt_coord(c1y),
        _fmt_coord(p1[0] - step),
        _fmt_coord(c2y),
        _fmt_coord(p1[0]),
        _fmt_coord(p1[1]),
    )


class _Axis:
    """一条 y 轴：数据范围 → 画布坐标。刻度在创建时算好，保证刻度和坐标一致。"""

    def __init__(
        self,
        lo: float,
        hi: float,
        cmin: float,
        cmax: float,
        step: float = 0.0,
        ticks: Optional[Sequence[float]] = None,
    ) -> None:
        self.lo = lo
        self.hi = hi
        self.cmin = cmin
        self.cmax = cmax
        self.step = step
        self.ticks = list(ticks) if ticks is not None else []

    def __call__(self, value: Optional[float]) -> Optional[float]:
        if value is None:
            return None
        frac = (value - self.lo) / (self.hi - self.lo)
        # lo 在底部（cmin = y1），hi 在顶部（cmax = y0）
        return self.cmin - frac * (self.cmin - self.cmax)

    def as_dict(self) -> Dict[str, float]:
        return {"min": self.lo, "max": self.hi}


def _make_axis(values: Sequence[float], cmin: float, cmax: float) -> _Axis:
    lo, hi, step, ticks = _nice_ticks(min(values), max(values), target=5)
    return _Axis(lo, hi, cmin, cmax, step, ticks)


def _axis_for(
    values: Sequence[float],
    bounds: Optional[Sequence[float]],
    cmin: float,
    cmax: float,
) -> _Axis:
    """按数据 min/max 造轴；给了 ``bounds``（如配平的 2%–98% 分位）则按它定范围。

    仍走 :func:`_nice_ticks` 把分位边界扩成整齐刻度（轴标注明「分位显示」）。
    """
    if bounds is not None and len(bounds) >= 2:
        lo, hi = float(bounds[0]), float(bounds[1])
        if not (math.isfinite(lo) and math.isfinite(hi)) or hi - lo < 1e-9:
            return _make_axis(values, cmin, cmax)
        nlo, nhi, step, ticks = _nice_ticks(lo, hi, target=5)
        return _Axis(nlo, nhi, cmin, cmax, step, ticks)
    return _make_axis(values, cmin, cmax)


class _XAxis:
    def __init__(self, t0: float, t1: float, cmin: float, cmax: float) -> None:
        self.t0 = t0
        self.t1 = t1
        self.cmin = cmin
        self.cmax = cmax

    def __call__(self, t: float) -> float:
        frac = (t - self.t0) / (self.t1 - self.t0)
        return self.cmin + frac * (self.cmax - self.cmin)


# ---------------------------------------------------------------------------
# 面板配置（每个 key 对应报告里的一页）
# ---------------------------------------------------------------------------


def _series(key: str, label: str, color: str, unit: str, axis: str = "left",
            decimals: int = 1, dash: Optional[Union[bool, str]] = None,
            width: Optional[float] = None,
            clip: Optional[str] = None, fill: Optional[str] = None,
            tooltip: bool = True, signed: bool = False,
            tooltip_label: Optional[str] = None,
            series_id: Optional[str] = None,
            step: bool = False, clamp: bool = False) -> Dict[str, Any]:
    """一条曲线的定义。

    ``dash`` / ``width`` 省略时取 :data:`LINE_STYLES` 里按 ``key`` 登记的线型
    （速度页 IAS/TAS/Mach/平均速度、姿态页 Pitch/Bank/Roll、舵面页的阶梯/细线已集中登记）；
    ``dash=True`` 兼容旧写法（= :data:`DEFAULT_DASH`），字符串则按 SVG
    ``stroke-dasharray`` 原样使用。

    ``series_id`` 是"图例开关"用的独立 id（默认为 ``key``）。同一份数据被拆成
    多段独立显示时（dEs/dt 的获得/损失能量、clip=pos/neg）用不同的 id，
    点一个图例只隐藏它自己那一段；``key`` 仍是取数/悬停用的数据列名。

    ``step=True`` 把曲线画成阶梯（舵面 1% 量化，突出整数台阶）；
    ``clamp=True`` 把超出轴范围的值压到绘图区边缘（配平轴按分位显示，
    地面尖峰不画到图外；悬停读数仍是真实值）。
    """
    style = line_style(key)
    if dash is None:
        pattern = style["dash"]
    elif dash is True:
        pattern = DEFAULT_DASH
    elif dash is False:
        pattern = None
    else:
        pattern = str(dash)
    return {
        "key": key,
        "series_id": series_id or key,
        "label": label,
        "color": color,
        "unit": unit,
        "axis": axis,
        "decimals": decimals,
        "dash": pattern,
        "width": style["width"] if width is None else width,
        "clip": clip,
        "fill": fill,
        "tooltip": tooltip,
        "signed": signed,
        "tooltip_label": tooltip_label,
        "step": bool(step),
        "clamp": bool(clamp),
    }


def _flight_panel_specs() -> List[Dict[str, Any]]:
    """单架次的 7 个数据主题（顺序 = 报告里的页面顺序）。"""
    height = PAGE_CHART_H
    return [
        {
            "key": "speed",
            "title": "速度",
            "subtitle": "IAS / TAS（左轴 km/h）与 Mach（右轴）",
            "height": height,
            "left_unit": "km/h",
            "right_unit": "Mach",
            #: 默认隐藏的曲线（图例开关的初始状态 / 「仅看主线」的目标状态）。
            #: 只列"主线以外"的辅助线；没有该线数据的页面自然不出现开关。
            "default_hidden": ("mach",),
            "series": [
                _series("ias", "IAS 指示空速", COLORS["ias"], "km/h", decimals=0),
                _series("tas", "TAS 真空速", COLORS["tas"], "km/h", decimals=0),
                _series("mach", "Mach", COLORS["mach"], "", axis="right", decimals=2),
            ],
        },
        {
            "key": "altitude",
            "title": "高度",
            "subtitle": "气压高度 （实线）+ 雷达高度（虚线）",
            "height": height,
            "left_unit": "m",
            "default_hidden": ("ralt",),
            "series": [
                _series("alt", "气压高度", COLORS["alt"], "m", decimals=0, width=1.8),
                _series("ralt", "雷达高度", COLORS["ralt"], "m", decimals=1, dash=True, width=1.3),
            ],
        },
        {
            "key": "energy",
            "title": "比能量高度 Es",
            "subtitle": "Es = 高度 + 速度² / 2g（米）",
            "height": height,
            "left_unit": "m",
            "series": [
                _series("es", "比能量高度 Es", COLORS["es"], "m", decimals=0, width=2.0, fill="min"),
            ],
        },
        {
            "key": "energy_rate",
            "title": "能量变化率 dEs/dt",
            "subtitle": "绿色 = 获得能量，红色 = 损失能量（m/s）",
            "height": height,
            "left_unit": "m/s",
            "series": [
                _series("des", "获得能量", COLORS["des_pos"], "m/s", decimals=1, width=1.4,
                        clip="pos", fill="zero", tooltip=True, signed=True,
                        tooltip_label="dEs/dt", series_id="des_pos"),
                _series("des", "损失能量", COLORS["des_neg"], "m/s", decimals=1, width=1.4,
                        clip="neg", fill="zero", tooltip=False, signed=True,
                        tooltip_label="dEs/dt", series_id="des_neg"),
            ],
        },
        {
            "key": "vy",
            "title": "垂直速度 Vy",
            "subtitle": "爬升率为正、下降率为负（m/s）",
            "height": height,
            "left_unit": "m/s",
            "series": [
                _series("vy", "Vy 垂直速度", COLORS["vy"], "m/s", decimals=1, width=1.6,
                        fill="zero"),
            ],
        },
        {
            "key": "aoa_ny",
            "title": "迎角与过载",
            "subtitle": "AoA 迎角（左轴 °）+ Ny 过载（右轴 g）",
            "height": height,
            "left_unit": "°",
            "right_unit": "g",
            "series": [
                _series("aoa", "AoA 迎角", COLORS["aoa"], "°", decimals=1, width=1.6),
                _series("ny", "Ny 过载", COLORS["ny"], "g", axis="right", decimals=2),
            ],
        },
        {
            "key": "attitude",
            "title": "姿态",
            "subtitle": "Pitch 俯仰（左轴 °）+ Bank 滚转 / Roll rate 滚转率（右轴）",
            "height": height,
            "left_unit": "°",
            "right_unit": "° / °/s",
            "default_hidden": ("roll",),
            "series": [
                _series("pitch", "Pitch 俯仰", COLORS["pitch"], "°", decimals=1),
                _series("bank", "Bank 滚转", COLORS["bank"], "°", axis="right", decimals=1),
                _series("roll", "Roll rate 滚转率", COLORS["roll"], "°/s",
                        axis="right", decimals=1),
            ],
        },
    ]


def _thumb_panel_spec() -> Dict[str, Any]:
    """概览页的比能量缩略图。"""
    return {
        "key": "es_thumb",
        "title": "比能量高度 Es",
        "subtitle": "Es = 高度 + 速度² / 2g（米）",
        "height": THUMB_CHART_H,
        "left_unit": "m",
        "series": [
            _series("es", "比能量高度 Es", COLORS["es"], "m", decimals=0, width=2.0, fill="min"),
        ],
    }


def _overview_panel_specs() -> List[Dict[str, Any]]:
    """多架次"全局总览"页：三张堆叠的合并时间轴图。"""
    height = GLOBAL_CHART_H
    return [
        {
            "key": "speed",
            "title": "速度（全局）",
            "height": height,
            "left_unit": "km/h",
            "right_unit": "Mach",
            "series": [
                _series("ias", "IAS", COLORS["ias"], "km/h", decimals=0, width=1.3),
                _series("tas", "TAS", COLORS["tas"], "km/h", decimals=0, width=1.3),
                _series("mach", "Mach", COLORS["mach"], "", axis="right", decimals=2, width=1.0),
            ],
        },
        {
            "key": "altitude",
            "title": "高度（全局）",
            "height": height,
            "left_unit": "m",
            "series": [
                _series("alt", "气压高度", COLORS["alt"], "m", decimals=0, width=1.3),
                _series("ralt", "雷达高度", COLORS["ralt"], "m", decimals=1, dash=True, width=1.0),
            ],
        },
        {
            "key": "energy",
            "title": "比能量高度 Es（全局）",
            "height": height,
            "left_unit": "m",
            "series": [
                _series("es", "Es", COLORS["es"], "m", decimals=0, width=1.5, fill="min"),
            ],
        },
    ]


#: 舵面页三根轴：(短 id, 中文名, 舵面字段, 指令轴字段, 指令轴×100 色键)。
SURFACE_AXES: Tuple[Tuple[str, str, str, str, str], ...] = (
    ("ail", "副翼", "aileron_pct", "stick_ailerons", "cmd_ail"),
    ("ele", "升降舵", "elevator_pct", "stick_elevator", "cmd_ele"),
    ("rud", "方向舵", "rudder_pct", "pedals", "cmd_rud"),
)

#: 舵面页的数据列名（= 图例开关 series id = 悬停取数键）。列由
#: :func:`_surface_columns` 从样本里现场展开，只有本架次真有这些字段时才进 payload。
SURFACE_COLUMNS: Tuple[str, ...] = (
    "AIL_SURF", "AIL_CMD",
    "ELE_SURF", "ELE_CMD",
    "RUD_SURF", "RUD_CMD",
    "DIFF_AIL", "DIFF_ELE", "DIFF_RUD",
    "TRIM",
)

#: 配平轴显示范围：按 2%–98% 分位取（地面尖峰 0.9+ 只占极小比例时不会压塌全图）。
TRIM_QUANTILE_LO = 0.02
TRIM_QUANTILE_HI = 0.98

#: 舵面页统计窗口的最短空中段（秒）：比它短就退回整段（与独立预览页口径一致）。
SURFACE_MIN_AIR_WINDOW_S = 5.0


def _surface_panel_specs(trim_bounds: Optional[Tuple[float, float]] = None) -> List[Dict[str, Any]]:
    """舵面页的 4 张堆叠图：9A 副翼 / 9B 升降舵 / 9C 方向舵 / 9D 差值 + 配平。

    * 9A–9C：舵面（灰阶梯，1% 量化）+ 指令轴×100（细彩线，蓝 / 橙 / 绿）；
    * 9D：三轴 ``舵面 − 指令轴×100`` 叠画（左轴 %，0 基线）+ 配平（右轴琥珀细线）。

    颜色全部取 :data:`COLORS`（主题调色板），线宽/阶梯取 :data:`LINE_STYLES`。
    缺字段的曲线由 :func:`_render_chart` 自动丢弃，不会画 0 线。
    """
    height = SURFACE_CHART_H
    specs: List[Dict[str, Any]] = []
    for index, (axis_id, label, surf_key, stick_key, color_key) in enumerate(SURFACE_AXES):
        code = "9" + "ABC"[index]
        surf_col = axis_id.upper() + "_SURF"
        cmd_col = axis_id.upper() + "_CMD"
        specs.append(
            {
                "key": "surface_%s" % axis_id,
                "code": code,
                "title": "%s %s" % (code, label),
                "subtitle": "舵面（灰阶梯 · 1%% 量化）/ 指令轴×100（细线）",
                "height": height,
                "left_unit": "%",
                "series": [
                    _series(
                        surf_col, surf_col.replace("_", " ") + " 舵面",
                        COLORS["surf"], "%", decimals=0, step=True, series_id=surf_col,
                    ),
                    _series(
                        cmd_col, cmd_col.replace("_", " ") + " 指令轴×100",
                        COLORS[color_key], "%", decimals=1, series_id=cmd_col,
                    ),
                ],
            }
        )
    diff_series: List[Dict[str, Any]] = []
    for axis_id, label, surf_key, stick_key, color_key in SURFACE_AXES:
        diff_col = "DIFF_" + axis_id.upper()
        diff_series.append(
            _series(
                diff_col, diff_col.replace("_", " ") + " 差值",
                COLORS[color_key], "%", decimals=1, series_id=diff_col,
            )
        )
    trim_spec: Dict[str, Any] = {
        "key": "surface_diff",
        "code": "9D",
        "title": "9D 差值（舵面 − 指令轴×100）+ 配平",
        "subtitle": "左轴 差值 %（0 基线）/ 右轴 配平（分位显示）",
        "height": height,
        "left_unit": "%",
        "right_unit": "配平",
        "series": diff_series + [
            _series(
                "TRIM", "TRIM 配平", COLORS["trim"], "", axis="right",
                decimals=3, series_id="TRIM",
            ),
        ],
    }
    if trim_bounds is not None:
        trim_spec["axis_bounds"] = {"right": tuple(trim_bounds)}
    specs.append(trim_spec)
    return specs


# ---------------------------------------------------------------------------
# SVG 片段
# ---------------------------------------------------------------------------


def _svg_series(
    defn: Dict[str, Any],
    times: Sequence[float],
    values: Sequence[Optional[float]],
    xaxis: _XAxis,
    yaxis: _Axis,
) -> str:
    """渲染一条曲线：三次贝塞尔平滑（含正值/负值裁剪与面积填充）。

    * 非中断段（相邻样本间隔 ≤ ``PATH_GAP_S``）不再画折线，改用
      :func:`_bezier_path`（Catmull-Rom 切线 + 限幅）平滑穿过各点；
    * **长序列改走像素包络**：样本数 > 2×像素列数时按屏幕像素列取 min/max
      （:func:`_envelope`），画成上下交错的 zigzag 折线，峰谷不被抽稀抹掉；
      短序列仍是平滑贝塞尔（行为不变）；
    * 每个 > 1 s 的时间空洞：实线断开，在断口两侧点之间补一条**虚线、
      低透明度、同色**的三次贝塞尔桥（表示插值 / 中断），不画实线直连；
    * 面积图的**底边保持直线**（``M baseline → L 首点 → 贝塞尔 → L baseline``）。
    """
    clip = defn.get("clip")
    fill = defn.get("fill")
    if clip == "pos":
        series = [None if v is None else max(0.0, v) for v in values]
    elif clip == "neg":
        series = [None if v is None else min(0.0, v) for v in values]
    else:
        series = list(values)

    segments, gaps = _iter_segments_with_gaps(times, series)
    if not segments:
        return ""

    # 断口桥：只画 <= GAP_BRIDGE_MAX_S 的（更大 = 换局/长暂停，保持断开）
    bridges: Dict[Tuple[float, float], Dict[str, float]] = {}
    for gap in gaps:
        if gap["gap"] <= GAP_BRIDGE_MAX_S:
            bridges[(gap["t0"], gap["t1"])] = gap

    color = defn["color"]
    width = defn.get("width", 1.7)
    dash_pattern = defn.get("dash")
    dash = ' stroke-dasharray="%s"' % dash_pattern if dash_pattern else ""
    # 曲线 / 面积填充 / 断口桥都带 data-series：图例开关（内联 JS）按此整组
    # 加/去 ``series-off`` class，屏幕与打印都同步隐藏（不删除 DOM）。
    series_attr = ' data-series="%s"' % html.escape(
        str(defn.get("series_id") or defn["key"])
    )
    parts: List[str] = []

    for index, segment in enumerate(segments):
        pixels: List[Tuple[float, float]] = []
        for t, v in segment:
            if defn.get("clamp"):
                # 轴范围按分位/固定值定死时，超范围值压在绘图区边缘（悬停仍读真实值，
                # 见 payload 里的原始序列）——避免配平地面尖峰把线画到图外。
                v = min(max(float(v), yaxis.lo), yaxis.hi)
            py = yaxis(v)
            if py is None:
                continue
            pixels.append((xaxis(t), py))
        if not pixels:
            continue
        # ---- 降采样：长日志按"屏幕像素列"取 min/max 包络；短序列保持贝塞尔平滑 ----
        columns = _chart_columns()
        budget = max(64, int(columns * ENVELOPE_TRIGGER))
        env: Optional[Dict[str, Any]] = None
        if LEGACY_DECIMATE:
            # A/B 对照：旧版等距抽稀（会丢尖峰）——只用于截图证据
            if len(pixels) > 1:
                pixels = _decimate(pixels, MAX_SVG_POINTS)
        elif len(pixels) > budget:
            env = _envelope(pixels, columns)
        else:
            pixels = _decimate(pixels, budget)
        if env is not None:
            upper = env["upper"]
            zigzag = env["zigzag"]
            env_attr = ' data-env="1" data-env-cols="%d" data-env-points="%d"' % (
                int(env["columns"]),
                int(env["points"]),
            )
            # 面积图：上包络 → 基线（保留原来的"面积填充"观感，不额外增加点数）
            if fill and len(upper) > 1:
                if fill == "zero":
                    baseline = yaxis(0.0)
                else:
                    baseline = yaxis(yaxis.lo)
                if baseline is not None:
                    first, last = upper[0], upper[-1]
                    area_parts: List[str] = [
                        "M%s,%s L%s,%s"
                        % (
                            _fmt_coord(first[0]),
                            _fmt_coord(baseline),
                            _fmt_coord(first[0]),
                            _fmt_coord(first[1]),
                        )
                    ]
                    for x, y in upper[1:]:
                        area_parts.append("L%s,%s" % (_fmt_coord(x), _fmt_coord(y)))
                    area_parts.append(
                        "L%s,%s Z" % (_fmt_coord(last[0]), _fmt_coord(baseline))
                    )
                    opacity = "0.16" if fill == "min" else "0.22"
                    parts.append(
                        '<path d="%s" fill="%s" fill-opacity="%s" stroke="none"%s/>'
                        % ("".join(area_parts), color, opacity, series_attr)
                    )
            # 上下包络交错的 zigzag：一列里 min/max 都保留，峰谷不会被抽稀抹掉。
            # 线在像素列级密度下自然连成"带"，不再糊成实心块。
            if len(zigzag) == 1:
                parts.append(
                    '<circle cx="%s" cy="%s" r="2.2" fill="%s"%s/>'
                    % (_fmt_coord(zigzag[0][0]), _fmt_coord(zigzag[0][1]), color,
                       series_attr)
                )
            else:
                env_width = max(0.9, float(width) * 0.85)
                parts.append(
                    '<path class="series-env" d="%s" fill="none" stroke="%s"'
                    ' stroke-width="%s" stroke-linejoin="round" stroke-linecap="round"'
                    ' opacity="0.92"%s vector-effect="non-scaling-stroke"%s%s/>'
                    % (_envelope_line_path(zigzag), color, env_width, dash,
                       series_attr, env_attr)
                )
        elif len(pixels) == 1:
            parts.append(
                '<circle cx="%s" cy="%s" r="2.2" fill="%s"%s/>'
                % (_fmt_coord(pixels[0][0]), _fmt_coord(pixels[0][1]), color, series_attr)
            )
        else:
            if fill:
                if fill == "zero":
                    baseline = yaxis(0.0)
                else:
                    baseline = yaxis(yaxis.lo)
                if baseline is not None:
                    first, last = pixels[0], pixels[-1]
                    area = (
                        "M%s,%s L%s,%s %s L%s,%s Z"
                        % (
                            _fmt_coord(first[0]),
                            _fmt_coord(baseline),
                            _fmt_coord(first[0]),
                            _fmt_coord(first[1]),
                            _bezier_commands(_bezier_segments(pixels)),
                            _fmt_coord(last[0]),
                            _fmt_coord(baseline),
                        )
                    )
                    opacity = "0.16" if fill == "min" else "0.22"
                    parts.append(
                        '<path d="%s" fill="%s" fill-opacity="%s" stroke="none"%s/>'
                        % (area, color, opacity, series_attr)
                    )
            # 舵面（1% 量化）画阶梯；其它曲线仍是三次贝塞尔平滑。
            curve_d = _step_path(pixels) if defn.get("step") else _bezier_path(pixels)
            parts.append(
                '<path d="%s" fill="none" stroke="%s" stroke-width="%s" stroke-linejoin="round"'
                ' stroke-linecap="round"%s vector-effect="non-scaling-stroke"%s/>'
                % (curve_d, color, width, dash, series_attr)
            )

        # 到下一段的断口：虚线贝塞尔桥（表示插值 / 中断，不画实线直连）
        if index + 1 < len(segments):
            gap = bridges.get((segment[-1][0], segments[index + 1][0][0]))
            if gap is None:
                continue
            py0 = yaxis(gap["v0"])
            py1 = yaxis(gap["v1"])
            if py0 is None or py1 is None:
                continue
            p0 = (xaxis(gap["t0"]), py0)
            p1 = (xaxis(gap["t1"]), py1)
            slope0 = _edge_slope_px(segment, "end", xaxis, yaxis)
            slope1 = _edge_slope_px(segments[index + 1], "start", xaxis, yaxis)
            bridge = _gap_bridge_path(p0, slope0, p1, slope1)
            if not bridge:
                continue
            parts.append(
                '<path class="gap-bridge" d="%s" fill="none" stroke="%s"'
                ' stroke-width="%s" stroke-dasharray="4 4" stroke-linecap="round"'
                ' opacity="%s" vector-effect="non-scaling-stroke"%s/>'
                % (bridge, color, GAP_BRIDGE_WIDTH, GAP_BRIDGE_OPACITY, series_attr)
            )
    return "".join(parts)


def _svg_axes(
    left: Optional[_Axis],
    right: Optional[_Axis],
    xstep: float,
    xticks: Sequence[float],
    xaxis: _XAxis,
    t_label: bool,
    height: float,
    y0: float,
    y1: float,
) -> str:
    """网格 / 刻度。

    分成两组输出，方便内联 JS 在**框选缩放**时只重画时间轴（``.js-xaxis``）：

    * ``.js-yaxis`` —— 水平网格 + 左右 y 轴刻度（框选只缩时间轴，y 轴不动）；
    * ``.js-xaxis`` —— 竖向网格 + 底部时间刻度（JS 按新区间重画）。

    图框边框留在两组之外（与时间区间无关）。
    """
    parts: List[str] = ['<g class="js-yaxis">']
    # 水平网格 + 左轴刻度
    if left is not None:
        step = left.step
        digits = _tick_digits(step)
        for tick in left.ticks:
            py = left(tick)
            if py is None:
                continue
            is_zero = abs(tick) < 1e-9
            parts.append(
                '<line x1="%s" y1="%s" x2="%s" y2="%s" stroke="%s" stroke-width="%s"/>'
                % (
                    _fmt_coord(PLOT_LEFT),
                    _fmt_coord(py),
                    _fmt_coord(PLOT_RIGHT),
                    _fmt_coord(py),
                    COLORS.get("grid_zero", COLORS["grid"]) if is_zero else COLORS["grid"],
                    1.0 if is_zero else 1.0,
                )
            )
            parts.append(
                '<text x="%s" y="%s" text-anchor="end" font-size="11" fill="%s">%s</text>'
                % (
                    _fmt_coord(PLOT_LEFT - 8),
                    _fmt_coord(py + 3.6),
                    COLORS["axis"],
                    _fmt_number(tick, digits),
                )
            )
    # 右轴刻度
    if right is not None:
        step = right.step
        digits = _tick_digits(step)
        for tick in right.ticks:
            py = right(tick)
            if py is None:
                continue
            parts.append(
                '<text x="%s" y="%s" text-anchor="start" font-size="11" fill="%s">%s</text>'
                % (
                    _fmt_coord(PLOT_RIGHT + 8),
                    _fmt_coord(py + 3.6),
                    COLORS["axis"],
                    _fmt_number(tick, digits),
                )
            )
    # 竖向网格 + 底部时间刻度
    parts.append("</g>")
    parts.append('<g class="js-xaxis">')
    for tick in xticks:
        px = xaxis(tick)
        parts.append(
            '<line x1="%s" y1="%s" x2="%s" y2="%s" stroke="%s" stroke-width="1"/>'
            % (
                _fmt_coord(px),
                _fmt_coord(y0),
                _fmt_coord(px),
                _fmt_coord(y1),
                COLORS["grid"],
            )
        )
        if t_label:
            parts.append(
                '<text x="%s" y="%s" text-anchor="middle" font-size="11" fill="%s">%s</text>'
                % (
                    _fmt_coord(px),
                    _fmt_coord(height - 8),
                    COLORS["axis"],
                    _fmt_time(tick, xstep),
                )
            )
    parts.append("</g>")
    # 边框
    parts.append(
        '<rect x="%s" y="%s" width="%s" height="%s" fill="none" stroke="%s"'
        ' stroke-width="1"/>'
        % (
            _fmt_coord(PLOT_LEFT),
            _fmt_coord(y0),
            _fmt_coord(PLOT_W),
            _fmt_coord(y1 - y0),
            COLORS["border"],
        )
    )
    return "".join(parts)


def _svg_events(
    events: Sequence[Dict[str, Any]],
    xaxis: _XAxis,
    t0: float,
    t1: float,
    y0: float,
    y1: float,
) -> str:
    parts: List[str] = []
    for event in events:
        t = event.get("t")
        if t is None or t < t0 - 0.05 or t > t1 + 0.05:
            continue
        px = min(max(xaxis(t), PLOT_LEFT), PLOT_RIGHT)
        color = EVENT_COLORS.get(event.get("kind", ""), COLORS["other"])
        parts.append(
            '<line data-t="%s" x1="%s" y1="%s" x2="%s" y2="%s" stroke="%s" stroke-width="1.4"'
            ' stroke-dasharray="5 4" opacity="0.85"/>'
            % (_data_t(t), _fmt_coord(px), _fmt_coord(y0), _fmt_coord(px),
               _fmt_coord(y1), color)
        )
    return "".join(parts)


def _svg_regions(
    regions: Sequence[Dict[str, Any]],
    xaxis: _XAxis,
    t0: float,
    t1: float,
    y0: float,
    y1: float,
) -> str:
    parts: List[str] = []
    for region in regions:
        start = max(region["t0"], t0)
        end = min(region["t1"], t1)
        if end - start <= 1e-9:
            continue
        x = xaxis(start)
        width = xaxis(end) - x
        parts.append(
            '<rect data-t0="%s" data-t1="%s" x="%s" y="%s" width="%s" height="%s"'
            ' fill="%s" fill-opacity="%s"/>'
            % (
                _data_t(region["t0"]),
                _data_t(region["t1"]),
                _fmt_coord(x),
                _fmt_coord(y0),
                _fmt_coord(width),
                _fmt_coord(y1 - y0),
                region.get("color", COLORS["death_region"]),
                region.get("opacity", 0.08),
            )
        )
    return "".join(parts)


def _svg_gap_bands(
    gaps: Sequence[Dict[str, Any]],
    xaxis: _XAxis,
    t0: float,
    t1: float,
    y0: float,
    y1: float,
    chart_id: str,
) -> str:
    """数据中断的底纹：淡灰竖带 + 45° 浅斜纹（很淡，压在曲线下面）。

    每个图用自己唯一的 ``gap-hatch-<chart_id>`` 图案 id，避免单文件里多张 SVG
    的 ``<pattern>`` id 撞车。带宽按时间区间真实宽度画；极窄时至少留 0.8 单位，
    保证"有中断"这件事看得见。
    """
    if not gaps:
        return ""
    gap_color = COLORS.get("gap") or COLORS["other"]
    pattern_id = "gap-hatch-%s" % re.sub(r"[^A-Za-z0-9_.-]", "-", str(chart_id))
    parts: List[str] = [
        '<defs><pattern id="%s" width="7" height="7" patternUnits="userSpaceOnUse"'
        ' patternTransform="rotate(45)"><line x1="0" y1="0" x2="0" y2="7" stroke="%s"'
        ' stroke-width="1.5" opacity="0.6"/></pattern></defs>' % (pattern_id, gap_color)
    ]
    for item in gaps:
        start = max(float(item["t0"]), float(t0))
        end = min(float(item["t1"]), float(t1))
        if end < start:
            continue
        x = xaxis(start)
        width = max(xaxis(end) - x, 0.8)
        parts.append(
            '<rect class="gap-band" data-t0="%s" data-t1="%s" x="%s" y="%s" width="%s"'
            ' height="%s" fill="%s" fill-opacity="%s"/>'
            % (
                _data_t(item["t0"]),
                _data_t(item["t1"]),
                _fmt_coord(x),
                _fmt_coord(y0),
                _fmt_coord(width),
                _fmt_coord(y1 - y0),
                gap_color,
                GAP_BAND_OPACITY,
            )
        )
        parts.append(
            '<rect class="gap-hatch" data-t0="%s" data-t1="%s" x="%s" y="%s" width="%s"'
            ' height="%s" fill="url(#%s)" fill-opacity="%s"/>'
            % (
                _data_t(item["t0"]),
                _data_t(item["t1"]),
                _fmt_coord(x),
                _fmt_coord(y0),
                _fmt_coord(width),
                _fmt_coord(y1 - y0),
                pattern_id,
                GAP_HATCH_OPACITY,
            )
        )
    return "".join(parts)


def _svg_vlines(
    lines: Sequence[Dict[str, Any]],
    xaxis: _XAxis,
    t0: float,
    t1: float,
    y0: float,
    y1: float,
) -> str:
    parts: List[str] = []
    for line in lines:
        t = line.get("t")
        if t is None or t < t0 or t > t1:
            continue
        px = xaxis(t)
        parts.append(
            '<line data-t="%s" x1="%s" y1="%s" x2="%s" y2="%s" stroke="%s" stroke-width="1"'
            ' stroke-dasharray="2 4" opacity="0.65"/>'
            % (
                _data_t(t),
                _fmt_coord(px),
                _fmt_coord(y0),
                _fmt_coord(px),
                _fmt_coord(y1),
                line.get("color", COLORS["vline"]),
            )
        )
    return "".join(parts)


def _svg_avg_overlay(
    avg: Dict[str, Any],
    chart_id: str,
    xaxis: _XAxis,
    left: Optional[_Axis],
    right: Optional[_Axis],
    y0: float,
    y1: float,
) -> str:
    """速度页的"平均速度统计区间"图层：半透明竖条 + 两条边界线 + 平均速度虚线。

    id 规则固定为 ``avg-<kind>-<chart_id>``（chart_id 形如 ``f1-speed``），
    内联 JS 在用户改范围后按同样的 id 原地更新几何，不需要重画整张 SVG。
    """
    start = max(float(avg["range_start"]), xaxis.t0)
    end = min(float(avg["range_end"]), xaxis.t1)
    if end < start:
        return ""
    parts: List[str] = []
    x1 = xaxis(start)
    x2 = xaxis(end)
    band_w = max(0.0, x2 - x1)
    # 统计区间浅色底纹（在曲线之上、但只有 7% 不透明度，不影响看曲线）
    parts.append(
        '<rect id="avg-band-%s" class="avg-band" data-t0="%s" data-t1="%s" x="%s" y="%s"'
        ' width="%s" height="%s" fill="%s" fill-opacity="0.09"/>'
        % (
            chart_id,
            _data_t(start),
            _data_t(end),
            _fmt_coord(x1),
            _fmt_coord(y0),
            _fmt_coord(band_w),
            _fmt_coord(y1 - y0),
            COLORS["avg_band"],
        )
    )
    # 区间两条边界：竖向细虚线
    for slot, px in (("edge0", x1), ("edge1", x2)):
        parts.append(
            '<line id="avg-%s-%s" class="avg-edge" data-t="%s" x1="%s" y1="%s" x2="%s"'
            ' y2="%s" stroke="%s" stroke-width="1" stroke-dasharray="3 4" opacity="0.6"/>'
            % (
                slot,
                chart_id,
                _data_t(start if slot == "edge0" else end),
                _fmt_coord(px),
                _fmt_coord(y0),
                _fmt_coord(px),
                _fmt_coord(y1),
                COLORS["avg_edge"],
            )
        )
    # 平均 IAS / 平均 TAS（左轴）与平均 Mach（右轴）的水平虚线。
    # 三条平均线统一用「中性灰 + 短虚线」的 avg_speed 线型：它们不是数据曲线，
    # 只表示统计区间的均值，靠位置 + 上方读数区分，不再和三条实测曲线抢颜色。
    avg_style = line_style("avg_speed")
    avg_dash = ' stroke-dasharray="%s"' % avg_style["dash"] if avg_style["dash"] else ""
    for key, axis in (("ias", left), ("tas", left), ("mach", right)):
        value = avg.get(key)
        if value is None or axis is None:
            continue
        py = axis(value)
        if py is None:
            continue
        parts.append(
            '<line id="avg-%s-%s" class="avg-line" data-avg-line="%s" data-series="%s"'
            ' x1="%s" y1="%s"'
            ' x2="%s" y2="%s" stroke="%s" stroke-width="%s"%s opacity="0.9"/>'
            % (
                key,
                chart_id,
                key,
                key,
                _fmt_coord(PLOT_LEFT),
                _fmt_coord(py),
                _fmt_coord(PLOT_RIGHT),
                _fmt_coord(py),
                COLORS["avg_speed"],
                avg_style["width"],
                avg_dash,
            )
        )
    return "".join(parts)


def _line_swatch(color: str, style: Dict[str, Any], css_class: str = "lg-line") -> str:
    """图例里的小线段：内联 SVG，颜色 / 线宽 / dash 与图上曲线**完全一致**。

    以前用 ``<i style="background:...">`` 只能画实色块（虚线靠 CSS 渐变近似），
    图例看不出虚实；这里直接复用 SVG 的 ``stroke-dasharray``，屏幕与打印都一致。
    """
    dash = style.get("dash")
    dash_attr = ' stroke-dasharray="%s"' % dash if dash else ""
    return (
        '<svg class="%s" width="24" height="8" viewBox="0 0 24 8" aria-hidden="true"'
        ' focusable="false"><line x1="1" y1="4" x2="23" y2="4" stroke="%s"'
        ' stroke-width="%s"%s stroke-linecap="round"/></svg>'
        % (css_class, color, style.get("width", 1.7), dash_attr)
    )


def _series_swatch(defn: Dict[str, Any]) -> str:
    """按曲线定义画图例线段（颜色 + 线宽 + dash）。"""
    return _line_swatch(
        defn["color"],
        {"dash": defn.get("dash"), "width": defn.get("width", 1.7)},
    )


def _wobble_ring(cx: float, cy: float, rx: float, ry: float, phase: float = 0.0,
                 amp: float = 0.055, n: int = 40) -> str:
    """手绘圈：一笔画出来的椭圆/圆。

    以前是 40 个正弦抖动点连成折线，转折太多、像机绘锯齿；真人用笔画的圈
    只有几个大的起伏。这里改成 **8 个锚点 + Catmull-Rom 转三次贝塞尔**，
    半径只做低频起伏（2/3 次谐波），轮廓平滑、封闭处不出现尖角。
    ``n`` 仅为兼容旧调用保留，不再使用。
    """
    anchors = 8
    points: List[Tuple[float, float]] = []
    for index in range(anchors):
        angle = 2.0 * math.pi * index / anchors
        wobble = (
            1.0
            + amp * 0.55 * math.sin(2.0 * angle + phase)
            + amp * 0.35 * math.sin(3.0 * angle + phase * 1.7)
        )
        points.append(
            (
                cx + rx * wobble * math.cos(angle),
                cy + ry * wobble * math.sin(angle),
            )
        )

    parts = ["M%.1f,%.1f" % points[0]]
    for index in range(anchors):
        p0 = points[(index - 1) % anchors]
        p1 = points[index]
        p2 = points[(index + 1) % anchors]
        p3 = points[(index + 2) % anchors]
        c1 = (p1[0] + (p2[0] - p0[0]) / 6.0, p1[1] + (p2[1] - p0[1]) / 6.0)
        c2 = (p2[0] - (p3[0] - p1[0]) / 6.0, p2[1] - (p3[1] - p1[1]) / 6.0)
        parts.append(
            "C%.1f,%.1f %.1f,%.1f %.1f,%.1f"
            % (c1[0], c1[1], c2[0], c2[1], p2[0], p2[1])
        )
    parts.append("Z")
    return "".join(parts)


def _text_width(text: str, size: float = 10.5) -> float:
    """粗略估算文字宽度（CJK ≈ 1.05em，ASCII ≈ 0.66em + 字距），用于标注条排布。"""
    width = 0.0
    for char in text:
        width += size * (1.05 if ord(char) > 0x2E80 else 0.66)
    return width + 2.0


def _box_hits(box: Tuple[float, float, float, float],
              boxes: Sequence[Tuple[float, float, float, float]]) -> bool:
    x, y, w, h = box
    for bx, by, bw, bh in boxes:
        if x < bx + bw + 4 and bx < x + w + 4 and y < by + bh + 3 and by < y + h + 3:
            return True
    return False


def _place_label(
    px: float, py: float, text: str,
    boxes: List[Tuple[float, float, float, float]],
    y0: float, y1: float,
) -> Tuple[float, float, float, float]:
    """给标注条找一个不压曲线、不出图框的位置；返回 ``(x, y, w, h)``。"""
    width = _text_width(text) + 22.0
    height = 19.0
    left_limit, right_limit = PLOT_LEFT + 2.0, PLOT_RIGHT - 2.0
    candidates = [
        (px + 14.0, py - height - 10.0),
        (px + 14.0, py + 10.0),
        (px - width - 14.0, py - height - 10.0),
        (px - width - 14.0, py + 10.0),
        (px + 14.0, py - height / 2.0),
        (px - width - 14.0, py - height / 2.0),
    ]
    chosen: Optional[Tuple[float, float, float, float]] = None
    for cx, cy in candidates:
        box = (cx, cy, width, height)
        if cx < left_limit or cx + width > right_limit:
            continue
        if cy < y0 + 1 or cy + height > y1 - 1:
            continue
        if not _box_hits(box, boxes):
            chosen = box
            break
    if chosen is None:
        x = min(max(candidates[0][0], left_limit), right_limit - width)
        y = min(max(candidates[0][1], y0 + 1), y1 - height - 1)
        chosen = (x, y, width, height)
    boxes.append(chosen)
    return chosen


def _interp_series_value(
    times: Sequence[float], values: Sequence[Optional[float]], t: float
) -> Optional[float]:
    """线性插值 ``t`` 时刻的值（跳过 None；越界时取最近已知值）。

    区间批注的 t0/t1 通常就是样本时刻；这里再插一次值，保证高亮段端点严格
    落在 t0/t1 的像素 x 上（即使边界恰好落在两个样本之间）。
    """
    count = min(len(times), len(values))
    if count < 1:
        return None
    index = bisect.bisect_left(times, t, 0, count)
    right: Optional[Tuple[float, float]] = None
    left: Optional[Tuple[float, float]] = None
    probe = index
    while probe < count:
        value = values[probe]
        if value is not None:
            right = (float(times[probe]), float(value))
            break
        probe += 1
    probe = index - 1
    while probe >= 0:
        value = values[probe]
        if value is not None:
            left = (float(times[probe]), float(value))
            break
        probe -= 1
    if left is None:
        return right[1] if right else None
    if right is None:
        return left[1]
    span = right[0] - left[0]
    if abs(span) < 1e-9:
        return left[1]
    return left[1] + (right[1] - left[1]) * (float(t) - left[0]) / span


def _range_series_slice(
    times: Sequence[float],
    values: Sequence[Optional[float]],
    t0: float,
    t1: float,
) -> Tuple[List[float], List[Optional[float]]]:
    """取 ``[t0, t1]`` 内的样本；端点不在样本上时按线性插值补上。"""
    out_t: List[float] = []
    out_v: List[Optional[float]] = []
    for t, v in zip(times, values):
        if v is None:
            continue
        if float(t) < t0 - 1e-9 or float(t) > t1 + 1e-9:
            continue
        out_t.append(float(t))
        out_v.append(float(v))
    v0 = _interp_series_value(times, values, t0)
    v1 = _interp_series_value(times, values, t1)
    if v0 is not None and (not out_t or out_t[0] > t0 + 1e-9):
        out_t.insert(0, t0)
        out_v.insert(0, v0)
    if v1 is not None and (not out_t or out_t[-1] < t1 - 1e-9):
        out_t.append(t1)
        out_v.append(v1)
    return out_t, out_v


def _curve_pixels(
    times: Sequence[float],
    values: Sequence[Optional[float]],
    t0: float,
    t1: float,
    xf: Any,
    yf: Any,
) -> List[Tuple[float, float]]:
    """区间 ``[t0, t1]`` 内同一曲线的像素点（端点严格对齐 t0 / t1 的像素 x）。"""
    seg_t, seg_v = _range_series_slice(times, values, t0, t1)
    points: List[Tuple[float, float]] = []
    for t, v in zip(seg_t, seg_v):
        if v is None:
            continue
        try:
            y = yf(float(v))
        except (TypeError, ValueError):
            continue
        if y is None or not math.isfinite(float(y)):
            continue
        points.append((float(xf(float(t))), float(y)))
    if len(points) < 2:
        return []
    return _decimate(points, MAX_SVG_POINTS)


def _svg_es_range_highlights(
    annotations: Sequence[Dict[str, Any]],
    series: Dict[str, Sequence[Optional[float]]],
    times: Sequence[float],
    xaxis: Any,
    left_axis: Optional[_Axis],
    right_axis: Optional[_Axis],
    y0: float,
    y1: float,
) -> str:
    """Es 断崖区间 = 「同一曲线加粗标红」：``[t0, t1]`` 上叠一条红色粗线。

    不再画区间竖带 / 两端括号。屏幕层用亮红 ``ES_HIGHLIGHT_COLOR``，打印 / PDF
    层用深红墨色 ``ES_HIGHLIGHT_PRINT_COLOR``；两端各加一个小圆点，标注文字放在
    区间上方（不压曲线）。高亮段带 ``data-series``：曲线开关隐藏 Es 时一起隐藏；
    ``ann-screen`` / ``ann-print`` 沿用现有打印规则（WYSIWYG、``body.no-annot`` 可关）。
    """
    parts: List[str] = []
    for order, item in enumerate(annotations):
        if not _annotation_is_range(item):
            continue
        series_key = item.get("series")
        if not series_key:
            continue
        values = series.get(series_key)
        if not values:
            continue
        axis = right_axis if item.get("axis") == "right" else left_axis
        if axis is None:
            continue
        t0 = float(item["t0"])
        t1 = float(item["t1"])
        points = _curve_pixels(times, values, t0, t1, xaxis, axis)
        if len(points) < 2:
            continue
        path = _bezier_path(points)
        if not path:
            continue
        series_attr = ' data-series="%s"' % html.escape(str(series_key))
        data_range = ' data-range="%s"' % html.escape(
            str(item.get("code") or "ES_DROP")
        )
        label = "%s %s" % (
            item.get("num") or _annotation_number(order),
            _annotation_range_line(item),
        )
        x_start, y_start = points[0]
        x_end, y_end = points[-1]
        top_y = min(point[1] for point in points)
        # 标注条放在区间**上方**：先取标注条水平覆盖范围内整条曲线的最高点
        # （不只是高亮段），文字基线再往上 12 px → 保证文字不压曲线；
        # 太靠上时回落到图表顶部内侧。水平居中并夹在图框内。
        text_w = _text_width(label, 10.5)
        text_x = min(
            max((x_start + x_end) / 2.0 - text_w / 2.0, PLOT_LEFT + 2.0),
            PLOT_RIGHT - text_w - 2.0,
        )
        span_left = text_x - 4.0
        span_right = text_x + text_w + 4.0
        curve_top: Optional[float] = None
        for t_raw, v_raw in zip(times, values):
            if v_raw is None:
                continue
            px_raw = xaxis(float(t_raw))
            if px_raw < span_left or px_raw > span_right:
                continue
            py_raw = axis(float(v_raw))
            if py_raw is None:
                continue
            if curve_top is None or py_raw < curve_top:
                curve_top = py_raw
        text_top = top_y if curve_top is None else min(top_y, curve_top)
        text_y = max(y0 + 15.0, text_top - 12.0)
        dots = (
            '<circle class="es-highlight-dot" cx="%.1f" cy="%.1f" r="%.1f" fill="%s"/>'
            '<circle class="es-highlight-dot" cx="%.1f" cy="%.1f" r="%.1f" fill="%s"/>'
        )
        screen = (
            '<g class="ann ann-screen es-highlight js-es"%s%s data-es-layer="screen"'
            ' data-es-t0="%s" data-es-t1="%s" data-es-series="%s" data-es-axis="%s">'
            '<path class="es-highlight-path" d="%s" fill="none" stroke="%s"'
            ' stroke-width="%.1f" stroke-linecap="round" stroke-linejoin="round"'
            ' opacity="%.2f" vector-effect="non-scaling-stroke"/>'
            + dots
            + '<text class="es-range-label" x="%.1f" y="%.1f" font-size="10.5"'
            ' font-family="Consolas,\'Courier New\',monospace">%s</text>'
            "</g>"
        ) % (
            series_attr, data_range,
            _data_t(t0), _data_t(t1), html.escape(str(series_key)),
            html.escape(str(item.get("axis") or "left")),
            path, ES_HIGHLIGHT_COLOR, ES_HIGHLIGHT_WIDTH, ES_HIGHLIGHT_OPACITY,
            x_start, y_start, ES_HIGHLIGHT_DOT_R, ES_HIGHLIGHT_COLOR,
            x_end, y_end, ES_HIGHLIGHT_DOT_R, ES_HIGHLIGHT_COLOR,
            text_x, text_y, html.escape(label),
        )
        parts.append(screen)
        # 打印层：深红粗线 + 打字机短注（位置沿用旧版：区间下沿靠右，避免压圈）
        ptw = _text_width(label, 11.0)
        ptx = x_end - ptw - 6.0
        if ptx < PLOT_LEFT + 2.0:
            ptx = min(max(x_start + 6.0, PLOT_LEFT + 2.0), PLOT_RIGHT - ptw - 2.0)
        pty = y1 - 10.0
        printed = (
            '<g class="ann ann-print es-highlight js-es"%s%s data-es-layer="print"'
            ' data-es-t0="%s" data-es-t1="%s" data-es-series="%s" data-es-axis="%s">'
            '<path class="es-highlight-path" d="%s" fill="none" stroke="%s"'
            ' stroke-width="%.1f" stroke-linecap="round" stroke-linejoin="round"'
            ' opacity="%.2f" vector-effect="non-scaling-stroke"/>'
            + dots
            + '<text class="ann-type" x="%.1f" y="%.1f" font-size="11">%s</text>'
            "</g>"
        ) % (
            series_attr, data_range,
            _data_t(t0), _data_t(t1), html.escape(str(series_key)),
            html.escape(str(item.get("axis") or "left")),
            path, ES_HIGHLIGHT_PRINT_COLOR, ES_HIGHLIGHT_PRINT_WIDTH, 0.92,
            x_start, y_start, ES_HIGHLIGHT_DOT_R, ES_HIGHLIGHT_PRINT_COLOR,
            x_end, y_end, ES_HIGHLIGHT_DOT_R, ES_HIGHLIGHT_PRINT_COLOR,
            ptx, pty, html.escape(label),
        )
        parts.append(printed)
    return "".join(parts)


def _svg_annotations(
    annotations: Sequence[Dict[str, Any]],
    y0: float,
    y1: float,
) -> str:
    """画审阅批注：屏幕层（红十字/方框 + 浅色标注条）与打印层（手绘双圈 + 打字机注）。

    图上只写「编号 + 缩写 code」（``① IAS_MAX``），完整中文名 / 数值 / 时间在
    图下方的对照表（``.ann-legend``）里。两层都在 DOM 里，用 ``@media print``
    切换；``body.no-annot`` 关掉打印层（图上标记与 legend 一起隐藏）。

    ``annotations`` 由 :func:`_render_chart` 预处理：每项已带 ``px`` / ``py`` / ``num``。
    """
    if not annotations:
        return ""
    parts: List[str] = []
    boxes: List[Tuple[float, float, float, float]] = []
    ring_slots: List[Tuple[float, float]] = []
    for order, annotation in enumerate(annotations):
        # 区间批注（Es 断崖）：曲线加粗标红 + 标注条由
        # :func:`_svg_es_range_highlights` 单独画（屏幕 / 打印各一层），这里跳过。
        if _annotation_is_range(annotation) and annotation.get("px0") is not None:
            continue
        px = float(annotation["px"])
        py = float(annotation["py"])
        # 批注关联的数据曲线（ias / alt / es / ny）：曲线被图例开关隐藏时，
        # 图面十字/方框与图下对照行一起隐藏；DEATH / KILL / GAP 没有 series，
        # 始终显示（它们不是某条曲线的一部分）。
        ann_series = annotation.get("series")
        ann_series_attr = (
            ' data-series="%s"' % html.escape(str(ann_series)) if ann_series else ""
        )
        text = "%s %s" % (
            annotation.get("num") or _annotation_number(order),
            _annotation_mark_text(annotation),
        )
        bx, by, bw, bh = _place_label(px, py, text, boxes, y0, y1)
        anchor = "start" if bx >= px else "end"
        tx = bx + 8.0 if bx >= px else bx + bw - 8.0
        ty = by + 13.0
        # 引线：从数据点连到标注条最近的边
        edge_x = bx if bx >= px else bx + bw
        edge_y = by + bh / 2.0
        # 框选缩放时整组按 `data-t` 平移（圈/方框/引线/文字一起动，圈心始终压在数据点上）
        parts.append(
            '<g class="js-t" data-t="%s">' % _data_t(annotation.get("t", 0.0))
        )
        group: List[str] = ['<g class="ann ann-screen"%s>' % ann_series_attr]
        group.append(
            '<line class="ann-mark" x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f"'
            ' opacity="0.9"/>' % (px, py, edge_x, edge_y)
        )
        if annotation.get("dimension"):
            group.append(
                '<line class="ann-mark" x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f"'
                ' stroke-dasharray="4 4" opacity="0.55"/>' % (px, py, px, y1)
            )
            group.append(
                '<line class="ann-mark" x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f"/>'
                % (px - 5, y1, px + 5, y1)
            )
        group.append(
            '<path class="ann-mark" d="M%.1f,%.1f L%.1f,%.1f M%.1f,%.1f L%.1f,%.1f"/>'
            % (px - 6, py, px + 6, py, px, py - 6, px, py + 6)
        )
        group.append(
            '<rect class="ann-mark" x="%.1f" y="%.1f" width="14" height="14"'
            ' stroke-dasharray="3 2"/>' % (px - 7, py - 7)
        )
        group.append(
            '<rect class="ann-box" x="%.1f" y="%.1f" width="%.1f" height="%.1f"/>'
            % (bx, by, bw, bh)
        )
        group.append(
            '<text class="ann-ink" x="%.1f" y="%.1f" text-anchor="%s"'
            ' font-size="10.5" font-family="Consolas,\'Courier New\',monospace">%s</text>'
            % (tx, ty, anchor, html.escape(text))
        )
        group.append("</g>")
        parts.append("".join(group))

        # ---- 打印层：手绘双圈 + 打字机短注（同样只写编号 + code） ----
        ring_rx, ring_ry = 30.0, 15.0
        ring_cy = py
        if ring_cy - ring_ry < y0 + 1:
            ring_cy = y0 + ring_ry + 1
        if ring_cy + ring_ry > y1 - 1:
            ring_cy = y1 - ring_ry - 1
        print_text = text
        ptw = _text_width(print_text, 11.0)
        ptx = px + ring_rx + 10.0
        if ptx + ptw > PLOT_RIGHT - 4:
            ptx = px - ring_rx - 10.0 - ptw
        pty = ring_cy + 4.0
        for slot in ring_slots:
            if abs(slot[1] - ring_cy) < 26 and abs(slot[0] - px) < 70:
                pty = ring_cy + 20.0
                break
        ring_slots.append((px, ring_cy))
        pgroup: List[str] = ['<g class="ann ann-print"%s>' % ann_series_attr]
        pgroup.append(
            '<path class="ann-crayon" d="%s" stroke-width="3.4" opacity="0.8"/>'
            % _wobble_ring(px, ring_cy, ring_rx, ring_ry, order * 1.7)
        )
        pgroup.append(
            '<path class="ann-crayon" d="%s" stroke-width="1.7" opacity="0.55"/>'
            % _wobble_ring(px, ring_cy, ring_rx * 0.9, ring_ry * 0.86, order * 1.7 + 2.2)
        )
        pgroup.append(
            '<path class="ann-crayon-arrow" d="M%.1f,%.1f L%.1f,%.1f"/>'
            % (ptx - 6.0 if ptx > px else ptx + ptw + 6.0, pty - 4.0,
               px + (ring_rx - 2.0) if ptx > px else px - (ring_rx - 2.0), ring_cy - 2.0)
        )
        pgroup.append(
            '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s" font-size="11">%s</text>'
            % (ptx, pty, "start" if ptx > px else "end", html.escape(print_text))
        )
        pgroup.append("</g>")
        parts.append("".join(pgroup))
        parts.append("</g>")
    return "".join(parts)


def _svg_event_marks(
    marks: Sequence[Dict[str, Any]],
    y0: float,
    y1: float,
) -> str:
    """死亡/坠毁等事件的"审阅圈"（只用于概览 / 能量页；竖线由事件层统一画）。

    图上只写「编号 + 缩写 code」（``③ DEATH``）；数值 / 时间 / 说明进 legend。
    ``marks`` 由 :func:`_render_chart` 预处理：已带 ``px`` / ``num``。
    """
    if not marks:
        return ""
    parts: List[str] = []
    boxes: List[Tuple[float, float, float, float]] = []
    for order, mark in enumerate(marks):
        px = float(mark["px"])
        py = y0 + 26.0
        text = "%s %s" % (
            mark.get("num") or _annotation_number(order),
            annotation_code(mark.get("kind")),
        )
        bx, by, bw, bh = _place_label(px, py, text, boxes, y0, y1)
        parts.append('<g class="js-t" data-t="%s">' % _data_t(mark.get("t", 0.0)))
        parts.append(
            '<g class="ann ann-screen">'
            '<path class="ann-mark" d="M%.1f,%.1f L%.1f,%.1f M%.1f,%.1f L%.1f,%.1f"/>'
            '<rect class="ann-mark" x="%.1f" y="%.1f" width="15" height="15"'
            ' stroke-dasharray="3 2"/>'
            '<line class="ann-mark" x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f"/>'
            '<rect class="ann-box" x="%.1f" y="%.1f" width="%.1f" height="%.1f"/>'
            '<text class="ann-ink" x="%.1f" y="%.1f" text-anchor="start" font-size="10.5"'
            ' font-family="Consolas,\'Courier New\',monospace">%s</text>'
            '</g>'
            % (
                px - 8, py - 8, px + 8, py + 8, px + 8, py - 8, px - 8, py + 8,
                px - 8, py - 8,
                bx, by + bh / 2.0,
                px + (8.0 if bx >= px else -8.0), py,
                bx, by, bw, bh, bx + 8.0, by + 13.0, html.escape(text),
            )
        )
        ring_cy = max(y0 + 16.0, py)
        death_text = text
        death_w = _text_width(death_text, 11.0)
        death_x = px + 40.0
        death_anchor = "start"
        if death_x + death_w > PLOT_RIGHT - 4:
            death_x = px - 40.0
            death_anchor = "end"
        parts.append(
            '<g class="ann ann-print">'
            '<path class="ann-crayon" d="%s" stroke-width="3.6" opacity="0.82"/>'
            '<path class="ann-crayon" d="%s" stroke-width="1.8" opacity="0.55"/>'
            '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s" font-size="11">%s</text>'
            '</g>'
            % (
                _wobble_ring(px, ring_cy, 34.0, 16.0, 1.1 + order),
                _wobble_ring(px, ring_cy, 30.0, 13.5, 3.3 + order),
                death_x, ring_cy + 4.0, death_anchor,
                html.escape(death_text),
            )
        )
        parts.append("</g>")
    return "".join(parts)


def _svg_blueprint_chrome(
    left: Optional[_Axis],
    right: Optional[_Axis],
    xaxis: _XAxis,
    y0: float,
    y1: float,
    xticks: Sequence[float],
) -> str:
    """蓝图专属图面元素：图框角标、左尺寸线、底部比例尺（打印时隐藏）。

    屏幕上是"工程图"语汇（尺寸线 / 比例尺）；打印成档案纸时不出现，
    让纸面更像 C 档案袋（曲线 + 红圈）。
    """
    parts: List[str] = ['<g class="bp-dwg">']
    # 绘图区角标（L 形）
    for cx, cy, sx, sy in (
        (PLOT_LEFT, y0, 1, 1), (PLOT_RIGHT, y0, -1, 1),
        (PLOT_LEFT, y1, 1, -1), (PLOT_RIGHT, y1, -1, -1),
    ):
        parts.append(
            '<path d="M%.1f,%.1f L%.1f,%.1f M%.1f,%.1f L%.1f,%.1f"'
            ' fill="none" stroke="%s" stroke-width="1.2"/>'
            % (cx, cy, cx + 14 * sx, cy, cx, cy, cx, cy + 14 * sy, COLORS["axis"])
        )
    axis = right if right is not None and left is None else left
    if axis is not None:
        lo, hi = axis.lo, axis.hi
        label = "%s … %s" % (_fmt_number(lo, 1), _fmt_number(hi, 1))
        dim_x = PLOT_LEFT - 40.0
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="0.8"'
            ' stroke-dasharray="6 4" opacity="0.7"/>'
            % (PLOT_LEFT, y0, dim_x, y0, COLORS["axis"])
        )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="0.8"'
            ' stroke-dasharray="6 4" opacity="0.7"/>'
            % (PLOT_LEFT, y1, dim_x, y1, COLORS["axis"])
        )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="0.9"/>'
            % (dim_x, y0, dim_x, y1, COLORS["axis"])
        )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="0.9"/>'
            % (dim_x - 4, y0, dim_x + 4, y0, COLORS["axis"])
        )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="0.9"/>'
            % (dim_x - 4, y1, dim_x + 4, y1, COLORS["axis"])
        )
        mid = (y0 + y1) / 2.0
        parts.append(
            '<text x="%.1f" y="%.1f" text-anchor="middle" font-size="9" fill="%s"'
            ' transform="rotate(-90 %.1f %.1f)" letter-spacing="1">%s</text>'
            % (dim_x - 6, mid, COLORS["axis"], dim_x - 6, mid,
               html.escape("RANGE " + label))
        )
    # 底部比例尺：60 s 对应的像素长度（贴在图线内侧，避开时间刻度）。
    # 框选缩放后时间刻度会变 → 单独成组，内联 JS 按新区间重画。
    parts.append('<g class="js-chrome">')
    if len(xticks) >= 2:
        span = xticks[-1] - xticks[0]
        if span > 0:
            seg = min(60.0, span)
            start_t = xticks[0]
            bar_x0 = xaxis(start_t)
            bar_x1 = xaxis(start_t + seg)
            bar_y = y1 - 8.0
            if bar_x1 - bar_x0 > 8:
                parts.append(
                    '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s"'
                    ' stroke-width="1" opacity="0.8"/>'
                    % (bar_x0, bar_y, bar_x1, bar_y, COLORS["axis"])
                )
                for frac in (0.0, 0.5, 1.0):
                    tick_x = bar_x0 + (bar_x1 - bar_x0) * frac
                    parts.append(
                        '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s"'
                        ' stroke-width="1" opacity="0.8"/>'
                        % (tick_x, bar_y - 3, tick_x, bar_y + 3, COLORS["axis"])
                    )
                parts.append(
                    '<text x="%.1f" y="%.1f" text-anchor="start" font-size="9" fill="%s"'
                    ' letter-spacing="1" opacity="0.9">%s</text>'
                    % (bar_x1 + 8.0, bar_y + 3.0, COLORS["axis"],
                       html.escape("SCALE %d s" % round(seg)))
                )
    parts.append("</g>")
    parts.append("</g>")
    return "".join(parts)


def _render_chart(
    panel: Dict[str, Any],
    times: Sequence[float],
    series: Dict[str, Sequence[Optional[float]]],
    t0: float,
    t1: float,
    chart_id: str,
    t_label: bool,
    events: Sequence[Dict[str, Any]] = (),
    regions: Sequence[Dict[str, Any]] = (),
    vlines: Sequence[Dict[str, Any]] = (),
    avg: Optional[Dict[str, Any]] = None,
    annotations: Sequence[Dict[str, Any]] = (),
    event_marks: Sequence[Dict[str, Any]] = (),
    event_legend: Sequence[Dict[str, Any]] = (),
    gap_events: Sequence[Dict[str, Any]] = (),
    gap_times: Optional[Sequence[float]] = None,
) -> Optional[Dict[str, Any]]:
    """画一张图，返回 (svg, 图例, 悬停几何)。没有数据时返回 None。

    ``avg`` 非空时（只有速度页用）额外画"平均速度统计区间"图层：半透明竖条 +
    边界虚线 + 平均 IAS/TAS/Mach 的水平虚线；默认范围 = 整个架次。

    ``annotations`` / ``event_marks`` 是审阅批注（屏幕十字/方框 + 打印手绘双圈）
    与事件圈（死亡/坠毁只在概览、能量页传）。批注按“值 → 轴”解析到左/右轴。

    ``event_legend`` 是"只进图下 legend、不在图面加圈"的事件（0.5.2 的 KILL）：
    竖线由 ``events`` 统一画，这里只补一行 ``④ KILL 击落 <target> · T+mm:ss``，
    编号顺延在数据批注 / 事件圈之后，不和数据批注编号冲突。

    数据中断（相邻样本 > 1 s，或 gap 事件）在这里统一处理：曲线层（
    :func:`_svg_series`）画虚线贝塞尔桥，本函数画淡灰竖带/斜纹并把
    ``GAP 数据中断 2.66s · T+00:19`` 追加到图下 legend（编号继续顺延，
    不占数据批注的 2 条上限）。
    """
    height = float(panel["height"])
    y0, y1 = PAD_TOP, height - PAD_BOTTOM
    xaxis = _XAxis(t0, t1, PLOT_LEFT, PLOT_RIGHT)

    defs: List[Dict[str, Any]] = []
    for defn in panel["series"]:
        values = series.get(defn["key"])
        if values is None:
            continue
        if not any(v is not None for v in values):
            continue
        defs.append(defn)
    if not defs:
        return None

    left_values: List[float] = []
    right_values: List[float] = []
    for defn in defs:
        values = series.get(defn["key"], [])
        bucket = right_values if defn["axis"] == "right" else left_values
        bucket.extend(v for v in values if v is not None)
    left_axis: Optional[_Axis] = None
    right_axis: Optional[_Axis] = None
    # 面板可以用 axis_bounds 覆盖轴范围（舵面页 9D 的配平轴按 2%–98% 分位显示）。
    bounds = panel.get("axis_bounds") or {}
    if left_values:
        left_axis = _axis_for(left_values, bounds.get("left"), y1, y0)
    if right_values:
        right_axis = _axis_for(right_values, bounds.get("right"), y1, y0)

    xstep, xticks = _time_ticks(t0, t1, target=8)

    # 数据中断：自动检测（样本间隔 > 1 s）为主，gap 事件合并去重（老日志没有事件也可用）。
    # 全局总览页的曲线是抽稀后的 times，自动检测要用**原始**时间轴（gap_times），
    # 否则抽稀间隔会被误判成空洞。
    gap_source: Sequence[float] = times if gap_times is None else gap_times
    gap_list = _gap_items_in_range(_gap_items(gap_source, gap_events), t0, t1)
    # 竖带/斜纹只画"样本里真有空洞"的中断；只有事件、样本连续的情况只进 legend
    # （没有可标记的空洞区间，画带会误导成"这里没数据"）。
    band_items = [item for item in gap_list if item.get("source") != "event"]

    # ---- 审阅批注：先按「值 → 轴」解析出像素点并编号，图面与 legend 共用同一套编号 ----
    # 区间批注（Es 断崖）额外解析 t0/t1 两个横向像素，供曲线加粗标红使用。
    ann_items: List[Dict[str, Any]] = []
    if annotations:
        axis_for = {defn["key"]: defn["axis"] for defn in defs}
        for annotation in annotations:
            item = dict(annotation)
            item["axis"] = axis_for.get(item.get("series") or "", "left")
            axis = right_axis if item["axis"] == "right" else left_axis
            value = item.get("value")
            if axis is None or value is None:
                continue
            try:
                px = xaxis(float(item["t"]))
                py = axis(float(value))
            except (TypeError, ValueError):
                continue
            if py is None or not math.isfinite(py):
                continue
            if not (PLOT_LEFT - 1.0 <= px <= PLOT_RIGHT + 1.0):
                continue
            item["px"] = px
            item["py"] = min(max(py, y0 + 2.0), y1 - 2.0)
            if _annotation_is_range(item):
                try:
                    x0 = xaxis(float(item["t0"]))
                    x1 = xaxis(float(item["t1"]))
                except (TypeError, ValueError):
                    continue
                item["px0"] = min(max(x0, PLOT_LEFT), PLOT_RIGHT)
                item["px1"] = min(max(x1, PLOT_LEFT), PLOT_RIGHT)
                if item["px1"] - item["px0"] < 2.0:  # 太窄也要看得见
                    item["px0"] = max(PLOT_LEFT, item["px0"] - 1.0)
                    item["px1"] = min(PLOT_RIGHT, item["px1"] + 1.0)
            ann_items.append(item)
    for index, item in enumerate(ann_items):
        item["num"] = _annotation_number(index)

    parts: List[str] = [
        '<svg id="svg-%s" viewBox="0 0 %.0f %.1f" class="chart-svg"'
        ' preserveAspectRatio="none" role="img" aria-label="%s">'
        % (chart_id, VIEW_W, height, html.escape(panel["title"]))
    ]
    # 每层一个 `<g class="js-*">`：框选缩放时内联 JS 只重画「曲线层 / 时间轴 / 比例尺」，
    # 其余图层按元素的 `data-t` 平移，不用整张 SVG 重生成（悬停层的圆点也不会被抹掉）。
    parts.append(_svg_group("js-gaps", _svg_gap_bands(band_items, xaxis, t0, t1, y0, y1, chart_id)))
    parts.append(_svg_group("js-regions", _svg_regions(regions, xaxis, t0, t1, y0, y1)))
    parts.append(_svg_group("js-vlines", _svg_vlines(vlines, xaxis, t0, t1, y0, y1)))
    parts.append(
        _svg_group(
            "js-axes",
            _svg_axes(left_axis, right_axis, xstep, xticks, xaxis, t_label, height, y0, y1),
        )
    )
    parts.append(_svg_group("js-events", _svg_events(events, xaxis, t0, t1, y0, y1)))
    # 悬停层放在曲线下面，曲线再覆盖上去；十字线由 JS 追加在最上层
    hover_group: List[str] = []
    for defn in defs:
        axis = right_axis if defn["axis"] == "right" else left_axis
        if axis is None:
            continue
        values = series.get(defn["key"], [])
        if not any(v is not None for v in values):
            continue
        hover_group.append(_svg_series(defn, times, values, xaxis, axis))
    parts.append(_svg_group("js-series", "".join(hover_group)))
    if avg is not None:
        parts.append(
            _svg_group(
                "js-avg",
                _svg_avg_overlay(avg, chart_id, xaxis, left_axis, right_axis, y0, y1),
            )
        )
    # 区间批注（Es 断崖）：在同一曲线的 [t0, t1] 上叠一条加粗红线（画在曲线**上面**，
    # 盖住原来那条细线），屏幕 / 打印各一层；标注文字放区间上方，不压曲线。
    parts.append(
        _svg_group(
            "js-eslayer",
            _svg_es_range_highlights(
                ann_items, series, times, xaxis, left_axis, right_axis, y0, y1
            ),
        )
    )

    mark_items: List[Dict[str, Any]] = []
    for mark in event_marks:
        try:
            t = float(mark["t"])
        except (KeyError, TypeError, ValueError):
            continue
        if t < t0 - 5.0 or t > t1 + 5.0:
            continue
        item = dict(mark)
        item["px"] = min(max(xaxis(t), PLOT_LEFT), PLOT_RIGHT)
        item["num"] = _annotation_number(len(ann_items) + len(mark_items))
        mark_items.append(item)

    # 只进 legend 的事件（KILL）：竖线已在 events 层画好，这里按事件编号顺延。
    legend_items: List[Dict[str, Any]] = []
    legend_base = len(ann_items) + len(mark_items)
    for event in event_legend:
        try:
            t = float(event["t"])
        except (KeyError, TypeError, ValueError):
            continue
        if t < t0 - 0.05 or t > t1 + 0.05:
            continue
        item = dict(event)
        item["index"] = legend_base + len(legend_items)
        legend_items.append(item)

    if ann_items:
        parts.append(_svg_group("js-anns", _svg_annotations(ann_items, y0, y1)))
    if mark_items:
        parts.append(_svg_group("js-marks", _svg_event_marks(mark_items, y0, y1)))

    if ACTIVE_THEME.key == "blueprint":
        parts.append(
            _svg_group(
                "js-bp",
                _svg_blueprint_chrome(left_axis, right_axis, xaxis, y0, y1, xticks),
            )
        )
    parts.append("</svg>")

    legend_parts: List[str] = []
    for defn in defs:
        label = defn["label"]
        legend_parts.append(
            '<span class="lg" data-series="%s" role="button" tabindex="0"'
            ' aria-pressed="true" title="%s">%s<span class="lg-t">%s</span></span>'
            % (
                html.escape(str(defn.get("series_id") or defn["key"])),
                html.escape(label + "：点击隐藏/显示，双击只看这一条"),
                _series_swatch(defn),
                html.escape(label),
            )
        )
    if avg is not None:
        legend_parts.append(
            '<span class="lg avg-legend">%s'
            '<span class="lg-t">平均速度（水平虚线，数值见上方；底纹 = 统计区间）</span></span>'
            % _line_swatch(COLORS["avg_speed"], line_style("avg_speed"))
        )

    # 批注对照表：图上只有 ① IAS_MAX，这里给出「缩写 + 全称 + 值 + 时间」。
    # 关联到某条曲线的行带 data-series，曲线被隐藏时整行一起隐藏；
    # DEATH / KILL / GAP 行没有 series，始终显示。
    ann_legend_parts: List[str] = []
    for index, item in enumerate(ann_items):
        series_key = item.get("series")
        series_attr = (
            ' data-series="%s"' % html.escape(str(series_key)) if series_key else ""
        )
        ann_legend_parts.append(
            '<span class="ai"%s>%s</span>'
            % (series_attr, html.escape(_annotation_legend_line(item, index)))
        )
    for index, item in enumerate(mark_items):
        ann_legend_parts.append(
            '<span class="ai">%s</span>'
            % html.escape(_death_legend_line(item, len(ann_items) + index))
        )
    # 击落（KILL）legend：每页都出（竖线每页都画），关闭「保留批注」时随整块隐藏。
    for item in legend_items:
        ann_legend_parts.append(
            '<span class="ai">%s</span>'
            % html.escape(_event_legend_line(item, int(item["index"])))
        )
    # 数据中断（GAP）legend：编号继续顺延（不占数据批注上限）；竖带/斜纹 + 虚线桥
    # 在每张图上都画，legend 只说明"这处空洞多大、发生在哪"。
    gap_legend: List[Dict[str, Any]] = []
    gap_base = legend_base + len(legend_items)
    for item in gap_list:
        entry = dict(item)
        entry["index"] = gap_base + len(gap_legend)
        gap_legend.append(entry)
    for item in gap_legend:
        ann_legend_parts.append(
            '<span class="ai gap-ai">%s</span>'
            % html.escape(_gap_legend_line(item, int(item["index"])))
        )

    geometry = {
        "id": chart_id,
        "title": panel["title"],
        "x0": PLOT_LEFT,
        "x1": PLOT_RIGHT,
        "y0": y0,
        "y1": y1,
        # 框选缩放用：当前图的完整时间范围 / 高度 / 是否画时间刻度。
        # 内联 JS 按选区重画 `.js-series` + `.js-xaxis` + `.js-chrome`，
        # 其余图层（网格 / 事件 / 批注 / 断口 / 平均线）按 `data-t` 平移。
        "t0": float(t0),
        "t1": float(t1),
        "height": float(height),
        "labelTime": bool(t_label),
        # 档位 / viewBox 宽度：JS 据此换算"屏幕像素列"数（包络分桶口径与 Python 一致）
        "profile": ACTIVE_PROFILE.key,
        "viewW": float(VIEW_W),
        "left": left_axis.as_dict() if left_axis is not None else None,
        "right": right_axis.as_dict() if right_axis is not None else None,
        "series": [
            {
                "key": defn["key"],
                "sid": defn.get("series_id") or defn["key"],
                "label": defn["label"],
                "color": defn["color"],
                "axis": defn["axis"],
                "clip": defn.get("clip"),
                "fill": defn.get("fill"),
                "step": bool(defn.get("step")),
                "width": defn.get("width", 1.7),
                "dash": defn.get("dash"),
                "decimals": defn.get("decimals", 1),
                "unit": defn.get("unit", ""),
                "tooltip": defn.get("tooltip", True),
                "signed": bool(defn.get("signed")),
                "tooltipLabel": defn.get("tooltip_label"),
            }
            for defn in defs
        ],
    }
    # 默认隐藏只保留"这张图里真的画了"的曲线（没有 ralt 数据的架次不出现开关）；
    # 面板清单写的是数据列名，这里换成一图例一份的 series_id。
    declared = set(panel.get("default_hidden") or ())
    default_hidden: List[str] = []
    for defn in defs:
        series_id = defn.get("series_id") or defn["key"]
        if defn["key"] in declared and series_id not in default_hidden:
            default_hidden.append(series_id)
    return {
        "svg": "".join(parts),
        "legend": "".join(legend_parts),
        "ann_legend": "".join(ann_legend_parts),
        "geometry": geometry,
        "default_hidden": default_hidden,
        "left_unit": panel.get("left_unit"),
        "right_unit": panel.get("right_unit"),
    }


#: 事件条里 kill 目标名最多显示多少字符（超出截断成 ``…``）。
#: 完整 ``① KILL 击落 <target> · T+mm:ss`` 仍保留在图下 legend / 对照表里。
STRIP_KILL_TARGET_MAX = 16
#: 事件条两行错位排布的最小水平间距（viewBox 单位）：太近就换第二行。
STRIP_ROW_GAP = 88.0


def _kill_target_type(target: str) -> str:
    """从 kill 的 ``target`` 里取被击落机型：``玩家名 (F-16C)`` → ``F-16C``。

    8111 的击落消息把目标原样保留（昵称 + 机型括号）；条带只显示机型，
    完整 ``昵称 (机型)`` 留在下方 legend。昵称里的括号（``张三(老阳)``）
    不含前置空格，不会被误当成机型。
    """
    text = (target or "").strip()
    sp = text.rfind(" (")
    if sp > 0 and text.endswith(")"):
        return text[sp + 2 : -1].strip()
    return ""


def _strip_kill_text(event: Dict[str, Any]) -> str:
    """事件条里的 kill 精简文案：``击杀（机型）``；没有机型就只写「击杀」。

    不再带玩家 id（id 只在下方 legend 的 ``① KILL 击落 <target> · T+mm:ss`` 里）。
    """
    target = str(event.get("target") or "").strip()
    vehicle = _kill_target_type(target)
    if not vehicle:
        return "击杀"
    if len(vehicle) > STRIP_KILL_TARGET_MAX:
        vehicle = vehicle[:STRIP_KILL_TARGET_MAX] + "…"
    return "击杀（%s）" % vehicle


def _strip_event_text(event: Dict[str, Any]) -> str:
    """事件条一行文字（与内联 JS ``stripEventText`` 同一口径）。

    kill 精简成 ``击杀（机型）``（时间在下方 legend 的 ``T+mm:ss`` 里，条带不再重复）；
    其余事件保持 ``<标签> <t>s``（如「死亡 120.5s」）。
    """
    kind = event.get("kind", "")
    if kind == "kill":
        return _strip_kill_text(event)
    label = event.get("label") or EVENT_LABELS.get(kind, kind)
    return "%s %s" % (label, _fmt_number(event.get("t"), 1) + "s")


def _render_event_strip(
    events: Sequence[Dict[str, Any]],
    t0: float,
    t1: float,
    strip_id: str,
    flight_index: Optional[int] = None,
) -> Optional[str]:
    """渲染一页顶部的事件时间线（静态 SVG；框选后由内联 JS 按显示范围原地重画）。

    除图形外还带 ``data-*`` 重建信息：``data-strip`` / ``data-flight`` / 原始范围
    ``data-t0``/``data-t1`` / 绘图区 ``data-plot-left``/``data-plot-right`` / ``data-height``。
    JS ``renderEventStrip`` 用同一套规则（viewBox 宽度不变、事件 x 按显示范围重算、
    两行错位、左右边缘 anchor）重画，不整页重渲染。
    """
    visible = [
        e
        for e in events
        if e.get("t") is not None and t0 - 0.05 <= e["t"] <= t1 + 0.05
    ]
    if not visible:
        return None
    height = 38.0
    xaxis = _XAxis(t0, t1, PLOT_LEFT, PLOT_RIGHT)
    strip_attrs = (
        ' data-strip="1" data-flight="%d" data-t0="%s" data-t1="%s"'
        ' data-plot-left="%s" data-plot-right="%s" data-height="%s"'
        ' data-strip-range="%.2f,%.2f" data-strip-count="%d"'
        % (
            -1 if flight_index is None else int(flight_index),
            _data_t(t0),
            _data_t(t1),
            _fmt_coord(PLOT_LEFT),
            _fmt_coord(PLOT_RIGHT),
            _fmt_coord(height),
            t0,
            t1,
            len(visible),
        )
    )
    parts: List[str] = [
        '<svg id="%s" viewBox="0 0 %.0f %.1f" class="strip-svg"%s'
        ' preserveAspectRatio="none" role="img" aria-label="事件时间线">'
        % (strip_id, VIEW_W, height, strip_attrs)
    ]
    row_state = [(-1e9, 0.0), (-1e9, 0.0)]   # 每行最后一个标签的 (x, 宽度)
    for event in visible:
        t = event["t"]
        px = min(max(xaxis(t), PLOT_LEFT), PLOT_RIGHT)
        kind = event.get("kind", "")
        color = EVENT_COLORS.get(kind, COLORS["other"])
        text = _strip_event_text(event)
        parts.append(
            '<line x1="%s" y1="10" x2="%s" y2="%.0f" stroke="%s" stroke-width="1.4"'
            ' opacity="0.9"/>'
            % (_fmt_coord(px), _fmt_coord(px), height, color)
        )
        parts.append(
            '<circle cx="%s" cy="10" r="2.6" fill="%s"/>' % (_fmt_coord(px), color)
        )
        # 标签放在竖线右侧（边缘处放左侧），避免竖线从文字中间穿过；
        # 行切换按实际文字宽度算，而不是固定 88 px（长机型名会互相压住）。
        text_width = _text_width(text, 11.0)
        row = 1
        for candidate in (0, 1):
            last_px, last_w = row_state[candidate]
            if px - last_px >= (last_w + text_width) / 2.0 + 6.0:
                row = candidate
                break
        row_state[row] = (px, text_width)
        text_y = 12.0 if row == 0 else 25.0
        if px + 6.0 + text_width > PLOT_RIGHT:
            anchor = "end"
            text_x = px - 6.0
        else:
            anchor = "start"
            text_x = px + 6.0
        parts.append(
            '<text x="%s" y="%s" text-anchor="%s" font-size="11" fill="%s">%s</text>'
            % (
                _fmt_coord(text_x),
                _fmt_coord(text_y),
                anchor,
                color,
                html.escape(text),
            )
        )
    parts.append("</svg>")
    return "".join(parts)


# ---------------------------------------------------------------------------
# 数据准备
# ---------------------------------------------------------------------------


def _events_dicts(flight: Flight) -> List[Dict[str, Any]]:
    items: List[Dict[str, Any]] = []
    for event in flight.events:
        if event.t is None:
            continue
        item = {
            "kind": event.kind,
            "label": EVENT_LABELS.get(event.kind, event.kind),
            "t": event.t,
            "target": event.target,
        }
        if event.gap is not None:
            item["gap"] = float(event.gap)
        items.append(item)
    return items


def _visible_events(events: Sequence[Dict[str, Any]], t0: float, t1: float) -> List[Dict[str, Any]]:
    return [e for e in events if e["t"] is not None and t0 - 0.05 <= e["t"] <= t1 + 0.05]


def _gap_items(
    times: Sequence[float], gap_events: Sequence[Dict[str, Any]] = ()
) -> List[Dict[str, Any]]:
    """收集图表要标出来的**数据中断**（空洞）列表。

    口径（与另一路 C# 的 ``event kind:"gap"`` 兼容、老日志也能工作）：

    * 自动检测：同一架次内**相邻样本间隔 >** :data:`PATH_GAP_S`（1 s）即一处中断，
      这是主口径（用户实测 220101：8 处 > 1 s，最长 2.66 s）；
    * gap 事件：新日志会带 ``{"kind":"gap","t":...,"gap":<秒>}``，按时间容差
      :data:`GAP_MERGE_S` 与自动检测**合并去重**；只有事件、没有样本空洞的
      （例如样本被补插过）也保留，用于 legend / 竖带，但没有桥可画；
    * 跨度 > :data:`GAP_BRIDGE_MAX_S`（30 s，= 架次切分阈值）不标：那是换局 /
      长暂停，不是 8111 轮询卡顿。

    返回 ``[{"t0","t1","gap","source"[,"event_t","event_gap"]}, ...]``，按 t0 排序。
    """
    items: List[Dict[str, Any]] = []
    for index in range(1, len(times)):
        try:
            prev_t = float(times[index - 1])
            cur_t = float(times[index])
        except (TypeError, ValueError):
            continue
        dt = cur_t - prev_t
        if PATH_GAP_S < dt <= GAP_BRIDGE_MAX_S:
            items.append(
                {"t0": prev_t, "t1": cur_t, "gap": dt, "source": "samples"}
            )
    for event in gap_events or ():
        if str(event.get("kind") or "") != "gap":
            continue  # 只认 gap 事件；调用方偷懒传全部事件也不会被误判
        raw_t = event.get("t")
        if raw_t is None:
            continue
        try:
            moment = float(raw_t)
        except (TypeError, ValueError):
            continue
        size = event.get("gap")
        try:
            size = float(size) if size is not None else None
        except (TypeError, ValueError):
            size = None
        matched: Optional[Dict[str, Any]] = None
        for item in items:
            if "event_t" in item:
                continue
            if item["t0"] - GAP_MERGE_S <= moment <= item["t1"] + GAP_MERGE_S:
                matched = item
                break
        if matched is not None:
            matched["event_t"] = moment
            if size is not None:
                matched["event_gap"] = size
            continue
        if size is not None and PATH_GAP_S < size <= GAP_BRIDGE_MAX_S:
            items.append(
                {
                    "t0": moment - size,
                    "t1": moment,
                    "gap": size,
                    "source": "event",
                    "event_t": moment,
                }
            )
    items.sort(key=lambda item: float(item["t0"]))
    return items


def _gap_items_in_range(
    gaps: Sequence[Dict[str, Any]], t0: float, t1: float
) -> List[Dict[str, Any]]:
    """只保留和图表时间范围有交集的空洞（多架次 / 全局总览用）。"""
    return [
        item
        for item in gaps
        if float(item["t1"]) >= t0 - 1e-6 and float(item["t0"]) <= t1 + 1e-6
    ]


def _integrity_stats(model: LogModel) -> Dict[str, Any]:
    """概览「数据完整性」统计（只在**架次内部**算相邻样本间隔）。

    * ``samples`` —— 样本总数；
    * ``holes`` —— 相邻样本间隔 > :data:`GAP_HOLE_S`（0.2 s）的处数；
    * ``interrupts`` —— 相邻样本间隔 > :data:`PATH_GAP_S`（1 s）的处数
      （= 报告里断线 / 画虚线贝塞尔桥的那些中断）；
    * ``longest_s`` —— 最长相邻样本间隔（秒）。

    架次之间本来就不连续（换局 / 长暂停 / 死亡后的空白），跨架次的时间差不算空洞。
    """
    samples = 0
    holes = 0
    interrupts = 0
    longest = 0.0
    for flight in model.flights:
        times = (flight.series or {}).get("t") or [sample["t"] for sample in flight.samples]
        samples += len(times)
        for index in range(1, len(times)):
            try:
                dt = float(times[index]) - float(times[index - 1])
            except (TypeError, ValueError):
                continue
            if dt <= 0.0:
                continue
            if dt > GAP_HOLE_S:
                holes += 1
            if dt > PATH_GAP_S:
                interrupts += 1
            if dt > longest:
                longest = dt
    return {
        "samples": samples,
        "holes": holes,
        "interrupts": interrupts,
        "longest_s": longest,
    }


def _integrity_html(model: LogModel) -> str:
    """概览页 KPI 下面的「数据完整性」一行（老日志同样适用）。"""
    stats = _integrity_stats(model)
    if not stats["samples"]:
        return ""
    if stats["longest_s"] <= 0.0:
        value_text = "—"
    else:
        value_text = _fmt_number(stats["longest_s"], 2) + " s"
    text = "数据完整性：%d 样本 / %d 空洞 / 最大 %s（>1 s 中断 %d 处）" % (
        stats["samples"],
        stats["holes"],
        value_text,
        stats["interrupts"],
    )
    hint = "空洞 = 相邻样本间隔 > 0.2 s（8111 轮询抖动）；中断 = > 1 s（断线 / 贝塞尔桥阈值）"
    # data-ov-integrity：概览「数据完整性」同样跟随显示范围（选区 = 区间内重算）
    return '<div class="integrity" data-ov-integrity="1" data-ov-scope="full" title="%s">%s</div>' % (
        _html_escape(hint),
        _html_escape(text),
    )


def _invalid_regions(series: Dict[str, Sequence[Optional[float]]]) -> List[Dict[str, Any]]:
    """valid=false 的连续区间（>=0.25 s 才画）。"""
    times = series["t"]
    valid = series["valid"]
    regions: List[Dict[str, Any]] = []
    start: Optional[float] = None
    for t, v in zip(times, valid):
        if v:
            if start is not None:
                regions.append({"t0": start, "t1": t, "color": COLORS["invalid"], "opacity": 0.10})
                start = None
        else:
            if start is None:
                start = t
    if start is not None and times:
        regions.append({"t0": start, "t1": times[-1], "color": COLORS["invalid"], "opacity": 0.10})
    return [r for r in regions if r["t1"] - r["t0"] >= 0.25]


def _post_death_regions(flight: Flight) -> List[Dict[str, Any]]:
    if flight.death_t is None or not flight.samples:
        return []
    end_t = flight.samples[-1]["t"]
    if end_t <= flight.death_t + 0.1:
        return []
    return [{"t0": flight.death_t, "t1": end_t, "color": COLORS["death_region"], "opacity": 0.10}]


def _render_all_panels(
    specs: Sequence[Dict[str, Any]],
    times: Sequence[float],
    series: Dict[str, Sequence[Optional[float]]],
    t0: float,
    t1: float,
    id_prefix: str,
    events: Sequence[Dict[str, Any]] = (),
    regions: Sequence[Dict[str, Any]] = (),
    vlines: Sequence[Dict[str, Any]] = (),
    event_legend: Sequence[Dict[str, Any]] = (),
    gap_events: Sequence[Dict[str, Any]] = (),
    gap_times: Optional[Sequence[float]] = None,
) -> List[Tuple[Dict[str, Any], Dict[str, Any]]]:
    """渲染一组面板；丢弃没有数据的面板，并让最后一个面板显示时间刻度。"""
    rendered: List[Tuple[Dict[str, Any], Dict[str, Any]]] = []
    for spec in specs:
        chart_id = "%s-%s" % (id_prefix, spec["key"])
        block = _render_chart(
            spec, times, series, t0, t1, chart_id, False, events, regions, vlines,
            event_legend=event_legend, gap_events=gap_events, gap_times=gap_times,
        )
        if block is not None:
            rendered.append((spec, block))
    if not rendered:
        return []
    spec, _block = rendered[-1]
    chart_id = "%s-%s" % (id_prefix, spec["key"])
    last = _render_chart(
        spec, times, series, t0, t1, chart_id, True, events, regions, vlines,
        event_legend=event_legend, gap_events=gap_events, gap_times=gap_times,
    )
    if last is not None:
        rendered[-1] = (spec, last)
    return rendered


# ---------------------------------------------------------------------------
# 舵面页数据准备（完整数据时第 9 个内容页）
# ---------------------------------------------------------------------------
#
# 数据来源：``Flight.samples`` 里的 7 个采集字段（parse.py 的 EXTRA_NUMERIC_FIELDS），
# **不进** ``flight.series``（其它页/统计/MFD 看不到这些键，行为不变）。
# 只有本架次真有这些字段时才展开成 SURFACE_COLUMNS；缺键是 None，绝不补 0。
#
# 统计口径与独立预览页（surface_preview.py）一致（handoff §8 的基线数字）：
#   * 窗口 = 最长一段连续 ``inflight``（< 5 s 退回全程）——地面静止段会把 p90 压到
#     0.2–0.4%，和空中段的 2–3% 不是同一件事，所以统计只在空中窗口上算；
#   * 相关 r = 指令轴（−1..1）与舵面（−100..100）的皮尔逊相关；
#   * 对齐 1 采样后 p90 = |舵面[i−1] − 指令轴[i]×100| 的 90 分位（指令轴滞后约 1 采样）；
#   * 量化台阶数 = 舵面唯一值个数；最大残差 = |舵面 − 指令轴×100| 最大值；
#   * 配平轴按 2%–98% 分位定显示范围（分位显示），全程极值只进图例。


def _surface_columns(flight: Flight) -> Optional[Dict[str, List[Optional[float]]]]:
    """把 7 个采集字段展开成舵面页数据列；一个字段都没有时返回 ``None``。

    列名就是图例开关 / 悬停取数的 series id（:data:`SURFACE_COLUMNS`）：
    舵面保持 −100..+100，指令轴统一 ×100，差值 = 舵面 − 指令轴×100。
    """
    samples = flight.samples
    if not samples:
        return None
    columns: Dict[str, List[Optional[float]]] = {}
    present = False
    for axis_id, _label, surf_key, stick_key, _color_key in SURFACE_AXES:
        surf: List[Optional[float]] = []
        cmd: List[Optional[float]] = []
        diff: List[Optional[float]] = []
        for sample in samples:
            s = sample.get(surf_key)
            k = sample.get(stick_key)
            surf.append(s)
            cmd.append(None if k is None else float(k) * 100.0)
            diff.append(None if (s is None or k is None) else float(s) - float(k) * 100.0)
            if s is not None or k is not None:
                present = True
        columns[axis_id.upper() + "_SURF"] = surf
        columns[axis_id.upper() + "_CMD"] = cmd
        columns["DIFF_" + axis_id.upper()] = diff
    trim = [sample.get("trimmer") for sample in samples]
    if any(value is not None for value in trim):
        present = True
    columns["TRIM"] = trim
    return columns if present else None


def _surface_window(flight: Flight) -> Tuple[List[Dict[str, Any]], str]:
    """统计窗口：最长一段连续 ``inflight``（地面段会把动作压扁），返回 (样本, 文案)。"""
    samples = flight.samples
    if not samples:
        return [], ""
    best_start, best_end = 0, len(samples) - 1
    best_span = 0.0
    index = 0
    total = len(samples)
    while index < total:
        if not samples[index].get("inflight"):
            index += 1
            continue
        end = index
        while end + 1 < total and samples[end + 1].get("inflight"):
            end += 1
        span = float(samples[end].get("t") or 0.0) - float(samples[index].get("t") or 0.0)
        if span > best_span:
            best_span = span
            best_start, best_end = index, end
        index = end + 1
    if best_span >= SURFACE_MIN_AIR_WINDOW_S:
        rows = samples[best_start:best_end + 1]
        text = "空中 %s–%s s" % (
            _fmt_number(rows[0].get("t"), 1),
            _fmt_number(rows[-1].get("t"), 1),
        )
        return rows, text
    text = "全程 %s–%s s" % (
        _fmt_number(samples[0].get("t"), 1),
        _fmt_number(samples[-1].get("t"), 1),
    )
    return list(samples), text


def _percentile(ordered: Sequence[float], q: float) -> Optional[float]:
    """已排序序列的分位数（nearest-rank，口径与独立预览页一致）。"""
    if not ordered:
        return None
    index = int(len(ordered) * q)
    return ordered[min(len(ordered) - 1, max(0, index))]


def _corr(xs: Sequence[float], ys: Sequence[float]) -> Optional[float]:
    """皮尔逊相关系数；样本 < 8 或方差为 0 时返回 None（页面写「—」）。"""
    if len(xs) < 8:
        return None
    mean_x = sum(xs) / len(xs)
    mean_y = sum(ys) / len(ys)
    num = sum((x - mean_x) * (y - mean_y) for x, y in zip(xs, ys))
    dx = math.sqrt(sum((x - mean_x) ** 2 for x in xs))
    dy = math.sqrt(sum((y - mean_y) ** 2 for y in ys))
    return num / (dx * dy) if dx and dy else None


def _surface_axis_stats(
    rows: Sequence[Dict[str, Any]], surf_key: str, stick_key: str
) -> Dict[str, Any]:
    """一根轴的统计：相关 / 最大残差 / 对齐 1 采样后 p90 / 量化台阶数。"""
    surf_values: List[float] = []
    stick_values: List[float] = []
    quantized: set = set()
    diffs: List[float] = []
    for row in rows:
        surf = row.get(surf_key)
        stick = row.get(stick_key)
        if surf is None or stick is None:
            continue
        surf_values.append(float(surf))
        stick_values.append(float(stick))
        diffs.append(float(surf) - float(stick) * 100.0)
        quantized.add(round(float(surf), 3))
    if not surf_values:
        return {"n": 0}
    # 舵面前移 1 个采样再比（/indicators 隔轮取 + 复用缓存 → 指令轴滞后约 1 采样）。
    aligned: List[float] = []
    for index in range(1, len(rows)):
        previous = rows[index - 1].get(surf_key)
        current = rows[index].get(stick_key)
        if previous is None or current is None:
            continue
        aligned.append(abs(float(previous) - float(current) * 100.0))
    aligned.sort()
    abs_diff = sorted(abs(value) for value in diffs)
    return {
        "n": len(surf_values),
        "surf_min": min(surf_values),
        "surf_max": max(surf_values),
        "stick_min": min(stick_values),
        "stick_max": max(stick_values),
        "corr": _corr(stick_values, surf_values),
        "max_abs_diff": abs_diff[-1],
        "aligned_p90": _percentile(aligned, 0.9) if aligned else None,
        "steps": len(quantized),
    }


def _surface_trim_stats(rows: Sequence[Dict[str, Any]]) -> Dict[str, Any]:
    """配平统计：全程范围 / 非零样本数 / 2%–98% 分位（轴范围按分位显示）。"""
    values = sorted(
        float(row["trimmer"]) for row in rows if row.get("trimmer") is not None
    )
    if not values:
        return {"n": 0}
    nonzero = sum(1 for value in values if abs(value) > 1e-9)
    return {
        "n": len(values),
        "min": values[0],
        "max": values[-1],
        "nz": nonzero,
        "qlo": _percentile(values, TRIM_QUANTILE_LO),
        "qhi": _percentile(values, TRIM_QUANTILE_HI),
    }


def _surface_trim_bounds(trim: Dict[str, Any]) -> Optional[Tuple[float, float]]:
    """配平轴的显示范围（2%–98% 分位 + 15% 余量）；没有配平数据时返回 None。"""
    if not trim or not trim.get("n"):
        return None
    qlo, qhi = float(trim["qlo"]), float(trim["qhi"])
    if qhi - qlo < 0.02:
        mid = (qlo + qhi) / 2.0
        qlo, qhi = mid - 0.01, mid + 0.01
    pad = (qhi - qlo) * 0.15 or 0.01
    return (qlo - pad, qhi + pad)


def _has_any(values: Sequence[Optional[float]]) -> bool:
    return any(value is not None for value in values)


def _surface_item(
    spec: Dict[str, Any],
    block: Optional[Dict[str, Any]],
    columns: Dict[str, List[Optional[float]]],
    trim: Dict[str, Any],
) -> Dict[str, Any]:
    """一张面板的渲染结果 + 缺字段提示（缺的轴写文字，不画 0 线）。"""
    key = spec["key"]
    hints: List[str] = []
    if key == "surface_diff":
        has_diff = any(
            _has_any(columns.get(column) or ())
            for column in ("DIFF_AIL", "DIFF_ELE", "DIFF_RUD")
        )
        has_trim = _has_any(columns.get("TRIM") or ())
        if not has_trim:
            hints.append("该窗口没有配平数据（trimmer 只在关闭「航电增稳 / 教练模式」时有值）")
        if not has_diff and not has_trim:
            return {
                "spec": spec,
                "block": None,
                "geometry": None,
                "empty": "该窗口没有差值 / 配平数据（机型未上报这 4 个字段）",
            }
    else:
        axis_id = key.rsplit("_", 1)[-1]
        label = spec["title"].split(" ", 1)[-1]
        has_surf = _has_any(columns.get(axis_id.upper() + "_SURF") or ())
        has_cmd = _has_any(columns.get(axis_id.upper() + "_CMD") or ())
        if not has_surf and not has_cmd:
            return {
                "spec": spec,
                "block": None,
                "geometry": None,
                "empty": "该窗口没有%s数据（机型未上报舵面 / 指令轴字段）" % label,
            }
        if not has_surf:
            hints.append("该窗口没有%s舵面数据" % label)
        if not has_cmd:
            hints.append("该窗口没有%s指令轴数据" % label)
    if block is not None:
        block = dict(block)
        legend = block["legend"]
        for hint in hints:
            legend += '<span class="lg surface-hint">%s</span>' % _html_escape(hint)
        if key == "surface_diff" and trim.get("n"):
            note = (
                "配平 %s…%s"
                % (_fmt_signed(trim["min"], 3), _fmt_signed(trim["max"], 3))
                + "（轴按 2%–98% 分位显示）"
                + " · 非零 {:,}/{:,}".format(int(trim["nz"]), int(trim["n"]))
            )
            legend += '<span class="lg trim-note">%s</span>' % _html_escape(note)
        block["legend"] = legend
    return {
        "spec": spec,
        "block": block,
        "geometry": block["geometry"] if block is not None else None,
        "empty": "",
    }


def _surface_payload(
    flight: Flight,
    columns: Dict[str, List[Optional[float]]],
    series: Dict[str, Sequence[Optional[float]]],
    times: Sequence[float],
    t0: float,
    t1: float,
    events: Sequence[Dict[str, Any]] = (),
    regions: Sequence[Dict[str, Any]] = (),
    event_legend: Sequence[Dict[str, Any]] = (),
    gap_events: Sequence[Dict[str, Any]] = (),
) -> Dict[str, Any]:
    """渲染舵面页的 4 张图（数据在 ``series`` 里，times 与其它页一致）。"""
    rows, window_text = _surface_window(flight)
    stats: Dict[str, Dict[str, Any]] = {}
    for axis_id, _label, surf_key, stick_key, _color_key in SURFACE_AXES:
        stats[axis_id] = _surface_axis_stats(rows, surf_key, stick_key)
    trim = _surface_trim_stats(rows)
    specs = _surface_panel_specs(_surface_trim_bounds(trim))
    items: List[Dict[str, Any]] = []
    for spec in specs:
        block = _render_chart(
            spec,
            times,
            series,
            t0,
            t1,
            _pid("f%d-%s" % (flight.index, spec["key"])),
            True,
            events=events,
            regions=regions,
            event_legend=event_legend,
            gap_events=gap_events,
        )
        items.append(_surface_item(spec, block, columns, trim))
    return {
        "stats": stats,
        "trim": trim,
        "window": window_text,
        "window_t0": float(rows[0].get("t")) if rows and rows[0].get("t") is not None else t0,
        "window_t1": float(rows[-1].get("t")) if rows and rows[-1].get("t") is not None else t1,
        "rows": len(rows),
        "items": items,
        "panels": [item["geometry"] for item in items if item["geometry"] is not None],
    }


def _build_flight_payload(
    flight: Flight, limits: Optional[SpeedLimits] = None
) -> Dict[str, Any]:
    series = flight.series
    times = series["t"]
    t0, t1 = flight.start_t, flight.end_t
    if t1 - t0 < 0.5:
        t1 = t0 + 0.5

    payload_series: Dict[str, List[Optional[float]]] = {}
    for key, values in series.items():
        payload_series[key] = _round_series(values, _series_digits(key))
    # 舵面页（完整数据时第 9 个内容页）：7 个采集字段只在本架次真有数据时才展开成列；
    # 列名与图例开关 series id 相同，悬停读数直接复用 __FLIGHTLOG__ 里的 series。
    surface_columns = _surface_columns(flight)
    if surface_columns is not None:
        for key, values in surface_columns.items():
            payload_series[key] = _round_series(values, _series_digits(key))

    all_events = _events_dicts(flight)
    # gap（数据中断）不画竖线/不进事件条：曲线断口 + 淡灰竖带 + legend 已经说明；
    # 这里单独拆出来给图表做"自动检测 + gap 事件合并"（老日志没有 gap 事件也能用）。
    gap_events: List[Dict[str, Any]] = [e for e in all_events if e["kind"] == "gap"]
    events = _visible_events([e for e in all_events if e["kind"] != "gap"], t0, t1)
    regions = _invalid_regions(series) + _post_death_regions(flight)
    vne_kmh, vne_source = (None, "")
    if limits is not None:
        vne_kmh, vne_source = limits.vne_for(flight.vehicle)
    annotations = compute_annotations(flight, vne_kmh)
    event_marks: List[Dict[str, Any]] = []
    if flight.death_t is not None:
        event_marks = [
            {"kind": "death", "t": flight.death_t, "label": "DEATH", "note": "数据终止"}
        ]
    # 击落事件（0.5.2）：竖线每页都画（已经在 events 里），图下 legend 每页补一行。
    kill_events: List[Dict[str, Any]] = [
        {"kind": "kill", "t": event.t, "label": "KILL", "target": event.target}
        for event in flight.events
        if event.kind == "kill" and event.t is not None
    ]

    # 每个数据主题渲染一张独立的 SVG（每页一张，都带时间刻度）
    blocks: Dict[str, Dict[str, Any]] = {}
    panels: List[Dict[str, Any]] = []
    default_avg: Optional[Dict[str, Any]] = None
    for spec in _flight_panel_specs():
        chart_id = _pid("f%d-%s" % (flight.index, spec["key"]))
        chart_avg: Optional[Dict[str, Any]] = None
        if spec["key"] == "speed":
            # 默认统计范围 = 整个当前架次（用户可在页面上手动改）
            chart_avg = average_speed(flight.samples, t0, t1)
            default_avg = chart_avg
        chart_marks = event_marks if spec["key"] == "energy" else ()
        block = _render_chart(
            spec, times, series, t0, t1, chart_id, True,
            events=events, regions=regions, avg=chart_avg,
            annotations=annotations.get(spec["key"], ()),
            event_marks=chart_marks,
            event_legend=kill_events,
            gap_events=gap_events,
        )
        if block is None:
            continue
        blocks[spec["key"]] = block
        panels.append(block["geometry"])

    thumb_spec = _thumb_panel_spec()
    thumb = _render_chart(
        thumb_spec,
        times,
        series,
        t0,
        t1,
        _pid("ovf%d-es" % flight.index),
        True,
        events=events,
        regions=regions,
        event_marks=event_marks,
        event_legend=kill_events,
        gap_events=gap_events,
    )
    if thumb is not None:
        panels.append(thumb["geometry"])

    # 舵面页（完整数据时第 9 个内容页）：只有本架次真采集到舵面字段时才准备数据块；
    # 4 张堆叠图的几何一起并入 panels（悬停十字线对整页 4 张图联动）。
    surface: Optional[Dict[str, Any]] = None
    if surface_columns is not None:
        surface = _surface_payload(
            flight,
            surface_columns,
            payload_series,
            times,
            t0,
            t1,
            events=events,
            regions=regions,
            event_legend=kill_events,
            gap_events=gap_events,
        )
        if surface["panels"]:
            panels.extend(surface["panels"])

    player = getattr(flight, "player", None)
    title = "架次 %d · %s · %s – %s" % (
        flight.index,
        flight.vehicle or "未知机型",
        _fmt_number(t0, 1) + "s",
        _fmt_number(flight.end_t, 1) + "s",
    )
    if player:
        title = "架次 %d · 玩家 %s · %s · %s – %s" % (
            flight.index,
            player,
            flight.vehicle or "未知机型",
            _fmt_number(t0, 1) + "s",
            _fmt_number(flight.end_t, 1) + "s",
        )
    return {
        "index": flight.index,
        "title": title,
        "vehicle": flight.vehicle or "未知机型",
        "player": player,
        "reason_label": flight.stats.get("reason_label"),
        "t0": t0,
        "t1": t1,
        "times": payload_series["t"],
        "series": payload_series,
        "panels": panels,
        "blocks": blocks,
        "thumb": thumb,
        "surface": surface,
        "avg_default": default_avg,
        "events": events,
        "badges": _flight_badges(flight),
        "annotations": annotations,
        "event_marks": event_marks,
        "kill_events": kill_events,
        "gap_events": gap_events,
        "vne_kmh": vne_kmh,
        "vne_source": vne_source,
        "death_t": flight.death_t,
        "stats": flight.stats,
    }


def _overview_payload(model: LogModel) -> Optional[Dict[str, Any]]:
    flights = [f for f in model.flights if f.samples]
    if len(flights) < 2:
        return None
    times: List[float] = []
    merged: Dict[str, List[Optional[float]]] = {
        key: [] for key in ("ias", "tas", "mach", "alt", "ralt", "es", "valid", "inflight")
    }
    for flight in flights:
        times.extend(flight.series["t"])
        for key in merged:
            merged[key].extend(flight.series.get(key, []))
    if not times:
        return None
    # 抽稀：总览只需要形状，悬停用抽稀点也够用
    keep: List[int] = []
    if len(times) > MAX_OVERVIEW_POINTS:
        step = len(times) / float(MAX_OVERVIEW_POINTS)
        pos = 0.0
        seen = -1
        while pos < len(times):
            idx = min(len(times) - 1, int(round(pos)))
            if idx != seen:
                keep.append(idx)
                seen = idx
            pos += step
        if not keep or keep[-1] != len(times) - 1:
            keep.append(len(times) - 1)
    else:
        keep = list(range(len(times)))
    times_f = [times[i] for i in keep]
    series_f = {key: [vals[i] for i in keep] for key, vals in merged.items()}
    series_f["t"] = times_f

    t0 = min(times_f)
    t1 = max(times_f)
    if t1 - t0 < 0.5:
        t1 = t0 + 0.5
    all_events = [
        {
            "kind": e.kind,
            "label": EVENT_LABELS.get(e.kind, e.kind),
            "t": e.t,
            "target": e.target,
            **({"gap": float(e.gap)} if e.gap is not None else {}),
        }
        for e in model.events
        if e.t is not None and t0 - 0.05 <= e.t <= t1 + 0.05
    ]
    # gap 事件单独给曲线层做"中断"标注（不画竖线、不进事件条）
    gap_events = [event for event in all_events if event["kind"] == "gap"]
    events = [event for event in all_events if event["kind"] != "gap"]
    vlines: List[Dict[str, Any]] = []
    for flight in flights[1:]:
        vlines.append(
            {
                "t": flight.start_t,
                "label": "架次 %d" % flight.index,
                "color": COLORS["vline"],
            }
        )
    regions = _invalid_regions(series_f)
    for flight in flights:
        regions.extend(_post_death_regions(flight))

    kill_events = [event for event in events if event["kind"] == "kill"]
    kept = _render_all_panels(
        _overview_panel_specs(),
        times_f,
        series_f,
        t0,
        t1,
        _pid("ov"),
        events=events,
        regions=regions,
        vlines=vlines,
        event_legend=kill_events,
        gap_events=gap_events,
        # 这里必须用**抽稀前**的原始时间轴做中断检测
        gap_times=times,
    )
    if not kept:
        return None
    rounded_times = _round_series(times_f, 3)
    return {
        "t0": t0,
        "t1": t1,
        "times": rounded_times,
        "series": {key: _round_series(vals, _series_digits(key)) for key, vals in series_f.items()},
        "panels": [block["geometry"] for _spec, block in kept],
        # 全局总览条带跨架次：给内联 JS 重建用；strip 本身 data-flight="-1"。
        "events": events,
        "html": {
            "blocks": kept,
            "strip": _render_event_strip(
                events, t0, t1, _pid("ev-overview"), flight_index=-1
            ),
            "events": events,
        },
    }


# ---------------------------------------------------------------------------
# 卡片 / 徽标
# ---------------------------------------------------------------------------


def _cards(model: LogModel) -> List[Dict[str, str]]:
    totals = model.summary["totals"]
    counts = model.summary["counts"]
    time = model.summary.get("time") or {}
    span = time.get("span_s") or 0.0
    samples = counts.get("samples") or 0
    rate = (samples - 1) / span if span > 0 and samples > 1 else None

    event_counts = model.summary.get("event_counts") or {}
    ev_bits = []
    for kind, label in (
        ("death", "死亡"),
        ("kill", "击落"),
        ("spawn", "复活"),
        ("vehicle_change", "换机型"),
    ):
        if event_counts.get(kind):
            ev_bits.append("%s %d" % (label, event_counts[kind]))
    if event_counts.get("gap"):
        # 数据中断是录制诊断事件，单独说明；不计入"事件数"
        ev_bits.append("数据中断 %d 处" % event_counts["gap"])
    gameplay_events = sum(
        count for kind, count in event_counts.items() if kind not in ("end", "gap")
    )

    ralt_max: Optional[float] = None
    for flight in model.flights:
        value = (flight.stats.get("ralt") or {}).get("max")
        if value is not None and (ralt_max is None or value > ralt_max):
            ralt_max = value

    replay = (model.meta or {}).get("replay") or {}
    is_replay = bool(replay)

    # ``key`` = 概览卡片的 DOM 钩子（``data-ov``）：显示范围切到「选区」时由内联 JS
    # 用当前架次的原始样本在区间内重算并原地改写；切回「全程」按快照还原。
    cards = [
        {
            "key": "duration",
            "label": "总时长",
            "value": _fmt_number(totals["duration_s"], 1) + " s",
            "sub": "%s 个样本" % samples,
        },
        {
            "key": "rate",
            "label": "采样率",
            "value": (_fmt_number(rate, 1) + " Hz") if rate else "—",
            "sub": ("ACMI 回放 · %s" % (model.meta.get("rate") or "?"))
            if is_replay
            else ("采样 %s" % (model.meta.get("rate") or "?")),
        },
        {
            "key": "ias",
            "label": "最大 IAS",
            "value": _fmt_number(totals["max_ias_kmh"], 0) + " km/h",
            "sub": "TAS %s km/h" % _fmt_number(totals["max_tas_kmh"], 0),
        },
        {
            "key": "mach",
            "label": "最大 Mach",
            "value": _fmt_number(totals["max_mach"], 2),
            "sub": "最大高度 %s m" % _fmt_number(totals["max_alt_m"], 0),
        },
        {
            "key": "alt",
            "label": "最大高度",
            "value": _fmt_number(totals["max_alt_m"], 0) + " m",
            "sub": "雷达 %s m" % _fmt_number(ralt_max, 0),
        },
        {
            "key": "ny",
            "label": "最大过载",
            "value": _fmt_number(totals["max_ny_g"], 2) + " g",
            "sub": "最大滚转 %s°" % _fmt_number(totals["max_bank_deg"], 1),
        },
        {
            "key": "energy",
            "label": "比能量范围",
            "value": "%s – %s m"
            % (
                _fmt_number(totals["energy_min_m"], 0),
                _fmt_number(totals["energy_max_m"], 0),
            ),
            "sub": "空中能量变化 %s m"
            % _fmt_number(totals.get("energy_delta_inflight_m"), 0),
        },
    ]
    if is_replay:
        selected = replay.get("selected_players") or "—"
        cards.append(
            {
                # 玩家数不随区间变化 → 不给 data-ov 钩子（JS 保持原值）
                "key": "players",
                "label": "玩家",
                "value": str(len(replay.get("players") or [])),
                "sub": "回放估算 · %s" % selected,
            }
        )
    else:
        cards.append(
            {
                "key": "events",
                "label": "事件数",
                "value": str(gameplay_events),
                "sub": " · ".join(ev_bits) if ev_bits else "无事件",
            }
        )
    return cards


def _flight_badges(flight: Flight) -> List[Dict[str, str]]:
    """概览页顶部的架次摘要 chips（机型 / 时长 / 样本 / 最大速度 / 能量 …）。

    返回 ``[{key, text}]``：``text`` = Python 侧按**全程**算好的原文（原样渲染）；
    ``key`` 给内联 JS 在「显示范围 = 选区」时按当前架次区间重算并改写
    （见 ``window.__overviewState`` 与 ``updateOverview``）。
    """
    stats = flight.stats
    energy = stats["energy"]

    def badge(key: str, text: str) -> Dict[str, str]:
        return {"key": key, "text": text}

    badges: List[Dict[str, str]] = []
    if getattr(flight, "player", None):
        badges.append(badge("player", "玩家 %s" % flight.player))
    badges.extend(
        [
            badge("vehicle", "机型 %s" % (flight.vehicle or "未知")),
            badge("duration", "时长 %s s" % _fmt_number(stats["duration_s"], 1)),
            badge("samples", "样本 %d" % stats["samples"]),
            badge("ias", "最大 IAS %s km/h" % _fmt_number(stats["ias"]["max"], 0)),
            badge("tas", "最大 TAS %s km/h" % _fmt_number(stats["tas"]["max"], 0)),
            badge("ny", "最大过载 %s g" % _fmt_number(stats["ny"]["abs_max"], 2)),
            badge(
                "es",
                "Es %s – %s m"
                % (
                    _fmt_number(energy["min"], 0),
                    _fmt_number(energy["max"], 0),
                ),
            ),
            badge(
                "energy",
                "能量获得 %s / 损失 %s m"
                % (
                    _fmt_number(energy["gain"], 0),
                    _fmt_number(energy["loss"], 0),
                ),
            ),
            badge(
                "inflight",
                "空中能量变化 %s m" % _fmt_number(energy.get("inflight_delta"), 0),
            ),
        ]
    )
    if stats.get("death_t") is not None:
        badges.append(badge("death", "死亡于 %s s" % _fmt_number(stats["death_t"], 1)))
    return badges


def _html_escape(value: Any) -> str:
    return html.escape("" if value is None else str(value))


# ---------------------------------------------------------------------------
# 页面组装
# ---------------------------------------------------------------------------


def _strip_html(flight_payload: Dict[str, Any], page_key: str) -> str:
    """一页一份事件时间线（id 按 架次+页 唯一；带 data-flight 让 JS 按架次重建）。"""
    strip = _render_event_strip(
        flight_payload["events"],
        flight_payload["t0"],
        flight_payload["t1"],
        _pid("ev-f%d-%s" % (flight_payload["index"], page_key)),
        flight_payload["index"],
    )
    return strip or ""


def _series_bar_html() -> str:
    """每张图表右上角的曲线显示工具条（纯按钮，逻辑全部在内联 JS 里）。

    * ``全部显示``：本页所有曲线可见；
    * ``仅看主线``：恢复面板默认清单（速度页 = 隐藏 Mach，高度页 = 隐藏雷达高度，
      姿态页 = 隐藏 Roll rate，其它页 = 全部可见）；
    * ``重置``：清掉本页 localStorage 记忆，再回到默认清单。

    工具条本身在 ``@media print`` 里隐藏，PDF 只保留当前可见曲线的图例。
    """
    return (
        '<div class="series-bar" role="group" aria-label="曲线显示开关">'
        '<button type="button" class="series-btn" data-series-act="all"'
        ' title="本页所有曲线都显示">全部显示</button>'
        '<button type="button" class="series-btn" data-series-act="main"'
        ' title="恢复默认：只留主线（Mach / Roll rate / 雷达高度 默认隐藏）">仅看主线</button>'
        '<button type="button" class="series-btn" data-series-act="reset"'
        ' title="清除本页记住的显示状态，回到默认清单">重置</button>'
        "</div>"
    )


def _flight_view_html(
    flight_payload: Dict[str, Any],
    page_key: str,
    block: Optional[Dict[str, Any]],
    is_active: bool,
    badges_html: str = "",
) -> str:
    """一页里"某个架次"的可切换内容：事件条 + 图例 + 图。"""
    defaults = ",".join(block.get("default_hidden") or ()) if block else ""
    parts = [
        '<div class="flight-view%s" data-flight="%d" data-default-hidden="%s">'
        % (" active" if is_active else "", flight_payload["index"], html.escape(defaults))
    ]
    if badges_html:
        parts.append(badges_html)
    strip = _strip_html(flight_payload, page_key)
    if strip:
        parts.append('<div class="strip">%s</div>' % strip)
    if block is None:
        parts.append('<div class="empty">该架次没有此项数据</div>')
    else:
        parts.append(
            '<div class="legend-row"><div class="legend" role="group"'
            ' aria-label="曲线显示开关：点按隐藏/显示，双击只看这一条">%s</div>%s</div>'
            % (block["legend"], _series_bar_html())
        )
        parts.append('<div class="chart-wrap">%s</div>' % block["svg"])
        if block.get("ann_legend"):
            parts.append(
                '<div class="ann-legend"><span class="ai-h">批注对照</span>%s</div>'
                % block["ann_legend"]
            )
    parts.append("</div>")
    return "".join(parts)


def _fmt_fixed(value: Any, digits: int) -> str:
    """固定小数位（不做去尾零），保证静态数值和 JS 更新后的格式一致。"""
    if value is None:
        return "—"
    return ("%." + str(digits) + "f") % float(value)


def _fmt_seconds_input(value: float) -> str:
    """秒数输入框的值：最多 3 位小数、去掉尾零（0.342 / 30 / 293.58）。"""
    text = "%.3f" % float(value)
    text = text.rstrip("0").rstrip(".")
    return text or "0"


def _avg_bar_html(flight_payload: Dict[str, Any]) -> str:
    """速度页顶部的"平均速度 + 可手动设置计算范围"控件条。

    静态 HTML 里放的是**默认范围（整个当前架次）**的平均值；内联 JS 加载后
    会用同样的数据重算一遍，并在用户点"应用"时原地更新数值和 SVG 图层。
    """
    avg = flight_payload.get("avg_default") or {}
    t0 = float(flight_payload["t0"])
    t1 = float(flight_payload["t1"])
    flight_index = int(flight_payload["index"])
    channels = (("ias", "IAS", "km/h", 1), ("tas", "TAS", "km/h", 1), ("mach", "Mach", "", 2))
    avg_swatch = _line_swatch(COLORS["avg_speed"], line_style("avg_speed"))
    value_parts: List[str] = []
    for key, label, unit, digits in channels:
        unit_text = (" · " + unit) if unit else ""
        value_parts.append(
            '<div class="avg-val"><span class="avg-k">%s平均 %s%s</span>'
            '<b data-avg-val="%s">%s</b></div>'
            % (avg_swatch, label, unit_text, key, _fmt_fixed(avg.get(key), digits))
        )
    range_start = avg.get("range_start", t0) if avg else t0
    range_end = avg.get("range_end", t1) if avg else t1
    sample_count = avg.get("samples") if avg else None
    if avg:
        meta_text = "范围 %s–%s s · %s 样本 · 底纹 = 统计区间，虚线 = 平均值（回车 = 应用）" % (
            _fmt_fixed(range_start, 1),
            _fmt_fixed(range_end, 1),
            sample_count,
        )
    else:
        meta_text = "该架次没有速度数据"
    disabled = "" if avg else " disabled"
    return (
        '<div class="avgbar" id="%s" data-avg-flight="%d"'
        ' data-avg-t0="%s" data-avg-t1="%s">'
        '<div class="avg-title">平均速度<b>可手动设置计算范围</b></div>'
        '<div class="avg-vals">%s</div>'
        '<div class="avg-ctl">'
        '<label class="avg-range">范围'
        '<input id="%s" class="avg-input" type="number" data-avg-start'
        ' step="0.1" min="%s" max="%s" value="%s" inputmode="decimal"'
        ' aria-label="平均速度统计开始时间（秒）"%s>'
        '<span>s</span><span class="avg-dash">–</span>'
        '<input id="%s" class="avg-input" type="number" data-avg-end'
        ' step="0.1" min="%s" max="%s" value="%s" inputmode="decimal"'
        ' aria-label="平均速度统计结束时间（秒）"%s>'
        "<span>s</span></label>"
        '<button type="button" class="avg-btn" data-avg-apply>应用</button>'
        '<button type="button" class="avg-btn ghost" data-avg-reset>重置</button>'
        "</div>"
        '<div class="avg-meta"><span data-avg-meta>%s</span>'
        '<span class="avg-msg" data-avg-msg role="status" aria-live="polite"></span></div>'
        "</div>"
        % (
            _pid("avgbar-speed"),
            flight_index,
            _fmt_seconds_input(t0),
            _fmt_seconds_input(t1),
            "".join(value_parts),
            _pid("avg-start-speed"),
            _fmt_seconds_input(t0),
            _fmt_seconds_input(t1),
            _fmt_seconds_input(range_start),
            disabled,
            _pid("avg-end-speed"),
            _fmt_seconds_input(t0),
            _fmt_seconds_input(t1),
            _fmt_seconds_input(range_end),
            disabled,
            _html_escape(meta_text),
        )
    )


def _section_open(base_id: str, active: bool = False, page_key: str = "") -> str:
    """拼 ``<section>`` 开标签：页面 id / class 按当前档位区分两套页面。

    * 横版：``class="page" id="page-speed"``（和旧版完全一致）；
    * 竖版：``class="page page-m" id="m-page-speed"`` —— 同一份 HTML 里两版共存，
      屏幕翻页 / 打印各取一套，id 不能撞。
    """
    classes = ["page"]
    if ACTIVE_PROFILE.page_id_prefix:
        classes.append("page-m")
    if active:
        classes.append("active")
    attrs = ' id="%s"' % _page_id(base_id)
    if page_key:
        attrs += ' data-page="%s"' % page_key
    return '<section class="%s"%s>' % (" ".join(classes), attrs)


def _overview_page_html(
    flight_payloads: Sequence[Dict[str, Any]],
    default_index: int,
    cards_html: str,
    warnings_html: str,
    note_html: str = "",
    players_html: str = "",
    integrity_html: str = "",
) -> str:
    views: List[str] = []
    for flight_payload in flight_payloads:
        # data-fb = 架次摘要 chip 的钩子：显示范围 = 选区时 JS 按区间重算
        badges = "".join(
            '<span data-fb="%s">%s</span>'
            % (_html_escape(badge["key"]), _html_escape(badge["text"]))
            for badge in flight_payload["badges"]
        )
        views.append(
            _flight_view_html(
                flight_payload,
                "overview",
                flight_payload["thumb"],
                flight_payload["index"] == default_index,
                badges_html='<div class="badges">%s</div>' % badges,
            )
        )
    return (
        _section_open("page-overview", active=True, page_key="overview")
        + '<div class="page-head"><div class="page-title">概览</div>'
        '<div class="page-sub">汇总指标 + 比能量缩略图；多架次时用右上角切换</div>'
        '<div class="page-right nav-hint">按 ← → 或 PageUp/PageDown 翻页</div></div>'
        '<div class="page-body"><div class="ovwrap">'
        "%s"
        '<div class="cards" data-ov-scope="full">%s</div>'
        "%s"
        "%s"
        "%s"
        '<div class="ovchart">%s</div>'
        "</div></div></section>"
        % (
            note_html,
            cards_html,
            integrity_html,
            players_html,
            warnings_html,
            "".join(views),
        )
    )


def _data_page_html(spec: Dict[str, Any], views_html: str) -> str:
    key = spec["key"]
    units = []
    if spec.get("left_unit"):
        units.append("左轴 %s" % spec["left_unit"])
    if spec.get("right_unit"):
        units.append("右轴 %s" % spec["right_unit"])
    units.append("时间轴 秒 (s)")
    return (
        _section_open("page-%s" % key, page_key=key)
        + '<div class="page-head"><div class="page-title">%s</div>'
        '<div class="page-sub">%s</div>'
        '<div class="page-right">%s</div></div>'
        '<div class="page-body single">%s</div>'
        "</section>"
        % (
            _html_escape(spec["title"]),
            _html_escape(spec.get("subtitle") or ""),
            _html_escape(" · ".join(units)),
            views_html,
        )
    )


def _speed_page_html(
    spec: Dict[str, Any], views_html: str, default_payload: Dict[str, Any]
) -> str:
    """速度页：顶部多一条"平均速度 / 手动范围"控件条，其余与普通数据页一致。"""
    key = spec["key"]
    units = []
    if spec.get("left_unit"):
        units.append("左轴 %s" % spec["left_unit"])
    if spec.get("right_unit"):
        units.append("右轴 %s" % spec["right_unit"])
    units.append("时间轴 秒 (s)")
    return (
        _section_open("page-%s" % key, page_key=key)
        + '<div class="page-head"><div class="page-title">%s</div>'
        '<div class="page-sub">%s</div>'
        '<div class="page-right">%s</div></div>'
        '<div class="page-body speed-body">%s'
        '<div class="speed-views">%s</div>'
        "</div></section>"
        % (
            _html_escape(spec["title"]),
            _html_escape(spec.get("subtitle") or ""),
            _html_escape(" · ".join(units)),
            _avg_bar_html(default_payload),
            views_html,
        )
    )



def _global_page_html(overview: Dict[str, Any]) -> str:
    items: List[str] = []
    for spec, block in overview["html"]["blocks"]:
        units = []
        if block.get("left_unit"):
            units.append("左轴 %s" % block["left_unit"])
        if block.get("right_unit"):
            units.append("右轴 %s" % block["right_unit"])
        items.append(
            '<div class="stack-item">'
            '<div class="chart-label">%s<span>%s</span></div>'
            '<div class="legend-row"><div class="legend" role="group"'
            ' aria-label="曲线显示开关：点按隐藏/显示，双击只看这一条">%s</div>%s</div>'
            '<div class="chart-wrap">%s</div>'
            "</div>"
            % (
                _html_escape(spec["title"]),
                _html_escape(" · ".join(units)),
                block["legend"],
                _series_bar_html(),
                block["svg"],
            )
        )
    strip = overview["html"].get("strip")
    return (
        _section_open("page-global", page_key="global")
        + '<div class="page-head"><div class="page-title">全局总览</div>'
        '<div class="page-sub">全部架次拼在同一条时间轴上，竖虚线为架次边界</div>'
        '<div class="page-right">时间轴 秒 (s)</div></div>'
        '<div class="page-body"><div class="stackwrap">'
        "%s%s"
        "</div></div></section>"
        % (
            ('<div class="strip">%s</div>' % strip) if strip else "",
            "".join(items),
        )
    )


def _surface_meta_html(surface: Dict[str, Any], flight_index: int = 0) -> str:
    """舵面页顶部信息条：窗口 / 样本 / 三轴相关 r / 对齐 1 采样 p90 / 量化台阶数。

    这里的数值是 **Python 侧按全程（默认统计窗口）算好的**；显示范围切到「选区」后
    由内联 JS :func:`window.__brushStats` 用全速率原始样本按区间重算并原地改写
    ``[data-sm-*]`` 里的读数；切回「全程」时按快照还原（两份状态由 ``brush.scope`` 驱动）。
    """
    stats = surface.get("stats") or {}
    window_text = surface.get("window") or "—"
    chips: List[str] = [
        '<span class="sm-chip"><b>窗口</b>'
        '<span data-sm-window>%s</span></span>' % _html_escape(window_text),
        '<span class="sm-chip"><b>样本</b>'
        '<span data-sm-samples>{:,}</span></span>'.format(int(surface.get("rows") or 0)),
    ]
    for axis_id, label, _surf_key, _stick_key, color_key in SURFACE_AXES:
        item = stats.get(axis_id) or {}
        corr = item.get("corr")
        max_diff = item.get("max_abs_diff")
        p90 = item.get("aligned_p90")
        # 信息条只放紧凑读数；「最大残差」等完整口径进 title（鼠标悬停可看）。
        detail = "%s：相关 %s · 最大残差 %s%% · 对齐 1 采样后 p90 %s%% · 量化台阶 %s" % (
            label,
            "—" if corr is None else "%.4f" % corr,
            "—" if max_diff is None else "%.2f" % max_diff,
            "—" if p90 is None else "%.2f" % p90,
            item.get("steps", "—") if item.get("n") else "—",
        )
        chips.append(
            '<span class="sm-chip sm-ax" title="%s"><i style="background:%s"></i>'
            '<b>r %s</b><span data-sm-r="%s">%s</span></span>'
            % (_html_escape(detail), COLORS[color_key], _html_escape(label),
               _html_escape(axis_id),
               "—" if corr is None else "%.4f" % corr)
        )
    p90_bits: List[str] = []
    step_bits: List[str] = []
    for axis_id, _label, _surf_key, _stick_key, _color_key in SURFACE_AXES:
        item = stats.get(axis_id) or {}
        p90 = item.get("aligned_p90")
        p90_bits.append("—" if p90 is None else "%.2f" % p90)
        step_bits.append(str(item.get("steps", "—")) if item.get("n") else "—")
    chips.append(
        '<span class="sm-chip"><b>对齐 1 采样 p90</b>'
        '<span data-sm-p90>%s</span> %%</span>' % " / ".join(p90_bits)
    )
    chips.append(
        '<span class="sm-chip"><b>量化台阶</b>'
        '<span data-sm-steps>%s</span></span>' % " / ".join(step_bits)
    )
    chips.append(
        '<span class="sm-chip sm-scope" data-sm-scope title="统计范围：跟随页眉「显示：全程 / '
        '显示：选区」——选区 = 当前框选区间内重算">全程</span>'
    )
    return '<div class="surface-meta" data-surface-flight="%d">%s</div>' % (
        int(flight_index),
        "".join(chips),
    )


def _surface_panel_html(item: Dict[str, Any]) -> str:
    """一张堆叠面板：图号小标题 + 图例（series toggle）+ 图，或「该窗口没有…数据」。"""
    spec = item["spec"]
    units: List[str] = []
    if spec.get("left_unit"):
        units.append("左轴 %s" % spec["left_unit"])
    if spec.get("right_unit"):
        units.append("右轴 %s" % spec["right_unit"])
    parts = [
        '<div class="stack-item">',
        '<div class="chart-label">%s<span>%s</span></div>'
        % (_html_escape(spec["title"]), _html_escape(" · ".join(units))),
    ]
    block = item.get("block")
    if block is not None:
        parts.append(
            '<div class="legend-row"><div class="legend" role="group"'
            ' aria-label="曲线显示开关：点按隐藏/显示，双击只看这一条">%s</div>%s</div>'
            % (block["legend"], _series_bar_html())
        )
        parts.append('<div class="chart-wrap">%s</div>' % block["svg"])
    else:
        parts.append(
            '<div class="surface-empty">%s</div>'
            % _html_escape(item.get("empty") or "该窗口没有数据")
        )
    parts.append("</div>")
    return "".join(parts)


def _surface_notes_html() -> str:
    """舵面页底部一行注释（1% 量化 / 采样滞后 / trimmer 前提 / A-10 分裂副翼）。"""
    bits = [
        "舵面按 1% 量化（阶梯）；指令轴 = 配平 + 增稳后的最终指令"
        "（同源、粗细两版，不是「玩家输入 vs 飞机响应」）",
        "指令轴滞后约 1 采样（≈24 ms）——9D 差值尖峰是采样滞后，不是操纵差动",
        "trimmer 只在关闭「航电增稳 / 教练模式」时有值；恒 0 = 这局没有配平在生效",
        "A-10 系列分裂副翼（deceleron）会让 airbrake% 跟随副翼，舵面数据需单独看",
    ]
    return '<div class="surface-note">%s</div>' % _html_escape(" · ".join(bits))


def _surface_view_html(
    flight_payload: Dict[str, Any],
    is_active: bool,
    item_range: Optional[Tuple[int, int]] = None,
    show_meta: bool = True,
    show_notes: bool = True,
) -> str:
    """一页里"某个架次"的舵面内容：事件条 + 信息条 + 4 张堆叠图 + 页脚注释。

    竖版把 4 张图拆成 2 页（每页 2 张）：``item_range`` 指定本页取哪几张；
    页脚注释只在最后一页输出，信息条每页都带（拆页后单独看也说得通）。
    """
    surface = flight_payload.get("surface")
    parts = [
        '<div class="flight-view%s" data-flight="%d" data-default-hidden="">'
        % (" active" if is_active else "", flight_payload["index"])
    ]
    if surface is None:
        parts.append(
            '<div class="empty">该架次没有舵面字段（0.5.10 之前录制，'
            "或 ACMI 回放不含这 7 个字段）</div>"
        )
    else:
        strip = _strip_html(flight_payload, "surface")
        if strip:
            parts.append('<div class="strip">%s</div>' % strip)
        if show_meta:
            parts.append(
                _surface_meta_html(surface, int(flight_payload.get("index") or 0))
            )
        parts.append('<div class="surface-stack">')
        items = surface["items"]
        if item_range is not None:
            items = items[item_range[0]:item_range[1]]
        for item in items:
            parts.append(_surface_panel_html(item))
        parts.append("</div>")
        if show_notes:
            parts.append(_surface_notes_html())
    parts.append("</div>")
    return "".join(parts)


def _surface_page_html(
    flight_payloads: Sequence[Dict[str, Any]], default_index: int
) -> List[str]:
    """舵面 / 配平 / 指令轴页（姿态页之后、全局总览之前；完整数据时第 9 个内容页）。

    每页放几张图由档位决定：横版 ``surface_split=(4,)`` = 一页 4 张（和旧版一致）；
    竖版 ``(2, 2)`` = 拆成 2 页（① 副翼+升降 ② 方向+差值+配平），页数 / 页码 /
    PDF 进度全部由实际页数推导。
    """
    split = ACTIVE_PROFILE.surface_split or (len(SURFACE_AXES) + 1,)
    if len(split) <= 1:
        ranges: List[Optional[Tuple[int, int]]] = [None]
    else:
        ranges = []
        start = 0
        for size in split:
            ranges.append((start, start + int(size)))
            start += int(size)
    pages: List[str] = []
    for page_index, item_range in enumerate(ranges):
        views = [
            _surface_view_html(
                flight_payload,
                flight_payload["index"] == default_index,
                item_range=item_range,
                show_notes=(page_index == len(ranges) - 1),
            )
            for flight_payload in flight_payloads
        ]
        if len(ranges) > 1:
            title = "舵面 / 配平 / 指令轴（%d/%d）" % (page_index + 1, len(ranges))
            subtitle = "本页 2 张图：舵面实际偏转（1% 量化阶梯）与指令轴×100 同源对比"
            if page_index == 0:
                subtitle = "本页 2 张图：副翼 / 升降舵的舵面（1% 量化阶梯）与指令轴×100 对比"
            else:
                subtitle = "本页 2 张图：方向舵 + 三轴差值 / 配平（9D 右轴按分位显示）"
        else:
            title = "舵面 / 配平 / 指令轴"
            subtitle = (
                "舵面实际偏转（1% 量化阶梯）与指令轴×100"
                "（配平 + 增稳后的最终指令）同源对比；9D = 三轴差值 + 配平"
            )
        head = (
            '<div class="page-head"><div class="page-title">%s</div>'
            '<div class="page-sub">%s</div>'
            '<div class="page-right">左轴 %% · 9D 右轴 配平</div></div>'
            % (_html_escape(title), _html_escape(subtitle))
        )
        base_id = "page-surface" if page_index == 0 else "page-surface-%d" % (page_index + 1)
        page_key = "surface" if page_index == 0 else "surface-%d" % (page_index + 1)
        pages.append(
            "".join(
                [
                    _section_open(base_id, page_key=page_key),
                    head,
                    '<div class="page-body surface-body"><div class="surface-views">',
                    "".join(views),
                    "</div></div></section>",
                ]
            )
        )
    return pages


def _flight_label(flight_payload: Dict[str, Any]) -> str:
    """架次选择器上的短标签：多玩家时带玩家名。"""
    player = flight_payload.get("player")
    vehicle = _html_escape(flight_payload["vehicle"])
    if player:
        return "%s · %s" % (_html_escape(player), vehicle)
    return vehicle


def _flight_selector_html(
    flight_payloads: Sequence[Dict[str, Any]], default_index: int
) -> str:
    """架次选择器：<=6 架次用分段按钮，更多用下拉框（避免页眉被撑爆）。"""
    if len(flight_payloads) < 2:
        return ""
    if len(flight_payloads) <= 6:
        buttons: List[str] = []
        for flight_payload in flight_payloads:
            active = " active" if flight_payload["index"] == default_index else ""
            buttons.append(
                '<button type="button" class="fbtn%s" data-flight-btn="%d" title="%s">'
                "架次 %d · %s</button>"
                % (
                    active,
                    flight_payload["index"],
                    _html_escape(flight_payload["title"]),
                    flight_payload["index"],
                    _flight_label(flight_payload),
                )
            )
        return '<div class="flights"><span class="flabel">架次</span>%s</div>' % "".join(buttons)
    options: List[str] = []
    for flight_payload in flight_payloads:
        selected = " selected" if flight_payload["index"] == default_index else ""
        options.append(
            '<option value="%d"%s>架次 %d · %s</option>'
            % (
                flight_payload["index"],
                selected,
                flight_payload["index"],
                _flight_label(flight_payload),
            )
        )
    return (
        '<div class="flights"><label class="flabel" for="flight-select">架次</label>'
        '<select id="flight-select" class="fselect">%s</select></div>' % "".join(options)
    )


def _player_switch_html(player_names: Sequence[str], default_player: Optional[str]) -> str:
    """页眉的玩家切换按钮（只有多玩家回放才会出现）。"""
    if len(player_names) < 2:
        return ""
    buttons: List[str] = []
    for name in player_names:
        active = " active" if name == default_player else ""
        buttons.append(
            '<button type="button" class="fbtn%s" data-player-btn="%s" title="跳到该玩家的架次">'
            "%s</button>" % (active, _html_escape(name), _html_escape(name))
        )
    return (
        '<div class="players-bar" id="player-bar"><span class="flabel">玩家</span>%s</div>'
        % "".join(buttons)
    )


def _players_strip_html(players: Sequence[Dict[str, Any]], flight_counts: Dict[str, int]) -> str:
    """概览页的玩家摘要条（玩家 / 机型 / 阵营 / 架次 / 时长）。"""
    if not players:
        return ""
    items: List[str] = []
    for player in players:
        name = player.get("name") or "—"
        vehicles = player.get("vehicles") or []
        vehicle_text = " / ".join(vehicles[:2]) if vehicles else "未知机型"
        if len(vehicles) > 2:
            vehicle_text += " 等"
        duration = player.get("duration_s")
        bits = [
            "机型 %s" % vehicle_text,
            "阵营 %s" % (player.get("coalition_label") or "未知"),
            "架次 %d" % flight_counts.get(name, 0),
            "时长 %s s" % _fmt_number(duration, 0),
            "样本 %s" % player.get("updates", 0),
        ]
        items.append(
            '<span class="pchip"><b>%s</b>%s</span>'
            % (_html_escape(name), _html_escape(" · ".join(bits)))
        )
    return '<div class="players-strip">%s</div>' % "".join(items)


def _replay_note_html(replay: Dict[str, Any]) -> str:
    """概览页顶部的「回放估算数据」声明条。"""
    if not replay:
        return ""
    bits = ["回放估算数据（IAS = EAS 近似，非座舱遥测）"]
    header = replay.get("header") or {}
    source_bits = []
    if replay.get("wrpl_file"):
        source_bits.append("源文件 %s" % replay["wrpl_file"])
    if header.get("title"):
        source_bits.append(str(header["title"]))
    if replay.get("samples"):
        source_bits.append("%s 个样本" % replay["samples"])
    if replay.get("duration_s") is not None:
        source_bits.append("时长 %s s" % _fmt_number(replay.get("duration_s"), 1))
    if source_bits:
        bits.append(" · ".join(source_bits))
    bits.append("姿态 / 过载 / AOA 由回放位置反演，速度与高度为估算值")
    return '<div class="replay-note"><b>%s</b>%s</div>' % (
        _html_escape(bits[0]),
        _html_escape(" · " + " · ".join(bits[1:])),
    )


def _blueprint_chrome_meta(model: LogModel) -> Dict[str, str]:
    """蓝图标题栏/图号用的元数据（项目 / 机型 / 日期 / REV）。"""
    meta = model.meta or {}
    generated = str((model.summary or {}).get("generated_utc") or "")
    log_utc = str(meta.get("utc") or "")
    date = (log_utc or generated or "")[:10] or "—"
    vehicle = str(meta.get("vehicle") or "")
    if not vehicle and model.flights:
        vehicle = model.flights[0].vehicle or ""
    stem = os.path.splitext(os.path.basename(model.path))[0]
    tokens = re.split(r"[-_]", stem)
    drawing = "LOG"
    for token in tokens:
        if re.fullmatch(r"\d{6}", token):
            drawing = token
            break
    return {
        "project": "WTHUD FLIGHT LOG",
        "vehicle": vehicle or "—",
        "date": date,
        "rev": "C",
        "dwg": "WT-FL-%s" % drawing,
    }


def _blueprint_chrome_html(page_no: int, page_total: int,
                           bp: Dict[str, str]) -> str:
    """每页的图框元素：坐标纸网格 + 注册标记 + 页脚 SHEET + 右下角标题栏。

    页脚输出两个 span，由打印 CSS 切换（两份 DOM 完全一致，A/B 两条 PDF 路径共用）：

    * ``.bp-sheet``：屏幕态 ``SHEET n/N`` —— 和屏幕 N 页翻页一致；
    * ``.bp-sheet-print``：打印 / PDF 态 ``SHEET (n+1)/(N+1)`` —— PDF 第 1 页是封面，
      所以第 n 个内容页 = PDF 第 n+1 页、总页数 = page_total + 1（N+1）。
    """
    return (
        '<div class="bp-chrome" aria-hidden="true">'
        '<div class="bp-grid"></div>'
        '<i class="bp-reg tl"></i><i class="bp-reg tr"></i>'
        '<i class="bp-reg bl"></i><i class="bp-reg br"></i>'
        '<div class="bp-foot">'
        '<span class="bp-sheet">%s</span>'
        '<span class="bp-sheet-print">%s</span>'
        '<span class="bp-tb">'
        "<span><em>PROJECT</em><b>%s</b></span>"
        "<span><em>ACFT</em><b>%s</b></span>"
        "<span><em>DATE</em><b>%s</b></span>"
        "<span><em>DWG NO.</em><b>%s</b></span>"
        "<span><em>REV</em><b>%s</b></span>"
        "</span></div></div>"
        % (
            _html_escape("SHEET %02d/%02d" % (page_no, page_total)),
            _html_escape("SHEET %02d/%02d" % (page_no + 1, page_total + 1)),
            _html_escape(bp["project"]),
            _html_escape(bp["vehicle"]),
            _html_escape(bp["date"]),
            _html_escape(bp["dwg"]),
            _html_escape(bp["rev"]),
        )
    )


def _inject_page_chrome(page: str, chrome: str) -> str:
    """把 chrome 插到 ``<section ...>`` 开标签之后（页面内容保持原样）。"""
    end = page.find(">")
    if end < 0:
        return page
    return page[: end + 1] + chrome + page[end + 1 :]


def _inject_page_no(page: str, page_no: int) -> str:
    """给 ``<section ...>`` 开标签补 ``data-page-no`` / ``data-fig``（1 起）。

    内联 JS 用 ``data-page-no`` 拼 localStorage 键（``wtflightlog:<文件>:p<页号>``），
    因此各页的曲线显示状态互不影响；DOM 顺序变了也不会串页。

    ``data-fig`` 是**图号**（``FIG. 09``）：屏幕翻页时其它页是 ``display:none``，
    CSS ``counter`` 在 Chrome 里不会给不渲染的元素计数（以前的屏幕图号永远是
    FIG. 01，只有打印/PDF 正常）。这里由 Python 按真实页序写死，屏幕与打印一致。
    """
    end = page.find(">")
    if end < 0:
        return page
    attrs = ' data-page-no="%d" data-fig="%02d" data-fig-n="%d"' % (
        page_no,
        page_no,
        page_no,
    )
    page = page[:end] + attrs + page[end:]
    # 图号伪元素（``.page-title::before``）只能读到**自己元素**的属性，
    # 所以把 data-fig 也挂到页标题上（attr() 不继承）。
    return page.replace(
        '<div class="page-title">',
        '<div class="page-title" data-fig="%02d" data-fig-n="%d">'
        % (page_no, page_no),
        1,
    )


def _build_payload(
    model: LogModel,
    limits: Optional[SpeedLimits] = None,
    profile: Optional[Any] = None,
) -> Dict[str, Any]:
    """渲染一个档位的完整 payload（页面 / 复盘卡 / 封面 / 内联数据）。

    ``render_report`` 对 ``desktop`` / ``mobile`` 各调用一次；函数开头会
    :func:`_apply_profile`，之后所有图表 / 页面构造函数读到的都是该档位几何。
    """
    active = _apply_profile(profile)
    flight_payloads: List[Dict[str, Any]] = [
        _build_flight_payload(flight, limits) for flight in model.flights
    ]
    default_index = flight_payloads[0]["index"] if flight_payloads else 1

    # 回放相关：玩家切换、概览声明条、玩家摘要条
    replay = (model.meta or {}).get("replay") or {}
    player_names: List[str] = []
    flight_counts: Dict[str, int] = {}
    for flight_payload in flight_payloads:
        player = flight_payload.get("player")
        if not player:
            continue
        if player not in player_names:
            player_names.append(player)
        flight_counts[player] = flight_counts.get(player, 0) + 1
    multi_player = len(player_names) > 1
    default_player = flight_payloads[0].get("player") if flight_payloads else None
    note_html = _replay_note_html(replay) if replay else ""
    players_html = ""
    if replay and player_names:
        players_html = _players_strip_html(replay.get("players") or [], flight_counts)
    player_switch = _player_switch_html(player_names, default_player)
    players_data = [
        {
            "name": name,
            "flight": next(
                (fp["index"] for fp in flight_payloads if fp.get("player") == name),
                default_index,
            ),
        }
        for name in player_names
    ]

    cards_html = "".join(
        '<div class="card"%s><div class="k">%s</div>'
        '<b data-ov-value>%s</b><span data-ov-sub>%s</span></div>'
        % (
            # data-ov = 概览 KPI 钩子：显示范围切「选区」时 JS 按区间重算
            (' data-ov="%s"' % _html_escape(card["key"]))
            if card.get("key") and card["key"] != "players"
            else "",
            _html_escape(card["label"]),
            _html_escape(card["value"]),
            _html_escape(card["sub"]),
        )
        for card in _cards(model)
    )

    warnings = model.warnings or []
    warnings_html = ""
    if warnings:
        items = "".join("<li>%s</li>" % _html_escape(w) for w in warnings)
        warnings_html = '<div class="warn"><b>解析提示</b><ul>%s</ul></div>' % items

    pages: List[str] = [
        _overview_page_html(
            flight_payloads,
            default_index,
            cards_html,
            warnings_html,
            note_html=note_html,
            players_html=players_html,
            integrity_html=_integrity_html(model),
        )
    ]
    for spec in _flight_panel_specs():
        views: List[str] = []
        any_data = False
        for flight_payload in flight_payloads:
            block = flight_payload["blocks"].get(spec["key"])
            if block is not None:
                any_data = True
            views.append(
                _flight_view_html(
                    flight_payload,
                    spec["key"],
                    block,
                    flight_payload["index"] == default_index,
                )
            )
        if not any_data:
            continue
        if spec["key"] == "speed":
            pages.append(_speed_page_html(spec, "".join(views), flight_payloads[0]))
        else:
            pages.append(_data_page_html(spec, "".join(views)))

    # 舵面 / 配平 / 指令轴（姿态页之后、全局总览之前）：任意架次采集到 7 字段才加一页；
    # schema<2 / ACMI 回放等全缺时保持原来的 9 页（页码/页脚/PDF 总页数全部由
    # len(pages) 推导，见下面 chrome 注入与 _build_payload 返回值）。
    if any(flight_payload.get("surface") for flight_payload in flight_payloads):
        pages.extend(_surface_page_html(flight_payloads, default_index))

    overview = _overview_payload(model)
    # 多玩家时不拼"全局总览"：不同玩家的时间轴互相重叠，拼在一起没有意义
    if overview is not None and not multi_player:
        pages.append(_global_page_html(overview))

    # 每页写死页号（1 起）：曲线显示状态按页存 localStorage，翻页/打印都不串。
    pages = [_inject_page_no(page, index + 1) for index, page in enumerate(pages)]

    # A 工程蓝图：每页注入图框 / 图号 / 页脚（屏幕 SHEET n/N、打印/PDF SHEET (n+1)/(N+1)，
    # / 右下角标题栏
    blueprint_meta: Optional[Dict[str, str]] = None
    if ACTIVE_THEME.key == "blueprint" and pages:
        blueprint_meta = _blueprint_chrome_meta(model)
        total = len(pages)
        pages = [
            _inject_page_chrome(
                page, _blueprint_chrome_html(index + 1, total, blueprint_meta)
            )
            for index, page in enumerate(pages)
        ]

    limits_info = None
    if limits is not None:
        limits_info = {
            "manual": limits.manual,
            "hud_dir": limits.hud_dir,
            "global_vne_kmh": limits.global_vne_kmh,
            "by_vehicle": len(limits.by_vehicle),
            "notes": list(limits.notes),
        }

    payload_flights = [
        {
            "index": flight_payload["index"],
            "title": flight_payload["title"],
            "player": flight_payload.get("player"),
            "t0": flight_payload["t0"],
            "t1": flight_payload["t1"],
            "times": flight_payload["times"],
            "series": flight_payload["series"],
            "panels": flight_payload["panels"],
        }
        for flight_payload in flight_payloads
    ]

    overview_data = None
    if overview is not None and not multi_player:
        overview_data = {key: value for key, value in overview.items() if key != "html"}

    title_prefix = "回放分析" if replay else "飞行日志分析"
    vne_items: List[Dict[str, Any]] = []
    for flight_payload in flight_payloads:
        if flight_payload.get("vne_kmh") is None:
            continue
        item = {
            "vehicle": flight_payload["vehicle"],
            "vne": flight_payload["vne_kmh"],
            "source": flight_payload.get("vne_source") or "",
        }
        if item not in vne_items:
            vne_items.append(item)
    player = limits.player_name if limits is not None else ""
    debrief_html = _debrief_host_html(
        model, flight_payloads, blueprint_meta, player_name=player, profile=active,
    )
    # PDF 第 1 页封面：复用 PNG 复盘卡（annotated + clean 两份），屏幕隐藏、只打印。
    # 封面是 PDF 第 1 页：页脚统一编号 SHEET 01/<PDF 总页数>（内容页从 02/(N+1) 起）。
    cover_html = _pdf_cover_html(
        model, flight_payloads, blueprint_meta, player_name=player,
        pdf_total=len(pages) + 1, profile=active,
    )
    pdf_page_count = len(pages) + (1 if cover_html else 0)
    return {
        "profile": active.key,
        "title": "%s · %s" % (title_prefix, os.path.basename(model.path)),
        "file": os.path.basename(model.path),
        "meta": model.meta,
        "cards": _cards(model),
        "warnings": warnings,
        "overview": overview_data,
        "flights": payload_flights,
        "players": players_data,
        "limits": limits_info,
        "vne": vne_items,
        "blueprint": blueprint_meta,
        # 两版合并内联数据用：原始 flight payload / overview payload（含 panels 几何）
        "raw_flights": flight_payloads,
        "raw_overview": overview,
        "html": {
            "pages": pages,
            "page_count": len(pages),
            "pdf_page_count": pdf_page_count,
            "flight_selector": _flight_selector_html(flight_payloads, default_index),
            "player_switch": player_switch,
            "debrief": debrief_html,
            "cover": cover_html,
        },
    }


# ---------------------------------------------------------------------------
# PNG 单张复盘卡（C 档案袋风格）：生成报告时用 Python 画成内嵌 SVG
# ---------------------------------------------------------------------------


def _card_polyline(
    times: Sequence[float],
    values: Sequence[Optional[float]],
    xf: Any,
    yf: Any,
    limit: int = 460,
) -> str:
    """复盘卡曲线：分段三次贝塞尔（同报告页，不再画折线），抽稀到 ``limit`` 点以内。"""
    out: List[str] = []
    for segment in _iter_segments(times, values):
        segment = _decimate(segment, limit)
        if len(segment) == 1:
            x, y = xf(segment[0][0]), yf(segment[0][1])
            if y is not None:
                out.append("M%.1f,%.1f L%.1f,%.1f" % (x, y, x + 0.1, y))
            continue
        points: List[Tuple[float, float]] = []
        for t, v in segment:
            y = yf(v)
            if y is None:
                continue
            points.append((xf(t), y))
        if points:
            out.append(_bezier_path(points))
    return "".join(out)


def _card_axis(values: Sequence[Optional[float]], target: int = 4,
               pad: float = 0.0) -> Tuple[float, float, List[float]]:
    """给复盘卡算一条轴：返回 ``(lo, hi, ticks)``。"""
    clean = [float(v) for v in values if v is not None]
    if not clean:
        return 0.0, 1.0, [0.0, 1.0]
    lo, hi, _step, ticks = _nice_ticks(min(clean), max(clean), target=target)
    if hi - lo < 1e-9:
        hi = lo + 1.0
        ticks = [lo, hi]
    return lo, hi, ticks


def _debrief_card_svg(
    model: LogModel,
    flight_payload: Dict[str, Any],
    clean: bool,
    meta: Dict[str, str],
    suffix: str = "",
    sheet_text: str = "SHEET 01/01",
    profile: Optional[Any] = None,
) -> str:
    """按档位画复盘卡：横版 3200×1800 / 竖版 1200×1600。"""
    active = get_profile(profile) if not isinstance(profile, PageProfile) else profile
    if active.key == "mobile":
        return _debrief_card_svg_mobile(
            model, flight_payload, clean, meta, suffix=suffix,
            sheet_text=sheet_text, profile=active,
        )
    return _debrief_card_svg_desktop(
        model, flight_payload, clean, meta, suffix=suffix,
        sheet_text=sheet_text, profile=active,
    )


def _debrief_card_svg_desktop(
    model: LogModel,
    flight_payload: Dict[str, Any],
    clean: bool,
    meta: Dict[str, str],
    suffix: str = "",
    sheet_text: str = "SHEET 01/01",
    profile: Optional[Any] = None,
) -> str:
    """一张 16:9 复盘卡（C 档案袋风格）：纸底 + 印章 + 关键数据 + 标注图 + 打字机注。

    版式设计坐标系仍是 1600×1000（旧版卡的全部坐标不动），整块内容按
    ``min(card_w/1600, card_h/1000)`` 等比缩放居中到 ``card_w × card_h``
    （横版 = 1.8× → 2880×1800），所以 3200×1800 的 PNG 仍是矢量清晰。

    ``clean=True`` 时去掉所有手绘圈 / 编号 / 分析员注记（保留曲线、坐标、事件线）。

    ``suffix`` 追加到 SVG 的 ``id`` 与内部 ``<pattern>`` 的 id 上（默认空 = 现有
    PNG 复盘卡导出用的 ``debrief-svg-annotated`` / ``debrief-svg-clean`` 保持不变）；
    PDF 封面用 ``suffix="-cover"`` 复用同一份画法，避免和 ``#debrief-src`` 里的
    两份卡在同一个文档里撞 id。

    ``sheet_text`` 是卡右上角的图号 / 页码文字：PNG 单张卡保持 ``SHEET 01/01``
    （默认值，单张卡不是 PDF 页）；只有 PDF 封面（第 1 页 / 共 N 页）传
    ``SHEET 01/N`` 覆盖（N = PDF 总页数 = 封面 + 内容页）。
    """
    times = [float(t) for t in (flight_payload.get("times") or []) if t is not None]
    series = flight_payload.get("series") or {}
    if not times:
        times = [0.0, 1.0]
    t0 = float(flight_payload.get("t0") or times[0])
    t1 = float(flight_payload.get("t1") or times[-1])
    if t1 <= t0:
        t1 = t0 + 1.0
    stats = flight_payload.get("stats") or {}
    vehicle = flight_payload.get("vehicle") or meta.get("vehicle") or "未知机型"
    duration = (t1 - t0)
    samples = len(flight_payload.get("times") or [])
    death_t = flight_payload.get("death_t")
    annotations = flight_payload.get("annotations") or {}
    flat: List[Dict[str, Any]] = []
    for page in ("speed", "altitude", "energy", "aoa_ny"):
        for annotation in annotations.get(page) or []:
            flat.append(annotation)
    flat.sort(key=lambda item: float(item["t"]))

    # ---------- 画布与纸张 ----------
    #：设计坐标系 1600×1000（旧版所有坐标不动）；外层画布 = 档位卡尺寸（横版 3200×1800）。
    W, H = 1600, 1000
    active = profile if isinstance(profile, PageProfile) else get_profile(profile)
    CW, CH = active.card_w, active.card_h
    scale = min(CW / float(W), CH / float(H))
    tx = (CW - W * scale) / 2.0
    ty = (CH - H * scale) / 2.0
    parts: List[str] = []
    svg_id = ("debrief-svg-clean" if clean else "debrief-svg-annotated") + suffix
    tag = ("a" if clean else "b") + suffix
    parts.append(
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d"'
        ' id="%s" class="debrief-svg" role="img" aria-label="%s">'
        % (CW, CH, CW, CH, svg_id,
           html.escape("飞行复盘卡（无批注）" if clean else "飞行复盘卡（带批注）"))
    )
    parts.append('<rect width="%d" height="%d" fill="#C9B28A"/>' % (CW, CH))
    parts.append('<g transform="translate(%.1f %.1f) scale(%.4f)">' % (tx, ty, scale))
    parts.append(
        '<defs>'
        '<pattern id="pcard-lines-%s" width="7" height="7" patternUnits="userSpaceOnUse">'
        '<rect width="7" height="7" fill="#C9B28A"/>'
        '<path d="M0,0 L7,0 M0,3 L7,3" stroke="#B79E74" stroke-width="0.7" opacity="0.5"/>'
        "</pattern>"
        '<pattern id="pcard-paper-%s" width="4" height="4" patternUnits="userSpaceOnUse">'
        '<rect width="4" height="4" fill="#F2EBD8"/>'
        '<path d="M0,0 L4,0" stroke="#E2D6BB" stroke-width="0.6" opacity="0.6"/>'
        "</pattern>"
        "</defs>"
        % (tag, tag)
    )
    parts.append('<rect width="%d" height="%d" fill="url(#pcard-lines-%s)"/>'
                 % (W, H, tag))
    parts.append('<rect x="52" y="42" width="%d" height="%d" fill="#00000018"/>'
                 % (W - 96, H - 76))
    parts.append(
        '<rect x="42" y="32" width="%d" height="%d" fill="url(#pcard-paper-%s)"'
        ' stroke="#8A734C" stroke-width="1.6"/>'
        % (W - 84, H - 64, tag)
    )
    parts.append(
        '<rect x="54" y="44" width="%d" height="%d" fill="none" stroke="#B7A483"'
        ' stroke-width="0.8" stroke-dasharray="5 4"/>' % (W - 108, H - 88)
    )
    # 胶带
    for tx, ty, rot in ((96, 34, -7), (1360, 30, 5), (104, 918, 3), (1330, 924, -4)):
        parts.append(
            '<rect x="%d" y="%d" width="150" height="30" fill="#E8DCC0" opacity="0.72"'
            ' transform="rotate(%d %d %d)"/>' % (tx, ty, rot, tx + 75, ty + 15)
        )

    # ---------- 页眉 ----------
    parts.append(
        '<text x="84" y="86" font-family="Courier New,Consolas,monospace" font-size="11"'
        ' fill="#6B5B41" letter-spacing="3">WAR THUNDER · FLIGHT LOG DIVISION · DEBRIEF SECTION</text>'
    )
    parts.append(
        '<text x="84" y="134" font-family="Courier New,Consolas,monospace" font-size="40"'
        ' font-weight="700" fill="#2B2418" letter-spacing="1.5">COMBAT FLIGHT DEBRIEF</text>'
    )
    parts.append(
        '<text x="84" y="160" font-family="Microsoft YaHei UI,Microsoft YaHei,sans-serif"'
        ' font-size="14" fill="#6B5B41" letter-spacing="5">飞 行 复 盘 卡 · DEBRIEF CARD</text>'
    )
    parts.append(
        '<text x="1516" y="96" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="15" font-weight="700" fill="#8E2A24" letter-spacing="1">NO. %s</text>'
        % _html_escape(meta.get("dwg") or "WT-FL-LOG")
    )
    parts.append(
        '<text x="1516" y="116" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="9.5" fill="#6B5B41" letter-spacing="2">CLASSIFIED · DEBRIEF COPY · DO NOT CIRCULATE</text>'
    )
    parts.append(
        '<text x="1516" y="150" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="10" fill="#6B5B41" letter-spacing="1">REV %s · %s · %s</text>'
        % (
            _html_escape(meta.get("rev") or "C"),
            _html_escape(sheet_text),
            _html_escape(meta.get("date") or "—"),
        )
    )
    parts.append('<line x1="84" y1="178" x2="1516" y2="178" stroke="#8A734C" stroke-width="2"/>')

    # ---------- 左列：任务字段 ----------
    mission = "FLT-%s" % (meta.get("dwg") or "LOG").replace("WT-FL-", "")
    outcome = "LOST · DEATH %s s" % _fmt_number(death_t, 1) if death_t is not None else "SURVIVED"
    pilot = (
        flight_payload.get("player")
        or meta.get("player")
        or "UNKNOWN"
    )
    pilot = str(pilot).strip() or "UNKNOWN"
    if len(pilot) > 24:
        pilot = pilot[:23] + "…"
    rows = [
        ("MISSION 任务", mission + "   · " + vehicle),
        ("DATE 日期", "%s   LOCAL" % (meta.get("date") or "—")),
        ("DURATION 时长", "%.1f s   · %d samples" % (duration, samples)),
        ("ACFT 机型", vehicle),
        ("PILOT 飞行员", pilot),
        ("OUTCOME 结果", outcome),
    ]
    row_y = 208.0
    for label, value in rows:
        parts.append(
            '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="10"'
            ' fill="#6B5B41" letter-spacing="1.5">%s</text>' % (row_y, _html_escape(label))
        )
        parts.append(
            '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="14.5"'
            ' fill="#2B2418">%s</text>' % (row_y + 20, _html_escape(value))
        )
        if "OUTCOME" in label and not clean:
            parts.append(
                '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="9"'
                ' fill="#8E2A24" letter-spacing="1.2">RED = REVIEW MARK</text>'
                % (row_y + 36)
            )
        parts.append(
            '<line x1="84" y1="%.1f" x2="452" y2="%.1f" stroke="#C3B294"'
            ' stroke-width="0.8" stroke-dasharray="2 3"/>' % (row_y + 29, row_y + 29)
        )
        row_y += 50.0

    # ---------- 左列下部：关键数据 ----------
    def kpi(label: str, value: str, unit: str, x: float, y: float) -> None:
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="9.5"'
            ' fill="#6B5B41" letter-spacing="1.6">%s</text>' % (x, y, _html_escape(label))
        )
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="25"'
            ' font-weight="700" fill="#2B2418">%s<tspan font-size="11" font-weight="400"'
            ' fill="#52708A"> %s</tspan></text>'
            % (x, y + 27, _html_escape(value), _html_escape(unit))
        )

    stats_i = stats.get("ias") or {}
    stats_ny = stats.get("ny") or {}
    stats_alt = stats.get("alt") or {}
    energy = stats.get("energy") or {}
    kpi("MAX IAS 最大指示空速", _fmt_number(stats_i.get("max"), 0), "km/h", 84, 546)
    kpi("MAX G 最大过载", _fmt_number(stats_ny.get("abs_max"), 2), "g", 268, 546)
    kpi("ES 比能量范围", "%s–%s" % (_fmt_number(energy.get("min"), 0),
                                  _fmt_number(energy.get("max"), 0)), "m", 84, 630)
    kpi("MAX ALT 最大气压高度", _fmt_number(stats_alt.get("max"), 0), "m", 268, 630)
    parts.append(
        '<text x="84" y="708" font-family="Courier New,monospace" font-size="9.5"'
        ' fill="#6B5B41" letter-spacing="1.4">SOURCE %s</text>'
        % _html_escape(os.path.basename(model.path))
    )
    parts.append(
        '<text x="84" y="724" font-family="Courier New,monospace" font-size="9.5"'
        ' fill="#6B5B41" letter-spacing="1.4">SCHEMA %s · %s %s</text>'
        % (
            _html_escape((model.meta or {}).get("schema") or "1"),
            _html_escape((model.meta or {}).get("app") or "WtHud"),
            _html_escape((model.meta or {}).get("rate") or ""),
        )
    )

    # ---------- 右侧：飞行剖面图 ----------
    X0, X1 = 500.0, 1516.0
    PA = {"top": 246.0, "bot": 352.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    PB = {"top": 372.0, "bot": 464.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    PC = {"top": 484.0, "bot": 574.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    ias_vals = series.get("ias") or []
    alt_vals = series.get("alt") or []
    es_vals = series.get("es") or []
    ny_vals = series.get("ny") or []
    PA["lo"], PA["hi"], PA["ticks"] = _card_axis(ias_vals, target=4)
    alt_lo, alt_hi, alt_ticks = _card_axis(alt_vals, target=3)
    PB["lo"], PB["hi"], PB["ticks"] = _card_axis(es_vals, target=3)
    PC["lo"], PC["hi"], PC["ticks"] = _card_axis(ny_vals, target=3)

    def xf(t: float) -> float:
        return X0 + (t - t0) / (t1 - t0) * (X1 - X0)

    def yf(panel: Dict[str, Any], value: float) -> float:
        return panel["top"] + (panel["hi"] - value) / (panel["hi"] - panel["lo"]) * (
            panel["bot"] - panel["top"]
        )

    parts.append(
        '<text x="%.1f" y="226" font-family="Courier New,monospace" font-size="11"'
        ' fill="#2B2418" letter-spacing="1.6">FIG. 2 — FLIGHT PROFILE'
        '   ·   IAS / ALT / Es / Ny vs MISSION TIME</text>' % X0
    )
    for panel, caption, ticks, right_ticks in (
        (PA, "2A  IAS（实线） / ALT（虚线） [km/h · m]", PA["ticks"], alt_ticks),
        (PB, "2B  SPECIFIC ENERGY ALTITUDE  Es [m]", PB["ticks"], []),
        (PC, "2C  NORMAL LOAD  Ny [g]", PC["ticks"], []),
    ):
        parts.append(
            '<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#FBF7EC"'
            ' stroke="#C0AE8C" stroke-width="1"/>'
            % (X0, panel["top"], X1 - X0, panel["bot"] - panel["top"])
        )
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="9.5"'
            ' fill="#4A3D2A" letter-spacing="0.5">%s</text>'
            % (X0 + 5, panel["top"] + 13, _html_escape(caption))
        )
        for tick in ticks:
            y = yf(panel, tick)
            parts.append(
                '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#DCD0B6"'
                ' stroke-width="0.8"/>' % (X0, y, X1, y)
            )
            parts.append(
                '<text x="%.1f" y="%.1f" text-anchor="end" font-family="Courier New,monospace"'
                ' font-size="9" fill="#6B5B41">%s</text>'
                % (X0 - 6, y + 3, _fmt_number(tick, 0))
            )
        if right_ticks:
            for tick in right_ticks:
                y = panel["top"] + (alt_hi - tick) / (alt_hi - alt_lo) * (
                    panel["bot"] - panel["top"]
                )
                parts.append(
                    '<text x="%.1f" y="%.1f" text-anchor="start" font-family="Courier New"'
                    ' font-size="9" fill="#8A734C">%s</text>'
                    % (X1 + 5, y + 3, _fmt_number(tick, 0))
                )
    # 时间网格 + 时间刻度
    for tick in range(0, int(t1 - t0) + 1, 60):
        x = xf(t0 + tick)
        if x > X1:
            break
        for panel in (PA, PB, PC):
            parts.append(
                '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#E4D8BE"'
                ' stroke-width="0.8"/>' % (x, panel["top"], x, panel["bot"])
            )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#C0AE8C"'
            ' stroke-width="0.8"/>' % (x, PC["bot"], x, PC["bot"] + 4)
        )
        parts.append(
            '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New"'
            ' font-size="9" fill="#6B5B41">%s</text>'
            % (x, PC["bot"] + 17, _html_escape(_tc_text(t0 + tick, tenths=False)))
        )

    def alt_yf(value: float) -> float:
        return PA["top"] + (alt_hi - value) / (alt_hi - alt_lo) * (
            PA["bot"] - PA["top"]
        )

    alt_path = _card_polyline(times, alt_vals, xf, alt_yf)
    if alt_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#8A734C" stroke-width="1"'
            ' stroke-dasharray="4 4"/>' % alt_path
        )
    ias_path = _card_polyline(times, ias_vals, xf, lambda v: yf(PA, v))
    if ias_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#2B2418" stroke-width="1.8"/>' % ias_path
        )
    es_path = _card_polyline(times, es_vals, xf, lambda v: yf(PB, v))
    if es_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#3A3226" stroke-width="1.3"/>' % es_path
        )
    ny_path = _card_polyline(times, ny_vals, xf, lambda v: yf(PC, v))
    if ny_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#3A3226" stroke-width="1.1"/>' % ny_path
        )
    if PC["lo"] < 0 < PC["hi"]:
        zero_y = yf(PC, 0.0)
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#C3B294"'
            ' stroke-width="0.9" stroke-dasharray="6 4"/>' % (X0, zero_y, X1, zero_y)
        )

    # 死亡线（每页/每卡保留；只有带批注时才加编号文字）
    death_index = len(flat)  # DEATH 在 legend 里排最后一条
    if death_t is not None and t0 <= float(death_t) <= t1:
        dx = xf(float(death_t))
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#A8322B"'
            ' stroke-width="1.1" stroke-dasharray="6 5" opacity="0.8"/>'
            % (dx, PA["top"], dx, PC["bot"])
        )
        if not clean:
            death_label = "%s DEATH" % _annotation_number(death_index)
            dl_w = _text_width(death_label, 10.5)
            dl_x = dx + 6.0
            dl_anchor = "start"
            if dl_x + dl_w > X1 - 4:
                dl_x = dx - 6.0
                dl_anchor = "end"
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s"'
                ' font-family="Courier New,monospace" font-size="10.5" fill="#9E2F26"'
                ' letter-spacing="0.3">%s</text>'
                % (dl_x, PA["top"] - 5.0, dl_anchor, _html_escape(death_label))
            )

    # 击落线（0.5.2）：青绿虚线，每卡保留；带批注时在线上方标「编号 KILL」。
    kills_visible = [
        kill
        for kill in (flight_payload.get("kill_events") or [])
        if t0 <= float(kill["t"]) <= t1
    ]
    kill_index_base = len(flat) + (1 if death_t is not None else 0)
    for offset, kill in enumerate(kills_visible):
        kx = xf(float(kill["t"]))
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#1F6F7A"'
            ' stroke-width="1.1" stroke-dasharray="6 5" opacity="0.85"/>'
            % (kx, PA["top"], kx, PC["bot"])
        )
        if not clean:
            kill_label = "%s KILL" % _annotation_number(kill_index_base + offset)
            kl_w = _text_width(kill_label, 10.5)
            kl_x = kx + 6.0
            kl_anchor = "start"
            if kl_x + kl_w > X1 - 4:
                kl_x = kx - 6.0
                kl_anchor = "end"
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s"'
                ' font-family="Courier New,monospace" font-size="10.5" fill="#1F6F7A"'
                ' letter-spacing="0.3">%s</text>'
                % (kl_x, PA["bot"] + 13.0, kl_anchor, _html_escape(kill_label))
            )

    # ---------- 批注：手绘圈 + 编号缩写（完整说明进下方 legend） ----------
    if not clean:
        panel_for = {
            "ias": PA, "alt": PA, "es": PB, "ny": PC,
        }
        for index, annotation in enumerate(flat):
            key = annotation.get("series") or ""
            panel = panel_for.get(key)
            # 区间批注（Es 断崖）：同一曲线在 [t0, t1] 上叠一条**红蜡笔加粗段**，
            # 不再画范围括号 / 双圈；图上只写「编号 + 区间数据」，完整说明进下方 legend。
            if _annotation_is_range(annotation) and panel is not None:
                t0a, t1a = float(annotation["t0"]), float(annotation["t1"])
                range_yf = alt_yf if key == "alt" else (
                    lambda value, p=panel: yf(p, value)
                )
                range_t, range_v = _range_series_slice(
                    times, series.get(key) or [], t0a, t1a
                )
                highlight = _card_polyline(range_t, range_v, xf, range_yf)
                if highlight:
                    parts.append(
                        '<path class="ann-crayon ann-range-highlight" d="%s"'
                        ' fill="none" stroke="%s" stroke-width="%.1f"'
                        ' stroke-linecap="round" stroke-linejoin="round"'
                        ' opacity="0.82"/>'
                        % (highlight, ES_RANGE_COLOR, ES_HIGHLIGHT_PRINT_WIDTH)
                    )
                    ends = (
                        (xf(range_t[0]), range_yf(range_v[0])),
                        (xf(range_t[-1]), range_yf(range_v[-1])),
                    )
                    for end_x, end_y in ends:
                        if end_y is None:
                            continue
                        parts.append(
                            '<circle class="ann-crayon-dot" cx="%.1f" cy="%.1f"'
                            ' r="3.4" fill="%s"/>'
                            % (end_x, end_y, ES_RANGE_COLOR)
                        )
                note = "%s %s" % (_annotation_number(index), _annotation_mark_text(annotation))
                note_w = _text_width(note, 10.5)
                # 靠区间右端向左排，避免压到区间右侧的最低点 / 事件圈
                note_x = xf(t1a) - note_w - 4.0
                if note_x < X0 + 2.0:
                    note_x = min(
                        max(xf(t0a) + 4.0, X0 + 2.0), X1 - note_w - 2.0
                    )
                parts.append(
                    '<text class="ann-type" x="%.1f" y="%.1f" font-family="Courier New,monospace"'
                    ' font-size="10.5" fill="#9E2F26" letter-spacing="0.3">%s</text>'
                    % (note_x, panel["bot"] + 13.0, _html_escape(note))
                )
                continue
            value = annotation.get("value")
            if panel is None or value is None:
                continue
            try:
                value_f = float(value)
            except (TypeError, ValueError):
                continue
            if key == "alt":
                y = alt_yf(value_f)
            else:
                y = yf(panel, value_f)
            y = min(max(y, panel["top"] + 6), panel["bot"] - 6)
            x = xf(float(annotation["t"]))
            rx, ry = 26.0, 12.0
            parts.append(
                '<path class="ann-crayon" d="%s" fill="none" stroke="#B0362A"'
                ' stroke-width="3.2" stroke-linecap="round" opacity="0.78"/>'
                % _wobble_ring(x, y, rx, ry, index * 1.6, n=36)
            )
            parts.append(
                '<path class="ann-crayon" d="%s" fill="none" stroke="#B0362A"'
                ' stroke-width="1.5" stroke-linecap="round" opacity="0.5"/>'
                % _wobble_ring(x, y, rx * 0.88, ry * 0.84, index * 1.6 + 2.4, n=36)
            )
            # 图上只写「编号 + 缩写」：① IAS_MAX（值 / 时间在下方 legend）
            note = "%s %s" % (_annotation_number(index), _annotation_mark_text(annotation))
            note_x = x + rx + 8
            if note_x + _text_width(note, 10.5) > X1 - 4:
                note_x = x - rx - 8 - _text_width(note, 10.5)
            note_y = y - ry - 6
            if note_y < panel["top"] + 12:
                note_y = y + ry + 14
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" font-family="Courier New,monospace"'
                ' font-size="10.5" fill="#9E2F26" letter-spacing="0.3">%s</text>'
                % (max(X0 + 2, note_x), note_y, _html_escape(note))
            )

    # ---------- 批注对照表（legend）/ 印章 / 签字 ----------
    parts.append(
        '<line x1="84" y1="770" x2="1516" y2="770" stroke="#B7A483" stroke-width="1"/>'
    )
    notes_top = 788.0
    if clean:
        parts.append(
            '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="13"'
            ' fill="#6B5B41" letter-spacing="0.4">CLEAN COPY — 本卡未启用批注：'
            '只保留曲线 / 坐标 / 事件竖线（无圈注、无批注对照表）</text>' % notes_top
        )
    else:
        legend_lines: List[str] = [
            _annotation_card_line(annotation, index)
            for index, annotation in enumerate(flat)
        ]
        if death_t is not None:
            legend_lines.append(_death_card_line({"t": death_t}, death_index))
        # 击落（KILL）legend：编号顺延在 DEATH 之后，不进数据批注的 5 条上限。
        for offset, kill in enumerate(kills_visible):
            legend_lines.append(_kill_card_line(kill, kill_index_base + offset))
        parts.append(
            '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="10"'
            ' fill="#6B5B41" letter-spacing="2">ANALYST REMARKS · 分析员注记 — '
            '红圈编号对照 LEGEND</text>' % notes_top
        )
        max_rows = 5
        col_count = 1 if len(legend_lines) <= max_rows else 2
        per_col = (
            max_rows
            if col_count == 1
            else max(1, (len(legend_lines) + col_count - 1) // col_count)
        )
        shown = legend_lines[: per_col * col_count]
        for index, line in enumerate(shown):
            column = index // per_col
            row = index % per_col
            size = 12.0 if _text_width(line, 12.0) <= 556.0 else 10.0
            parts.append(
                '<text x="%.1f" y="%.1f" font-family="Courier New,monospace"'
                ' font-size="%.1f" fill="#3A3023">%s</text>'
                % (84 + column * 592, notes_top + 22 + row * 17, size,
                   _html_escape(line))
            )
        extra = len(legend_lines) - len(shown)
        note_y = notes_top + 22 + per_col * 17 + 4
        if extra > 0:
            parts.append(
                '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="9.5"'
                ' fill="#6B5B41">… 另有 %d 条批注（见 PDF 各页）</text>'
                % (note_y, extra)
            )
        else:
            parts.append(
                '<text x="84" y="%.1f" font-family="Courier New,monospace" font-size="9.5"'
                ' fill="#6B5B41" letter-spacing="1">红圈 / 编号为自动审阅批注，'
                '时间相近（&lt;10 s）已合并；数值取自全速率样本。</text>'
                % note_y
            )
    # 印章
    stamp_x, stamp_y = 1216.0, 700.0
    parts.append(
        '<g transform="rotate(-10 %.1f %.1f)" opacity="0.82">'
        '<rect x="%.1f" y="%.1f" width="272" height="78" fill="none" stroke="#A8322B"'
        ' stroke-width="4"/>'
        '<rect x="%.1f" y="%.1f" width="264" height="70" fill="none" stroke="#A8322B"'
        ' stroke-width="1.6"/>'
        '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New,monospace"'
        ' font-size="31" font-weight="700" fill="#A8322B" letter-spacing="4">DEBRIEF</text>'
        '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New,monospace"'
        ' font-size="10" fill="#A8322B" letter-spacing="2.6">REVIEWED · WTHUD ANALYST</text>'
        "</g>"
        % (
            stamp_x + 136, stamp_y + 39,
            stamp_x + 4, stamp_y + 4,
            stamp_x + 8, stamp_y + 8,
            stamp_x + 136, stamp_y + 40,
            stamp_x + 136, stamp_y + 58,
        )
    )
    # 签字
    parts.append(
        '<path d="M1194,876 C1210,850 1218,884 1230,866 C1240,852 1246,882 1258,872'
        ' C1272,860 1276,878 1292,870 C1306,862 1310,876 1326,868"'
        ' fill="none" stroke="#2B2418" stroke-width="1.8" stroke-linecap="round"/>'
    )
    parts.append(
        '<line x1="1180" y1="884" x2="1360" y2="884" stroke="#4A3D2A" stroke-width="1.2"/>'
    )
    parts.append(
        '<text x="1500" y="900" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="9" fill="#6B5B41" letter-spacing="1.4">ANALYST SIGNATURE · 分析员签字'
        '<tspan fill="#8E2A24" letter-spacing="0.8">   ■■■■■ . Bulannikov</tspan></text>'
    )
    # 页脚
    parts.append(
        '<line x1="84" y1="918" x2="1120" y2="918" stroke="#B7A483" stroke-width="0.9"/>'
    )
    parts.append(
        '<text x="84" y="936" font-family="Courier New,monospace" font-size="9.5"'
        ' fill="#6B5B41" letter-spacing="1.2">ARCHIVED %s · %s · PNG %d×%d · %s</text>'
        % (
            _html_escape(meta.get("date") or "—"),
            _html_escape(meta.get("dwg") or "WT-FL-LOG"),
            CW,
            CH,
            _html_escape("CLEAN" if clean else "ANNOTATED"),
        )
    )
    parts.append(
        '<text x="1516" y="936" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="9.5" fill="#6B5B41" letter-spacing="1.2">%s · REV %s</text>'
        % (_html_escape(meta.get("project") or "WTHUD FLIGHT LOG"),
           _html_escape(meta.get("rev") or "C"))
    )
    parts.append("</g></svg>")
    return "".join(parts)


def _debrief_card_svg_mobile(
    model: LogModel,
    flight_payload: Dict[str, Any],
    clean: bool,
    meta: Dict[str, str],
    suffix: str = "",
    sheet_text: str = "SHEET 01/01",
    profile: Optional[Any] = None,
) -> str:
    """一张竖版 1200×1600 复盘卡：核心信息重排（标题 / 字段 / 主图 / legend / 备注）。

    与横版同一套档案袋视觉（纸底 / 胶带 / 图号 / 印章 / 分析员签字 / 打字机注），
    只是把"左栏字段 + 右栏图"改成竖排：字段两列 → KPI 2×2 → 三张主图 → legend。
    """
    active = profile if isinstance(profile, PageProfile) else get_profile(profile)
    CW, CH = active.card_w, active.card_h

    times = [float(t) for t in (flight_payload.get("times") or []) if t is not None]
    series = flight_payload.get("series") or {}
    if not times:
        times = [0.0, 1.0]
    t0 = float(flight_payload.get("t0") or times[0])
    t1 = float(flight_payload.get("t1") or times[-1])
    if t1 <= t0:
        t1 = t0 + 1.0
    stats = flight_payload.get("stats") or {}
    vehicle = flight_payload.get("vehicle") or meta.get("vehicle") or "未知机型"
    duration = t1 - t0
    samples = len(flight_payload.get("times") or [])
    death_t = flight_payload.get("death_t")
    annotations = flight_payload.get("annotations") or {}
    flat: List[Dict[str, Any]] = []
    for page in ("speed", "altitude", "energy", "aoa_ny"):
        for annotation in annotations.get(page) or []:
            flat.append(annotation)
    flat.sort(key=lambda item: float(item["t"]))

    parts: List[str] = []
    svg_id = ("debrief-svg-clean" if clean else "debrief-svg-annotated") + suffix
    tag = ("a" if clean else "b") + suffix
    parts.append(
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d"'
        ' id="%s" class="debrief-svg debrief-svg-mobile" role="img" aria-label="%s">'
        % (CW, CH, CW, CH, svg_id,
           html.escape("飞行复盘卡 · 竖版（无批注）" if clean else "飞行复盘卡 · 竖版（带批注）"))
    )
    parts.append(
        '<defs>'
        '<pattern id="pcardm-lines-%s" width="7" height="7" patternUnits="userSpaceOnUse">'
        '<rect width="7" height="7" fill="#C9B28A"/>'
        '<path d="M0,0 L7,0 M0,3 L7,3" stroke="#B79E74" stroke-width="0.7" opacity="0.5"/>'
        "</pattern>"
        '<pattern id="pcardm-paper-%s" width="4" height="4" patternUnits="userSpaceOnUse">'
        '<rect width="4" height="4" fill="#F2EBD8"/>'
        '<path d="M0,0 L4,0" stroke="#E2D6BB" stroke-width="0.6" opacity="0.6"/>'
        "</pattern>"
        "</defs>"
        % (tag, tag)
    )
    parts.append('<rect width="%d" height="%d" fill="url(#pcardm-lines-%s)"/>'
                 % (CW, CH, tag))
    parts.append('<rect x="40" y="34" width="%d" height="%d" fill="#00000018"/>'
                 % (CW - 76, CH - 62))
    parts.append(
        '<rect x="30" y="24" width="%d" height="%d" fill="url(#pcardm-paper-%s)"'
        ' stroke="#8A734C" stroke-width="1.5"/>'
        % (CW - 60, CH - 48, tag)
    )
    parts.append(
        '<rect x="42" y="36" width="%d" height="%d" fill="none" stroke="#B7A483"'
        ' stroke-width="0.8" stroke-dasharray="5 4"/>' % (CW - 84, CH - 72)
    )
    for tx, ty, rot in ((66, 26, -7), (1012, 22, 5), (70, 1500, 3), (1000, 1506, -4)):
        parts.append(
            '<rect x="%d" y="%d" width="118" height="24" fill="#E8DCC0" opacity="0.72"'
            ' transform="rotate(%d %d %d)"/>' % (tx, ty, rot, tx + 59, ty + 12)
        )

    # ---------- 页眉 ----------
    parts.append(
        '<text x="64" y="76" font-family="Courier New,Consolas,monospace" font-size="9.5"'
        ' fill="#6B5B41" letter-spacing="2.4">WAR THUNDER · FLIGHT LOG DIVISION · DEBRIEF</text>'
    )
    parts.append(
        '<text x="64" y="122" font-family="Courier New,Consolas,monospace" font-size="33"'
        ' font-weight="700" fill="#2B2418" letter-spacing="1.2">COMBAT FLIGHT</text>'
    )
    parts.append(
        '<text x="64" y="158" font-family="Courier New,Consolas,monospace" font-size="33"'
        ' font-weight="700" fill="#2B2418" letter-spacing="1.2">DEBRIEF</text>'
    )
    parts.append(
        '<text x="64" y="184" font-family="Microsoft YaHei UI,Microsoft YaHei,sans-serif"'
        ' font-size="13" fill="#6B5B41" letter-spacing="4">飞 行 复 盘 卡 · 竖 版 · DEBRIEF CARD</text>'
    )
    parts.append(
        '<text x="1136" y="82" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="13" font-weight="700" fill="#8E2A24" letter-spacing="1">NO. %s</text>'
        % _html_escape(meta.get("dwg") or "WT-FL-LOG")
    )
    parts.append(
        '<text x="1136" y="102" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="8.5" fill="#6B5B41" letter-spacing="1.4">CLASSIFIED · DEBRIEF COPY</text>'
    )
    parts.append(
        '<text x="1136" y="122" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="9" fill="#6B5B41" letter-spacing="1">REV %s · %s</text>'
        % (_html_escape(meta.get("rev") or "C"), _html_escape(meta.get("date") or "—"))
    )
    parts.append(
        '<text x="1136" y="142" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="9" fill="#6B5B41" letter-spacing="1">%s</text>'
        % _html_escape(sheet_text)
    )
    parts.append('<line x1="64" y1="202" x2="1136" y2="202" stroke="#8A734C" stroke-width="2"/>')

    # ---------- 字段（两列三行） ----------
    mission = "FLT-%s" % (meta.get("dwg") or "LOG").replace("WT-FL-", "")
    outcome = "LOST · DEATH %s s" % _fmt_number(death_t, 1) if death_t is not None else "SURVIVED"
    pilot = str(
        flight_payload.get("player") or meta.get("player") or "UNKNOWN"
    ).strip() or "UNKNOWN"
    if len(pilot) > 22:
        pilot = pilot[:21] + "…"
    fields = [
        ("MISSION 任务", mission),
        ("ACFT 机型", vehicle),
        ("DATE 日期", "%s   LOCAL" % (meta.get("date") or "—")),
        ("DURATION 时长", "%.1f s · %d samples" % (duration, samples)),
        ("PILOT 飞行员", pilot),
        ("OUTCOME 结果", outcome),
    ]
    for index, (label, value) in enumerate(fields):
        column = index % 2
        row = index // 2
        x = 64.0 + column * 552.0
        y = 232.0 + row * 62.0
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="9"'
            ' fill="#6B5B41" letter-spacing="1.3">%s</text>'
            % (x, y, _html_escape(label))
        )
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="13"'
            ' fill="#2B2418">%s</text>' % (x, y + 18, _html_escape(value))
        )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#C3B294"'
            ' stroke-width="0.8" stroke-dasharray="2 3"/>' % (x, y + 26, x + 500, y + 26)
        )
    if not clean:
        parts.append(
            '<text x="64" y="420" font-family="Courier New,monospace" font-size="8.5"'
            ' fill="#8E2A24" letter-spacing="1.1">RED = REVIEW MARK · 红圈编号见下方 LEGEND</text>'
        )

    # ---------- KPI 2×2 ----------
    def kpi(label: str, value: str, unit: str, x: float, y: float) -> None:
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="9"'
            ' fill="#6B5B41" letter-spacing="1.4">%s</text>' % (x, y, _html_escape(label))
        )
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="22"'
            ' font-weight="700" fill="#2B2418">%s<tspan font-size="10" font-weight="400"'
            ' fill="#52708A"> %s</tspan></text>'
            % (x, y + 25, _html_escape(value), _html_escape(unit))
        )

    stats_i = stats.get("ias") or {}
    stats_ny = stats.get("ny") or {}
    stats_alt = stats.get("alt") or {}
    energy = stats.get("energy") or {}
    kpi("MAX IAS 最大指示空速", _fmt_number(stats_i.get("max"), 0), "km/h", 64, 450)
    kpi("MAX G 最大过载", _fmt_number(stats_ny.get("abs_max"), 2), "g", 616, 450)
    kpi("ES 比能量范围", "%s–%s" % (_fmt_number(energy.get("min"), 0),
                                  _fmt_number(energy.get("max"), 0)), "m", 64, 512)
    kpi("MAX ALT 最大气压高度", _fmt_number(stats_alt.get("max"), 0), "m", 616, 512)
    parts.append(
        '<text x="64" y="566" font-family="Courier New,monospace" font-size="8.5"'
        ' fill="#6B5B41" letter-spacing="1.1">SOURCE %s · SCHEMA %s · %s %s</text>'
        % (
            _html_escape(os.path.basename(model.path)),
            _html_escape((model.meta or {}).get("schema") or "1"),
            _html_escape((model.meta or {}).get("app") or "WtHud"),
            _html_escape((model.meta or {}).get("rate") or ""),
        )
    )

    # ---------- 主图（竖排三张） ----------
    X0, X1 = 64.0, 1136.0
    PA = {"top": 604.0, "bot": 752.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    PB = {"top": 776.0, "bot": 892.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    PC = {"top": 916.0, "bot": 1024.0, "lo": 0.0, "hi": 0.0, "ticks": []}
    ias_vals = series.get("ias") or []
    alt_vals = series.get("alt") or []
    es_vals = series.get("es") or []
    ny_vals = series.get("ny") or []
    PA["lo"], PA["hi"], PA["ticks"] = _card_axis(ias_vals, target=4)
    alt_lo, alt_hi, alt_ticks = _card_axis(alt_vals, target=3)
    PB["lo"], PB["hi"], PB["ticks"] = _card_axis(es_vals, target=3)
    PC["lo"], PC["hi"], PC["ticks"] = _card_axis(ny_vals, target=3)

    def xf(t: float) -> float:
        return X0 + (t - t0) / (t1 - t0) * (X1 - X0)

    def yf(panel: Dict[str, Any], value: float) -> float:
        return panel["top"] + (panel["hi"] - value) / (panel["hi"] - panel["lo"]) * (
            panel["bot"] - panel["top"]
        )

    parts.append(
        '<text x="64" y="590" font-family="Courier New,monospace" font-size="10.5"'
        ' fill="#2B2418" letter-spacing="1.4">FIG. 2 — FLIGHT PROFILE'
        '   ·   IAS / ALT / Es / Ny vs MISSION TIME</text>'
    )
    for panel, caption, ticks, right_ticks in (
        (PA, "2A  IAS（实线） / ALT（虚线） [km/h · m]", PA["ticks"], alt_ticks),
        (PB, "2B  SPECIFIC ENERGY ALTITUDE  Es [m]", PB["ticks"], []),
        (PC, "2C  NORMAL LOAD  Ny [g]", PC["ticks"], []),
    ):
        parts.append(
            '<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#FBF7EC"'
            ' stroke="#C0AE8C" stroke-width="1"/>'
            % (X0, panel["top"], X1 - X0, panel["bot"] - panel["top"])
        )
        parts.append(
            '<text x="%.1f" y="%.1f" font-family="Courier New,monospace" font-size="9"'
            ' fill="#4A3D2A" letter-spacing="0.4">%s</text>'
            % (X0 + 5, panel["top"] + 12, _html_escape(caption))
        )
        for tick in ticks:
            y = yf(panel, tick)
            parts.append(
                '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#DCD0B6"'
                ' stroke-width="0.8"/>' % (X0, y, X1, y)
            )
            parts.append(
                '<text x="%.1f" y="%.1f" text-anchor="end" font-family="Courier New,monospace"'
                ' font-size="8.5" fill="#6B5B41">%s</text>'
                % (X0 - 5, y + 3, _fmt_number(tick, 0))
            )
        if right_ticks:
            for tick in right_ticks:
                y = panel["top"] + (alt_hi - tick) / (alt_hi - alt_lo) * (
                    panel["bot"] - panel["top"]
                )
                parts.append(
                    '<text x="%.1f" y="%.1f" text-anchor="start" font-family="Courier New"'
                    ' font-size="8.5" fill="#8A734C">%s</text>'
                    % (X1 + 4, y + 3, _fmt_number(tick, 0))
                )
    for tick in range(0, int(t1 - t0) + 1, 60):
        x = xf(t0 + tick)
        if x > X1:
            break
        for panel in (PA, PB, PC):
            parts.append(
                '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#E4D8BE"'
                ' stroke-width="0.8"/>' % (x, panel["top"], x, panel["bot"])
            )
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#C0AE8C"'
            ' stroke-width="0.8"/>' % (x, PC["bot"], x, PC["bot"] + 4)
        )
        parts.append(
            '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New"'
            ' font-size="8.5" fill="#6B5B41">%s</text>'
            % (x, PC["bot"] + 16, _html_escape(_tc_text(t0 + tick, tenths=False)))
        )

    def alt_yf(value: float) -> float:
        return PA["top"] + (alt_hi - value) / (alt_hi - alt_lo) * (
            PA["bot"] - PA["top"]
        )

    alt_path = _card_polyline(times, alt_vals, xf, alt_yf)
    if alt_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#8A734C" stroke-width="1"'
            ' stroke-dasharray="4 4"/>' % alt_path
        )
    ias_path = _card_polyline(times, ias_vals, xf, lambda v: yf(PA, v))
    if ias_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#2B2418" stroke-width="1.7"/>' % ias_path
        )
    es_path = _card_polyline(times, es_vals, xf, lambda v: yf(PB, v))
    if es_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#3A3226" stroke-width="1.3"/>' % es_path
        )
    ny_path = _card_polyline(times, ny_vals, xf, lambda v: yf(PC, v))
    if ny_path:
        parts.append(
            '<path d="%s" fill="none" stroke="#3A3226" stroke-width="1.1"/>' % ny_path
        )
    if PC["lo"] < 0 < PC["hi"]:
        zero_y = yf(PC, 0.0)
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#C3B294"'
            ' stroke-width="0.9" stroke-dasharray="6 4"/>' % (X0, zero_y, X1, zero_y)
        )

    # 死亡 / 击落竖线
    death_index = len(flat)
    if death_t is not None and t0 <= float(death_t) <= t1:
        dx = xf(float(death_t))
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#A8322B"'
            ' stroke-width="1.1" stroke-dasharray="6 5" opacity="0.8"/>'
            % (dx, PA["top"], dx, PC["bot"])
        )
        if not clean:
            death_label = "%s DEATH" % _annotation_number(death_index)
            dl_x = dx + 5.0
            dl_anchor = "start"
            if dl_x + _text_width(death_label, 10.5) > X1 - 4:
                dl_x = dx - 5.0
                dl_anchor = "end"
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s"'
                ' font-family="Courier New,monospace" font-size="10" fill="#9E2F26"'
                ' letter-spacing="0.3">%s</text>'
                % (dl_x, PA["top"] - 5.0, dl_anchor, _html_escape(death_label))
            )
    kills_visible = [
        kill
        for kill in (flight_payload.get("kill_events") or [])
        if t0 <= float(kill["t"]) <= t1
    ]
    kill_index_base = len(flat) + (1 if death_t is not None else 0)
    for offset, kill in enumerate(kills_visible):
        kx = xf(float(kill["t"]))
        parts.append(
            '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#1F6F7A"'
            ' stroke-width="1.1" stroke-dasharray="6 5" opacity="0.85"/>'
            % (kx, PA["top"], kx, PC["bot"])
        )
        if not clean:
            kill_label = "%s KILL" % _annotation_number(kill_index_base + offset)
            kl_x = kx + 5.0
            kl_anchor = "start"
            if kl_x + _text_width(kill_label, 10.5) > X1 - 4:
                kl_x = kx - 5.0
                kl_anchor = "end"
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" text-anchor="%s"'
                ' font-family="Courier New,monospace" font-size="10" fill="#1F6F7A"'
                ' letter-spacing="0.3">%s</text>'
                % (kl_x, PA["bot"] + 12.0, kl_anchor, _html_escape(kill_label))
            )

    # 批注圈 + 编号（与横版同一套编号规则）
    if not clean:
        panel_for = {"ias": PA, "alt": PA, "es": PB, "ny": PC}
        for index, annotation in enumerate(flat):
            key = annotation.get("series") or ""
            panel = panel_for.get(key)
            if _annotation_is_range(annotation) and panel is not None:
                t0a, t1a = float(annotation["t0"]), float(annotation["t1"])
                range_yf = alt_yf if key == "alt" else (
                    lambda value, p=panel: yf(p, value)
                )
                range_t, range_v = _range_series_slice(
                    times, series.get(key) or [], t0a, t1a
                )
                highlight = _card_polyline(range_t, range_v, xf, range_yf)
                if highlight:
                    parts.append(
                        '<path class="ann-crayon ann-range-highlight" d="%s"'
                        ' fill="none" stroke="%s" stroke-width="%.1f"'
                        ' stroke-linecap="round" stroke-linejoin="round"'
                        ' opacity="0.82"/>'
                        % (highlight, ES_RANGE_COLOR, ES_HIGHLIGHT_PRINT_WIDTH)
                    )
                    ends = (
                        (xf(range_t[0]), range_yf(range_v[0])),
                        (xf(range_t[-1]), range_yf(range_v[-1])),
                    )
                    for end_x, end_y in ends:
                        if end_y is None:
                            continue
                        parts.append(
                            '<circle class="ann-crayon-dot" cx="%.1f" cy="%.1f"'
                            ' r="3.2" fill="%s"/>' % (end_x, end_y, ES_RANGE_COLOR)
                        )
                note = "%s %s" % (_annotation_number(index), _annotation_mark_text(annotation))
                note_w = _text_width(note, 10.0)
                note_x = xf(t1a) - note_w - 4.0
                if note_x < X0 + 2.0:
                    note_x = min(max(xf(t0a) + 4.0, X0 + 2.0), X1 - note_w - 2.0)
                parts.append(
                    '<text class="ann-type" x="%.1f" y="%.1f" font-family="Courier New,monospace"'
                    ' font-size="10" fill="#9E2F26" letter-spacing="0.3">%s</text>'
                    % (note_x, panel["bot"] + 12.0, _html_escape(note))
                )
                continue
            value = annotation.get("value")
            if panel is None or value is None:
                continue
            try:
                value_f = float(value)
            except (TypeError, ValueError):
                continue
            y = alt_yf(value_f) if key == "alt" else yf(panel, value_f)
            y = min(max(y, panel["top"] + 6), panel["bot"] - 6)
            x = xf(float(annotation["t"]))
            rx, ry = 22.0, 10.0
            parts.append(
                '<path class="ann-crayon" d="%s" fill="none" stroke="#B0362A"'
                ' stroke-width="2.8" stroke-linecap="round" opacity="0.78"/>'
                % _wobble_ring(x, y, rx, ry, index * 1.6, n=36)
            )
            parts.append(
                '<path class="ann-crayon" d="%s" fill="none" stroke="#B0362A"'
                ' stroke-width="1.4" stroke-linecap="round" opacity="0.5"/>'
                % _wobble_ring(x, y, rx * 0.88, ry * 0.84, index * 1.6 + 2.4, n=36)
            )
            note = "%s %s" % (_annotation_number(index), _annotation_mark_text(annotation))
            note_x = x + rx + 6
            if note_x + _text_width(note, 10.0) > X1 - 4:
                note_x = x - rx - 6 - _text_width(note, 10.0)
            note_y = y - ry - 5
            if note_y < panel["top"] + 11:
                note_y = y + ry + 13
            parts.append(
                '<text class="ann-type" x="%.1f" y="%.1f" font-family="Courier New,monospace"'
                ' font-size="10" fill="#9E2F26" letter-spacing="0.3">%s</text>'
                % (max(X0 + 2, note_x), note_y, _html_escape(note))
            )

    # ---------- legend / 印章 / 签字 / 页脚 ----------
    parts.append(
        '<line x1="64" y1="1072" x2="1136" y2="1072" stroke="#B7A483" stroke-width="1"/>'
    )
    notes_top = 1094.0
    if clean:
        parts.append(
            '<text x="64" y="%.1f" font-family="Courier New,monospace" font-size="11.5"'
            ' fill="#6B5B41" letter-spacing="0.3">CLEAN COPY — 本卡未启用批注：'
            '只保留曲线 / 坐标 / 事件竖线（无圈注、无批注对照表）</text>' % notes_top
        )
    else:
        legend_lines: List[str] = [
            _annotation_card_line(annotation, index)
            for index, annotation in enumerate(flat)
        ]
        if death_t is not None:
            legend_lines.append(_death_card_line({"t": death_t}, death_index))
        for offset, kill in enumerate(kills_visible):
            legend_lines.append(_kill_card_line(kill, kill_index_base + offset))
        parts.append(
            '<text x="64" y="%.1f" font-family="Courier New,monospace" font-size="9.5"'
            ' fill="#6B5B41" letter-spacing="1.6">ANALYST REMARKS · 分析员注记 — '
            '红圈编号对照 LEGEND</text>' % notes_top
        )
        max_rows = 7
        shown = legend_lines[:max_rows]
        for index, line in enumerate(shown):
            size = 11.0 if _text_width(line, 11.0) <= 1040.0 else 9.5
            parts.append(
                '<text x="64" y="%.1f" font-family="Courier New,monospace"'
                ' font-size="%.1f" fill="#3A3023">%s</text>'
                % (notes_top + 20 + index * 17, size, _html_escape(line))
            )
        extra = len(legend_lines) - len(shown)
        note_y = notes_top + 20 + len(shown) * 17 + 3
        if extra > 0:
            parts.append(
                '<text x="64" y="%.1f" font-family="Courier New,monospace" font-size="9"'
                ' fill="#6B5B41">… 另有 %d 条批注（见 PDF 各页）</text>' % (note_y, extra)
            )
        else:
            parts.append(
                '<text x="64" y="%.1f" font-family="Courier New,monospace" font-size="8.5"'
                ' fill="#6B5B41" letter-spacing="0.8">红圈 / 编号为自动审阅批注，'
                '时间相近（&lt;10 s）已合并；数值取自全速率样本。</text>' % note_y
            )
    stamp_x, stamp_y = 790.0, 1310.0
    parts.append(
        '<g transform="rotate(-9 %.1f %.1f)" opacity="0.82">'
        '<rect x="%.1f" y="%.1f" width="236" height="68" fill="none" stroke="#A8322B"'
        ' stroke-width="3.6"/>'
        '<rect x="%.1f" y="%.1f" width="228" height="60" fill="none" stroke="#A8322B"'
        ' stroke-width="1.4"/>'
        '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New,monospace"'
        ' font-size="26" font-weight="700" fill="#A8322B" letter-spacing="3.4">DEBRIEF</text>'
        '<text x="%.1f" y="%.1f" text-anchor="middle" font-family="Courier New,monospace"'
        ' font-size="8.5" fill="#A8322B" letter-spacing="2.2">REVIEWED · WTHUD ANALYST</text>'
        "</g>"
        % (
            stamp_x + 118, stamp_y + 34,
            stamp_x + 4, stamp_y + 4,
            stamp_x + 8, stamp_y + 8,
            stamp_x + 118, stamp_y + 35,
            stamp_x + 118, stamp_y + 50,
        )
    )
    parts.append(
        '<path d="M836,1404 C850,1382 858,1410 868,1394 C876,1382 882,1408 892,1398'
        ' C904,1388 908,1404 922,1396 C934,1390 938,1402 952,1394"'
        ' fill="none" stroke="#2B2418" stroke-width="1.7" stroke-linecap="round"/>'
    )
    parts.append(
        '<line x1="824" y1="1412" x2="980" y2="1412" stroke="#4A3D2A" stroke-width="1.1"/>'
    )
    parts.append(
        '<text x="1136" y="1424" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="8.5" fill="#6B5B41" letter-spacing="1.1">ANALYST SIGNATURE · 分析员签字'
        '<tspan fill="#8E2A24" letter-spacing="0.7">   ■■■■■ . Bulannikov</tspan></text>'
    )
    parts.append(
        '<line x1="64" y1="1461" x2="900" y2="1461" stroke="#B7A483" stroke-width="0.9"/>'
    )
    parts.append(
        '<text x="64" y="1482" font-family="Courier New,monospace" font-size="8.8"'
        ' fill="#6B5B41" letter-spacing="0.9">ARCHIVED %s · %s · PNG %d×%d · %s</text>'
        % (
            _html_escape(meta.get("date") or "—"),
            _html_escape(meta.get("dwg") or "WT-FL-LOG"),
            CW,
            CH,
            _html_escape("CLEAN" if clean else "ANNOTATED"),
        )
    )
    parts.append(
        '<text x="64" y="1504" font-family="Courier New,monospace" font-size="8.8"'
        ' fill="#6B5B41" letter-spacing="0.9">SOURCE %s · SCHEMA %s · %s</text>'
        % (
            _html_escape(os.path.basename(model.path)),
            _html_escape((model.meta or {}).get("schema") or "1"),
            _html_escape((model.meta or {}).get("app") or "WtHud"),
        )
    )
    parts.append(
        '<text x="1136" y="1482" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="8.8" fill="#6B5B41" letter-spacing="1">%s · REV %s</text>'
        % (_html_escape(meta.get("project") or "WTHUD FLIGHT LOG"),
           _html_escape(meta.get("rev") or "C"))
    )
    parts.append(
        '<text x="1136" y="1504" text-anchor="end" font-family="Courier New,monospace"'
        ' font-size="8.8" fill="#6B5B41" letter-spacing="1">%s · %s</text>'
        % (_html_escape(sheet_text), _html_escape("CLEAN" if clean else "ANNOTATED"))
    )
    parts.append("</svg>")
    return "".join(parts)



def _debrief_card_source(
    flight_payloads: Sequence[Dict[str, Any]],
    bp: Optional[Dict[str, str]],
    player_name: str = "",
) -> Tuple[Optional[Dict[str, Any]], Dict[str, str]]:
    """复盘卡 / PDF 封面共用的「用哪个架次 + 卡片元信息」选择逻辑。

    多架次时取样本数最多的那一个（与 PNG 复盘卡一致）；没有可用架次时返回
    ``(None, {})``，调用方据此不输出卡片。
    """
    usable = [payload for payload in flight_payloads if payload.get("times")]
    if not usable:
        return None, {}
    main = max(usable, key=lambda item: len(item.get("times") or []))
    meta = dict(bp) if bp else {
        "project": "WTHUD FLIGHT LOG",
        "vehicle": main.get("vehicle") or "—",
        "date": "",
        "rev": "C",
        "dwg": "WT-FL-LOG",
    }
    if player_name:
        meta["player"] = player_name
    return main, meta


def _debrief_host_html(
    model: LogModel,
    flight_payloads: Sequence[Dict[str, Any]],
    bp: Optional[Dict[str, str]],
    player_name: str = "",
    profile: Optional[Any] = None,
) -> str:
    """隐藏容器：内嵌两份复盘卡 SVG（带批注 / 无批注）+ 下载文件名前缀。

    横版 / 竖版各一个容器（``#debrief-src`` / ``#debrief-src-m``），保存设置里的
    「版式」决定导出哪一版卡；两版的 SVG / pattern id 都带后缀，同文档里不撞。
    """
    active = get_profile(profile) if not isinstance(profile, PageProfile) else profile
    main, meta = _debrief_card_source(flight_payloads, bp, player_name)
    if main is None:
        return ""
    stem = os.path.splitext(os.path.basename(model.path))[0]
    prefix = "debrief-%s-" % stem
    mobile = active.key == "mobile"
    host_id = "debrief-src-m" if mobile else "debrief-src"
    suffix = "-m" if mobile else ""
    return (
        '<div id="%s" aria-hidden="true" data-prefix="%s" data-profile="%s">'
        "%s%s"
        "</div>"
        % (
            host_id,
            _html_escape(prefix),
            active.key,
            _debrief_card_svg(model, main, False, meta, suffix=suffix, profile=active),
            _debrief_card_svg(model, main, True, meta, suffix=suffix, profile=active),
        )
    )


#: PDF 封面复用复盘卡的两个版本：``(变体名, clean)``，打印时按批注开关二选一。
PDF_COVER_VARIANTS: Tuple[Tuple[str, bool], ...] = (
    ("annotated", False),
    ("clean", True),
)


def _pdf_cover_html(
    model: LogModel,
    flight_payloads: Sequence[Dict[str, Any]],
    bp: Optional[Dict[str, str]],
    player_name: str = "",
    pdf_total: int = 0,
    profile: Optional[Any] = None,
) -> str:
    """PDF 第 1 页封面：**直接复用** PNG 复盘卡的 SVG（annotated + clean 两份）。

    * 屏幕：``#pdf-cover{display:none}``（CSS），不进 ``.page`` 集合 → 不占翻页、
      不进 pager、不影响 localStorage 页号；
    * 打印 / PDF（方案 A headless 打印 + 方案 B html2canvas）：变成档位物理尺寸
      （横版 3200×1800 / 竖版 1200×1600）的第 1 页，``page-break-after:always``，
      无页边距、整页铺满；
    * 批注联动：打印态里默认显示 annotated 卡，``body.no-annot`` 时换成 clean 卡
      （与正文页「保留批注」开关同一个 class，方案 B 导出前会切这个 class）。

    两份卡的 SVG id / pattern id 都带后缀（横版 ``-cover`` / 竖版 ``-cover-m``），
    避免和 ``#debrief-src`` 里用于 PNG 导出的两份卡撞 id。

    ``pdf_total`` 是完整 PDF 的总页数（封面 + 内容页）。>0 时把卡上的页脚改成
    ``SHEET 01/<pdf_total>``（封面是 PDF 第 1 页）；PNG 复盘卡不传，仍写 01/01。
    """
    active = get_profile(profile) if not isinstance(profile, PageProfile) else profile
    main, meta = _debrief_card_source(flight_payloads, bp, player_name)
    if main is None:
        return ""
    sheet_text = "SHEET 01/%02d" % pdf_total if pdf_total > 0 else "SHEET 01/01"
    suffix = active.card_suffix
    cards = "".join(
        '<div class="pdf-cover-card pdf-cover-%s" data-cover="%s">%s</div>'
        % (
            variant,
            variant,
            _debrief_card_svg(
                model, main, clean, meta, suffix=suffix,
                sheet_text=sheet_text, profile=active,
            ),
        )
        for variant, clean in PDF_COVER_VARIANTS
    )
    mobile = active.key == "mobile"
    cover_id = "pdf-cover-m" if mobile else "pdf-cover"
    return (
        '<div class="pdf-cover%s" id="%s" data-pdf-page="cover"'
        ' data-profile="%s" aria-hidden="true">%s</div>'
        % (" pdf-cover-m" if mobile else "", cover_id, active.key, cards)
    )


# ---------------------------------------------------------------------------
# CSS / JS（内联，无外链）
# ---------------------------------------------------------------------------

def _root_vars(theme: Theme) -> Dict[str, str]:
    """主题 -> ``:root`` CSS 变量表（键名不带 ``--``）。

    基础变量从 :class:`Theme` 的字段派生，细节（按钮/提示框/徽标/打印……）
    由 ``theme.css`` 覆盖；这样 ``CSS_BASE`` 里不出现任何硬编码颜色。
    """
    values: Dict[str, str] = {
        "bg": theme.bg,
        "panel": theme.panel,
        "panel2": theme.panel2,
        "line": theme.line,
        "line-strong": theme.line,
        "text": theme.text,
        "muted": theme.muted,
        "muted2": theme.muted,
        "accent": theme.accent,
        "accent2": theme.accent2,
        "danger": theme.danger,
        "ok": theme.ok,
        "radius": theme.radius,
        "radius-sm": theme.radius_sm,
        "radius-xs": theme.radius_xs,
        "pill": theme.pill,
        "font-ui": theme.font_ui,
        "font-title": theme.font_title,
        "font-num": theme.font_num,
        "body-size": "14px",
        "header-bg": "linear-gradient(180deg,%s,%s)" % (theme.panel, theme.bg),
        "header-border": theme.line,
        "subline-code-bg": theme.panel2,
        "chip-bg": theme.panel,
        "chip-border": theme.line,
        "chip-fg": theme.muted,
        "chip-b": theme.text,
        "btn-bg": theme.panel2,
        "btn-fg": theme.muted,
        "btn-border": theme.line,
        "btn-hover-fg": theme.text,
        "btn-active-bg": _alpha(theme.accent, "2e"),
        "btn-active-fg": theme.text,
        "link": theme.accent,
        "replay-fg": theme.accent2,
        "replay-b": theme.accent2,
        "note-bg": theme.panel2,
        "note-border": theme.line,
        "note-fg": theme.text,
        "note-b": theme.text,
        "pchip-bg": theme.panel,
        "pchip-fg": theme.muted,
        "pchip-b": theme.text,
        "badge-bg": theme.panel,
        "badge-fg": theme.muted,
        "legend-fg": theme.muted,
        "chart-label-fg": theme.text,
        "input-bg": theme.panel2,
        "avg-btn-bg": theme.accent,
        "avg-btn-border": theme.accent,
        "avg-btn-fg": theme.bg,
        "avg-btn-hover-bg": theme.accent2,
        "ghost-fg": theme.muted,
        "avg-msg": theme.accent2,
        "avg-msg-warn": theme.danger,
        "warn-bg": theme.panel2,
        "warn-border": theme.accent2,
        "warn-fg": theme.accent2,
        "card-bg": theme.panel,
        "card-border": theme.line,
        "card-shadow": "none",
        "pager-bg": theme.bg,
        "pager-border": theme.line,
        "dot": theme.line,
        "dot-hover": theme.muted,
        "dot-ring": _alpha(theme.accent, "2e"),
        "hint-fg": theme.muted,
        "side-bg": theme.panel,
        "side-fg": theme.text,
        "side-hover-bg": theme.panel2,
        "tip-bg": theme.bg,
        "tip-border": theme.line,
        "tip-fg": theme.text,
        "tip-strong": theme.text,
        "tip-shadow": "0 10px 30px #00000066",
        "dash-fg": theme.text,
        "avgdash-fg": theme.muted,
        "avg-dash": theme.muted,
        "chart-bg": "transparent",
        "chart-ring": "none",
        "chart-radius": "0",
        "color-scheme": theme.mode,
        "print-bg": theme.bg,
        "print-fg": theme.text,
        "print-header-bg": theme.bg,
        # 审阅批注：屏幕标注条的底色/字色与标记色（蓝图主题在 theme.css 里覆盖）
        "ann-box": theme.panel2,
        "ann-ink": theme.text,
        "ann-mark": theme.danger,
    }
    values.update(theme.css)
    return values


CSS_BASE = """
*{box-sizing:border-box}
html{color-scheme:var(--color-scheme)}
html,body{height:100%;margin:0;padding:0;overflow:hidden}
body{
  background:var(--bg); color:var(--text);
  font-family:var(--font-ui);
  font-size:var(--body-size); line-height:1.5;
  -webkit-font-smoothing:antialiased;
}
.app{height:100%;display:flex;flex-direction:column;min-height:0}
header{
  flex:0 0 auto;display:flex;flex-direction:column;
  padding:11px 22px 8px;border-bottom:1px solid var(--header-border);
  background:var(--header-bg);
}
.hrow{display:flex;align-items:baseline;gap:14px;min-width:0;flex-wrap:wrap}
header h1{
  font-family:var(--font-title);font-size:19px;margin:0;font-weight:650;
  letter-spacing:.3px;white-space:nowrap;
}
.subline{
  color:var(--muted);font-size:12px;margin-top:3px;
  white-space:nowrap;overflow:hidden;text-overflow:ellipsis;
}
.subline code{
  background:var(--subline-code-bg);border:1px solid var(--line);padding:1px 5px;
  border-radius:var(--radius-xs);
}
.flights{margin-left:auto;display:flex;flex-wrap:wrap;gap:6px;align-items:center}
.flights .flabel{font-size:12px;color:var(--muted);margin-right:2px;white-space:nowrap}
.fbtn{
  font-family:inherit;font-size:12px;color:var(--btn-fg);background:var(--btn-bg);
  border:1px solid var(--btn-border);border-radius:var(--pill);padding:3px 11px;cursor:pointer;
  transition:.15s;white-space:nowrap;
}
.fbtn:hover{border-color:var(--accent);color:var(--btn-hover-fg)}
.fbtn.active{background:var(--btn-active-bg);border-color:var(--accent);color:var(--btn-active-fg)}
.fselect{
  font-family:inherit;font-size:12px;color:var(--btn-fg);background:var(--btn-bg);
  border:1px solid var(--btn-border);border-radius:var(--radius-sm);padding:3px 8px;
  cursor:pointer;max-width:240px;
}
.fselect:hover{border-color:var(--accent)}
/* 回放：玩家切换条 / 估算声明 / 概览玩家摘要 */
.players-bar{
  display:flex;flex-wrap:wrap;gap:6px;align-items:center;
  margin-top:6px;font-size:12px;color:var(--muted);
}
.players-bar .flabel{font-size:12px;color:var(--muted);margin-right:2px;white-space:nowrap}
.replay-banner{
  color:var(--replay-fg)!important;font-size:11.5px;white-space:normal!important;
  overflow:visible!important;text-overflow:clip!important;
}
.replay-banner b{color:var(--replay-b)}
.replay-note{
  flex:0 0 auto;background:var(--note-bg);border:1px solid var(--note-border);
  color:var(--note-fg);border-radius:var(--radius-sm);padding:5px 12px;font-size:12px;
}
.replay-note b{color:var(--note-b);margin-right:2px}
.players-strip{flex:0 0 auto;display:flex;flex-wrap:wrap;gap:6px;max-height:58px;overflow:auto}
.pchip{
  font-size:11.5px;color:var(--pchip-fg);background:var(--pchip-bg);
  border:1px solid var(--line);border-radius:var(--radius-xs);padding:2px 8px;
  white-space:nowrap;font-variant-numeric:tabular-nums;
}
.pchip b{color:var(--pchip-b);font-weight:600;margin-right:6px}
main{position:relative;flex:1 1 auto;min-height:0}
.page{position:absolute;inset:0;display:none;flex-direction:column;padding:9px 26px 4px;min-height:0}
.page.active{display:flex}
.page-head{flex:0 0 auto;display:flex;align-items:baseline;gap:12px;flex-wrap:wrap;margin-bottom:4px}
.page-title{font-family:var(--font-title);font-size:16px;font-weight:650}
.page-sub{font-size:12px;color:var(--muted)}
.page-right{
  margin-left:auto;font-size:12px;color:var(--muted);
  font-variant-numeric:tabular-nums;white-space:nowrap;
}
.page-body{flex:1 1 auto;min-height:0;position:relative}
.page-body.single>.flight-view{position:absolute;inset:0}
.flight-view{display:none;flex-direction:column;min-height:0}
.flight-view.active{display:flex}
.badges{
  flex:0 0 auto;display:flex;flex-wrap:wrap;gap:6px;margin-bottom:5px;
  overflow:hidden;max-height:56px;
}
.badges span{
  font-size:11.5px;color:var(--badge-fg);background:var(--badge-bg);border:1px solid var(--line);
  border-radius:var(--radius-xs);padding:2px 8px;font-variant-numeric:tabular-nums;
}
.strip{flex:0 0 auto;margin-bottom:1px}
.strip svg{width:100%;height:34px;display:block;overflow:hidden}
.legend{
  flex:0 0 auto;display:flex;flex-wrap:wrap;gap:13px;font-size:12px;color:var(--legend-fg);
  margin:2px 0 3px;
}
.lg{display:inline-flex;align-items:center;gap:5px;white-space:nowrap}
.lg svg.lg-line{display:inline-block;width:24px;height:8px;flex:0 0 auto;overflow:visible;vertical-align:middle}
.lg i{display:inline-block;width:15px;height:3px;border-radius:2px}
.lg i.dashed{
  background-image:linear-gradient(90deg,var(--dash-fg) 0 60%,transparent 60% 100%)!important;
  background-size:7px 3px;background-repeat:repeat-x;
}
/* ---------- 曲线显示/隐藏：图例即开关 + 右上角工具条 ---------- */
/* 每张图的图例行右侧放「全部显示 / 仅看主线 / 重置」；屏幕可切，打印时整条工具条不出现 */
.legend-row{display:flex;align-items:flex-start;gap:10px;flex-wrap:wrap}
.legend-row .legend{flex:1 1 auto;min-width:0}
.series-bar{flex:0 0 auto;display:flex;align-items:center;gap:4px;margin:2px 0 3px}
.series-btn{
  font-family:var(--font-num);font-size:10.5px;letter-spacing:.04em;
  color:var(--legend-fg);background:transparent;border:1px solid var(--line);
  border-radius:var(--radius-xs);padding:0 7px;line-height:1.6;cursor:pointer;
  transition:.12s;
}
.series-btn:hover{border-color:var(--accent);color:var(--text)}
.series-btn:focus-visible{outline:1px solid var(--accent);outline-offset:1px}
/* 图例项 = 按钮：Tab 可聚焦、Enter/Space 切换、双击 solo */
.lg[data-series]{cursor:pointer;border-radius:3px;padding:0 2px;transition:opacity .12s}
.lg[data-series]:hover{background:rgba(127,127,127,.16)}
.lg[data-series]:focus-visible{outline:1px solid var(--accent);outline-offset:1px}
.lg.series-off{opacity:.42}
.lg.series-off .lg-t{text-decoration:line-through}
/* 曲线 / 面积填充 / 断口桥 / 批注圈（SVG 内）与批注对照行（图下）一起隐藏；
   事件类批注（死亡 / 击落 / 数据中断）没有 data-series，不受影响，始终显示 */
svg [data-series].series-off{display:none}
.ann-legend .ai.series-off{display:none}
.chart-wrap{
  flex:1 1 auto;min-height:0;position:relative;background:var(--chart-bg);
  box-shadow:var(--chart-ring);border-radius:var(--chart-radius);
}
.chart-svg{width:100%;height:100%;display:block;overflow:hidden}
.chart-svg text{font-family:var(--font-num)}
.empty{
  flex:1 1 auto;display:flex;align-items:center;justify-content:center;
  color:var(--muted);font-size:13px;
}
/* ---------- 批注对照表（legend）：图上只有 ① IAS_MAX，图下列全称 / 值 / 时间 ---------- */
.ann-legend{
  flex:0 0 auto;display:flex;flex-wrap:wrap;align-items:baseline;gap:1px 16px;
  margin:3px 0 0;padding-top:3px;border-top:1px dotted var(--line);
  font-family:var(--font-num);font-size:11px;line-height:1.5;
  color:var(--muted);letter-spacing:.02em;
}
.ann-legend .ai{white-space:nowrap}
.ann-legend .ai-h{
  font-size:9.5px;letter-spacing:.22em;color:var(--muted);
  text-transform:uppercase;opacity:.75;margin-right:2px;
}
body.no-annot .ann-legend{display:none!important}
/* 速度页：平均速度 / 手动统计范围（只在第 2 页出现） */
.speed-body{display:flex;flex-direction:column;min-height:0}
.speed-views{position:relative;flex:1 1 auto;min-height:0}
.speed-views>.flight-view{position:absolute;inset:0}
.avgbar{
  flex:0 0 auto;display:flex;align-items:center;gap:20px;flex-wrap:wrap;
  background:var(--panel);border:1px solid var(--line);border-radius:var(--radius);
  padding:6px 13px;margin-bottom:5px;font-variant-numeric:tabular-nums;
}
.avgbar .avg-title{font-size:12px;color:var(--muted);line-height:1.35;white-space:nowrap}
.avgbar .avg-title b{display:block;font-size:13px;color:var(--text);font-weight:600}
.avg-vals{display:flex;gap:18px;flex-wrap:wrap}
.avg-val{display:flex;flex-direction:column;line-height:1.15}
.avg-val b{font-size:19px;font-weight:650;letter-spacing:.2px;white-space:nowrap}
.avg-k{display:inline-flex;align-items:center;gap:5px;font-size:10.5px;color:var(--muted);white-space:nowrap}
.avgdash{
  display:inline-block;width:13px;height:3px;border-radius:2px;
  background-image:linear-gradient(90deg,currentColor 0 60%,transparent 60% 100%);
  background-size:7px 3px;background-repeat:repeat-x;
}
.avg-ctl{display:flex;align-items:center;gap:8px;margin-left:auto;flex-wrap:wrap}
.avg-range{display:flex;align-items:center;gap:5px;font-size:12px;color:var(--muted);white-space:nowrap}
.avg-dash{color:var(--avg-dash)}
.avg-input{
  width:82px;font-family:inherit;font-size:12.5px;color:var(--text);background:var(--input-bg);
  border:1px solid var(--line);border-radius:var(--radius-xs);padding:3px 6px;
  font-variant-numeric:tabular-nums;
}
.avg-input:focus{outline:none;border-color:var(--accent)}
.avg-input:disabled{opacity:.45}
.avg-btn{
  font-family:inherit;font-size:12.5px;color:var(--avg-btn-fg);background:var(--avg-btn-bg);
  border:1px solid var(--avg-btn-border);border-radius:var(--radius-xs);
  padding:4px 12px;cursor:pointer;transition:.15s;
}
.avg-btn:hover{background:var(--avg-btn-hover-bg);border-color:var(--accent)}
.avg-btn.ghost{background:var(--panel2);border-color:var(--line);color:var(--ghost-fg)}
.avg-btn.ghost:hover{border-color:var(--accent);color:var(--text)}
.avg-meta{
  flex-basis:100%;display:flex;gap:12px;align-items:baseline;flex-wrap:wrap;
  font-size:11.5px;color:var(--muted);margin-top:1px;min-height:14px;
}
.avg-msg{color:var(--avg-msg)}
.avg-msg.warn{color:var(--avg-msg-warn)}
/* SVG 里的平均速度图层不拦截悬停 */
.avg-band,.avg-edge,.avg-line{pointer-events:none}
/* 数据中断图层（淡灰竖带 / 斜纹 / 虚线贝塞尔桥）同样不拦截悬停 */
.gap-band,.gap-hatch,.gap-bridge{pointer-events:none}
.lg i.avgdash{
  background-image:linear-gradient(90deg,var(--avgdash-fg) 0 60%,transparent 60% 100%);
  background-size:7px 3px;background-repeat:repeat-x;
}
/* 概览页 */
.ovwrap{position:absolute;inset:0;display:flex;flex-direction:column;gap:9px;min-height:0}
.cards{flex:0 0 auto;display:grid;grid-template-columns:repeat(auto-fit,minmax(168px,1fr));gap:8px}
.card{
  background:var(--card-bg);border:1px solid var(--card-border);border-radius:var(--radius);
  padding:7px 11px;box-shadow:var(--card-shadow);
}
.card .k{font-size:12px;color:var(--muted)}
.card b{
  display:block;font-size:17px;font-weight:650;letter-spacing:.2px;
  font-variant-numeric:tabular-nums;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;
}
.card span{
  display:block;font-size:11.5px;color:var(--muted);margin-top:1px;
  white-space:nowrap;overflow:hidden;text-overflow:ellipsis;
}
/* 概览卡片 / 数据完整性：显示范围 = 选区时变成主题色，标签后缀「（区间）」
   （data-ov-scope 由内联 JS 切换；打印 / PDF 里同样可见） */
.cards[data-ov-scope="sel"] .card b{color:var(--accent)}
.cards[data-ov-scope="sel"] .card .k::after{content:"（区间）";color:var(--accent);font-size:11px}
.integrity[data-ov-scope="sel"]{color:var(--accent)}
/* 概览「数据完整性」：样本 / 空洞 / 最大间隔 / >1 s 中断（口径见 title 提示） */
.integrity{
  flex:0 0 auto;display:flex;align-items:baseline;gap:6px;flex-wrap:wrap;
  font-family:var(--font-num);font-size:11.5px;color:var(--muted);
  font-variant-numeric:tabular-nums;letter-spacing:.02em;margin-top:-2px;
}
.warn{
  flex:0 0 auto;background:var(--warn-bg);border:1px solid var(--warn-border);color:var(--warn-fg);
  border-radius:var(--radius-sm);padding:6px 12px;font-size:12.5px;max-height:64px;overflow:auto;
}
.warn ul{margin:3px 0 0;padding-left:18px}
.ovchart{flex:1 1 auto;min-height:0;position:relative}
.ovchart>.flight-view{position:absolute;inset:0}
/* 全局总览页（多图堆叠） */
.stackwrap{position:absolute;inset:0;display:flex;flex-direction:column;gap:5px;min-height:0}
.stack-item{flex:1 1 0;min-height:0;display:flex;flex-direction:column}
.chart-label{flex:0 0 auto;font-size:12.5px;font-weight:650;color:var(--chart-label-fg)}
.chart-label span{font-weight:400;color:var(--muted);margin-left:8px;font-size:11.5px}
.stack-item .legend{margin:0 0 2px;font-size:11.5px}
/* 舵面 / 配平 / 指令轴页（姿态页之后 / 全局总览之前）：顶部信息条 + 4 张面板竖排 + 底注 */
.surface-body{display:flex;flex-direction:column;min-height:0}
.surface-views{position:relative;flex:1 1 auto;min-height:0}
.surface-views>.flight-view{position:absolute;inset:0}
.surface-meta{
  flex:0 0 auto;display:flex;flex-wrap:wrap;align-items:baseline;gap:3px 7px;
  font-family:var(--font-num);font-size:10.5px;line-height:1.5;color:var(--muted);
  margin:0 0 3px;font-variant-numeric:tabular-nums;letter-spacing:.02em;
}
.surface-meta .sm-chip{
  background:var(--panel);border:1px solid var(--line);border-radius:var(--radius-xs);
  padding:0 7px;white-space:nowrap;
}
.surface-meta .sm-chip b{color:var(--text);font-weight:600;margin-right:5px}
.surface-meta .sm-chip i{
  display:inline-block;width:9px;height:3px;border-radius:1px;margin-right:4px;
  vertical-align:middle;
}
.surface-stack{flex:1 1 auto;min-height:0;display:flex;flex-direction:column;gap:3px}
.surface-stack .stack-item{flex:1 1 0;min-height:0}
.surface-stack .chart-label{font-size:12px}
.surface-stack .chart-label span{font-size:11px;margin-left:6px}
.surface-stack .legend{font-size:10.5px;gap:10px;margin:0 0 1px}
.surface-stack .lg svg.lg-line{width:22px;height:7px}
/* 缺字段：写「该窗口没有…数据」，不画 0 线（None ≠ 0） */
.surface-empty{
  display:flex;align-items:center;padding:0 5px;font-size:11.5px;color:var(--muted);
  border:1px dashed var(--line);border-radius:var(--radius-xs);
  font-family:var(--font-num);letter-spacing:.02em;
}
.surface-stack .surface-hint{color:var(--muted);font-style:normal}
.surface-stack .trim-note{color:var(--muted)}
.surface-note{
  flex:0 0 auto;margin-top:2px;padding-top:2px;border-top:1px dotted var(--line);
  font-size:10px;line-height:1.45;color:var(--muted);letter-spacing:.01em;
}
/* 翻页控件 */
.pager{
  flex:0 0 auto;display:flex;align-items:center;justify-content:center;gap:14px;
  padding:7px 22px 9px;border-top:1px solid var(--pager-border);background:var(--pager-bg);
  position:relative;
}
.pbtn{
  font-family:inherit;font-size:13px;color:var(--text);background:var(--btn-bg);
  border:1px solid var(--btn-border);border-radius:var(--pill);padding:5px 15px;
  cursor:pointer;transition:.15s;
}
.pbtn:hover:not(:disabled){border-color:var(--accent);color:var(--btn-hover-fg)}
.pbtn:disabled{opacity:.35;cursor:default}
.page-label{
  font-size:13px;color:var(--text);font-variant-numeric:tabular-nums;
  min-width:104px;text-align:center;
}
.dots{display:flex;gap:7px;align-items:center}
.dot{
  width:9px;height:9px;padding:0;border:0;border-radius:50%;background:var(--dot);
  cursor:pointer;transition:.15s;
}
.dot:hover{background:var(--dot-hover)}
.dot.active{background:var(--accent);box-shadow:0 0 0 3px var(--dot-ring)}
.hint{
  position:absolute;right:16px;bottom:12px;font-size:11.5px;color:var(--hint-fg);
  white-space:nowrap;
}
.side{
  position:absolute;top:50%;transform:translateY(-50%);z-index:6;width:32px;height:76px;
  display:flex;align-items:center;justify-content:center;font-size:22px;line-height:1;
  color:var(--side-fg);background:var(--side-bg);border:1px solid var(--line);cursor:pointer;
  font-family:inherit;border-radius:var(--radius-sm);transition:.15s;
}
.side:hover:not(:disabled){border-color:var(--accent);color:var(--text);background:var(--side-hover-bg)}
.side:disabled{opacity:.22;cursor:default}
.side.prev{left:3px}
.side.next{right:3px}
.tip{
  position:fixed;z-index:999;display:none;pointer-events:none;
  background:var(--tip-bg);border:1px solid var(--tip-border);border-radius:var(--radius-sm);
  padding:8px 11px;font-size:12px;color:var(--tip-fg);
  box-shadow:var(--tip-shadow);min-width:180px;
}
.tip .tip-t{
  font-weight:650;margin-bottom:5px;color:var(--tip-strong);
  font-variant-numeric:tabular-nums;
}
.tip table{border-collapse:collapse;width:100%}
.tip td{padding:1px 0;vertical-align:top}
.tip td.v{
  text-align:right;padding-left:14px;font-variant-numeric:tabular-nums;white-space:nowrap;
}
.tip td i{display:inline-block;width:8px;height:8px;border-radius:50%;margin-right:6px}
a{color:var(--link)}
/* 等宽数字：座舱/手册/战术主题下所有读数统一用 --font-num */
.card b,.avg-val b,.page-label,.page-right,.badges span,.pchip,.avg-input,.avg-meta,
.tip .tip-t,.tip td.v{font-family:var(--font-num)}
@media (max-width:1000px){
  .hint{display:none}
  .side{width:26px;height:60px;font-size:18px}
}
@media (max-width:760px){
  .side{display:none}
  header{padding:9px 12px 6px}
  .page{padding:7px 12px 3px}
  .cards{grid-template-columns:repeat(auto-fit,minmax(140px,1fr))}
}
@media (max-height:660px){
  .strip svg{height:26px}
  .legend{font-size:11px;margin:0 0 2px}
  .badges{max-height:28px}
  .cards .card b{font-size:15px}
}
/* ---------- 审阅批注：屏幕层 / 打印层 ---------- */
/* 打印层默认藏起来；@media print 里反过来（见 CSS_PRINT），body.no-annot 再关掉。 */
.ann-print{display:none}
.ann-box{fill:var(--ann-box)}
.ann-ink{fill:var(--ann-ink)}
.ann-mark{stroke:var(--ann-mark);fill:none;stroke-width:1.4}
.ann-mark-fill{fill:var(--ann-mark)}
.ann-crayon{fill:none;stroke:#B0362A;stroke-linecap:round;stroke-linejoin:round}
.ann-crayon-arrow{fill:none;stroke:#B0362A;stroke-width:2;stroke-linecap:round}
.ann-type{font-family:"Courier New",Consolas,monospace;fill:#9E2F26;letter-spacing:.02em}
.ann-num{font-family:"Courier New",Consolas,monospace;fill:#9E2F26}
/* 区间批注（Es 断崖）：同一曲线 [t0,t1] 上的加粗红线 + 红字标注条（不再画竖带 / 括号） */
.es-highlight-path{pointer-events:none}
.es-highlight-dot{pointer-events:none}
.es-range-label{fill:#8E2A24;font-family:"Courier New",Consolas,monospace;
  letter-spacing:.02em}
/* ---------- 页眉「保存」按钮 + 保存设置二级页（模态） ---------- */
.header-save{
  margin-left:10px;font-family:var(--font-num);font-size:12.5px;letter-spacing:.1em;
  color:var(--btn-active-fg);background:var(--btn-active-bg);border:1px solid var(--accent);
  border-radius:var(--radius-xs);padding:4px 16px;cursor:pointer;white-space:nowrap;
}
.header-save:hover{background:var(--accent);color:var(--bg)}
.save-modal{position:fixed;inset:0;z-index:200;display:flex;align-items:center;
  justify-content:center}
.save-modal[hidden]{display:none!important}
.save-backdrop{position:absolute;inset:0;background:#02101fd9}
.save-dialog{position:relative;width:520px;max-width:calc(100vw - 40px);
  background:var(--panel);border:1.4px solid var(--accent);border-radius:var(--radius);
  box-shadow:0 30px 80px #00000099;color:var(--text);font-family:var(--font-ui);
  padding:0;outline:none}
.save-head{display:flex;align-items:baseline;justify-content:space-between;gap:12px;
  padding:14px 22px 11px;border-bottom:1px solid var(--line)}
.save-head b{font-family:var(--font-title);font-size:19px;letter-spacing:1.4px}
.save-head span{font-family:var(--font-num);font-size:9.5px;letter-spacing:.26em;
  color:var(--muted)}
.save-body{padding:16px 22px 8px;display:flex;flex-direction:column;gap:14px}
.save-group{border:1px solid var(--line);padding:10px 13px;border-radius:var(--radius-xs);
  background:var(--panel2)}
.save-label{font-family:var(--font-num);font-size:9.5px;letter-spacing:.24em;
  color:var(--muted);margin-bottom:8px}
.save-opt{display:flex;align-items:flex-start;gap:10px;padding:7px 2px;cursor:pointer}
.save-opt+.save-opt{border-top:1px dotted var(--line)}
.save-opt input,.save-check input{margin-top:3px;accent-color:var(--accent)}
.save-opt b{display:block;font-size:13.5px;letter-spacing:.3px}
.save-opt i,.save-check i{display:block;font-style:normal;font-family:var(--font-num);
  font-size:10.5px;color:var(--muted);letter-spacing:.06em;margin-top:1px}
.save-check{display:flex;align-items:flex-start;gap:10px;padding:2px;cursor:pointer}
.save-check b{display:block;font-size:13.5px}
.save-foot{display:flex;justify-content:flex-end;gap:10px;padding:12px 22px 16px;
  border-top:1px solid var(--line)}
.save-foot .save-btn{font-family:var(--font-num);font-size:12.5px;letter-spacing:.1em;
  padding:7px 20px;cursor:pointer}
.save-btn{background:var(--btn-active-bg);color:var(--btn-active-fg);
  border:1px solid var(--accent);border-radius:var(--radius-xs)}
.save-btn.ghost{background:transparent;color:var(--ghost-fg)}
body.modal-open{overflow:hidden}
/* PNG 复盘卡隐藏容器：横版 #debrief-src / 竖版 #debrief-src-m 都移到屏外，不占版面 */
#debrief-src,#debrief-src-m{
  position:absolute;left:-10000px;top:0;width:1px;height:1px;overflow:hidden}
/* ---------- 框选时间段（图表拖拽框选 / 双击复位 / 显示范围切换） ---------- */
.brush-bar{
  display:flex;align-items:center;gap:12px;flex-wrap:wrap;margin-top:5px;
  font-size:11.5px;color:var(--muted);line-height:1.35;
}
.brush-bar .brush-sel{display:inline-flex;align-items:baseline;gap:6px;min-width:0}
.brush-bar .brush-sel b{font-family:var(--font-num);font-size:12px;color:var(--text);
  letter-spacing:.05em;font-weight:600}
.brush-bar[data-selection="yes"] .brush-sel b{color:var(--accent)}
.brush-scope{display:inline-flex;border:1px solid var(--line);border-radius:var(--radius-xs);
  overflow:hidden;flex:0 0 auto}
.brush-btn{
  font-family:inherit;font-size:11.5px;color:var(--btn-fg);background:var(--btn-bg);
  border:0;border-right:1px solid var(--line);padding:2px 10px;cursor:pointer;white-space:nowrap;
}
.brush-btn:last-child{border-right:0}
.brush-btn.active{background:var(--btn-active-bg);color:var(--btn-active-fg)}
.brush-btn:disabled{opacity:.45;cursor:not-allowed}
.brush-reset{
  font-family:inherit;font-size:11.5px;color:var(--ghost-fg);background:transparent;
  border:1px solid var(--line);border-radius:var(--radius-xs);padding:2px 11px;cursor:pointer;
  white-space:nowrap;
}
.brush-reset:not(:disabled){color:var(--accent);border-color:var(--accent);
  box-shadow:inset 0 0 0 1px var(--accent)}
.brush-reset:disabled{opacity:.45;cursor:not-allowed}
.brush-scope-state{font-size:11px;color:var(--accent);white-space:nowrap;
  font-family:var(--font-num);letter-spacing:.02em}
/* 拖拽中的半透明选区矩形（直接画在 SVG 里，随 preserveAspectRatio 拉伸） */
.brush-rect{fill:var(--accent);fill-opacity:.16;stroke:var(--accent);stroke-width:1.2;
  stroke-dasharray:4 3;pointer-events:none}
.brush-edge{stroke:var(--accent);stroke-width:1;stroke-dasharray:3 3;opacity:.75;
  pointer-events:none}
.chart-svg.is-brushable{cursor:crosshair}
/* 保存设置里的「选区」提示行 */
.save-sel{font-size:12px;line-height:1.5}
.save-sel b{display:block;font-family:var(--font-num);font-size:10.5px;color:var(--muted);
  letter-spacing:.05em;margin-top:2px}
.save-sel.warn b{color:var(--avg-msg-warn,#A8322B)}
.save-dialog{max-height:calc(100vh - 32px);overflow:auto}

/* PDF 封面（第 1 页，两版各一个）：屏幕不显示、也不在 .page 集合里 → 不占翻页 / 不进 pager /
   不影响 localStorage 页号；只在 @media print 与方案 B 的 .pdf-capture 里变成整页。 */
#pdf-cover,#pdf-cover-m{display:none}
"""

#: 方案 B（找不到 Edge/Chrome 时在浏览器内生成 PDF）的「打印态仿真」基础布局。
#: html2canvas 只能读屏幕样式，导出时给 ``<body>`` 挂 ``.pdf-capture``，
#: 把每一页摆成**设计尺寸**的纸（横版 1600×900 / 竖版 1200×1600）、隐藏交互层、
#: 只留打印批注层；清晰度由 html2canvas 的 ``scale`` 乘（标准 = 半分辨率），
#: 所以这里**不能**用 zoom（否则 html2canvas 抓不到正确尺寸）。
def _capture_base_css() -> str:
    d = PROFILES["desktop"]
    m = PROFILES["mobile"]
    return """
body.pdf-capture{height:auto!important;overflow:visible!important}
body.pdf-capture .stage{
  position:static!important;display:block!important;inset:auto!important;overflow:visible!important}
body.pdf-capture .app{
  width:auto!important;height:auto!important;transform:none!important;display:block!important}
body.pdf-capture main{
  position:static!important;display:block!important;min-height:0!important;height:auto!important}
body.pdf-capture #pages-mobile{display:none!important}
body.pdf-capture[data-export-profile="mobile"] #pages{display:none!important}
body.pdf-capture[data-export-profile="mobile"] #pages-mobile{display:block!important}
body.pdf-capture .page{
  position:relative!important;inset:auto!important;display:flex!important;
  min-height:0!important;margin:0!important;overflow:hidden!important;
  page-break-after:auto!important;
}
body.pdf-capture #pages>.page{width:%dpx!important;height:%dpx!important}
body.pdf-capture #pages-mobile>.page{width:%dpx!important;height:%dpx!important}
body.pdf-capture .pdf-cover{
  position:relative!important;display:block!important;margin:0!important;
  padding:0!important;overflow:hidden!important;background:#F6F1E3!important;
}
body.pdf-capture #pages>.pdf-cover{width:%dpx!important;height:%dpx!important}
body.pdf-capture #pages-mobile>.pdf-cover{width:%dpx!important;height:%dpx!important}
body.pdf-capture .pdf-cover-card{display:block!important;width:100%%!important;
  height:100%%!important;line-height:0}
body.pdf-capture .pdf-cover-card svg{display:block!important;width:100%%!important;
  height:100%%!important}
body.pdf-capture .pdf-cover-clean{display:none!important}
body.pdf-capture.no-annot .pdf-cover-annotated{display:none!important}
body.pdf-capture.no-annot .pdf-cover-clean{display:block!important}
body.pdf-capture .pager,body.pdf-capture .side,body.pdf-capture .hint,
body.pdf-capture .header-save,body.pdf-capture .save-modal,
body.pdf-capture #debrief-src,body.pdf-capture #debrief-src-m,
body.pdf-capture #tip{display:none!important}
body.pdf-capture .series-bar{display:none!important}
body.pdf-capture .ann-screen{display:none!important}
body.pdf-capture .ann-print{display:inline!important}
body.pdf-capture.no-annot .ann-print{display:none!important}
body.pdf-capture.no-annot .ann-legend{display:none!important}
""" % (
        d.design_w,
        d.design_h,
        m.design_w,
        m.design_h,
        d.design_w,
        d.design_h,
        m.design_w,
        m.design_h,
    )


CSS_PRINT = """
@media print{
  html,body{height:auto;overflow:visible}
  body{
    background:var(--print-bg);color:var(--print-fg);
    -webkit-print-color-adjust:exact;print-color-adjust:exact;
  }
  .app{height:auto}
  header{background:var(--print-header-bg);border-color:var(--line)}
  main{position:static}
  .page{
    position:relative;inset:auto;display:flex!important;
  }
  /* PDF 封面：第 1 页 = PNG 复盘卡（无页边距、整页铺满）。
     封面用独立容器而不是 .page：屏幕翻页 / pager / localStorage 页号都不受影响。
     尺寸（1600×900 设计 / 3200×1800 物理）由 _print_page_css() 按档位定义。 */
  #pdf-cover,#pdf-cover-m{
    position:relative;display:block;margin:0;padding:0;
    overflow:hidden;background:#F6F1E3;
    page-break-after:always;break-after:page;
  }
  .pdf-cover-card{display:block;width:100%;height:100%;line-height:0}
  .pdf-cover-card svg{display:block;width:100%;height:100%}
  /* 批注开关联动：默认 annotated 卡，body.no-annot 时换成 clean 卡 */
  .pdf-cover .pdf-cover-clean,.pdf-cover-m .pdf-cover-clean{display:none}
  body.no-annot .pdf-cover .pdf-cover-annotated,
  body.no-annot .pdf-cover-m .pdf-cover-annotated{display:none}
  body.no-annot .pdf-cover .pdf-cover-clean,
  body.no-annot .pdf-cover-m .pdf-cover-clean{display:block}
  .page-body{min-height:420px}
  .flight-view{display:none!important}
  .flight-view.active{display:flex!important}
  .pager,.side,.hint,.header-save,.save-modal,#debrief-src,#debrief-src-m,#tip{display:none}
  /* 框选控件 / 拖拽选区框只属于屏幕交互，打印与 PDF 不出现 */
  .brush-bar,.brush-rect,.brush-edge{display:none!important}
  /* 曲线显示/隐藏：WYSIWYG —— 打印/PDF 只保留当前可见曲线。
     工具条不打印；被隐藏的 path/area/断口桥/批注圈和图例行（含图例项）整块不出现 */
  .series-bar{display:none!important}
  .series-off{display:none!important}
  .card{box-shadow:none}
  /* 批注：打印层显示手绘圈 + 打字机短注，屏幕层隐藏；关闭批注时整层隐藏 */
  .ann-screen{display:none!important}
  .ann-print{display:inline}
  body.no-annot .ann-print{display:none!important}
}
"""


def _css(theme: Theme) -> str:
    """把主题配置渲染成完整内联 CSS（变量 + 结构样式 + 主题纹理 + 打印）。"""
    root = ":root{" + "".join(
        "--%s:%s;" % (key, value) for key, value in _root_vars(theme).items()
    ) + "}"
    # 主题打印覆盖必须包在 @media print 里，否则会污染屏幕样式
    print_extra = ("@media print{" + theme.print_css + "}") if theme.print_css else ""
    # 打印时把 SVG 里的深色曲线/网格按主题配置换成纸上的墨色（属性选择器只影响
    # 内联 SVG 的 stroke/fill 属性值，屏幕样式完全不变）。
    chart_rules = ""
    if theme.print_chart:
        pairs: Dict[str, str] = {}
        # 曲线/网格颜色可能重复（ias / alt / pitch 都是正文色），只保留第一次映射，
        # 否则后出现的装饰色（avg_band 等）会把主曲线改成红色。
        for key, new_color in theme.print_chart.items():
            old_color = theme.chart.get(key)
            if old_color and old_color != new_color and old_color not in pairs:
                pairs[old_color] = new_color
        chart_rules = "".join(
            '[stroke="%s"]{stroke:%s!important}[fill="%s"]{fill:%s!important}'
            % (old, new, old, new)
            for old, new in pairs.items()
        )
    chart_print = ("@media print{" + chart_rules + "}") if chart_rules else ""
    # 方案 B（浏览器内生成 PDF）：html2canvas 只能读屏幕样式，所以把 @media print
    # 的纸张 / 批注 / 墨色规则复制成 ``body.pdf-capture`` 作用域，导出瞬间挂上/摘掉。
    capture = _capture_base_css() + _pdf_capture_css(theme, chart_rules)
    return (
        root + "\n" + CSS_BASE + theme.extra_css + CSS_PRINT + chart_print
        + capture + print_extra
    )


def _profile_css() -> str:
    """屏幕舞台 + 两版页面共用的档位 CSS（尺寸由 :data:`PROFILES` 生成）。

    * 屏幕：固定 1600×900 设计画布（16:9），JS 按 ``--stage-scale`` 等比缩放到窗口；
    * 竖版页面在屏幕上隐藏，只在导出（打印 / PDF）时启用；
    * 竖版字号相对 1200 宽更大（同一份 CSS 在更窄的页面上排），图例更积极换行。
    """
    d = PROFILES["desktop"]
    m = PROFILES["mobile"]
    return """
/* ===== 屏幕舞台：16:9 设计画布 + 等比缩放（JS 设 --stage-scale） ===== */
.stage{position:fixed;inset:0;display:flex;align-items:center;justify-content:center;
  overflow:hidden}
.app{width:%dpx;height:auto;transform-origin:center center;
  transform:scale(var(--stage-scale,1))}
#pages{flex:0 0 %dpx;height:%dpx;min-height:0}
#pages-mobile{display:none}
.pages-mobile{display:none!important}
/* ===== 竖版页面（只在导出时可见）：窄页面 → 字号相对更大、图例换行、卡片两列 ===== */
#pages-mobile .page{padding:32px 34px 42px}
#pages-mobile .cards{grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}
#pages-mobile .card b{font-size:18px}
#pages-mobile .legend{gap:4px 12px;font-size:12.5px}
#pages-mobile .legend-row{gap:6px}
#pages-mobile .surface-stack .legend{gap:3px 10px;font-size:11px}
#pages-mobile .surface-meta{font-size:11.5px;gap:4px 8px}
#pages-mobile .surface-note{font-size:11px}
#pages-mobile .page-title{font-size:19px}
#pages-mobile .page-sub,#pages-mobile .page-right{font-size:12.5px}
#pages-mobile .chart-label{font-size:13.5px}
#pages-mobile .chart-label span{font-size:12px}
#pages-mobile .ann-legend{font-size:12px}
#pages-mobile .bp-foot{font-size:10px;left:36px;right:32px;bottom:%dpx}
#pages-mobile .bp-tb b{font-size:10.5px}
#pages-mobile .bp-tb em{font-size:8px}
#pages-mobile .bp-sheet,#pages-mobile .bp-sheet-print{padding:0 10px}
#pages-mobile .avgbar{gap:16px}
#pages-mobile .avg-val b{font-size:21px}
#pages-mobile .strip svg{height:44px}
/* 竖版图例竖排：堆叠页（舵面 / 全局）信息密度高，图例换行更像清单 */
#pages-mobile .surface-stack .legend-row .legend{flex-direction:column;align-items:flex-start}
""" % (d.design_w, d.design_h, d.design_h, m.footer_bottom)


def _print_page_css() -> str:
    """打印 / PDF 页面尺寸：按档位 + 清晰度生成 ``@page`` 与两套页面的物理尺寸。

    * 高清：横版 3200×1800、竖版 1200×1600（设计画布按 zoom = 物理/设计 放大）；
    * 标准：横版 1600×900、竖版 600×800（zoom 减半）——字号 / 版式完全不变，
      只是整页按比例缩小，所以标准与高清的 PDF 页码 / 页脚文字一模一样；
    * 用命名页（``@page d-high`` 等）让一份 HTML 同时支持四种页面尺寸；
      ``body[data-export-profile]`` / ``body[data-clarity]`` 决定打印哪一版。
    """
    d = PROFILES["desktop"]
    m = PROFILES["mobile"]
    # (物理宽, 物理高) 给 @page；(设计宽, 设计高, zoom) 给 .page —— zoom 把设计坐标放大到物理像素
    d_phys = (d.width, d.height)
    d_std = (d.standard_width, d.standard_height)
    m_phys = (m.width, m.height)
    m_std = (m.standard_width, m.standard_height)
    d_high_rule = (d.design_w, d.design_h, d.render_scale_high)
    d_std_rule = (d.design_w, d.design_h, d.render_scale(CLARITY_STANDARD))
    m_high_rule = (m.design_w, m.design_h, m.render_scale_high)
    m_std_rule = (m.design_w, m.design_h, m.render_scale(CLARITY_STANDARD))

    def _page_rule(name: str, size: Tuple[int, int]) -> str:
        return "@page %s{size:%dpx %dpx;margin:0}" % (name, size[0], size[1])

    def _layer_rules(sel: str, name: str, rule: Tuple[int, int, float]) -> str:
        return (
            "%s{page:%s;width:%dpx!important;height:%dpx!important;zoom:%.4f}"
            % (sel, name, rule[0], rule[1], rule[2])
        )

    return "\n".join(
        [
            _page_rule("d-high", d_phys),
            _page_rule("d-std", d_std),
            _page_rule("m-high", m_phys),
            _page_rule("m-std", m_std),
            "@media print{",
            "  .stage{position:static!important;display:block!important;inset:auto!important;"
            "overflow:visible!important}",
            "  .app{width:auto!important;height:auto!important;transform:none!important;"
            "display:block!important}",
            "  main{display:block!important;position:static!important;height:auto!important;"
            "min-height:0!important}",
            "  #pages-mobile{display:none!important}",
            '  body[data-export-profile="mobile"] #pages{display:none!important}',
            '  body[data-export-profile="mobile"] #pages-mobile{display:block!important}',
            "  #pages>.page,#pages>.pdf-cover{page-break-after:always;break-after:page;"
            "overflow:hidden;padding:32px 34px 42px;position:relative!important;"
            "inset:auto!important;display:flex!important;flex-direction:column;margin:0}",
            "  #pages-mobile>.page,#pages-mobile>.pdf-cover{page-break-after:always;"
            "break-after:page;overflow:hidden;padding:32px 34px 42px;position:relative!important;"
            "inset:auto!important;display:flex!important;flex-direction:column;margin:0}",
            "  #pages>.pdf-cover,#pages-mobile>.pdf-cover{display:block!important;"
            "padding:0!important;background:#F6F1E3}",
            "  #pages>.page:last-child,#pages-mobile>.page:last-child,"
            "#pages>.pdf-cover:last-child,#pages-mobile>.pdf-cover:last-child"
            "{page-break-after:auto;break-after:auto}",
            "  " + _layer_rules("#pages>.page,#pages>.pdf-cover", "d-high", d_high_rule),
            "  " + _layer_rules("#pages-mobile>.page,#pages-mobile>.pdf-cover", "m-high",
                                m_high_rule),
            '  body[data-clarity="standard"] #pages>.page,'
            'body[data-clarity="standard"] #pages>.pdf-cover'
            + "{page:d-std;width:%dpx!important;height:%dpx!important;zoom:%.4f}"
            % (d_std_rule[0], d_std_rule[1], d_std_rule[2]),
            '  body[data-clarity="standard"] #pages-mobile>.page,'
            'body[data-clarity="standard"] #pages-mobile>.pdf-cover'
            + "{page:m-std;width:%dpx!important;height:%dpx!important;zoom:%.4f}"
            % (m_std_rule[0], m_std_rule[1], m_std_rule[2]),
            "}",
        ]
    )


def _scope_css(css: str, scope: str = "body.pdf-capture") -> str:
    """把一段（打印用）CSS 规则整体加前缀，变成 ``body.pdf-capture`` 作用域。

    ``@page`` 丢掉（屏幕仿真不需要纸张设置），``html`` / ``body`` 选择器合并到
    ``body.pdf-capture`` 本身，``body.no-annot ...`` 变成 ``body.pdf-capture.no-annot ...``。
    """
    css = re.sub(r"/\*.*?\*/", "", css, flags=re.S)
    css = re.sub(r"@page\s*\{[^{}]*\}", "", css)
    out: List[str] = []
    for match in re.finditer(r"([^{}]+)\{([^{}]*)\}", css):
        selectors = [part.strip() for part in match.group(1).split(",") if part.strip()]
        if not selectors:
            continue
        scoped: List[str] = []
        for selector in selectors:
            if selector in ("html", "body"):
                scoped.append(scope)
            elif selector.startswith("body."):
                scoped.append(scope + selector[len("body"):])
            elif selector.startswith("html "):
                scoped.append(scope + " " + selector[len("html "):])
            elif selector.startswith("body "):
                scoped.append(scope + " " + selector[len("body "):])
            elif selector.startswith("@"):
                continue
            else:
                scoped.append(scope + " " + selector)
        if scoped:
            out.append(",".join(scoped) + "{" + match.group(2) + "}")
    return "".join(out)


def _pdf_capture_css(theme: Theme, chart_rules: str = "") -> str:
    """方案 B 的打印态仿真 CSS：通用打印布局 + 主题打印覆盖 + 打印墨色映射。"""
    inner = CSS_PRINT
    start = inner.find("@media print{")
    if start >= 0:
        depth = 0
        end = start + len("@media print{")
        for index in range(start + len("@media print{") - 1, len(inner)):
            char = inner[index]
            if char == "{":
                depth += 1
            elif char == "}":
                depth -= 1
                if depth == 0:
                    end = index
                    break
        inner = inner[start + len("@media print{"):end]
    scoped = _scope_css(inner) + _scope_css(theme.print_css or "")
    if chart_rules:
        scoped += _scope_css(chart_rules)
    return scoped

JS = r"""
(function(){
  "use strict";
  var DATA = window.__FLIGHTLOG__ || {};
  var THEME = DATA.theme || {};
  var NS = "http://www.w3.org/2000/svg";
  var tip = document.getElementById("tip");
  var hiders = [];

  function qsa(sel, root){
    return Array.prototype.slice.call((root || document).querySelectorAll(sel));
  }

  function nearest(times, t){
    var lo = 0, hi = times.length - 1;
    if (hi < 0) return -1;
    if (t <= times[0]) return 0;
    if (t >= times[hi]) return hi;
    while (lo < hi - 1){
      var mid = (lo + hi) >> 1;
      if (times[mid] <= t) lo = mid; else hi = mid;
    }
    return (t - times[lo] <= times[hi] - t) ? lo : hi;
  }

  function fmt(v, decimals){
    if (v === null || v === undefined || !isFinite(v)) return "—";
    if (decimals === undefined || decimals === null){
      var a = Math.abs(v);
      decimals = a >= 100 ? 0 : (a >= 10 ? 1 : 2);
    }
    return v.toFixed(decimals);
  }

  function signed(v, decimals){
    var s = fmt(Math.abs(v), decimals);
    if (v > 0) return "+" + s;
    if (v < 0) return "-" + s;
    return s;
  }

  // 只对"当前页 + 当前架次"里可见的图表做十字线联动
  function isShown(el){
    if (!el || !el.closest) return true;
    var page = el.closest(".page");
    if (page && !page.classList.contains("active")) return false;
    var view = el.closest(".flight-view");
    if (view && !view.classList.contains("active")) return false;
    return true;
  }

  function hideAll(){
    for (var i = 0; i < hiders.length; i++) hiders[i]();
  }

  // 屏幕坐标 -> SVG 用户坐标（兼容 preserveAspectRatio="none" 的拉伸）
  function localPoint(svg, clientX, clientY){
    if (svg.getScreenCTM){
      var m = svg.getScreenCTM();
      if (m && m.inverse){
        var pt = svg.createSVGPoint();
        pt.x = clientX;
        pt.y = clientY;
        return pt.matrixTransform(m.inverse());
      }
    }
    var rect = svg.getBoundingClientRect();
    var vb = (svg.viewBox && svg.viewBox.baseVal && svg.viewBox.baseVal.width) || 1500;
    return {x: rect.width ? (clientX - rect.left) / rect.width * vb : 0, y: 0};
  }

  function setup(desc){
    if (!desc || !desc.panels || !desc.panels.length) return;
    var panels = [];
    desc.panels.forEach(function(p){
      var svg = document.getElementById("svg-" + p.id);
      if (!svg || !svg.viewBox) return;
      var dots = [];
      (p.series || []).forEach(function(s){
        var c = document.createElementNS(NS, "circle");
        c.setAttribute("r", "3.2");
        c.setAttribute("fill", s.color);
        c.setAttribute("stroke", THEME.crosshairStroke || "#0a0e13");
        c.setAttribute("stroke-width", "0.9");
        c.setAttribute("opacity", "0");
        svg.appendChild(c);
        dots.push({el: c, s: s});
      });
      var line = document.createElementNS(NS, "line");
      line.setAttribute("stroke", THEME.crosshair || "#e6eef7");
      line.setAttribute("stroke-width", "0.9");
      line.setAttribute("stroke-dasharray", "3 3");
      line.setAttribute("opacity", "0");
      svg.appendChild(line);
      panels.push({p: p, svg: svg, dots: dots, line: line});
    });
    if (!panels.length) return;

    function xFor(p, t){
      return p.x0 + (t - desc.t0) / (desc.t1 - desc.t0) * (p.x1 - p.x0);
    }
    function yFor(p, axisName, v){
      var b = axisName === "right" ? p.right : p.left;
      if (!b) return null;
      var frac = (v - b.min) / (b.max - b.min);
      // 配平轴按分位显示：超出轴范围的真实值把悬停点压到绘图区边缘（读数仍是真实值），
      // 不然地面尖峰会跑到图外、十字线上看不见点。
      if (frac < 0) frac = 0; else if (frac > 1) frac = 1;
      return p.y1 - frac * (p.y1 - p.y0);
    }
    function hide(){
      tip.style.display = "none";
      panels.forEach(function(P){
        P.line.setAttribute("opacity", "0");
        P.dots.forEach(function(D){ D.el.setAttribute("opacity", "0"); });
      });
    }
    function show(index, clientX, clientY){
      var t = desc.times[index];
      var rows = [];
      panels.forEach(function(P){
        if (!isShown(P.svg)) return;
        var px = xFor(P.p, t);
        P.line.setAttribute("x1", px);
        P.line.setAttribute("x2", px);
        P.line.setAttribute("y1", P.p.y0);
        P.line.setAttribute("y2", P.p.y1);
        P.line.setAttribute("opacity", "0.7");
        P.dots.forEach(function(D){
          // 被图例开关隐藏的曲线不画悬停点、也不进数值浮窗
          var dotPage = P.svg.closest ? P.svg.closest(".page") : null;
          if (dotPage && !seriesEnabled(dotPage, D.s.sid || D.s.key)){
            D.el.setAttribute("opacity", "0");
            return;
          }
          var raw = desc.series[D.s.key] ? desc.series[D.s.key][index] : null;
          if (raw === null || raw === undefined){
            D.el.setAttribute("opacity", "0");
            return;
          }
          var v = raw;
          if (D.s.clip === "pos") v = Math.max(0, raw);
          else if (D.s.clip === "neg") v = Math.min(0, raw);
          if (D.s.clip && Math.abs(v) < 1e-9 && Math.abs(raw) > 1e-9){
            D.el.setAttribute("opacity", "0");
          } else {
            var cy = yFor(P.p, D.s.axis, v);
            if (cy === null){
              D.el.setAttribute("opacity", "0");
            } else {
              D.el.setAttribute("cx", px);
              D.el.setAttribute("cy", cy);
              D.el.setAttribute("opacity", "1");
            }
          }
          if (D.s.tooltip !== false && D.s.clip !== "neg"){
            var text = D.s.signed ? signed(raw, D.s.decimals) : fmt(raw, D.s.decimals);
            var unit = D.s.unit ? (" " + D.s.unit) : "";
            rows.push({label: D.s.tooltipLabel || D.s.label, color: D.s.color, text: text + unit});
          }
        });
      });
      if (!rows.length){ hide(); return; }
      var html = '<div class="tip-t">t = ' + t.toFixed(2) + " s</div><table>";
      rows.forEach(function(r){
        html += '<tr><td><i style="background:' + r.color + '"></i>' +
          r.label + '</td><td class="v">' + r.text + "</td></tr>";
      });
      html += "</table>";
      tip.innerHTML = html;
      tip.style.display = "block";
      var x = clientX + 16, y = clientY + 16;
      var w = tip.offsetWidth, h = tip.offsetHeight;
      if (x + w > window.innerWidth - 8) x = clientX - w - 16;
      if (y + h > window.innerHeight - 8) y = clientY - h - 16;
      tip.style.left = Math.max(4, x) + "px";
      tip.style.top = Math.max(4, y) + "px";
    }
    function hover(ev){
      var clientX = ev.clientX, clientY = ev.clientY;
      var q = localPoint(ev.currentTarget, clientX, clientY);
      if (!isFinite(q.x)) return;
      var t = desc.t0 + (q.x - panels[0].p.x0) / (panels[0].p.x1 - panels[0].p.x0) *
        (desc.t1 - desc.t0);
      var idx = nearest(desc.times, t);
      if (idx >= 0) show(idx, clientX, clientY);
    }
    function touchHover(ev){
      var touch = ev.touches && ev.touches[0];
      if (!touch) return;
      var q = localPoint(ev.currentTarget, touch.clientX, touch.clientY);
      if (!isFinite(q.x)) return;
      var t = desc.t0 + (q.x - panels[0].p.x0) / (panels[0].p.x1 - panels[0].p.x0) *
        (desc.t1 - desc.t0);
      var idx = nearest(desc.times, t);
      if (idx >= 0) show(idx, touch.clientX, touch.clientY);
    }
    panels.forEach(function(P){
      P.svg.addEventListener("mousemove", hover);
      P.svg.addEventListener("mouseleave", hide);
      P.svg.addEventListener("touchstart", touchHover, {passive: true});
      P.svg.addEventListener("touchmove", touchHover, {passive: true});
    });
    hiders.push(hide);
  }

  if (DATA.overview) setup(DATA.overview);
  (DATA.flights || []).forEach(setup);
  // 竖版页面的图表 id 带 m 前缀，用同一份 series/times + 竖版 panels 几何再绑一遍
  function setupMobile(desc){
    if (!desc || !desc.panels_m || !desc.panels_m.length) return;
    var clone = {};
    for (var k in desc){
      if (Object.prototype.hasOwnProperty.call(desc, k)) clone[k] = desc[k];
    }
    clone.panels = desc.panels_m;
    setup(clone);
  }
  if (DATA.overview) setupMobile(DATA.overview);
  (DATA.flights || []).forEach(setupMobile);

  // ---------------- 舞台等比缩放（屏幕固定 16:9 设计画布，缩放到窗口） ----------------
  function fitStage(){
    var app = document.getElementById("app");
    if (!app || !app.offsetWidth) return;
    var w = app.offsetWidth, h = app.offsetHeight || 1;
    var s = Math.min(window.innerWidth / w, window.innerHeight / h);
    if (!isFinite(s) || s <= 0) s = 1;
    app.style.setProperty("--stage-scale", s.toFixed(4));
  }
  fitStage();
  window.addEventListener("resize", fitStage);
  window.addEventListener("load", fitStage);

  // ---------------- 翻页（屏幕只翻横版页面；竖版页面只用于导出） ----------------
  var pages = qsa("#pages > .page");
  var mobilePages = qsa("#pages-mobile > .page");
  var labelEl = document.getElementById("page-label");
  var dotsBox = document.getElementById("dots");
  var prevBtns = qsa('[data-nav="prev"]');
  var nextBtns = qsa('[data-nav="next"]');
  var current = 0;
  var dots = [];

  pages.forEach(function(page, i){
    if (!dotsBox) return;
    var dot = document.createElement("button");
    dot.type = "button";
    dot.className = "dot";
    dot.title = "第 " + (i + 1) + " 页 · " + (page.querySelector(".page-title") || {}).textContent;
    dot.setAttribute("aria-label", "第 " + (i + 1) + " 页");
    dot.addEventListener("click", function(){ showPage(i, true); });
    dotsBox.appendChild(dot);
    dots.push(dot);
  });

  function showPage(index, updateHash){
    if (!pages.length) return;
    index = Math.max(0, Math.min(pages.length - 1, index));
    current = index;
    pages.forEach(function(page, i){
      page.classList.toggle("active", i === index);
    });
    if (labelEl) labelEl.textContent = "第 " + (index + 1) + " / " + pages.length + " 页";
    dots.forEach(function(dot, i){
      dot.classList.toggle("active", i === index);
    });
    prevBtns.forEach(function(btn){ btn.disabled = index === 0; });
    nextBtns.forEach(function(btn){ btn.disabled = index === pages.length - 1; });
    hideAll();
    if (updateHash){
      try { history.replaceState(null, "", "#" + pages[index].id); } catch (err) { /* file:// */ }
    }
  }

  prevBtns.forEach(function(btn){
    btn.addEventListener("click", function(){ showPage(current - 1, true); });
  });
  nextBtns.forEach(function(btn){
    btn.addEventListener("click", function(){ showPage(current + 1, true); });
  });

  document.addEventListener("keydown", function(ev){
    if (ev.defaultPrevented || ev.ctrlKey || ev.metaKey || ev.altKey) return;
    var tag = (ev.target && ev.target.tagName) || "";
    if (tag === "INPUT" || tag === "SELECT" || tag === "TEXTAREA") return;
    var key = ev.key;
    if (key === "ArrowLeft" || key === "PageUp"){
      ev.preventDefault();
      showPage(current - 1, true);
    } else if (key === "ArrowRight" || key === "PageDown"){
      ev.preventDefault();
      showPage(current + 1, true);
    } else if (key === "Home"){
      ev.preventDefault();
      showPage(0, true);
    } else if (key === "End"){
      ev.preventDefault();
      showPage(pages.length - 1, true);
    }
  });

  // ---------------- 曲线显示 / 隐藏（图例开关 + 工具条 + localStorage） ----------------
  // 状态结构：{page: {seriesKey: 是否可见}}。localStorage 键 =
  //   wtflightlog:<日志文件名>:p<页号>
  // 所以各页开关互不影响、重开报告还能保持。默认清单由 Python 写在
  // data-default-hidden（速度页 mach / 高度页 ralt / 姿态页 roll；别的页为空）。
  // 隐藏 = 给图例项 / 曲线 / 面积 / 断口桥 / 批注圈 / 批注对照行加 series-off class，
  // 屏幕显示为图例变灰划掉、图面不画；@media print 里整块 display:none（WYSIWYG）。
  var SERIES_KEY_PREFIX = "wtflightlog:";
  var SERIES_FILE = DATA.file || "log";
  var seriesStore = (function(){
    try {
      var probe = "__wtflightlog_probe__";
      window.localStorage.setItem(probe, "1");
      window.localStorage.removeItem(probe);
      return window.localStorage;
    } catch (err) {
      // file:// 隐私模式 / 禁用存储：退化成只记在内存里（本次打开有效）
      var memory = {};
      return {
        getItem: function(key){
          return Object.prototype.hasOwnProperty.call(memory, key) ? memory[key] : null;
        },
        setItem: function(key, value){ memory[key] = String(value); },
        removeItem: function(key){ delete memory[key]; }
      };
    }
  })();
  var seriesCache = {};

  // 竖版拆页后页号与横版不同（竖版 1 页舵面 = 横版 2 页、页号整体后移），
  // 这里把竖版页面映射回"同内容"的横版页面，复用同一份曲线显示状态。
  function seriesSourcePage(pageEl){
    var key = pageEl ? (pageEl.getAttribute("data-page") || "") : "";
    if (!key) return pageEl;
    var want = key.replace(/-[0-9]+$/, "");
    var desktop = qsa("#pages > .page");
    for (var i = 0; i < desktop.length; i++){
      var dk = desktop[i].getAttribute("data-page") || "";
      if (dk === want) return desktop[i];
    }
    return pageEl;
  }
  function seriesPageNo(pageEl){
    pageEl = seriesSourcePage(pageEl);
    var n = pageEl ? parseInt(pageEl.getAttribute("data-page-no"), 10) : NaN;
    if (isFinite(n) && n > 0) return n;
    var index = pages.indexOf(pageEl);
    return index < 0 ? 1 : index + 1;
  }
  function seriesStorageKey(pageEl){
    return SERIES_KEY_PREFIX + SERIES_FILE + ":p" + seriesPageNo(pageEl);
  }
  function seriesKeys(pageEl){
    var seen = {}, keys = [];
    qsa(".legend .lg[data-series]", pageEl).forEach(function(item){
      var key = item.getAttribute("data-series");
      if (!key || seen[key]) return;
      seen[key] = true;
      keys.push(key);
    });
    return keys;
  }
  function seriesDefaults(pageEl){
    var hidden = {};
    qsa("[data-default-hidden]", pageEl).forEach(function(el){
      var raw = el.getAttribute("data-default-hidden") || "";
      raw.split(",").forEach(function(key){
        key = key.replace(/^\s+|\s+$/g, "");
        if (key) hidden[key] = false;
      });
    });
    return hidden;
  }
  function seriesState(pageEl){
    var no = seriesPageNo(pageEl);
    if (seriesCache[no]) return seriesCache[no];
    var saved = null;
    try {
      var raw = seriesStore.getItem(seriesStorageKey(pageEl));
      if (raw) saved = JSON.parse(raw);
    } catch (err) { saved = null; }
    if (!saved || typeof saved !== "object") saved = null;
    var defaults = seriesDefaults(pageEl);
    var state = {};
    seriesKeys(pageEl).forEach(function(key){
      if (saved && Object.prototype.hasOwnProperty.call(saved, key)){
        state[key] = !!saved[key];
      } else {
        state[key] = defaults[key] !== false;
      }
    });
    seriesCache[no] = state;
    return state;
  }
  function seriesSave(pageEl){
    try {
      seriesStore.setItem(seriesStorageKey(pageEl), JSON.stringify(seriesState(pageEl)));
    } catch (err) { /* 存储不可写：状态只留在内存 */ }
  }
  function seriesEnabled(pageEl, key){
    var state = seriesState(pageEl);
    return state[key] !== false;
  }
  function seriesApply(pageEl){
    var state = seriesState(seriesSourcePage(pageEl));
    qsa(".legend .lg[data-series]", pageEl).forEach(function(item){
      var key = item.getAttribute("data-series");
      var shown = state[key] !== false;
      item.classList.toggle("series-off", !shown);
      item.setAttribute("aria-pressed", shown ? "true" : "false");
    });
    // SVG 内的曲线 / 面积填充 / 断口桥 / 平均速度虚线 / 批注圈
    qsa("svg [data-series]", pageEl).forEach(function(el){
      var key = el.getAttribute("data-series");
      el.classList.toggle("series-off", state[key] === false);
    });
    // 图下批注对照行（只隐藏关联到该曲线的行；事件类批注没有 data-series，始终显示）
    qsa(".ann-legend [data-series]", pageEl).forEach(function(el){
      var key = el.getAttribute("data-series");
      el.classList.toggle("series-off", state[key] === false);
    });
  }
  function seriesApplyAll(){ pages.forEach(seriesApply); mobilePages.forEach(seriesApply); }
  function seriesApplyFamily(pageEl){
    var source = seriesSourcePage(pageEl);
    pages.forEach(function(p){ if (seriesSourcePage(p) === source) seriesApply(p); });
    mobilePages.forEach(function(p){ if (seriesSourcePage(p) === source) seriesApply(p); });
  }
  function seriesSetMany(pageEl, values){
    var state = seriesState(seriesSourcePage(pageEl));
    Object.keys(values).forEach(function(key){ state[key] = !!values[key]; });
    seriesSave(seriesSourcePage(pageEl));
    seriesApplyFamily(pageEl);
    hideAll();
  }
  function seriesShowAll(pageEl){
    var values = {};
    seriesKeys(pageEl).forEach(function(key){ values[key] = true; });
    seriesSetMany(pageEl, values);
  }
  function seriesShowDefaults(pageEl){
    var defaults = seriesDefaults(pageEl), values = {};
    seriesKeys(pageEl).forEach(function(key){ values[key] = defaults[key] !== false; });
    seriesSetMany(pageEl, values);
  }
  function seriesReset(pageEl){
    pageEl = seriesSourcePage(pageEl);
    try { seriesStore.removeItem(seriesStorageKey(pageEl)); } catch (err) { /* ignore */ }
    delete seriesCache[seriesPageNo(pageEl)];
    seriesApplyFamily(pageEl);
    hideAll();
  }
  // 双击 solo：只看这一条；再次双击恢复全部（作用范围 = 该图例所在的这张图）
  function seriesSolo(pageEl, item, key){
    var scope = item.closest ? item.closest(".legend") : null;
    var keys = scope ? qsa(".lg[data-series]", scope).map(function(el){
      return el.getAttribute("data-series");
    }) : seriesKeys(pageEl);
    var state = seriesState(pageEl);
    var onlyThis = state[key] !== false;
    keys.forEach(function(other){
      if (other !== key && state[other] !== false) onlyThis = false;
    });
    var values = {};
    keys.forEach(function(other){
      values[other] = onlyThis ? true : (other === key);
    });
    seriesSetMany(pageEl, values);
  }

  var seriesClickTimer = null;  // 单击延迟执行，给双击 solo 让路（全局只保留一个）
  pages.forEach(function(pageEl){
    qsa(".legend .lg[data-series]", pageEl).forEach(function(item){
      var key = item.getAttribute("data-series");
      function toggle(){
        var state = seriesState(pageEl);
        var values = {};
        values[key] = state[key] === false;  // 取反
        seriesSetMany(pageEl, values);
      }
      item.addEventListener("click", function(ev){
        // 双击的第二下不单独切换（等 dblclick 的 solo 生效）
        if (ev.detail > 1) return;
        if (seriesClickTimer){ clearTimeout(seriesClickTimer); seriesClickTimer = null; }
        seriesClickTimer = setTimeout(function(){
          seriesClickTimer = null;
          toggle();
        }, 220);
      });
      item.addEventListener("dblclick", function(ev){
        ev.preventDefault();
        if (seriesClickTimer){ clearTimeout(seriesClickTimer); seriesClickTimer = null; }
        seriesSolo(pageEl, item, key);
      });
      // 键盘可用性：Tab 聚焦，Enter / Space 切换
      item.addEventListener("keydown", function(ev){
        if (ev.key === "Enter" || ev.key === " " || ev.key === "Spacebar"){
          ev.preventDefault();
          toggle();
        }
      });
    });
    qsa(".series-btn[data-series-act]", pageEl).forEach(function(btn){
      btn.addEventListener("click", function(){
        var act = btn.getAttribute("data-series-act");
        if (act === "all") seriesShowAll(pageEl);
        else if (act === "main") seriesShowDefaults(pageEl);
        else if (act === "reset") seriesReset(pageEl);
      });
    });
  });
  // 首屏就把默认清单 / 上次记忆应用到所有页（打印时非当前页也是对的）
  seriesApplyAll();

  // ---------------- 平均速度 / 手动统计范围（速度页） ----------------
  // 静态 HTML 里已经画好默认（全程）的平均值和 SVG 图层；这里加载后按同一份
  // 数据重算一遍，用户改起止时间点"应用"时只原地更新数值和图层几何。
  var AVG = null;

  function initAverage(){
    var bar = document.getElementById("avgbar-speed");
    if (!bar) return null;
    var startEl = bar.querySelector("[data-avg-start]");
    var endEl = bar.querySelector("[data-avg-end]");
    var applyEl = bar.querySelector("[data-avg-apply]");
    var resetEl = bar.querySelector("[data-avg-reset]");
    var metaEl = bar.querySelector("[data-avg-meta]");
    var msgEl = bar.querySelector("[data-avg-msg]");
    var viewEls = {
      ias: bar.querySelector('[data-avg-val="ias"]'),
      tas: bar.querySelector('[data-avg-val="tas"]'),
      mach: bar.querySelector('[data-avg-val="mach"]')
    };
    var byIndex = {};
    (DATA.flights || []).forEach(function(fl){ byIndex[fl.index] = fl; });
    var state = {a: null, b: null};

    function toNum(v, fallback){
      var n = parseFloat(v);
      return isFinite(n) ? n : fallback;
    }
    function f1(t){ return (Math.round(t * 10) / 10).toFixed(1); }
    function fsec(t){
      var s = t.toFixed(3);
      s = s.replace(/0+$/, "").replace(/\.$/, "");
      return s || "0";
    }
    function fixed(v, d){
      if (v === null || v === undefined || !isFinite(v)) return "—";
      return v.toFixed(d);
    }
    function setMsg(text, warn){
      if (!msgEl) return;
      msgEl.textContent = text || "";
      msgEl.className = "avg-msg" + (warn ? " warn" : "");
    }
    function currentFlight(){
      var el = document.querySelector(".flight-view.active[data-flight]");
      if (!el) return null;
      var idx = parseInt(el.getAttribute("data-flight"), 10);
      return byIndex[idx] || null;
    }
    // 夹取到 [t0, t1]：写反交换、超界夹边界、完全不相交则退回全程
    function clampRange(fl, rawA, rawB){
      var t0 = fl.t0, t1 = fl.t1;
      var a = toNum(rawA, t0);
      var b = toNum(rawB, t1);
      var notes = [];
      if (a > b){ var tmp = a; a = b; b = tmp; notes.push("起止时间写反，已交换"); }
      var ca = a, cb = b;
      if (ca < t0) ca = t0;
      if (cb > t1) cb = t1;
      if (ca !== a || cb !== b) notes.push("超出当前架次时间轴，已夹到边界");
      if (ca > cb){ ca = t0; cb = t1; notes.push("范围与当前架次不相交，已重置为全程"); }
      return {a: ca, b: cb, notes: notes};
    }
    function slice(fl, a, b){
      var times = fl.times, s = fl.series;
      var n = 0, si = 0, st = 0, sm = 0, ci = 0, ct = 0, cm = 0, v;
      for (var i = 0; i < times.length; i++){
        var t = times[i];
        if (t < a) continue;
        if (t > b) break;
        n++;
        v = s.ias ? s.ias[i] : null;
        if (v !== null && v !== undefined){ si += v; ci++; }
        v = s.tas ? s.tas[i] : null;
        if (v !== null && v !== undefined){ st += v; ct++; }
        v = s.mach ? s.mach[i] : null;
        if (v !== null && v !== undefined){ sm += v; cm++; }
      }
      return {
        samples: n,
        ias: ci ? si / ci : null,
        tas: ct ? st / ct : null,
        mach: cm ? sm / cm : null
      };
    }
    function panelFor(fl){
      var panels = fl.panels || [];
      for (var i = 0; i < panels.length; i++){
        if (panels[i].id === "f" + fl.index + "-speed") return panels[i];
      }
      return null;
    }
    function yFor(p, axis, v){
      if (!axis) return null;
      var span = axis.max - axis.min;
      if (!isFinite(span) || span === 0) return null;
      return p.y1 - (v - axis.min) / span * (p.y1 - p.y0);
    }
    function find(id){ return document.getElementById(id); }
    function updateOverlay(fl, a, b, avg){
      var p = panelFor(fl);
      if (!p) return;
      var suffix = "f" + fl.index + "-speed";
      var span = (fl.t1 - fl.t0) || 1;
      var xa = p.x0 + (a - fl.t0) / span * (p.x1 - p.x0);
      var xb = p.x0 + (b - fl.t0) / span * (p.x1 - p.x0);
      xa = Math.max(p.x0, Math.min(p.x1, xa));
      xb = Math.max(p.x0, Math.min(p.x1, xb));
      if (xb < xa){ var tmp = xa; xa = xb; xb = tmp; }
      var band = find("avg-band-" + suffix);
      if (band){
        band.setAttribute("x", xa.toFixed(1));
        band.setAttribute("width", (xb - xa).toFixed(1));
      }
      var edge0 = find("avg-edge0-" + suffix);
      if (edge0){ edge0.setAttribute("x1", xa.toFixed(1)); edge0.setAttribute("x2", xa.toFixed(1)); }
      var edge1 = find("avg-edge1-" + suffix);
      if (edge1){ edge1.setAttribute("x1", xb.toFixed(1)); edge1.setAttribute("x2", xb.toFixed(1)); }
      [["ias", p.left], ["tas", p.left], ["mach", p.right]].forEach(function(pair){
        var line = find("avg-" + pair[0] + "-" + suffix);
        if (!line) return;
        var y = yFor(p, pair[1], avg[pair[0]]);
        if (y === null){
          line.setAttribute("opacity", "0");
        } else {
          line.setAttribute("y1", y.toFixed(1));
          line.setAttribute("y2", y.toFixed(1));
          line.setAttribute("opacity", "0.85");
        }
      });
    }
    function render(fl){
      if (!fl) return;
      var result = slice(fl, state.a, state.b);
      if (viewEls.ias) viewEls.ias.textContent = fixed(result.ias, 1);
      if (viewEls.tas) viewEls.tas.textContent = fixed(result.tas, 1);
      if (viewEls.mach) viewEls.mach.textContent = fixed(result.mach, 2);
      if (metaEl){
        metaEl.textContent = "范围 " + f1(state.a) + "–" + f1(state.b) + " s · " +
          result.samples + " 样本 · 底纹 = 统计区间，虚线 = 平均值（回车 = 应用）";
      }
      updateOverlay(fl, state.a, state.b, result);
    }
    function syncInputs(fl){
      var lo = fsec(fl.t0), hi = fsec(fl.t1);
      if (startEl){
        startEl.min = lo; startEl.max = hi;
        startEl.value = fsec(state.a);
      }
      if (endEl){
        endEl.min = lo; endEl.max = hi;
        endEl.value = fsec(state.b);
      }
    }
    function apply(){
      var fl = currentFlight();
      if (!fl) return;
      var out = clampRange(fl, startEl ? startEl.value : state.a,
                           endEl ? endEl.value : state.b);
      state.a = out.a;
      state.b = out.b;
      syncInputs(fl);
      render(fl);
      setMsg(out.notes.join("；"), out.notes.length > 0);
    }
    function reset(){
      var fl = currentFlight();
      if (!fl) return;
      state.a = fl.t0;
      state.b = fl.t1;
      syncInputs(fl);
      render(fl);
      setMsg("已重置为当前架次全程", false);
    }
    function onFlight(value){
      var fl = byIndex[parseInt(value, 10)];
      if (!fl) return;
      var out = clampRange(fl, state.a === null ? fl.t0 : state.a,
                           state.b === null ? fl.t1 : state.b);
      state.a = out.a;
      state.b = out.b;
      syncInputs(fl);
      render(fl);
      if (out.notes.length) setMsg("切换架次后：" + out.notes.join("；"), true);
      else setMsg("", false);
    }

    if (applyEl) applyEl.addEventListener("click", apply);
    if (resetEl) resetEl.addEventListener("click", reset);
    if (startEl) startEl.addEventListener("keydown", function(ev){
      if (ev.key === "Enter"){ ev.preventDefault(); apply(); }
    });
    if (endEl) endEl.addEventListener("keydown", function(ev){
      if (ev.key === "Enter"){ ev.preventDefault(); apply(); }
    });

    var first = currentFlight();
    if (first){
      state.a = first.t0;
      state.b = first.t1;
      syncInputs(first);
      render(first);
    }
    return {apply: apply, reset: reset, onFlight: onFlight};
  }

  AVG = initAverage();

  // ---------------- 架次切换（只换当前页的曲线） ----------------
  var flightBtns = qsa("[data-flight-btn]");
  var flightViews = qsa(".flight-view[data-flight]");
  var flightSelect = document.getElementById("flight-select");
  var flightPlayer = {};
  (DATA.flights || []).forEach(function(fl){ flightPlayer[fl.index] = fl.player || ""; });
  function selectFlight(value){
    flightViews.forEach(function(view){
      view.classList.toggle("active", view.getAttribute("data-flight") === value);
    });
    flightBtns.forEach(function(btn){
      btn.classList.toggle("active", btn.getAttribute("data-flight-btn") === value);
    });
    if (flightSelect && flightSelect.value !== value) flightSelect.value = value;
    if (AVG) AVG.onFlight(value);
    syncPlayer(value);
    hideAll();
    // 概览 KPI 的「区间」值按活动架次重算（显示范围 = 全程时只是还原本快照）
    if (brush && brush.ovSnap) updateOverview();
  }
  flightBtns.forEach(function(btn){
    btn.addEventListener("click", function(){
      selectFlight(btn.getAttribute("data-flight-btn"));
    });
  });
  if (flightSelect){
    flightSelect.addEventListener("change", function(){
      selectFlight(flightSelect.value);
    });
  }

  // ---------------- 玩家切换（多玩家回放；跳到该玩家第一个架次） ----------------
  var playerBtns = qsa("[data-player-btn]");
  function syncPlayer(value){
    if (!playerBtns.length) return;
    var name = flightPlayer[parseInt(value, 10)] || "";
    playerBtns.forEach(function(btn){
      btn.classList.toggle("active", btn.getAttribute("data-player-btn") === name);
    });
  }
  playerBtns.forEach(function(btn){
    btn.addEventListener("click", function(){
      var name = btn.getAttribute("data-player-btn");
      var target = null;
      (DATA.players || []).forEach(function(player){
        if (player.name === name) target = player.flight;
      });
      if (target !== null) selectFlight(String(target));
    });
  });
  (function initPlayer(){
    var view = document.querySelector(".flight-view.active[data-flight]");
    if (view) syncPlayer(view.getAttribute("data-flight"));
  })();

  // ---------------- 初始页（支持 #page-speed 直链） ----------------
  var startPage = 0;
  var hash = (window.location.hash || "").replace(/^#/, "");
  if (hash){
    for (var i = 0; i < pages.length; i++){
      if (pages[i].id === hash){ startPage = i; break; }
    }
  }
  showPage(startPage, false);

  // ---------------- 保存：二级页（版式 / 清晰度 / 输出类型 / 批注） ----------------
  // 版式 = 横版 16:9 / 竖版 3:4；清晰度 = 高清（基准 2×）/ 标准（1×）。
  // 屏幕始终显示横版高清；这两个选项只影响导出（A 预生成 / B 浏览器内 / PNG）。
  var saveModal = document.getElementById("save-modal");
  var saveBtn = document.getElementById("btn-save");
  var saveLastFocus = null;
  var PROFILES = DATA.profiles || {};
  var DEFAULT_PROFILE = DATA.defaultProfile || "desktop";
  var SAVE_KEY = "wtflightlog:" + (DATA.file || "log") + ":save";

  function saveIsOpen(){ return !!(saveModal && !saveModal.hidden); }
  function saveProfile(){
    var el = saveModal && saveModal.querySelector('input[name="save-profile"]:checked');
    return el ? el.value : DEFAULT_PROFILE;
  }
  function saveClarity(){
    var el = saveModal && saveModal.querySelector('input[name="save-clarity"]:checked');
    return el ? el.value : "high";
  }
  function saveKind(){
    var el = saveModal && saveModal.querySelector('input[name="save-kind"]:checked');
    return el ? el.value : "pdf";
  }
  function saveAnnot(){
    var el = document.getElementById("save-annot");
    return el ? !!el.checked : true;
  }
  function profileMeta(key){
    return (PROFILES && PROFILES[key]) || {
      key: key, label: key, short: "",
      width: 0, height: 0, standardWidth: 0, standardHeight: 0,
      designW: 0, designH: 0, contentPages: 0, pdfPages: 0,
      cardW: 0, cardH: 0, cardSuffix: key === "mobile" ? "-m" : "",
      captureScaleHigh: 1, captureScaleStandard: 0.5
    };
  }
  function profilePhysical(profile, clarity){
    var p = profileMeta(profile);
    if (clarity === "standard") return [p.standardWidth, p.standardHeight];
    return [p.width, p.height];
  }
  function cardSize(profile, clarity){
    var p = profileMeta(profile);
    var scale = clarity === "standard" ? 0.5 : 1;
    return [Math.round(p.cardW * scale), Math.round(p.cardH * scale)];
  }
  function saveTexts(){
    var profile = saveProfile(), clarity = saveClarity();
    var p = profileMeta(profile);
    var phys = profilePhysical(profile, clarity);
    var nodes = pdfPageNodes(profile);
    var pdfPages = nodes.length || p.pdfPages;
    var pagesEl = document.getElementById("pages");
    if (pagesEl && pdfPages) pagesEl.setAttribute("data-pdf-pages", String(pdfPages));
    qsa("[data-save-pdf-pages]").forEach(function(el){
      el.textContent = String(pdfPages);
    });
    var card = cardSize(profile, clarity);
    qsa("[data-save-png-size]").forEach(function(el){
      el.textContent = card[0] + " × " + card[1];
    });
    qsa("[data-profile-pages]").forEach(function(el){
      var key = el.getAttribute("data-profile-pages");
      var meta = profileMeta(key);
      var count = pdfPageNodes(key).length || meta.pdfPages;
      el.textContent = String(count);
    });
    qsa("[data-profile-size]").forEach(function(el){
      var key = el.getAttribute("data-profile-size");
      var meta = profileMeta(key);
      el.textContent = meta.width + " × " + meta.height;
    });
    if (saveModal){
      saveModal.setAttribute("data-profile", profile);
      saveModal.setAttribute("data-clarity", clarity);
    }
    document.body.setAttribute("data-export-profile", profile);
    document.body.setAttribute("data-clarity", clarity);
    // 有选区时提示「按选区导出将使用浏览器内生成（较慢）」
    updateSaveSelectionHint();
    return {profile: profile, clarity: clarity, pdfPages: pdfPages, physical: phys, card: card};
  }
  function savePersist(){
    try {
      seriesStore.setItem(SAVE_KEY, JSON.stringify({
        profile: saveProfile(), clarity: saveClarity(), annot: saveAnnot()
      }));
    } catch (err) { /* 存储不可写：只留本次打开 */ }
  }
  function saveOpen(){
    if (!saveModal) return;
    saveLastFocus = document.activeElement;
    saveTexts();
    saveModal.hidden = false;
    saveModal.setAttribute("aria-hidden", "false");
    document.body.classList.add("modal-open");
    var focusEl = saveModal.querySelector('input[name="save-kind"]:checked') ||
      saveModal.querySelector("input");
    if (focusEl && focusEl.focus) focusEl.focus();
  }
  function saveClose(){
    if (!saveModal) return;
    saveModal.hidden = true;
    saveModal.setAttribute("aria-hidden", "true");
    document.body.classList.remove("modal-open");
    if (saveLastFocus && saveLastFocus.focus) saveLastFocus.focus();
  }
  function debriefPrefix(){
    var host = document.getElementById("debrief-src") ||
      document.getElementById("debrief-src-m");
    return (DATA.debrief && DATA.debrief.prefix) ||
      (host && host.getAttribute("data-prefix")) || "debrief-";
  }
  function debriefTimestamp(){
    var d = new Date();
    function p(n){ return (n < 10 ? "0" : "") + n; }
    return d.getFullYear() + p(d.getMonth() + 1) + p(d.getDate()) + "-" +
      p(d.getHours()) + p(d.getMinutes()) + p(d.getSeconds());
  }
  // 内嵌 SVG -> canvas -> PNG（不引外部库；SVG 里没有外链，canvas 不会被污染）
  // 卡尺寸 = 档位卡尺寸 × 清晰度（标准 = 半分辨率）；SVG 本身是矢量的，高清更清晰。
  function renderDebriefCanvas(annotated, profile, clarity, done, fail){
    var meta = profileMeta(profile);
    var svg = document.getElementById(
      (annotated ? "debrief-svg-annotated" : "debrief-svg-clean") +
      (meta.cardSuffix || ""));
    if (!svg){ if (fail) fail("缺少复盘卡 SVG"); return; }
    var xml = new XMLSerializer().serializeToString(svg);
    if (xml.indexOf('xmlns="http://www.w3.org/2000/svg"') < 0){
      xml = xml.replace("<svg ", '<svg xmlns="http://www.w3.org/2000/svg" ');
    }
    var blob = new Blob(['<?xml version="1.0" encoding="UTF-8"?>' + xml],
      {type: "image/svg+xml;charset=utf-8"});
    var url = URL.createObjectURL(blob);
    var img = new Image();
    img.onload = function(){
      try {
        var size = cardSize(profile, clarity);
        var canvas = document.createElement("canvas");
        canvas.width = size[0]; canvas.height = size[1];
        var ctx = canvas.getContext("2d");
        ctx.fillStyle = "#C9B28A";
        ctx.fillRect(0, 0, size[0], size[1]);
        ctx.drawImage(img, 0, 0, size[0], size[1]);
        URL.revokeObjectURL(url);
        done(canvas);
      } catch (err) {
        URL.revokeObjectURL(url);
        if (fail) fail("canvas 失败: " + (err && err.message ? err.message : err));
      }
    };
    img.onerror = function(){
      URL.revokeObjectURL(url);
      if (fail) fail("SVG 载入失败");
    };
    img.src = url;
  }
  function exportDebriefPNG(annotated, profile, clarity, done, fail){
    renderDebriefCanvas(annotated, profile, clarity, function(canvas){
      var name = debriefPrefix() + debriefTimestamp() + ".png";
      var link = document.createElement("a");
      link.href = canvas.toDataURL("image/png");
      link.download = name;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      if (done) done({name: name, width: canvas.width, height: canvas.height,
        profile: profile, clarity: clarity});
    }, fail);
  }
  // 自动化验证钩子：返回 PNG dataURL（headless 通过 CDP 取回写成样张）
  window.__exportDebrief = function(annotated, profile, clarity){
    return new Promise(function(resolve, reject){
      renderDebriefCanvas(annotated !== false, profile || saveProfile(),
        clarity || saveClarity(), function(canvas){
          resolve(canvas.toDataURL("image/png"));
        }, reject);
    });
  };
  window.__debriefInfo = function(){
    return {prefix: debriefPrefix(), filename: debriefPrefix() + debriefTimestamp() + ".png"};
  };

  // ---------------- PDF 完整版：file:// 必走内联生成，http(s) 可直下预生成 ----------------
  // file://：Chromium 会拦截 <a download>（file:// 没有常规 origin，等同于跨源），
  //         只能打开 PDF 查看器、不能真下载 → **一律走方案 B**：逐页
  //         html2canvas(封面 + .page) → jsPDF → doc.save("report.pdf")。
  // http(s)：有 <body data-pdf="report.pdf">（headless 预生成）就 <a download> 直接下载；
  //         预生成文件只对应「默认档位 + 高清」，所以切换版式 / 标准清晰度后也走 B。
  function pdfDataFile(){
    var body = document.body;
    return (body && body.getAttribute("data-pdf")) || "";
  }
  function pdfFileProtocol(){
    return location.protocol === "file:";
  }
  function pdfPrebuiltValid(profile, clarity){
    var file = pdfDataFile();
    if (!file) return false;
    if (profile !== DEFAULT_PROFILE) return false;
    if (clarity && clarity !== "high") return false;
    // A 预生成 PDF 是生成时的静态文件，无法反映运行期视图 → 显示范围 = 选区时一律走 B；
    // 显示范围 = 全程时即使有选区也按全程导出 → 预生成仍然有效。
    if (currentExportRange()) return false;
    return true;
  }
  function pdfModeName(profile, clarity){
    profile = profile || saveProfile();
    clarity = clarity || saveClarity();
    if (pdfFileProtocol()) return "file-vendor";
    if (pdfPrebuiltValid(profile, clarity)) return "prebuilt";
    return pdfFallbackReady() ? "vendor" : "print";
  }
  function pdfFallbackReady(){
    var jsPDFCtor = (window.jspdf && window.jspdf.jsPDF) || window.jsPDF;
    return !!(jsPDFCtor && window.html2canvas);
  }
  function clickDownload(href, name, allowNewTab){
    var link = document.createElement("a");
    link.href = href;
    link.download = name;
    if (allowNewTab){
      link.target = "_blank";
      link.rel = "noopener";
    }
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  }
  // PDF 页序：封面（.pdf-cover，第 1 页）→ 全部内容页（页数由 DOM 决定，不写死）
  function pdfPageNodes(profile){
    var root = document.getElementById(profile === "mobile" ? "pages-mobile" : "pages");
    if (!root || !root.querySelectorAll) return [];
    return Array.prototype.slice.call(
      root.querySelectorAll(":scope > .pdf-cover, :scope > section.page"));
  }
  function nextFrame(){
    return new Promise(function(resolve){
      window.setTimeout(resolve, 0);
    });
  }
  function pdfBackground(){
    try {
      var style = window.getComputedStyle(document.body);
      var bg = style.backgroundColor;
      if (bg && bg !== "rgba(0, 0, 0, 0)" && bg !== "transparent") return bg;
      var variable = style.getPropertyValue("--print-bg").trim();
      if (variable) return variable;
    } catch (err) { /* 忽略：用下面的兜底色 */ }
    return "#FBF7EC";
  }
  function generatePdfInBrowser(annotated, profile, clarity, done, fail){
    var body = document.body;
    var jsPDFCtor = (window.jspdf && window.jspdf.jsPDF) || window.jsPDF;
    if (!jsPDFCtor || !window.html2canvas){
      fail("离线 PDF 组件缺失");
      return;
    }
    var meta = profileMeta(profile);
    var nodes = pdfPageNodes(profile);
    if (!nodes.length){
      fail("没有可导出的页面");
      return;
    }
    // 捕获尺寸 = 设计尺寸（横版 1600×900 / 竖版 1200×1600）；清晰度用 scale 乘。
    var W = meta.designW, H = meta.designH;
    var scale = clarity === "standard" ? meta.captureScaleStandard : meta.captureScaleHigh;
    var outW = Math.round(W * scale), outH = Math.round(H * scale);
    var orientation = outW > outH ? "landscape" : "portrait";
    body.setAttribute("data-export-profile", profile);
    body.setAttribute("data-clarity", clarity);
    body.classList.toggle("no-annot", !annotated);
    body.classList.add("pdf-capture");
    // 导出跟随**显示范围**：`.pdf-capture` 下按当前 scope 重新铺一遍全部页面
    // （选区视图 = 只画区间；全程视图 = 即使有选区也画全程），逐页 html2canvas 抓到的
    // 就是最终视图；导出后再按同一 scope 恢复一次（幂等）。
    applyViewRange();
    var background = pdfBackground();
    nextFrame().then(function(){
      var doc = new jsPDFCtor({
        unit: "px", format: [outW, outH], orientation: orientation,
        hotfixes: ["px_scaling"], compress: true
      });
      var index = 0;
      function finishFail(err){
        body.classList.remove("pdf-capture");
        body.classList.remove("no-annot");
        applyViewRange();
        fail(err);
      }
      function step(){
        if (index >= nodes.length){
          body.classList.remove("pdf-capture");
          body.removeAttribute("data-pdf-progress");
          // 导出结束：恢复原视图（与导出前完全一致的显示范围视图，幂等）
          applyViewRange();
          try {
            doc.save("report.pdf");
          } catch (err) {
            finishFail("PDF 保存失败: " + (err && err.message ? err.message : err));
            return;
          }
          done({mode: "vendor", name: "report.pdf", pages: nodes.length,
            profile: profile, clarity: clarity, width: outW, height: outH,
            scope: brush.scope,
            range: currentExportRange(),
            selection: brush.sel});
          return;
        }
        var page = nodes[index];
        body.setAttribute("data-pdf-progress", (index + 1) + "/" + nodes.length);
        window.html2canvas(page, {
          width: W, height: H, windowWidth: W, windowHeight: H,
          scale: scale, backgroundColor: background, useCORS: false, logging: false,
          scrollX: 0, scrollY: 0
        }).then(function(canvas){
          var data = canvas.toDataURL("image/jpeg", 0.92);
          if (index > 0) doc.addPage([outW, outH], orientation);
          doc.addImage(data, "JPEG", 0, 0, outW, outH);
          canvas.width = 0;
          canvas.height = 0;
          index += 1;
          nextFrame().then(step);
        }).catch(function(err){
          finishFail("第 " + (index + 1) + " 页渲染失败: "
            + (err && err.message ? err.message : err));
        });
      }
      step();
    });
  }
  function exportFullPdf(annotated, profile, clarity, done, fail){
    profile = profile || saveProfile();
    clarity = clarity || saveClarity();
    var body = document.body;
    var file = pdfDataFile();
    // A 预生成只对应「默认档位 + 高清」；其余组合走 B（逐页渲染，尺寸按档位/清晰度）。
    if (!pdfFileProtocol() && pdfPrebuiltValid(profile, clarity)){
      var name = (file.split("/").pop() || "").split("\\").pop() || "report.pdf";
      clickDownload(encodeURI(file), name, false);
      done({mode: "prebuilt", name: name, profile: profile, clarity: clarity});
      return;
    }
    if (pdfFallbackReady()){
      generatePdfInBrowser(annotated, profile, clarity, done, fail);
      return;
    }
    // 最后的兜底：浏览器打印界面（打印 CSS 按 body 上的档位 / 清晰度属性出页）
    body.setAttribute("data-export-profile", profile);
    body.setAttribute("data-clarity", clarity);
    body.classList.toggle("no-annot", !annotated);
    window.setTimeout(function(){
      try {
        window.print();
      } catch (err) {
        body.classList.remove("no-annot");
      }
    }, 40);
    done({mode: "print", name: "print", profile: profile, clarity: clarity});
  }
  // 自动化验证钩子：返回 {mode, name, pages?}，B 分支会真的走一遍逐页渲染
  window.__exportPdf = function(annotated, profile, clarity){
    return new Promise(function(resolve, reject){
      exportFullPdf(annotated !== false, profile || saveProfile(),
        clarity || saveClarity(), resolve, reject);
    });
  };
  window.__pdfState = function(){
    var profile = saveProfile(), clarity = saveClarity();
    var file = pdfDataFile();
    var nodes = pdfPageNodes(profile);
    return {
      profile: profile,
      clarity: clarity,
      defaultProfile: DEFAULT_PROFILE,
      prebuilt: file || null,
      prebuiltValid: pdfPrebuiltValid(profile, clarity),
      fallback: pdfFallbackReady(),
      file: pdfFileProtocol(),
      mode: pdfModeName(profile, clarity),
      progress: (document.body && document.body.getAttribute("data-pdf-progress")) || "",
      pageCount: nodes.length,
      pageIds: nodes.map(function(node){ return node.id; }),
      pages: {
        desktop: (PROFILES.desktop || {}).pdfPages || 0,
        mobile: (PROFILES.mobile || {}).pdfPages || 0
      },
      contentPages: {
        desktop: (PROFILES.desktop || {}).contentPages || 0,
        mobile: (PROFILES.mobile || {}).contentPages || 0
      },
      dataPdfPages: (document.getElementById("pages") || {}).getAttribute
        ? document.getElementById("pages").getAttribute("data-pdf-pages") : ""
    };
  };

  window.__saveState = function(){
    return {
      open: saveIsOpen(), kind: saveKind(), annot: saveAnnot(),
      profile: saveProfile(), clarity: saveClarity(),
      text: saveTexts()
    };
  };
  if (saveBtn) saveBtn.addEventListener("click", function(ev){
    ev.preventDefault();
    saveOpen();
  });
  if (saveModal){
    saveModal.querySelectorAll("[data-save-cancel]").forEach(function(el){
      el.addEventListener("click", function(ev){ ev.preventDefault(); saveClose(); });
    });
    // 版式 / 清晰度切换：只改状态 + 文案（屏幕始终横版高清；导出时按这两个值）
    saveModal.querySelectorAll('input[name="save-profile"]').forEach(function(el){
      el.addEventListener("change", function(){ saveTexts(); savePersist(); });
    });
    saveModal.querySelectorAll('input[name="save-clarity"]').forEach(function(el){
      el.addEventListener("change", function(){ saveTexts(); savePersist(); });
    });
    var annotInput = document.getElementById("save-annot");
    if (annotInput) annotInput.addEventListener("change", function(){
      document.body.classList.toggle("no-annot", !annotInput.checked);
      savePersist();
    });
    var generateBtn = document.getElementById("save-generate");
    if (generateBtn) generateBtn.addEventListener("click", function(ev){
      ev.preventDefault();
      var kind = saveKind();
      var annot = saveAnnot();
      var profile = saveProfile();
      var clarity = saveClarity();
      var body = document.body;
      var state = {kind: kind, annot: annot, profile: profile, clarity: clarity, result: ""};
      savePersist();
      saveClose();
      if (kind === "png"){
        body.classList.toggle("no-annot", !annot);
        exportDebriefPNG(annot, profile, clarity, function(info){
          state.result = info.name;
          body.setAttribute("data-last-save",
            "png:" + info.name + ":" + info.width + "x" + info.height +
            ":" + info.profile + ":" + info.clarity);
        }, function(message){
          state.result = "error:" + message;
          body.setAttribute("data-last-save", "png-error:" + message);
        });
      } else {
        // PDF 完整版：默认档位 + 高清且 http(s) 有预生成 → 直下；否则 B 浏览器内生成；
        // 都没有才退回 window.print()。
        exportFullPdf(annot, profile, clarity, function(info){
          state.result = info.mode + ":" + info.name;
          body.setAttribute("data-last-save",
            "pdf:" + (annot ? "annotated" : "clean") + ":" + info.mode + ":" +
            info.name + ":" + profile + ":" + clarity);
        }, function(message){
          state.result = "error:" + message;
          body.setAttribute("data-last-save", "pdf-error:" + message);
        });
      }
    });
    var cancelBtn = document.getElementById("save-cancel");
    if (cancelBtn) cancelBtn.addEventListener("click", function(ev){
      ev.preventDefault();
      saveClose();
    });
  }
  // 初始化：恢复上次的版式 / 清晰度 / 批注（localStorage，按日志文件名隔离）
  (function initSaveState(){
    var saved = null;
    var defaultClarity = DATA.clarity === "standard" ? "standard" : "high";
    try {
      var raw = seriesStore.getItem(SAVE_KEY);
      if (raw) saved = JSON.parse(raw);
    } catch (err) { saved = null; }
    var profile = (saved && saved.profile) || DEFAULT_PROFILE;
    var clarity = (saved && saved.clarity) || defaultClarity;
    if (!PROFILES[profile]) profile = DEFAULT_PROFILE;
    if (clarity !== "standard") clarity = "high";
    qsa('input[name="save-profile"]').forEach(function(el){
      el.checked = el.value === profile;
    });
    qsa('input[name="save-clarity"]').forEach(function(el){
      el.checked = el.value === clarity;
    });
    var annotEl = document.getElementById("save-annot");
    if (annotEl) annotEl.checked = saved ? !!saved.annot : true;
    document.body.classList.toggle("no-annot", annotEl ? !annotEl.checked : false);
    saveTexts();
  })();
  document.addEventListener("keydown", function(ev){
    if (!saveIsOpen()) return;
    if (ev.key === "Escape"){
      ev.preventDefault();
      saveClose();
    } else if (ev.key === "Enter" && ev.target && ev.target.tagName === "INPUT"){
      ev.preventDefault();
      var gen = document.getElementById("save-generate");
      if (gen) gen.click();
    }
  });
  window.addEventListener("afterprint", function(){
    document.body.classList.remove("no-annot");
  });

  // ======================================================================
  // 框选时间段（首交互）：拖拽框选 → 所有页 / 所有图同步缩放 + 显示范围开关
  // ======================================================================
  //
  // 设计要点：
  // * 全局状态分成两层：
  //   ``brush.sel = {t0, t1} | null`` —— 框选出来的区间（绝对秒，跨页 / 跨版式 / 跨架次同步）；
  //   ``brush.scope = "full" | "sel"`` —— **显示范围**（整份报告画全程还是只画区间）。
  //   两者分开：切回「全程」只改 scope，选区仍保留，再切「选区」能回到刚才的区间。
  // * ``viewRange()``（= :func:`rangeForPanel`）按 scope 决定每张图画哪段；所有图表、
  //   概览 KPI / 数据完整性、舵面页统计、导出都用它，不再各自判断 ``brush.sel``；
  // * **不在 JS 里另写一套画图**：Python 已按图层分组输出
  //   （``.js-series`` / ``.js-xaxis`` / ``.js-chrome`` + 每个时间元素的 ``data-t``），
  //   框选时只重画"曲线层 / 时间轴 / 比例尺"，事件竖线 / 断口竖带 / 批注圈 /
  //   平均速度区间按 ``data-t`` 平移，悬停层（追加在 SVG 根上）完全不受影响；
  // * 数据结构 + 包络算法与 Python 侧一致（像素列 min/max），缩放后按新的像素密度
  //   重新分桶，所以放大后能看见更多细节、缩小后也不会糊成实心块；
  // * 复位 = 清空选区 + scope 回全程，把三个图层还原成 Python 生成时的原始 innerHTML
  //   （像素级还原，不重算）。
  var BRUSH_MIN_PX = 4;
  var brush = {
    sel: null,        // 框选区间（绝对秒）；切「显示：全程」时保留，可再次切回
    scope: "full",    // 显示范围："full" = 全程 / "sel" = 只显示 brush.sel
    panels: [],
    entryOf: {},
    orig: {},
    dragging: null,
    statsSnap: [],
    ovSnap: null,     // 概览卡片全程值快照（DOM 原样文本）
    ovBadges: [],     // 概览页架次摘要 chips 的全程值快照
    ovIntegrity: []   // 概览「数据完整性」全程值快照
  };

  function hasSelection(){
    return !!(brush && brush.sel && (brush.sel.t1 - brush.sel.t0) > 0);
  }
  // 显示范围 = 选区？注意「全程」时即使有选区也不缩放（选区只是保留着）。
  function showingSelection(){
    return !!(brush && brush.scope === "sel" && hasSelection());
  }
  // 导出跟随显示范围：只有显式「选区」才导出区间；复位 / 全程即使有选区也导出全程。
  function currentExportRange(){
    return showingSelection() ? [brush.sel.t0, brush.sel.t1] : null;
  }
  function cfgColors(){ return DATA.colors || {}; }
  function escText(text){
    return String(text === null || text === undefined ? "" : text)
      .replace(/&/g, "&amp;").replace(/</g, "&lt;")
      .replace(/>/g, "&gt;").replace(/"/g, "&quot;");
  }
  function clampNum(v, lo, hi){ return v < lo ? lo : (v > hi ? hi : v); }
  function coord1(v){ return (Math.round(v * 10) / 10).toFixed(1); }
  function fmtClock(sec){
    if (!isFinite(sec)) return "--:--";
    var neg = sec < 0;
    if (neg) sec = -sec;
    var m = Math.floor(sec / 60);
    var s = sec - m * 60;
    return (neg ? "-" : "") + (m < 10 ? "0" : "") + m + ":" +
      (s < 10 ? "0" : "") + s.toFixed(1);
  }
  function flightByIndex(index){
    var list = DATA.flights || [];
    for (var i = 0; i < list.length; i++) if (list[i].index === index) return list[i];
    return null;
  }
  function lowerBound(times, value){
    var lo = 0, hi = times.length;
    while (lo < hi){
      var mid = (lo + hi) >> 1;
      if (times[mid] < value) lo = mid + 1; else hi = mid;
    }
    return lo;
  }
  function upperBound(times, value){
    var lo = 0, hi = times.length;
    while (lo < hi){
      var mid = (lo + hi) >> 1;
      if (times[mid] <= value) lo = mid + 1; else hi = mid;
    }
    return lo;
  }

  // ---------- 像素包络（与 report.py :func:`_envelope` 同一口径） ----------
  function panelColumns(panel){
    var meta = (DATA.profiles || {})[panel.profile || "desktop"] || {};
    var designW = meta.designW || 1600;
    var viewW = panel.viewW || 1500;
    return Math.max(160, Math.round((panel.x1 - panel.x0) * designW / viewW));
  }
  function envelopeOf(points, panel){
    var columns = panelColumns(panel);
    var span = panel.x1 - panel.x0;
    if (!(span > 0) || points.length < 2) return null;
    var cols = Math.max(8, Math.min(columns, points.length));
    var colW = span / cols;
    var buckets = new Array(cols);
    for (var i = 0; i < points.length; i++){
      var index = Math.floor((points[i][0] - panel.x0) / colW);
      if (index < 0) index = 0; else if (index >= cols) index = cols - 1;
      var bucket = buckets[index];
      if (!bucket) buckets[index] = [points[i][1], points[i][1]];
      else {
        if (points[i][1] < bucket[0]) bucket[0] = points[i][1];
        if (points[i][1] > bucket[1]) bucket[1] = points[i][1];
      }
    }
    var upper = [], lower = [], zigzag = [], spikes = 0;
    var firstX = points[0][0], lastX = points[points.length - 1][0];
    for (var j = 0; j < cols; j++){
      var item = buckets[j];
      if (!item) continue;
      var x = j === 0 ? firstX : (j === cols - 1 ? lastX : panel.x0 + (j + 0.5) * colW);
      var lo = item[0], hi = item[1];
      if (hi - lo < 0.6){
        var mid = (lo + hi) / 2;
        upper.push([x, mid]); lower.push([x, mid]); zigzag.push([x, mid]);
      } else {
        upper.push([x, lo]); lower.push([x, hi]);
        zigzag.push([x, lo]); zigzag.push([x, hi]);
        spikes += 1;
      }
    }
    return {upper: upper, lower: lower, zigzag: zigzag, columns: cols, spikes: spikes};
  }
  function polyPath(points){
    if (!points.length) return "";
    var out = "M" + coord1(points[0][0]) + "," + coord1(points[0][1]);
    for (var i = 1; i < points.length; i++){
      out += "L" + coord1(points[i][0]) + "," + coord1(points[i][1]);
    }
    return out;
  }
  // 三次贝塞尔（Catmull-Rom 切线 + Fritsch–Carlson 限幅，零过冲）—— report.py 同款
  function bezierPath(points){
    var clean = [];
    for (var i = 0; i < points.length; i++){
      var x = points[i][0], y = points[i][1];
      if (!isFinite(x) || !isFinite(y)) continue;
      if (clean.length && Math.abs(x - clean[clean.length - 1][0]) < 1e-9){
        clean[clean.length - 1] = [x, y];
      } else {
        clean.push([x, y]);
      }
    }
    var n = clean.length;
    if (n < 2) return "";
    var h = [], delta = [];
    for (var i2 = 0; i2 < n - 1; i2++){
      h.push(clean[i2 + 1][0] - clean[i2][0]);
      delta.push((clean[i2 + 1][1] - clean[i2][1]) / h[i2]);
    }
    var tan = new Array(n);
    tan[0] = delta[0];
    tan[n - 1] = delta[n - 2];
    for (var i3 = 1; i3 < n - 1; i3++){
      if (delta[i3 - 1] * delta[i3] <= 0){
        tan[i3] = 0;
      } else {
        tan[i3] = (h[i3] * delta[i3 - 1] + h[i3 - 1] * delta[i3]) /
          (h[i3 - 1] + h[i3]);
      }
    }
    for (var i4 = 0; i4 < n - 1; i4++){
      if (Math.abs(delta[i4]) < 1e-12){ tan[i4] = 0; tan[i4 + 1] = 0; continue; }
      var a = Math.max(0, tan[i4] / delta[i4]);
      var b = Math.max(0, tan[i4 + 1] / delta[i4]);
      var norm = a * a + b * b;
      if (norm > 9){
        var scale = 3 / Math.sqrt(norm);
        tan[i4] = scale * a * delta[i4];
        tan[i4 + 1] = scale * b * delta[i4];
      }
    }
    var out = "M" + coord1(clean[0][0]) + "," + coord1(clean[0][1]);
    for (var i5 = 0; i5 < n - 1; i5++){
      var step = h[i5] / 3;
      var p0 = clean[i5], p1 = clean[i5 + 1];
      out += "C" + coord1(p0[0] + step) + "," + coord1(p0[1] + tan[i5] * step) +
        " " + coord1(p1[0] - step) + "," + coord1(p1[1] - tan[i5 + 1] * step) +
        " " + coord1(p1[0]) + "," + coord1(p1[1]);
    }
    return out;
  }
  function stepPath(points){
    if (!points.length) return "";
    var out = "M" + coord1(points[0][0]) + "," + coord1(points[0][1]);
    var prevY = points[0][1];
    for (var i = 1; i < points.length; i++){
      if (Math.abs(points[i][1] - prevY) > 1e-9){
        out += "L" + coord1(points[i][0]) + "," + coord1(prevY) +
          "L" + coord1(points[i][0]) + "," + coord1(points[i][1]);
        prevY = points[i][1];
      }
    }
    var last = points[points.length - 1];
    out += "L" + coord1(last[0]) + "," + coord1(prevY);
    return out;
  }
  function axisOf(panel, side){
    var ax = side === "right" ? panel.right : panel.left;
    if (!ax || !(ax.max > ax.min)) return null;
    return {
      lo: ax.min,
      hi: ax.max,
      at: function(value){
        var frac = (value - ax.min) / (ax.max - ax.min);
        if (!isFinite(frac)) return null;
        return panel.y1 - frac * (panel.y1 - panel.y0);
      }
    };
  }
  function seriesHtml(panel, fl, t0, t1){
    var times = fl.times || [], source = fl.series || {};
    var span = t1 - t0;
    if (!(span > 0)) return "";
    var out = [];
    var cols = panelColumns(panel);
    var trigger = (DATA.envelope && DATA.envelope.trigger) || 2;
    var budget = Math.max(64, Math.round(cols * trigger));
    (panel.series || []).forEach(function(sd){
      var values = source[sd.key];
      if (!values || !values.length) return;
      var axis = axisOf(panel, sd.axis);
      if (!axis) return;
      var segments = [], current = [], bridges = [], lastT = null;
      var start = lowerBound(times, t0 - 1e-9), end = upperBound(times, t1 + 1e-9);
      for (var i = start; i < end; i++){
        var t = times[i], v = values[i];
        if (v === null || v === undefined){
          if (current.length){ segments.push(current); current = []; }
          lastT = null;
          continue;
        }
        if (sd.clip === "pos") v = Math.max(0, v);
        else if (sd.clip === "neg") v = Math.min(0, v);
        if (lastT !== null && (t - lastT) > 1.0){
          if (current.length){
            bridges.push([lastT, current[current.length - 1][1], t, v]);
            segments.push(current);
            current = [];
          }
        }
        current.push([t, v]);
        lastT = t;
      }
      if (current.length) segments.push(current);
      var seriesAttr = ' data-series="' + escText(sd.sid || sd.key) + '"';
      var dash = sd.dash ? ' stroke-dasharray="' + escText(sd.dash) + '"' : "";
      var width = sd.width || 1.7;
      segments.forEach(function(segment, segIndex){
        var pixels = [];
        for (var k = 0; k < segment.length; k++){
          var tv = segment[k][0];
          var vv = segment[k][1];
          if (sd.clamp) vv = clampNum(vv, axis.lo, axis.hi);
          var py = axis.at(vv);
          if (py === null || !isFinite(py)) continue;
          pixels.push([panel.x0 + (tv - t0) / span * (panel.x1 - panel.x0), py]);
        }
        if (!pixels.length) return;
        var env = null;
        if (pixels.length > budget) env = envelopeOf(pixels, panel);
        else if (pixels.length > budget) pixels = [];
        if (env){
          var envAttr = ' data-env="1" data-env-cols="' + env.columns +
            '" data-env-points="' + env.zigzag.length + '"';
          if (sd.fill && env.upper.length > 1){
            var baseline = sd.fill === "zero" ? axis.at(0) : axis.at(axis.lo);
            if (baseline !== null){
              var areaPts = env.upper.slice();
              out.push('<path d="M' + coord1(areaPts[0][0]) + ',' + coord1(baseline) +
                polyPath(areaPts).replace(/^M[^L]*/, "") +
                "L" + coord1(areaPts[areaPts.length - 1][0]) + "," + coord1(baseline) +
                ' Z" fill="' + escText(sd.color) + '" fill-opacity="' +
                (sd.fill === "min" ? "0.16" : "0.22") + '" stroke="none"' +
                seriesAttr + "/>");
            }
          }
          out.push('<path class="series-env" d="' + polyPath(env.zigzag) +
            '" fill="none" stroke="' + escText(sd.color) + '" stroke-width="' +
            Math.max(0.9, width * 0.85).toFixed(2) +
            '" stroke-linejoin="round" stroke-linecap="round" opacity="0.92"' +
            dash + ' vector-effect="non-scaling-stroke"' + seriesAttr + envAttr + "/>");
        } else {
          if (pixels.length === 1){
            out.push('<circle cx="' + coord1(pixels[0][0]) + '" cy="' +
              coord1(pixels[0][1]) + '" r="2.2" fill="' + escText(sd.color) + '"' +
              seriesAttr + "/>");
          } else {
            if (sd.fill){
              var base = sd.fill === "zero" ? axis.at(0) : axis.at(axis.lo);
              if (base !== null){
                var first = pixels[0], last = pixels[pixels.length - 1];
                out.push('<path d="M' + coord1(first[0]) + "," + coord1(base) +
                  "L" + coord1(first[0]) + "," + coord1(first[1]) +
                  bezierPath(pixels).replace(/^M[^C]*/, "") +
                  "L" + coord1(last[0]) + "," + coord1(base) +
                  ' Z" fill="' + escText(sd.color) + '" fill-opacity="' +
                  (sd.fill === "min" ? "0.16" : "0.22") + '" stroke="none"' +
                  seriesAttr + "/>");
              }
            }
            var curve = sd.step ? stepPath(pixels) : bezierPath(pixels);
            out.push('<path d="' + curve + '" fill="none" stroke="' +
              escText(sd.color) + '" stroke-width="' + width +
              '" stroke-linejoin="round" stroke-linecap="round"' + dash +
              ' vector-effect="non-scaling-stroke"' + seriesAttr + "/>");
          }
        }
        var bridge = bridges[segIndex];
        if (bridge){
          var by0 = axis.at(bridge[1]), by1 = axis.at(bridge[3]);
          if (by0 !== null && by1 !== null){
            var bx0 = panel.x0 + (bridge[0] - t0) / span * (panel.x1 - panel.x0);
            var bx1 = panel.x0 + (bridge[2] - t0) / span * (panel.x1 - panel.x0);
            out.push('<path class="gap-bridge" d="M' + coord1(bx0) + "," +
              coord1(by0) + "L" + coord1(bx1) + "," + coord1(by1) + '" fill="none" stroke="' +
              escText(sd.color) + '" stroke-width="1.35" stroke-dasharray="4 4"' +
              ' stroke-linecap="round" opacity="0.42" vector-effect="non-scaling-stroke"' +
              seriesAttr + "/>");
          }
        }
      });
    });
    return out.join("");
  }

  // ---------- 时间轴 / 比例尺（与 Python _time_ticks / _fmt_time 同口径） ----------
  function timeStepOf(t0, t1, target){
    var span = Math.max(t1 - t0, 1e-6);
    var raw = span / Math.max(2, target || 8);
    var candidates = [0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600];
    var step = candidates[candidates.length - 1];
    for (var i = 0; i < candidates.length; i++){
      if (raw <= candidates[i]){ step = candidates[i]; break; }
    }
    return step;
  }
  function tickDigitsOf(step){
    if (step >= 1) return 0;
    if (step >= 0.1) return 1;
    return 2;
  }
  function fmtTick(value, step){
    if (step >= 1) return String(Math.round(value));
    return value.toFixed(tickDigitsOf(step));
  }
  function timeTicks(t0, t1){
    var step = timeStepOf(t0, t1, 8);
    var start = Math.ceil(t0 / step) * step;
    var ticks = [];
    for (var i = 0; i < 400; i++){
      var v = start + i * step;
      if (v > t1 + 1e-9) break;
      ticks.push(Math.round(v * 1e6) / 1e6);
    }
    return {step: step, ticks: ticks};
  }
  function xAxisHtml(panel, t0, t1){
    var info = timeTicks(t0, t1);
    var colors = cfgColors();
    var gridColor = colors.grid || "#3b6a8f";
    var axisColor = colors.axis || "#c9e0f5";
    var span = t1 - t0, width = panel.x1 - panel.x0;
    var out = [];
    for (var i = 0; i < info.ticks.length; i++){
      var px = panel.x0 + (info.ticks[i] - t0) / span * width;
      out.push('<line x1="' + coord1(px) + '" y1="' + coord1(panel.y0) +
        '" x2="' + coord1(px) + '" y2="' + coord1(panel.y1) +
        '" stroke="' + escText(gridColor) + '" stroke-width="1"/>');
      if (panel.labelTime){
        out.push('<text x="' + coord1(px) + '" y="' +
          coord1((panel.height || panel.y1 + 26) - 8) +
          '" text-anchor="middle" font-size="11" fill="' + escText(axisColor) +
          '">' + escText(fmtTick(info.ticks[i], info.step)) + "</text>");
      }
    }
    return out.join("");
  }
  function chromeHtml(panel, t0, t1){
    var info = timeTicks(t0, t1);
    if (info.ticks.length < 2) return "";
    var span = info.ticks[info.ticks.length - 1] - info.ticks[0];
    if (!(span > 0)) return "";
    var seg = Math.min(60, span);
    var axisColor = cfgColors().axis || "#c9e0f5";
    var width = panel.x1 - panel.x0, range = t1 - t0;
    function pxOf(t){ return panel.x0 + (t - t0) / range * width; }
    var barX0 = pxOf(info.ticks[0]);
    var barX1 = pxOf(info.ticks[0] + seg);
    var barY = panel.y1 - 8;
    if (barX1 - barX0 <= 8) return "";
    var out = ['<line x1="' + coord1(barX0) + '" y1="' + coord1(barY) + '" x2="' +
      coord1(barX1) + '" y2="' + coord1(barY) + '" stroke="' + escText(axisColor) +
      '" stroke-width="1" opacity="0.8"/>'];
    [0, 0.5, 1].forEach(function(frac){
      var tickX = barX0 + (barX1 - barX0) * frac;
      out.push('<line x1="' + coord1(tickX) + '" y1="' + coord1(barY - 3) +
        '" x2="' + coord1(tickX) + '" y2="' + coord1(barY + 3) +
        '" stroke="' + escText(axisColor) + '" stroke-width="1" opacity="0.8"/>');
    });
    out.push('<text x="' + coord1(barX1 + 8) + '" y="' + coord1(barY + 3) +
      '" text-anchor="start" font-size="9" fill="' + escText(axisColor) +
      '" letter-spacing="1" opacity="0.9">SCALE ' + Math.round(seg) + " s</text>");
    return out.join("");
  }

  // ---------- 时间元素平移（事件 / 断口 / 无效区 / 批注 / 平均速度区间） ----------
  function pxInPanel(panel, t, t0, t1){
    return panel.x0 + (t - t0) / (t1 - t0) * (panel.x1 - panel.x0);
  }
  function shiftTimeLayer(svg, panel, t0, t1){
    var full = panel.t1 - panel.t0;
    if (!(full > 0) || !(t1 - t0 > 0)) return;
    var nodes = svg.querySelectorAll("[data-t],[data-t0]");
    Array.prototype.forEach.call(nodes, function(el){
      if (el.getAttribute("data-t0") !== null){
        var a = parseFloat(el.getAttribute("data-t0"));
        var b = parseFloat(el.getAttribute("data-t1"));
        var start = Math.max(a, t0), end = Math.min(b, t1);
        if (!(end - start > 0)){ el.style.display = "none"; return; }
        el.style.display = "";
        var left = pxInPanel(panel, start, t0, t1);
        var right = pxInPanel(panel, end, t0, t1);
        el.setAttribute("x", coord1(left));
        el.setAttribute("width", coord1(Math.max(right - left, 0.8)));
        return;
      }
      var t = parseFloat(el.getAttribute("data-t"));
      if (!isFinite(t)) return;
      if (t < t0 - 1e-9 || t > t1 + 1e-9){ el.style.display = "none"; return; }
      el.style.display = "";
      var now = pxInPanel(panel, t, t0, t1);
      if (el.tagName === "line"){
        el.setAttribute("x1", coord1(now));
        el.setAttribute("x2", coord1(now));
      } else if (el.tagName === "g"){
        var before = pxInPanel(panel, t, panel.t0, panel.t1);
        el.setAttribute("transform", "translate(" + (now - before).toFixed(2) + " 0)");
      } else {
        el.setAttribute("x", coord1(now));
      }
    });
  }

  // ---------- Es 断崖高亮（同一曲线加粗标红）：按新区间重算路径 ----------
  function renderEs(svg, panel, fl, t0, t1){
    var style = DATA.esStyle || {};
    var groups = svg.querySelectorAll(".js-es");
    var span = t1 - t0, width = panel.x1 - panel.x0;
    Array.prototype.forEach.call(groups, function(group){
      var a = parseFloat(group.getAttribute("data-es-t0"));
      var b = parseFloat(group.getAttribute("data-es-t1"));
      var key = group.getAttribute("data-es-series");
      var side = group.getAttribute("data-es-axis") || "left";
      var layer = group.getAttribute("data-es-layer") || "screen";
      var labelEl = group.querySelector(".es-range-label,.ann-type");
      var label = labelEl ? labelEl.textContent : "";
      var start = Math.max(a, t0), end = Math.min(b, t1);
      var values = key && fl.series ? fl.series[key] : null;
      var axis = axisOf(panel, side);
      if (!(end - start > 0) || !values || !axis){ group.style.display = "none"; return; }
      var points = [];
      var i0 = lowerBound(fl.times, start - 1e-9), i1 = upperBound(fl.times, end + 1e-9);
      for (var i = i0; i < i1; i++){
        var v = values[i];
        if (v === null || v === undefined) continue;
        var py = axis.at(v);
        if (py === null) continue;
        points.push([panel.x0 + (fl.times[i] - t0) / span * width, py]);
      }
      if (points.length < 2){ group.style.display = "none"; return; }
      group.style.display = "";
      var path = bezierPath(points);
      var first = points[0], last = points[points.length - 1];
      var color = layer === "print" ? style.print : style.screen;
      var lineWidth = layer === "print" ? style.printWidth : style.width;
      var opacity = layer === "print" ? 0.92 : (style.opacity || 0.62);
      var dotR = style.dotR || 2;
      var dots = '<circle class="es-highlight-dot" cx="' + coord1(first[0]) + '" cy="' +
        coord1(first[1]) + '" r="' + dotR + '" fill="' + escText(color) + '"/>' +
        '<circle class="es-highlight-dot" cx="' + coord1(last[0]) + '" cy="' +
        coord1(last[1]) + '" r="' + dotR + '" fill="' + escText(color) + '"/>';
      if (layer === "print"){
        var labelW = label.length * 6.2;
        var tx = Math.max(panel.x0 + 2, Math.min(last[0] - labelW - 6, panel.x1 - labelW - 2));
        var ty = panel.y1 - 10;
        group.innerHTML = '<path class="es-highlight-path" d="' + path +
          '" fill="none" stroke="' + escText(color) + '" stroke-width="' + lineWidth +
          '" stroke-linecap="round" stroke-linejoin="round" opacity="' + opacity +
          '" vector-effect="non-scaling-stroke"/>' + dots +
          '<text class="ann-type" x="' + coord1(tx) + '" y="' + coord1(ty) +
          '" font-size="11">' + escText(label) + "</text>";
      } else {
        var topY = points[0][1];
        for (var k = 1; k < points.length; k++) if (points[k][1] < topY) topY = points[k][1];
        var center = (first[0] + last[0]) / 2;
        var textX = Math.max(panel.x0 + 2, Math.min(center - labelW0(label) / 2,
          panel.x1 - labelW0(label) - 2));
        var textY = Math.max(panel.y0 + 15, topY - 12);
        group.innerHTML = '<path class="es-highlight-path" d="' + path +
          '" fill="none" stroke="' + escText(color) + '" stroke-width="' + lineWidth +
          '" stroke-linecap="round" stroke-linejoin="round" opacity="' + opacity +
          '" vector-effect="non-scaling-stroke"/>' + dots +
          '<text class="es-range-label" x="' + coord1(textX) + '" y="' + coord1(textY) +
          '" font-size="10.5" font-family="Consolas,\'Courier New\',monospace">' +
          escText(label) + "</text>";
      }
    });
  }
  function labelW0(text){
    var w = 0;
    for (var i = 0; i < text.length; i++){
      w += text.charCodeAt(i) > 255 ? 10.5 : 6.2;
    }
    return w;
  }

  // ---------- 构图：显示范围 → 每张图的范围 ----------
  function rangeForPanel(panel){
    if (!showingSelection()) return null;
    var a = Math.max(panel.t0, brush.sel.t0);
    var b = Math.min(panel.t1, brush.sel.t1);
    if (!(b - a > 0.4)) return null;
    if (b - a >= (panel.t1 - panel.t0) - 1e-6) return null;
    return [a, b];
  }
  function snapshotPanel(entry){
    var svg = entry.svg;
    var orig = {series: "", xaxis: "", chrome: "", es: [], time: []};
    var seriesG = svg.querySelector(".js-series");
    var xaxisG = svg.querySelector(".js-xaxis");
    var chromeG = svg.querySelector(".js-chrome");
    if (seriesG) orig.series = seriesG.innerHTML;
    if (xaxisG) orig.xaxis = xaxisG.innerHTML;
    if (chromeG) orig.chrome = chromeG.innerHTML;
    Array.prototype.forEach.call(svg.querySelectorAll(".js-es"), function(el){
      orig.es.push(el.innerHTML);
    });
    Array.prototype.forEach.call(svg.querySelectorAll("[data-t],[data-t0]"), function(el){
      orig.time.push({
        el: el,
        x: el.getAttribute("x"),
        x1: el.getAttribute("x1"),
        x2: el.getAttribute("x2"),
        width: el.getAttribute("width"),
        transform: el.getAttribute("transform"),
        display: el.style ? el.style.display : ""
      });
    });
    brush.orig[entry.panel.id] = orig;
  }
  function restorePanel(entry){
    var svg = entry.svg, orig = brush.orig[entry.panel.id];
    if (!svg || !orig) return;
    var seriesG = svg.querySelector(".js-series");
    var xaxisG = svg.querySelector(".js-xaxis");
    var chromeG = svg.querySelector(".js-chrome");
    if (seriesG) seriesG.innerHTML = orig.series;
    if (xaxisG) xaxisG.innerHTML = orig.xaxis;
    if (chromeG) chromeG.innerHTML = orig.chrome;
    var esGroups = svg.querySelectorAll(".js-es");
    Array.prototype.forEach.call(esGroups, function(el, index){
      if (orig.es[index] !== undefined) el.innerHTML = orig.es[index];
      el.style.display = "";
    });
    orig.time.forEach(function(item){
      var el = item.el;
      if (item.x !== null) el.setAttribute("x", item.x);
      if (item.x1 !== null) el.setAttribute("x1", item.x1);
      if (item.x2 !== null) el.setAttribute("x2", item.x2);
      if (item.width !== null) el.setAttribute("width", item.width);
      if (item.transform !== null) el.setAttribute("transform", item.transform);
      else el.removeAttribute("transform");
      el.style.display = item.display || "";
      if (el.tagName === "g" && item.transform === null) el.removeAttribute("transform");
    });
    svg.removeAttribute("data-brush-range");
    var page = svg.closest ? svg.closest(".page") : null;
    if (page) seriesApply(page);
  }
  function renderPanelRange(entry){
    var svg = entry.svg;
    if (!svg || !entry.flight) return;
    var panel = entry.panel;
    var range = rangeForPanel(panel);
    if (!range){ restorePanel(entry); return; }
    var seriesG = svg.querySelector(".js-series");
    if (seriesG) seriesG.innerHTML = seriesHtml(panel, entry.flight, range[0], range[1]);
    var xaxisG = svg.querySelector(".js-xaxis");
    if (xaxisG) xaxisG.innerHTML = xAxisHtml(panel, range[0], range[1]);
    var chromeG = svg.querySelector(".js-chrome");
    if (chromeG) chromeG.innerHTML = chromeHtml(panel, range[0], range[1]);
    shiftTimeLayer(svg, panel, range[0], range[1]);
    renderEs(svg, panel, entry.flight, range[0], range[1]);
    var page = svg.closest ? svg.closest(".page") : null;
    if (page) seriesApply(page);
    svg.setAttribute("data-brush-range",
      range[0].toFixed(2) + "," + range[1].toFixed(2));
  }
  // ---------- 顶部事件时间线：按显示范围原地重画（不整页重渲染） ----------
  // Python 已把重建所需信息写进 data-*（原始范围 / 绘图区 / 高度）；事件数据从
  // DATA.flights[].events 读取（跨架次的全局总览条 data-flight="-1" 用
  // DATA.overview.events），按显示范围过滤后重画，规则与 _render_event_strip 一致。
  function fmtStripSec(t){
    if (!isFinite(t)) return "—";
    var text = t.toFixed(1);
    if (text.indexOf(".") >= 0) text = text.replace(/\.?0+$/, "");
    return text;
  }
  function stripKillText(ev){
    var target = String(ev && ev.target !== null && ev.target !== undefined
      ? ev.target : "").trim();
    if (!target) return "击杀";
    // 只取目标末端的机型括号：玩家名 (F-16C) → F-16C；玩家 id 只留在下方 legend。
    var m = target.match(/^(.*?)\s*\(([^()]*)\)\s*$/);
    var vehicle = m ? m[2].trim() : "";
    if (!vehicle) return "击杀";
    var max = (DATA.strip && DATA.strip.killTargetMax) || 16;
    if (vehicle.length > max) vehicle = vehicle.slice(0, max) + "…";
    return "击杀（" + vehicle + "）";
  }
  // 与 Python _strip_event_text 同一口径：kill = 击杀（目标）不带时间；其余 = 标签 + 秒数。
  function stripEventText(ev){
    var kind = (ev && ev.kind) || "";
    if (kind === "kill") return stripKillText(ev);
    var label = (ev && ev.label) || kind;
    return label + " " + fmtStripSec(ev ? ev.t : null) + "s";
  }
  // 事件条标签的近似宽度（CJK 约 1 em，ASCII 约 0.56 em），用于行切换避让。
  function stripTextWidth(text, size){
    var w = 0;
    for (var i = 0; i < text.length; i++){
      var c = text.charCodeAt(i);
      w += c > 0x2e80 ? size : size * 0.56;
    }
    return w;
  }
  function stripEventsOf(flightIndex){
    if (flightIndex >= 0){
      var fl = flightByIndex(flightIndex);
      return (fl && fl.events) || [];
    }
    var overview = DATA.overview;
    if (overview && overview.events) return overview.events;
    var all = [];
    (DATA.flights || []).forEach(function(fl){
      (fl.events || []).forEach(function(ev){ all.push(ev); });
    });
    return all;
  }
  // 显示范围与图表同一口径（rangeForPanel）：选区与该条带原始范围的交集；
  // 交集 ≤ 0.4 s / 几乎没缩小时保持原范围（跨架次选区不会误裁整条）。
  function stripDisplayRange(svg){
    var t0 = parseFloat(svg.getAttribute("data-t0"));
    var t1 = parseFloat(svg.getAttribute("data-t1"));
    if (!isFinite(t0) || !isFinite(t1)) return null;
    if (!showingSelection()) return [t0, t1];
    var a = Math.max(t0, brush.sel.t0), b = Math.min(t1, brush.sel.t1);
    if (!(b - a > 0.4)) return [t0, t1];
    if (b - a >= (t1 - t0) - 1e-6) return [t0, t1];
    return [a, b];
  }
  // 按显示范围重画一条事件时间线；返回可见事件数（0 = 整条隐藏）。
  function renderEventStrip(svg, flightIndex, t0, t1){
    if (!svg) return 0;
    var host = svg.parentNode;
    var base0 = parseFloat(svg.getAttribute("data-t0"));
    var base1 = parseFloat(svg.getAttribute("data-t1"));
    if (!isFinite(t0) || !isFinite(t1) || !(t1 - t0 > 1e-9)){ t0 = base0; t1 = base1; }
    var key = flightIndex + "|" + t0.toFixed(4) + "|" + t1.toFixed(4);
    var fullKey = flightIndex + "|" + base0.toFixed(4) + "|" + base1.toFixed(4);
    if (svg.__stripKey === undefined && key === fullKey){
      // Python 已按原始范围画好：第一次调用且范围没变 → 不重建。
      svg.__stripKey = key;
      return svg.querySelectorAll ? svg.querySelectorAll("line").length : 0;
    }
    if (svg.__stripKey === key) return parseInt(svg.getAttribute("data-strip-count"), 10) || 0;
    var plotLeft = parseFloat(svg.getAttribute("data-plot-left"));
    var plotRight = parseFloat(svg.getAttribute("data-plot-right"));
    var height = parseFloat(svg.getAttribute("data-height"));
    var vb = (svg.getAttribute("viewBox") || "").split(/\s+/);
    var viewW = parseFloat(vb[2]);
    if (!isFinite(plotLeft)) plotLeft = isFinite(viewW) ? viewW * 0.04 : 0;
    if (!isFinite(plotRight)) plotRight = isFinite(viewW) ? viewW - plotLeft : plotLeft + 1;
    if (!isFinite(height)) height = 38;
    var span = t1 - t0;
    var plotW = plotRight - plotLeft;
    var events = stripEventsOf(flightIndex);
    var colors = DATA.eventColors || {};
    var rowGap = (DATA.strip && DATA.strip.rowGap) || 88;
    var visible = [];
    for (var i = 0; i < events.length; i++){
      var ev = events[i];
      var et = ev ? Number(ev.t) : NaN;
      if (!isFinite(et)) continue;
      if (et < t0 - 0.05 || et > t1 + 0.05) continue;
      visible.push(ev);
    }
    if (!visible.length){
      // 区间内没有事件：条带保持隐藏 / 空（不占版面）。
      svg.innerHTML = "";
      svg.style.display = "none";
      if (host && host.classList && host.classList.contains("strip")) host.style.display = "none";
      svg.setAttribute("data-strip-range", t0.toFixed(2) + "," + t1.toFixed(2));
      svg.setAttribute("data-strip-count", "0");
      svg.__stripKey = key;
      return 0;
    }
    svg.style.display = "";
    if (host && host.classList && host.classList.contains("strip")) host.style.display = "";
    var parts = [];
    var rowState = [[-1e9, 0], [-1e9, 0]];
    for (var j = 0; j < visible.length; j++){
      var item = visible[j];
      var t = Number(item.t);
      var px = plotLeft + (t - t0) / span * plotW;
      if (px < plotLeft) px = plotLeft;
      if (px > plotRight) px = plotRight;
      var kind = item.kind || "";
      var color = colors[kind] || colors.other || "#6B5B41";
      parts.push('<line x1="' + coord1(px) + '" y1="10" x2="' + coord1(px) +
        '" y2="' + coord1(height) + '" stroke="' + escText(color) +
        '" stroke-width="1.4" opacity="0.9"/>');
      parts.push('<circle cx="' + coord1(px) + '" cy="10" r="2.6" fill="' +
        escText(color) + '"/>');
      var label = stripEventText(item);
      var textW = stripTextWidth(label, 11);
      // 标签放竖线右侧（右边缘放左侧），行切换按文字实际宽度算，避免竖线穿字 / 长标签互压。
      var row = 1;
      for (var cand = 0; cand < 2; cand++){
        if (px - rowState[cand][0] >= (rowState[cand][1] + textW) / 2 + 6){ row = cand; break; }
      }
      rowState[row] = [px, textW];
      var textY = row === 0 ? 12.0 : 25.0;
      var anchor = "start", textX = px + 6;
      if (px + 6 + textW > plotRight){ anchor = "end"; textX = px - 6; }
      parts.push('<text x="' + coord1(textX) + '" y="' + coord1(textY) +
        '" text-anchor="' + anchor + '" font-size="11" fill="' + escText(color) +
        '">' + escText(label) + "</text>");
    }
    svg.innerHTML = parts.join("");
    svg.setAttribute("data-strip-range", t0.toFixed(2) + "," + t1.toFixed(2));
    svg.setAttribute("data-strip-count", String(visible.length));
    svg.__stripKey = key;
    return visible.length;
  }
  function updateEventStrips(){
    qsa(".strip-svg[data-strip]").forEach(function(svg){
      var index = parseInt(svg.getAttribute("data-flight"), 10);
      var range = stripDisplayRange(svg);
      if (!range) return;
      renderEventStrip(svg, isFinite(index) ? index : -1, range[0], range[1]);
    });
  }
  // 把当前**显示范围**应用到整份报告：所有图表（含竖版页 / 概览缩略图）+
  // 顶部事件时间线 + 工具条 + 舵面页统计 + 概览 KPI / 数据完整性 + 保存设置里的导出提示。
  // 幂等：scope = full 时等价于"全部还原成 Python 生成的全程视图"。
  function applyViewRange(){
    if (!brush) return;
    brush.panels.forEach(renderPanelRange);
    updateEventStrips();
    updateBrushBar();
    updateSurfaceStats();
    updateOverview();
  }
  // 历史钩子名（旧证据脚本按这个名字找）：等价于 applyViewRange
  function applySelection(){ applyViewRange(); }

  // ---------- 顶部工具条 ----------
  function updateBrushBar(){
    var bar = document.getElementById("brush-bar");
    if (!bar) return;
    var has = hasSelection();
    var sel = showingSelection();
    bar.setAttribute("data-selection", has ? "yes" : "none");
    bar.setAttribute("data-scope", sel ? "sel" : "full");
    var label = document.getElementById("brush-sel-text");
    if (label){
      label.textContent = has
        ? ("已选 " + fmtClock(brush.sel.t0) + "–" + fmtClock(brush.sel.t1))
        : "未选区间";
    }
    var reset = document.getElementById("brush-reset");
    if (reset) reset.disabled = !has;
    qsa("[data-view-scope]").forEach(function(btn){
      var scope = btn.getAttribute("data-view-scope");
      if (scope === "sel") btn.disabled = !has;
      var active = (scope === (sel ? "sel" : "full"));
      btn.classList.toggle("active", active);
      btn.setAttribute("aria-pressed", active ? "true" : "false");
    });
    // 状态文字只有两种：全区 / 选区 + 时间；选区是否保留由按钮状态表达，不加提示后缀。
    var scopeState = document.getElementById("brush-scope-state");
    if (scopeState){
      scopeState.textContent = sel
        ? ("显示范围：选区 " + fmtClock(brush.sel.t0) + "–" + fmtClock(brush.sel.t1))
        : "显示范围：全程";
    }
    if (!has && brush.scope !== "full") brush.scope = "full";
    updateSaveSelectionHint();
  }

  // ---------- 舵面统计：跟随显示范围（全程 = Python 预算 / 选区 = JS 用全速率样本现算） ----------
  function snapshotSurfaceStats(){
    brush.statsSnap = [];
    qsa(".surface-meta").forEach(function(block){
      var entry = {block: block, r: {}, p90: "", steps: "", samples: "", window: "",
        scope: ""};
      var win = block.querySelector("[data-sm-window]");
      var samples = block.querySelector("[data-sm-samples]");
      var p90 = block.querySelector("[data-sm-p90]");
      var steps = block.querySelector("[data-sm-steps]");
      var scope = block.querySelector("[data-sm-scope]");
      if (win) entry.window = win.textContent;
      if (samples) entry.samples = samples.textContent;
      if (p90) entry.p90 = p90.textContent;
      if (steps) entry.steps = steps.textContent;
      if (scope) entry.scope = scope.textContent;
      block.querySelectorAll("[data-sm-r]").forEach(function(el){
        entry.r[el.getAttribute("data-sm-r")] = el.textContent;
      });
      brush.statsSnap.push(entry);
    });
  }
  function percentile(sorted, q){
    if (!sorted.length) return null;
    var index = Math.floor(sorted.length * q);
    if (index > sorted.length - 1) index = sorted.length - 1;
    if (index < 0) index = 0;
    return sorted[index];
  }
  function pearson(xs, ys){
    if (xs.length < 8) return null;
    var mx = 0, my = 0, i;
    for (i = 0; i < xs.length; i++){ mx += xs[i]; my += ys[i]; }
    mx /= xs.length; my /= ys.length;
    var num = 0, dx = 0, dy = 0;
    for (i = 0; i < xs.length; i++){
      var ax = xs[i] - mx, ay = ys[i] - my;
      num += ax * ay; dx += ax * ax; dy += ay * ay;
    }
    if (!(dx > 0) || !(dy > 0)) return null;
    return num / Math.sqrt(dx * dy);
  }
  function computeSurfaceStats(fl, t0, t1){
    var out = {};
    var times = fl.times || [];
    var i0 = lowerBound(times, t0 - 1e-9), i1 = upperBound(times, t1 + 1e-9);
    var rows = 0;
    ((fl.surface && fl.surface.axes) || []).forEach(function(ax){
      var surf = fl.series ? fl.series[ax.surf] : null;
      var cmd = fl.series ? fl.series[ax.cmd] : null;
      if (!surf || !cmd){ out[ax.id] = {n: 0}; return; }
      var xs = [], ys = [], aligned = [], diffs = [], quant = {};
      for (var i = i0; i < i1; i++){
        var s = surf[i], k = cmd[i];
        if (s === null || s === undefined || k === null || k === undefined) continue;
        xs.push(k); ys.push(s);
        diffs.push(Math.abs(s - k));
        quant[Math.round(s * 1000)] = 1;
        if (i > 0 && surf[i - 1] !== null && surf[i - 1] !== undefined){
          aligned.push(Math.abs(surf[i - 1] - k));
        }
      }
      if (xs.length > rows) rows = xs.length;
      aligned.sort(function(a, b){ return a - b; });
      diffs.sort(function(a, b){ return a - b; });
      out[ax.id] = {
        n: xs.length,
        corr: pearson(xs, ys),
        aligned_p90: percentile(aligned, 0.9),
        steps: Object.keys(quant).length,
        max_abs_diff: diffs.length ? diffs[diffs.length - 1] : null
      };
    });
    // 样本数口径与 Python 一致 = 区间内的样本行数（不按轴重复计数）
    out._rows = Math.max(0, i1 - i0);
    return out;
  }
  function updateSurfaceStats(){
    if (!brush || !brush.statsSnap.length) return;
    var useSel = showingSelection();
    brush.statsSnap.forEach(function(entry){
      var block = entry.block;
      var index = parseInt(block.getAttribute("data-surface-flight"), 10);
      var fl = flightByIndex(index);
      var win = block.querySelector("[data-sm-window]");
      var samples = block.querySelector("[data-sm-samples]");
      var p90 = block.querySelector("[data-sm-p90]");
      var steps = block.querySelector("[data-sm-steps]");
      var scope = block.querySelector("[data-sm-scope]");
      var stats = null, a = 0, b = 0;
      if (useSel && fl){
        a = Math.max(brush.sel.t0, fl.t0);
        b = Math.min(brush.sel.t1, fl.t1);
        if (b - a > 0.4) stats = computeSurfaceStats(fl, a, b);
      }
      if (!stats){
        if (win) win.textContent = entry.window;
        if (samples) samples.textContent = entry.samples;
        if (p90) p90.textContent = entry.p90;
        if (steps) steps.textContent = entry.steps;
        block.querySelectorAll("[data-sm-r]").forEach(function(el){
          var id = el.getAttribute("data-sm-r");
          if (entry.r[id] !== undefined) el.textContent = entry.r[id];
        });
        if (scope) scope.textContent = entry.scope || "全程";
        return;
      }
      var p90Bits = [], stepBits = [];
      var axes = (fl.surface && fl.surface.axes) || [];
      block.querySelectorAll("[data-sm-r]").forEach(function(el){
        var id = el.getAttribute("data-sm-r");
        var st = stats[id];
        if (!st || !st.n){ el.textContent = "—"; return; }
        el.textContent = st.corr === null ? "—" : st.corr.toFixed(4);
      });
      axes.forEach(function(ax){
        var st = stats[ax.id];
        p90Bits.push(st && st.n && st.aligned_p90 !== null
          ? st.aligned_p90.toFixed(2) : "—");
        stepBits.push(st && st.n ? String(st.steps) : "—");
      });
      if (p90) p90.textContent = p90Bits.join(" / ");
      if (steps) steps.textContent = stepBits.join(" / ");
      if (samples) samples.textContent = String(stats._rows);
      if (win) win.textContent = "选区 " + a.toFixed(1) + "–" + b.toFixed(1) + " s";
      if (scope) scope.textContent = "选区";
    });
  }

  // ---------- 概览页：卡片 / 数据完整性（全程 = Python 预算快照；选区 = 原始样本现算） ----------
  function fmtMetric(value, digits){
    if (value === null || value === undefined || !isFinite(value)) return "—";
    var text = Number(value).toFixed(digits);
    if (text.indexOf(".") >= 0) text = text.replace(/0+$/, "").replace(/\.$/, "");
    return text;
  }
  // 当前活动架次：概览页的 .flight-view.active（多架次时由右上角 / 页眉切换）
  function overviewFlight(){
    var el = document.querySelector("#page-overview .flight-view.active[data-flight]");
    var index = el ? parseInt(el.getAttribute("data-flight"), 10) : NaN;
    return flightByIndex(isFinite(index) ? index : null) || (DATA.flights || [])[0] || null;
  }
  function snapshotOverview(){
    brush.ovSnap = qsa(".cards[data-ov-scope]").map(function(host){
      var values = {}, subs = {};
      qsa(".card[data-ov]", host).forEach(function(card){
        var key = card.getAttribute("data-ov");
        var value = card.querySelector("[data-ov-value]");
        var sub = card.querySelector("[data-ov-sub]");
        values[key] = value ? value.textContent : "";
        subs[key] = sub ? sub.textContent : "";
      });
      return {host: host, values: values, subs: subs};
    });
    brush.ovIntegrity = qsa("[data-ov-integrity]").map(function(el){
      return {el: el, text: el.textContent};
    });
  }
  // 概览页当前活动架次的 .flight-view（架次摘要 chips 在这里面）
  function overviewFlightView(){
    return document.querySelector("#page-overview .flight-view.active[data-flight]");
  }
  function snapshotOverviewBadges(){
    brush.ovBadges = qsa(".badges [data-fb]").map(function(el){
      return {el: el, key: el.getAttribute("data-fb"), text: el.textContent};
    });
  }
  function seriesMinMax(fl, key, i0, i1){
    var values = (fl.series || {})[key];
    var min = null, max = null;
    if (!values) return {min: null, max: null};
    for (var i = i0; i < i1; i++){
      var v = values[i];
      if (v === null || v === undefined || !isFinite(v)) continue;
      if (min === null || v < min) min = v;
      if (max === null || v > max) max = v;
    }
    return {min: min, max: max};
  }
  // 区间内重算概览 KPI：口径对齐 Python（全程值 = model.summary / _integrity_stats；
  // 区间值 = 当前活动架次原始样本在 [a,b] 内重算，空洞 0.2 s / 中断 1 s 同阈值）
  function rangeOverviewMetrics(fl, a, b){
    var times = fl.times || [];
    var i0 = lowerBound(times, a - 1e-9), i1 = upperBound(times, b + 1e-9);
    var samples = Math.max(0, i1 - i0);
    var holes = 0, interrupts = 0, longest = 0, prev = null;
    for (var i = i0; i < i1; i++){
      var t = times[i];
      if (prev !== null && isFinite(prev) && isFinite(t)){
        var dt = t - prev;
        if (dt > 0){
          if (dt > 0.2) holes += 1;
          if (dt > 1) interrupts += 1;
          if (dt > longest) longest = dt;
        }
      }
      prev = t;
    }
    // 区间时长 / 采样率与 Python 同口径：时长 = 区间内首末样本差，rate = (样本数-1)/时长
    var span = (samples >= 2) ? (times[i1 - 1] - times[i0]) : Math.max(0, b - a);
    var rate = (samples > 1 && span > 0) ? (samples - 1) / span : null;
    var ias = seriesMinMax(fl, "ias", i0, i1);
    var tas = seriesMinMax(fl, "tas", i0, i1);
    var mach = seriesMinMax(fl, "mach", i0, i1);
    var alt = seriesMinMax(fl, "alt", i0, i1);
    var ralt = seriesMinMax(fl, "ralt", i0, i1);
    var ny = seriesMinMax(fl, "ny", i0, i1);
    var bank = seriesMinMax(fl, "bank", i0, i1);
    var es = seriesMinMax(fl, "es", i0, i1);
    function absMax(lo, hi){
      if (lo === null && hi === null) return null;
      return Math.max(Math.abs(lo === null ? 0 : lo), Math.abs(hi === null ? 0 : hi));
    }
    // 空中比能量首尾差（与 Python compute_flight_stats 同口径：只看 inflight 样本）
    var inflight = (fl.series && fl.series.inflight) || [];
    var esValues = (fl.series && fl.series.es) || [];
    var esFirst = null, esLast = null, inflightCount = 0;
    for (var k = i0; k < i1; k++){
      if (!inflight[k]) continue;
      var ev = esValues[k];
      if (ev === null || ev === undefined || !isFinite(ev)) continue;
      if (esFirst === null) esFirst = ev;
      esLast = ev;
      inflightCount += 1;
    }
    // 能量获得 / 损失：与 Python :func:`_integrate` 同口径（相邻样本梯形积分，dt > 10 s 断开）
    var des = (fl.series && fl.series.des) || [];
    var gain = 0, loss = 0;
    for (var j = i0 + 1; j < i1; j++){
      var d0 = des[j - 1], d1 = des[j];
      if (d0 === null || d0 === undefined) continue;
      if (d1 === null || d1 === undefined) continue;
      var step = times[j] - times[j - 1];
      if (!(step > 0) || step > 10) continue;
      var pa = d0 > 0 ? d0 : 0, pb = d1 > 0 ? d1 : 0;
      var na = d0 < 0 ? d0 : 0, nb = d1 < 0 ? d1 : 0;
      gain += 0.5 * (pa + pb) * step;
      loss += 0.5 * (na + nb) * step;
    }
    var counts = {}, gapCount = 0;
    function inRange(value){
      return value !== null && value !== undefined && isFinite(value) &&
        value >= a - 0.05 && value <= b + 0.05;
    }
    (fl.events || []).forEach(function(ev){
      if (!inRange(ev.t)) return;
      if (ev.kind === "end" || ev.kind === "gap") return;
      counts[ev.kind] = (counts[ev.kind] || 0) + 1;
    });
    (fl.gap_events || []).forEach(function(ev){
      if (inRange(ev.t)) gapCount += 1;
    });
    var eventCount = 0;
    Object.keys(counts).forEach(function(key){ eventCount += counts[key]; });
    var bits = [];
    [["death", "死亡"], ["kill", "击落"], ["spawn", "复活"], ["vehicle_change", "换机型"]]
      .forEach(function(pair){
        if (counts[pair[0]]) bits.push(pair[1] + " " + counts[pair[0]]);
      });
    if (gapCount) bits.push("数据中断 " + gapCount + " 处");
    return {
      a: a, b: b, span: span, samples: samples, holes: holes,
      interrupts: interrupts, longest: longest, rate: rate,
      iasMax: ias.max, tasMax: tas.max, machMax: mach.max,
      altMax: alt.max, raltMax: ralt.max,
      nyAbsMax: absMax(ny.min, ny.max), bankAbsMax: absMax(bank.min, bank.max),
      esMin: es.min, esMax: es.max,
      inflightDelta: inflightCount >= 2 ? esLast - esFirst : null,
      gain: gain, loss: loss,
      eventCount: eventCount, eventSub: bits.length ? bits.join(" · ") : "无事件"
    };
  }
  function overviewCardText(key, m){
    if (key === "duration"){
      return {value: fmtMetric(m.span, 1) + " s", sub: m.samples + " 个样本"};
    }
    if (key === "rate"){
      return {value: m.rate === null ? "—" : fmtMetric(m.rate, 1) + " Hz"};
    }
    if (key === "ias"){
      return {value: fmtMetric(m.iasMax, 0) + " km/h",
        sub: "TAS " + fmtMetric(m.tasMax, 0) + " km/h"};
    }
    if (key === "mach"){
      return {value: fmtMetric(m.machMax, 2),
        sub: "最大高度 " + fmtMetric(m.altMax, 0) + " m"};
    }
    if (key === "alt"){
      return {value: fmtMetric(m.altMax, 0) + " m",
        sub: "雷达 " + fmtMetric(m.raltMax, 0) + " m"};
    }
    if (key === "ny"){
      return {value: fmtMetric(m.nyAbsMax, 2) + " g",
        sub: "最大滚转 " + fmtMetric(m.bankAbsMax, 1) + "°"};
    }
    if (key === "energy"){
      return {value: fmtMetric(m.esMin, 0) + " – " + fmtMetric(m.esMax, 0) + " m",
        sub: "空中能量变化 " + fmtMetric(m.inflightDelta, 0) + " m"};
    }
    if (key === "events"){
      return {value: String(m.eventCount), sub: m.eventSub};
    }
    return null;
  }
  // 概览页「架次摘要 chips」的区间值（机型 / 玩家 / 死亡时刻这类架次级事实保持原样）
  function overviewBadgeText(key, m){
    if (key === "duration") return "时长 " + fmtMetric(m.span, 1) + " s";
    if (key === "samples") return "样本 " + m.samples;
    if (key === "ias") return "最大 IAS " + fmtMetric(m.iasMax, 0) + " km/h";
    if (key === "tas") return "最大 TAS " + fmtMetric(m.tasMax, 0) + " km/h";
    if (key === "ny") return "最大过载 " + fmtMetric(m.nyAbsMax, 2) + " g";
    if (key === "es"){
      return "Es " + fmtMetric(m.esMin, 0) + " – " + fmtMetric(m.esMax, 0) + " m";
    }
    if (key === "energy"){
      return "能量获得 " + fmtMetric(m.gain, 0) + " / 损失 " +
        fmtMetric(m.loss, 0) + " m";
    }
    if (key === "inflight"){
      return "空中能量变化 " + fmtMetric(m.inflightDelta, 0) + " m";
    }
    return null;
  }
  // 概览卡片 / 架次摘要 / 完整性行按显示范围刷新：选区 → 区间值（卡片值变主题色 +
  // 标签「（区间）」）；全程 → 还原 Python 生成的全程快照（不重算）。
  function updateOverview(){
    if (!brush) return;
    var sel = showingSelection();
    var fl = overviewFlight();
    var metrics = null;
    if (sel && fl){
      var a = Math.max(brush.sel.t0, fl.t0), b = Math.min(brush.sel.t1, fl.t1);
      if (b - a > 0.4) metrics = rangeOverviewMetrics(fl, a, b);
    }
    if (brush.ovSnap){
      brush.ovSnap.forEach(function(block){
        block.host.setAttribute("data-ov-scope", metrics ? "sel" : "full");
        Object.keys(block.values).forEach(function(key){
          var card = block.host.querySelector('.card[data-ov="' + key + '"]');
          if (!card) return;
          var valueEl = card.querySelector("[data-ov-value]");
          var subEl = card.querySelector("[data-ov-sub]");
          var patch = metrics ? overviewCardText(key, metrics) : null;
          if (valueEl) valueEl.textContent = patch ? patch.value : block.values[key];
          if (subEl){
            subEl.textContent = (patch && patch.sub !== undefined)
              ? patch.sub : block.subs[key];
          }
        });
      });
    }
    // 架次摘要 chips：全程先全部还原，再只改当前可见架次（横版 / 竖版两套都改，
    // 多架次切换时各自正确）。按 .flight-view[data-flight] 判所属架次，不依赖单个 #id。
    var view = overviewFlightView();
    var activeIndex = view ? view.getAttribute("data-flight") : null;
    brush.ovBadges.forEach(function(item){
      var holder = (activeIndex !== null && item.el.closest)
        ? item.el.closest(".flight-view[data-flight]") : null;
      var inActive = !!(holder &&
        holder.getAttribute("data-flight") === activeIndex);
      var patch = (metrics && inActive) ? overviewBadgeText(item.key, metrics) : null;
      item.el.textContent = (patch === null) ? item.text : patch;
    });
    brush.ovIntegrity.forEach(function(item){
      if (metrics){
        item.el.textContent = "数据完整性（区间）：" + metrics.samples + " 样本 / " +
          metrics.holes + " 空洞 / 最大 " + fmtMetric(metrics.longest, 2) +
          " s（>1 s 中断 " + metrics.interrupts + " 处）";
        item.el.setAttribute("data-ov-scope", "sel");
      } else {
        item.el.textContent = item.text;
        item.el.setAttribute("data-ov-scope", "full");
      }
    });
  }

  // ---------- 保存设置里的选区提示 ----------
  function updateSaveSelectionHint(){
    var host = document.getElementById("save-sel");
    if (!host) return;
    var has = hasSelection();
    var sel = showingSelection();
    host.setAttribute("data-selection", has ? "yes" : "none");
    host.setAttribute("data-scope", sel ? "sel" : "full");
    host.classList.toggle("warn", sel);
    var text = host.querySelector("[data-save-sel-text]");
    var hint = host.querySelector("[data-save-sel-hint]");
    if (text){
      if (!has){
        text.textContent = "当前显示范围：全程（没有选区）：PDF / PNG 都按全程导出";
      } else if (sel){
        text.textContent = "当前显示范围 = 选区 " + fmtClock(brush.sel.t0) + "–" +
          fmtClock(brush.sel.t1) + "（共 " + (brush.sel.t1 - brush.sel.t0).toFixed(1) +
          " s）：PDF 只画该区间";
      } else {
        text.textContent = "当前显示范围 = 全程（已选区间保留、未启用）：PDF / PNG 按全程导出";
      }
    }
    if (hint){
      if (!has){
        hint.textContent = "先在任意图表上拖动框选时间段，再切「显示：选区」即可只导出该区间";
      } else if (sel){
        hint.textContent = "PDF 导出跟随显示范围（浏览器内生成，较慢）· PNG 复盘卡 / PDF 封面始终全程";
      } else {
        hint.textContent = "点「显示：选区」只导出该区间 · PNG 复盘卡 / PDF 封面始终全程";
      }
    }
  }

  // ---------- 拖拽框选 / 双击复位 / 显示范围切换 ----------
  function setBarScope(scope){
    if (scope === "sel" && !hasSelection()) scope = "full";
    // 只切**显示范围**（scope）→ 重画所有图表 + 舵面统计 + 概览卡片 + 导出提示。
    // 选区本身不动：所以先点「全程」、再点「选区」能回到刚才选择的区间。
    brush.scope = scope;
    applyViewRange();
  }
  function resetSelection(){
    if (!hasSelection() && brush.scope === "full") return;
    brush.sel = null;
    brush.scope = "full";
    applyViewRange();
  }
  function commitSelection(entry, px0, px1){
    var panel = entry.panel;
    var range = rangeForPanel(panel) || [panel.t0, panel.t1];
    var left = clampNum(Math.min(px0, px1), panel.x0, panel.x1);
    var right = clampNum(Math.max(px0, px1), panel.x0, panel.x1);
    if (right - left < 2){ return; }
    var t0 = range[0] + (left - panel.x0) / (panel.x1 - panel.x0) * (range[1] - range[0]);
    var t1 = range[0] + (right - panel.x0) / (panel.x1 - panel.x0) * (range[1] - range[0]);
    if (!(t1 - t0 > 0.4)) return;
    brush.sel = {t0: Math.round(t0 * 1000) / 1000, t1: Math.round(t1 * 1000) / 1000};
    // 框选完成 → 自动把显示范围切到「选区」（所有图表 + 概览立即按区间重画）
    brush.scope = "sel";
    applyViewRange();
  }
  function brushLayer(svg){
    var layer = svg.querySelector(".brush-layer");
    if (!layer){
      layer = document.createElementNS(NS, "g");
      layer.setAttribute("class", "brush-layer");
      svg.appendChild(layer);
    }
    return layer;
  }
  function drawBrushRect(drag, left, right, panel){
    var layer = brushLayer(drag.svg);
    layer.innerHTML = '<rect class="brush-rect" x="' + coord1(left) + '" y="' +
      coord1(panel.y0) + '" width="' + coord1(Math.max(right - left, 0.5)) +
      '" height="' + coord1(panel.y1 - panel.y0) + '"/>' +
      '<line class="brush-edge" x1="' + coord1(left) + '" y1="' + coord1(panel.y0) +
      '" x2="' + coord1(left) + '" y2="' + coord1(panel.y1) + '"/>' +
      '<line class="brush-edge" x1="' + coord1(right) + '" y1="' + coord1(panel.y0) +
      '" x2="' + coord1(right) + '" y2="' + coord1(panel.y1) + '"/>';
  }
  function clearBrushRect(svg){
    var layer = svg.querySelector(".brush-layer");
    if (layer && layer.parentNode) layer.parentNode.removeChild(layer);
  }
  function onBrushDown(ev){
    if (ev.button !== undefined && ev.button !== 0) return;
    var entry = brush.entryOf[ev.currentTarget.id];
    if (!entry) return;
    var q = localPoint(ev.currentTarget, ev.clientX, ev.clientY);
    if (!isFinite(q.x)) return;
    brush.dragging = {
      entry: entry, svg: ev.currentTarget, startClientX: ev.clientX,
      startX: clampNum(q.x, entry.panel.x0, entry.panel.x1),
      pointerId: ev.pointerId, moved: false, lastX: q.x
    };
    try { ev.currentTarget.setPointerCapture(ev.pointerId); } catch (err) { /* ignore */ }
  }
  function onBrushMove(ev){
    var drag = brush.dragging;
    if (!drag || drag.svg !== ev.currentTarget) return;
    if (!drag.moved && Math.abs(ev.clientX - drag.startClientX) < BRUSH_MIN_PX) return;
    drag.moved = true;
    drag.svg.classList.add("is-brushing");
    if (typeof hideAll === "function") hideAll();
    var q = localPoint(drag.svg, ev.clientX, ev.clientY);
    if (!isFinite(q.x)) return;
    drag.lastX = q.x;
    var panel = drag.entry.panel;
    var left = clampNum(Math.min(drag.startX, q.x), panel.x0, panel.x1);
    var right = clampNum(Math.max(drag.startX, q.x), panel.x0, panel.x1);
    drawBrushRect(drag, left, right, panel);
  }
  function onBrushUp(ev){
    var drag = brush.dragging;
    if (!drag || drag.svg !== ev.currentTarget) return;
    brush.dragging = null;
    try { drag.svg.releasePointerCapture(drag.pointerId); } catch (err) { /* ignore */ }
    drag.svg.classList.remove("is-brushing");
    clearBrushRect(drag.svg);
    if (!drag.moved) return;
    commitSelection(drag.entry, drag.startX, drag.lastX);
  }
  function bindBrush(){
    var panels = [];
    (DATA.flights || []).forEach(function(fl){
      var list = (fl.panels || []).concat([]);
      var listM = (fl.panels_m || []).concat([]);
      list.forEach(function(panel){ panels.push({panel: panel, flight: fl, mobile: false}); });
      listM.forEach(function(panel){ panels.push({panel: panel, flight: fl, mobile: true}); });
    });
    panels.forEach(function(entry){
      var id = "svg-" + entry.panel.id;
      var svg = document.getElementById(id);
      if (!svg || !svg.querySelector(".js-series")) return;
      entry.svg = svg;
      entry.svgId = id;
      brush.panels.push(entry);
      brush.entryOf[id] = entry;
      snapshotPanel(entry);
      svg.classList.add("is-brushable");
      svg.addEventListener("pointerdown", onBrushDown);
      svg.addEventListener("pointermove", onBrushMove);
      svg.addEventListener("pointerup", onBrushUp);
      svg.addEventListener("pointercancel", onBrushUp);
      svg.addEventListener("dblclick", function(ev){
        ev.preventDefault();
        ev.stopPropagation();
        resetSelection();
      });
    });
    snapshotSurfaceStats();
    snapshotOverview();
    snapshotOverviewBadges();
    var resetBtn = document.getElementById("brush-reset");
    if (resetBtn){
      resetBtn.addEventListener("click", function(ev){
        ev.preventDefault();
        resetSelection();
      });
    }
    qsa("[data-view-scope]").forEach(function(btn){
      btn.addEventListener("click", function(ev){
        ev.preventDefault();
        setBarScope(btn.getAttribute("data-view-scope"));
      });
    });
    updateBrushBar();
  }
  bindBrush();

  // 自动化 / 自检钩子（headless 证据脚本用）
  window.__brushState = function(){
    return {
      selection: brush.sel,
      hasSelection: hasSelection(),
      scope: brush.scope,
      showingSelection: showingSelection(),
      exportRange: currentExportRange(),
      panels: brush.panels.length,
      panelsWithRange: qsa(".chart-svg[data-brush-range]").length,
      pdfMode: pdfModeName(saveProfile(), saveClarity()),
      ranges: qsa(".chart-svg[data-brush-range]").map(function(el){
        return [el.id, el.getAttribute("data-brush-range")];
      }),
      statsScope: qsa(".surface-meta [data-sm-scope]").map(function(el){
        return el.textContent;
      }),
      // 事件时间线状态（CDP 证据脚本用）：显示范围 / 可见事件数 / 是否隐藏。
      strips: qsa(".strip-svg[data-strip]").map(function(el){
        var hidden = el.style.display === "none" ||
          !!(el.parentNode && el.parentNode.style &&
             el.parentNode.style.display === "none");
        return {
          id: el.id,
          flight: el.getAttribute("data-flight"),
          range: el.getAttribute("data-strip-range") || "",
          count: parseInt(el.getAttribute("data-strip-count") || "0", 10) || 0,
          hidden: hidden
        };
      }),
      scopeText: (document.getElementById("brush-scope-state") || {}).textContent || "",
      saveSelText: (document.querySelector("[data-save-sel-text]") || {}).textContent || ""
    };
  };
  window.__overviewState = function(){
    var out = {scope: brush.scope, showing: showingSelection(), cards: {},
      integrity: "", ranges: []};
    var host = document.querySelector(".cards[data-ov-scope]");
    if (host){
      out.ovScope = host.getAttribute("data-ov-scope");
      qsa(".card[data-ov]", host).forEach(function(card){
        var value = card.querySelector("[data-ov-value]");
        out.cards[card.getAttribute("data-ov")] = value ? value.textContent : "";
      });
    }
    var integrity = document.querySelector("[data-ov-integrity]");
    if (integrity) out.integrity = integrity.textContent;
    var view = overviewFlightView();
    out.badges = {};
    if (view){
      qsa("[data-fb]", view).forEach(function(el){
        out.badges[el.getAttribute("data-fb")] = el.textContent;
      });
    }
    var fl = overviewFlight();
    if (fl) out.flight = fl.index;
    if (showingSelection() && fl){
      var a = Math.max(brush.sel.t0, fl.t0), b = Math.min(brush.sel.t1, fl.t1);
      if (b - a > 0.4) out.metrics = rangeOverviewMetrics(fl, a, b);
    }
    return out;
  };
  window.__brushSelect = function(t0, t1){
    brush.sel = {t0: Number(t0), t1: Number(t1)};
    // 与真实拖拽一致：框选后自动切「显示：选区」
    brush.scope = "sel";
    applyViewRange();
    return window.__brushState();
  };
  window.__brushReset = function(){
    brush.sel = null;
    brush.scope = "full";
    applyViewRange();
    return window.__brushState();
  };
  window.__brushStats = function(index){
    var fl = flightByIndex(index === undefined ? null : index) ||
      (DATA.flights || [])[0];
    if (!fl) return null;
    if (!hasSelection()) return {scope: brush.scope, selection: null};
    var a = Math.max(brush.sel.t0, fl.t0), b = Math.min(brush.sel.t1, fl.t1);
    return {scope: brush.scope, a: a, b: b, stats: computeSurfaceStats(fl, a, b)};
  };
  window.__brushScope = function(scope){ setBarScope(scope); return window.__brushState(); };
  document.addEventListener("keydown", function(ev){
    if (ev.key !== "Escape") return;
    if (!hasSelection()) return;
    ev.preventDefault();
    resetSelection();
  });

})();
"""

NOSCRIPT = """<noscript><style>
html,body{height:auto;overflow:auto}
.stage{position:static;display:block}
.app{width:auto;height:auto;transform:none!important}
main{position:static;height:auto!important}
.page{position:relative;inset:auto;display:flex!important;flex-direction:column;
  height:auto;min-height:70vh;border-top:1px solid var(--line);margin-top:8px}
.page-body{min-height:420px}
.pager,.side,.hint,.flights{display:none}
</style><p style="color:var(--muted);font-size:12px;padding:0 22px">
本报告用脚本实现翻页；当前浏览器禁用了脚本，已改为纵向平铺显示全部页面。
</p></noscript>"""

#: 页眉「保存」打开的二级页（模态）：版式 + 清晰度 + 输出类型 + 批注开关。
#: 页数 / 尺寸占位由 :func:`render_report` 按两版实际页数替换；运行中切版式时
#: JS 会就地更新 ``[data-save-pdf-pages]`` / ``[data-save-png-size]`` 文案。
SAVE_MODAL = """<div class="save-modal" id="save-modal" role="dialog" aria-modal="true"
     aria-labelledby="save-title" aria-hidden="true" hidden
     data-profile="@@PROFILE@@" data-clarity="@@CLARITY@@">
  <div class="save-backdrop" data-save-cancel></div>
  <div class="save-dialog" role="document">
    <div class="save-head"><b id="save-title">保存设置</b><span>SAVE / EXPORT</span></div>
    <div class="save-body">
      <div class="save-group">
        <div class="save-label">版式 / LAYOUT</div>
        <label class="save-opt"><input type="radio" name="save-profile" value="desktop"@@PROFILE_DESKTOP_CHECKED@@>
          <span><b>横版 16:9（电脑）</b><i><span data-profile-size="desktop">3200 × 1800</span> · <span data-profile-pages="desktop">@@DESKTOP_PDF_PAGES@@</span> 页 PDF · 屏幕浏览 + 横版导出</i></span></label>
        <label class="save-opt"><input type="radio" name="save-profile" value="mobile"@@PROFILE_MOBILE_CHECKED@@>
          <span><b>竖版 3:4（手机）</b><i><span data-profile-size="mobile">1200 × 1600</span> · <span data-profile-pages="mobile">@@MOBILE_PDF_PAGES@@</span> 页 PDF · 只用于导出（手机竖屏）</i></span></label>
      </div>
      <div class="save-group">
        <div class="save-label">清晰度 / CLARITY</div>
        <label class="save-opt"><input type="radio" name="save-clarity" value="high"@@CLARITY_HIGH_CHECKED@@>
          <span><b>高清（基准 2×）</b><i>3200 × 1800 / 1200 × 1600 · 默认，B 路径更慢但更清晰</i></span></label>
        <label class="save-opt"><input type="radio" name="save-clarity" value="standard"@@CLARITY_STANDARD_CHECKED@@>
          <span><b>标准（1×）</b><i>1600 × 900 / 600 × 800 · 只用于导出，屏幕始终高清</i></span></label>
      </div>
      <div class="save-group">
        <div class="save-label">输出类型 / OUTPUT</div>
        <label class="save-opt"><input type="radio" name="save-kind" value="pdf" checked>
          <span><b>PDF 完整版</b><i><span data-save-pdf-pages>@@PDF_PAGES@@</span> 页 · 档案纸（封面 + @@CONTENT_PAGES@@ 页内容）· 直接下载 PDF 文件（file:// 双击打开时浏览器内生成，http 下用预生成同名 .pdf）</i></span></label>
        <label class="save-opt"><input type="radio" name="save-kind" value="png">
          <span><b>PNG 单张复盘卡</b><i><span data-save-png-size>3200 × 1800</span> · 档案袋风格 · 下载单张 PNG</i></span></label>
      </div>
      <div class="save-group">
        <label class="save-check"><input type="checkbox" id="save-annot" checked>
          <span><b>保留批注</b><i>红色审阅标记 / 手绘双圈 / 打字机短注；关闭后只留曲线、坐标、事件竖线</i></span></label>
      </div>
      <div class="save-group">
        <div class="save-label">选区 / SELECTION</div>
        <div class="save-sel" id="save-sel" data-selection="none">
          <span data-save-sel-text>当前没有选区：PDF / PNG 都按全程导出</span>
          <b data-save-sel-hint>先在任意图表上拖动框选时间段，再导出即可只出该区间</b>
        </div>
      </div>
    </div>
    <div class="save-foot">
      <button type="button" class="save-btn ghost" id="save-cancel">取消</button>
      <button type="button" class="save-btn" id="save-generate">生成</button>
    </div>
  </div>
</div>"""


#: 页眉下面的「框选时间段」工具条（0.5.10 1/2）。
#:
#: * 左侧 = 当前选区读数（``已选 mm:ss–mm:ss``；没有选区时「未选区间」）；
#: * 中间 = **显示范围**切换（全程 / 选区；无选区时「选区」禁用）：这不只是顶部 chips，
#:   而是整份报告的视图范围 —— 所有图表、概览 KPI / 数据完整性、舵面页统计一起切；
#: * 右侧 = 复位按钮（有选区时高亮）+ 当前显示范围文字（只写「全程」/「选区 mm:ss–mm:ss」，
#:   选区是否保留由按钮状态表达，不再加提示后缀）。
#:
#: 交互全部在内联 JS 里：在任意 ``.chart-svg`` 上拖动 > 4 px 进入框选，松手后记录
#: ``brush.sel`` 并自动切到「选区」；切回「全程」时 **选区保留**（再点「选区」回到原区间）；
#: 双击任意图 / 「复位」清空选区并回全程。
BRUSH_BAR = """<div class="brush-bar" id="brush-bar" data-selection="none"
     data-scope="full">
  <span class="brush-sel"><b id="brush-sel-text">未选区间</b></span>
  <span class="brush-scope" role="group" aria-label="显示范围">
    <button type="button" class="brush-btn active" data-view-scope="full"
      aria-pressed="true" title="显示范围 = 全程：所有图表与概览都按整段日志绘制（选区保留，随时可切回）">显示：全程</button>
    <button type="button" class="brush-btn" data-view-scope="sel" aria-pressed="false"
      disabled title="显示范围 = 选区：所有图表与概览都只用框选区间内的数据">显示：选区</button>
  </span>
  <button type="button" class="brush-reset" id="brush-reset" disabled
    title="清除选区并把显示范围恢复到全程（双击任意图表也可以）">复位（双击图表）</button>
  <span class="brush-scope-state" id="brush-scope-state">显示范围：全程</span>
</div>"""


def _profile_meta(profile: PageProfile, payload: Dict[str, Any]) -> Dict[str, Any]:
    """内联给 JS 的档位元数据（尺寸 / 页数 / 清晰度倍率 / 复盘卡尺寸）。"""
    content_pages = int(payload["html"]["page_count"])
    pdf_pages = int(payload["html"]["pdf_page_count"])
    return {
        "key": profile.key,
        "label": profile.label,
        "short": profile.short,
        "width": profile.width,
        "height": profile.height,
        "standardWidth": profile.standard_width,
        "standardHeight": profile.standard_height,
        "designW": profile.design_w,
        "designH": profile.design_h,
        "contentPages": content_pages,
        "pdfPages": pdf_pages,
        "cardW": profile.card_w,
        "cardH": profile.card_h,
        "cardSuffix": "-m" if profile.key == "mobile" else "",
        "captureScaleHigh": round(profile.render_scale(CLARITY_HIGH), 4),
        "captureScaleStandard": round(profile.render_scale(CLARITY_STANDARD), 4),
        "surfaceSplit": list(profile.surface_split),
    }


def _merge_report_data(
    desktop: Dict[str, Any],
    mobile: Dict[str, Any],
    default_key: str,
    theme_obj: Theme,
    stem: str,
    clarity: str = CLARITY_HIGH,
) -> Dict[str, Any]:
    """把两版 payload 合成一份内联数据（series / times 只存一份，panels 各存一套）。"""
    flights: List[Dict[str, Any]] = []
    for d_flight, m_flight in zip(desktop["raw_flights"], mobile["raw_flights"]):
        surface = d_flight.get("surface")
        surface_meta = None
        if surface:
            surface_meta = {
                "window": surface.get("window"),
                "windowT0": surface.get("window_t0"),
                "windowT1": surface.get("window_t1"),
                "rows": surface.get("rows"),
                "stats": surface.get("stats"),
                "axes": [
                    {
                        "id": axis_id,
                        "label": label,
                        "surf": axis_id.upper() + "_SURF",
                        "cmd": axis_id.upper() + "_CMD",
                        "color": COLORS[color_key],
                    }
                    for axis_id, label, _surf, _stick, color_key in SURFACE_AXES
                ],
            }
        flights.append(
            {
                "index": d_flight["index"],
                "title": d_flight["title"],
                "player": d_flight.get("player"),
                "t0": d_flight["t0"],
                "t1": d_flight["t1"],
                "times": d_flight["times"],
                "series": d_flight["series"],
                "panels": d_flight["panels"],
                "panels_m": m_flight["panels"],
                "surface": surface_meta,
                # 显示范围 = 选区时，概览「事件数 / 数据中断」按区间过滤要用到事件时间
                "events": d_flight["events"],
                "gap_events": d_flight["gap_events"],
            }
        )
    overview = desktop["overview"]
    if overview is not None:
        overview = dict(overview)
        overview["panels_m"] = (mobile["overview"] or {}).get("panels") or []
    profiles = {
        "desktop": _profile_meta(PROFILES["desktop"], desktop),
        "mobile": _profile_meta(PROFILES["mobile"], mobile),
    }
    return {
        "title": desktop["title"],
        "file": desktop["file"],
        "overview": overview,
        "flights": flights,
        "players": desktop.get("players") or [],
        "debrief": {
            "prefix": "debrief-%s-" % stem,
            "suffix": {"desktop": "", "mobile": "-m"},
        },
        "limits": desktop.get("limits"),
        "profiles": profiles,
        "defaultProfile": default_key,
        "clarity": normalize_clarity(clarity),
        "clarityKeys": list(CLARITY_KEYS),
        "theme": {
            "key": theme_obj.key,
            "label": theme_obj.label,
            "crosshair": COLORS["crosshair"],
            "crosshairStroke": COLORS["crosshair_stroke"],
        },
        # 框选重绘用的主题色（x 轴网格 / 刻度字 / 图框 / ES 高亮两层的颜色与线宽）
        "colors": {
            "grid": COLORS["grid"],
            "gridZero": COLORS.get("grid_zero", COLORS["grid"]),
            "axis": COLORS["axis"],
            "border": COLORS["border"],
        },
        "esStyle": {
            "screen": ES_HIGHLIGHT_COLOR,
            "print": ES_HIGHLIGHT_PRINT_COLOR,
            "width": ES_HIGHLIGHT_WIDTH,
            "printWidth": ES_HIGHLIGHT_PRINT_WIDTH,
            "opacity": ES_HIGHLIGHT_OPACITY,
            "dotR": ES_HIGHLIGHT_DOT_R,
        },
        # 事件时间线按显示范围重画：事件配色（与 Python EVENT_COLORS 同源）+ 文案/排布口径。
        "eventColors": dict(EVENT_COLORS),
        "strip": {
            "killTargetMax": STRIP_KILL_TARGET_MAX,
            "rowGap": STRIP_ROW_GAP,
        },
        "envelope": {"trigger": ENVELOPE_TRIGGER},
    }


def render_report(
    model: LogModel,
    title: Optional[str] = None,
    theme: Optional[str] = None,
    limits: Optional[SpeedLimits] = None,
    profile: Optional[str] = None,
    clarity: Optional[str] = None,
) -> str:
    """把模型渲染成完整 HTML 字符串（翻页式、单文件自包含）。

    ``theme`` 取 :data:`THEMES` 里的键（``blueprint`` / ``glass`` / ``manual`` /
    ``tactical`` / ``clean`` / ``mfd``）；省略时用 :data:`DEFAULT_THEME`
    （= ``blueprint`` A 工程蓝图）。

    ``limits`` 是预先读好的限速表（:func:`load_speed_limits`）；省略时跳过
    限速批注（不影响其它批注）。

    ``profile`` 是**默认导出档位**（``desktop`` 横版 / ``mobile`` 竖版）：屏幕始终
    显示横版；它决定 ``<body data-export-profile>`` 初值（A 预生成 PDF 用哪一版）
    和保存设置里的默认选项。HTML 里两版页面都在（竖版默认隐藏），保存设置可以在
    运行时切换版式 / 清晰度做 B/PNG 导出。

    ``clarity`` 是**默认导出清晰度**（``high`` 高清 = 基准 2× / ``standard`` 标准 = 1×）：
    只决定 A 预生成打印时的页面物理尺寸与保存设置的初始选项；屏幕始终高清。
    """
    theme_obj = _apply_theme(get_theme(theme))
    default_profile = get_profile(profile)
    default_clarity = normalize_clarity(clarity)
    desktop = _build_payload(model, limits, PROFILES["desktop"])
    mobile = _build_payload(model, limits, PROFILES["mobile"])
    # 屏幕 / 页眉 / 保存设置默认值按「默认导出档位」来；页面本身两版都渲染好了。
    _apply_profile(PROFILES["desktop"])
    page_title = title or desktop["title"]
    desktop_count = int(desktop["html"]["page_count"])
    mobile_count = int(mobile["html"]["page_count"])
    desktop_pdf = int(desktop["html"]["pdf_page_count"])
    mobile_pdf = int(mobile["html"]["pdf_page_count"])
    pages_html = "\n".join(desktop["html"]["pages"])
    mobile_pages_html = "\n".join(mobile["html"]["pages"])

    meta = model.meta or {}
    replay = meta.get("replay") or {}
    meta_bits = ["文件 <code>%s</code>" % _html_escape(desktop["file"])]
    if replay:
        header = replay.get("header") or {}
        if header.get("title"):
            meta_bits.append("场景 %s" % _html_escape(header["title"]))
        meta_bits.append("玩家 %s" % _html_escape(replay.get("selected_players") or "—"))
        if header.get("file_version"):
            meta_bits.append("ACMI %s" % _html_escape(header["file_version"]))
        meta_bits.append("导出器 %s" % _html_escape(header.get("exporter") or "wrpl-acmi"))
    else:
        meta_bits.append("机型 %s" % _html_escape(meta.get("vehicle") or "未知"))
        meta_bits.append("WtHud %s" % _html_escape(meta.get("app") or "未知"))
        meta_bits.append(
            "schema %s"
            % _html_escape(meta.get("schema") if meta.get("schema") is not None else "?")
        )
    meta_bits.append("采样 %s" % _html_escape(meta.get("rate") or "?"))
    meta_bits.append("生成于 %s" % _html_escape(model.summary.get("generated_utc", "")))
    for item in desktop.get("vne") or []:
        meta_bits.append(
            "限速 %s %s km/h"
            % (_html_escape(item["vehicle"]), _html_escape(_fmt_number(item["vne"], 0)))
        )
    subline = " · ".join(meta_bits)
    replay_banner = ""
    if replay:
        replay_banner = (
            '<div class="subline replay-banner">'
            "<b>回放估算数据</b>（IAS = EAS 近似，非座舱遥测）"
            " · 姿态 / 过载 / AOA 由回放位置反演估算，速度与高度为估算值，"
            "仅供参考，不等同于游戏内遥测。</div>"
        )

    pager = (
        '<nav class="pager" aria-label="翻页">'
        '<button type="button" class="pbtn" data-nav="prev" id="nav-prev"'
        ' aria-label="上一页" disabled>&#8249; 上一页</button>'
        '<span class="page-label" id="page-label">第 1 / %d 页</span>'
        '<span class="dots" id="dots"></span>'
        '<button type="button" class="pbtn" data-nav="next" id="nav-next"'
        ' aria-label="下一页">下一页 &#8250;</button>'
        '<span class="hint">&#8592; &#8594; / PageUp PageDown 翻页 · 鼠标悬停看数值</span>'
        "</nav>" % desktop_count
    )
    save_button = (
        '<button type="button" class="header-save" id="btn-save"'
        ' title="导出 PDF 完整版 / PNG 复盘卡（横版 / 竖版）">保存</button>'
    )
    debrief_host = (desktop["html"].get("debrief") or "") + (
        mobile["html"].get("debrief") or ""
    )
    cover_html = desktop["html"].get("cover") or ""
    mobile_cover_html = mobile["html"].get("cover") or ""
    stem = os.path.splitext(os.path.basename(model.path))[0]

    data_json = json.dumps(
        _merge_report_data(
            desktop, mobile, default_profile.key, theme_obj, stem, default_clarity
        ),
        ensure_ascii=False,
        allow_nan=False,
        separators=(",", ":"),
    )
    # 避免数据里出现 </script> 提前闭合
    data_json = data_json.replace("</", "<\\/")

    # 保存设置页的页数 / 尺寸文案按两版实际页数动态生成。
    save_modal = (
        SAVE_MODAL.replace("@@PROFILE@@", default_profile.key)
        .replace("@@CLARITY@@", default_clarity)
        .replace(
            "@@PDF_PAGES@@",
            str(desktop_pdf if default_profile.key == "desktop" else mobile_pdf),
        )
        .replace(
            "@@CONTENT_PAGES@@",
            str(desktop_count if default_profile.key == "desktop" else mobile_count),
        )
        .replace("@@DESKTOP_PDF_PAGES@@", str(desktop_pdf))
        .replace("@@DESKTOP_CONTENT_PAGES@@", str(desktop_count))
        .replace("@@MOBILE_PDF_PAGES@@", str(mobile_pdf))
        .replace("@@MOBILE_CONTENT_PAGES@@", str(mobile_count))
        .replace(
            "@@PROFILE_DESKTOP_CHECKED@@",
            " checked" if default_profile.key == "desktop" else "",
        )
        .replace(
            "@@PROFILE_MOBILE_CHECKED@@",
            " checked" if default_profile.key == "mobile" else "",
        )
        .replace(
            "@@CLARITY_HIGH_CHECKED@@",
            " checked" if default_clarity == CLARITY_HIGH else "",
        )
        .replace(
            "@@CLARITY_STANDARD_CHECKED@@",
            " checked" if default_clarity == CLARITY_STANDARD else "",
        )
    )
    stage_css = _profile_css()
    print_css = _print_page_css()

    return (
        "<!DOCTYPE html>\n"
        '<html lang="zh-CN" data-theme="%s" data-default-profile="%s">\n<head>\n'
        '<meta charset="utf-8">\n'
        '<meta name="viewport" content="width=device-width, initial-scale=1">\n'
        "<title>%s</title>\n<style>%s\n%s\n%s</style>\n</head>\n<body"
        ' data-export-profile="%s" data-clarity="%s">\n'
        '<div class="stage" id="stage">\n'
        '<div class="app" id="app">\n'
        "<header>\n"
        '<div class="hrow"><h1>%s</h1>%s%s</div>\n'
        "%s"
        "%s"
        '<div class="subline">%s</div>\n'
        "%s"
        "</header>\n"
        "%s\n"
        '<main id="pages" class="pages-desktop" data-profile="desktop"'
        ' data-pdf-pages="%d" data-content-pages="%d">\n%s\n%s\n'
        '<button type="button" class="side prev" data-nav="prev" aria-label="上一页" disabled>'
        "&#8249;</button>"
        '<button type="button" class="side next" data-nav="next" aria-label="下一页">'
        "&#8250;</button>\n"
        "</main>\n"
        '<main id="pages-mobile" class="pages-mobile" data-profile="mobile"'
        ' data-pdf-pages="%d" data-content-pages="%d" aria-hidden="true">\n%s\n%s\n'
        "</main>\n"
        "%s\n"
        "</div>\n"
        "</div>\n"
        "%s\n"
        '<div id="tip" class="tip"></div>\n'
        "%s\n"
        "<script>window.__FLIGHTLOG__=%s;</script>\n"
        "<script>%s</script>\n"
        "</body>\n</html>\n"
        % (
            theme_obj.key,
            default_profile.key,
            _html_escape(page_title),
            _css(theme_obj),
            stage_css,
            print_css,
            default_profile.key,
            default_clarity,
            "回放分析" if replay else "飞行日志分析",
            desktop["html"]["flight_selector"],
            save_button,
            desktop["html"].get("player_switch") or "",
            replay_banner,
            subline,
            BRUSH_BAR,
            NOSCRIPT,
            desktop_pdf,
            desktop_count,
            cover_html,
            pages_html,
            mobile_pdf,
            mobile_count,
            mobile_cover_html,
            mobile_pages_html,
            pager,
            debrief_host,
            save_modal,
            data_json,
            JS,
        )
    )


# ---------------------------------------------------------------------------
# PDF 导出：方案 A（本机 Chrome/Edge headless 预生成）
# ---------------------------------------------------------------------------


def _env_flag(name: str) -> bool:
    value = str(os.environ.get(name, "") or "").strip().lower()
    return value in ("1", "true", "yes", "on")


def pdf_disabled() -> bool:
    """``FLIGHTLOG_NO_PDF=1``：完全跳过 PDF 预生成（selftest / 只要 HTML 的场景）。"""
    return _env_flag(PDF_DISABLE_ENV)


def _registry_browser_paths() -> List[str]:
    """注册表 ``App Paths`` 里的 Chrome / Edge 完整路径（Windows；失败静默）。"""
    paths: List[str] = []
    try:
        import winreg  # type: ignore
    except Exception:
        return paths
    subkeys = (
        r"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe",
        r"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
        r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe",
        r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
    )
    for hive in (winreg.HKEY_CURRENT_USER, winreg.HKEY_LOCAL_MACHINE):
        for subkey in subkeys:
            try:
                with winreg.OpenKey(hive, subkey) as key:
                    value = str(winreg.QueryValueEx(key, "")[0] or "").strip()
            except OSError:
                continue
            except Exception:
                continue
            if value:
                paths.append(value.strip('"'))
    return paths


def _browser_path_candidates() -> List[str]:
    """按优先级列出浏览器候选：环境变量 → 常见安装路径 → PATH → 注册表。"""
    candidates: List[str] = []
    explicit = str(os.environ.get(PDF_BROWSER_ENV, "") or "").strip()
    if explicit:
        candidates.append(explicit)
    for template, _engine in PDF_BROWSER_CANDIDATES:
        expanded = os.path.expandvars(template)
        if "%" in expanded:  # 非 Windows / 变量不存在
            continue
        candidates.append(expanded)
    for name in (
        "chrome", "chrome.exe", "msedge", "msedge.exe",
        "google-chrome", "chromium", "chromium-browser", "microsoft-edge",
    ):
        found = shutil.which(name)
        if found:
            candidates.append(found)
    candidates.extend(_registry_browser_paths())
    seen = set()
    ordered: List[str] = []
    for path in candidates:
        key = os.path.normcase(os.path.abspath(path)) if path else ""
        if not key or key in seen:
            continue
        seen.add(key)
        ordered.append(path)
    return ordered


def find_pdf_browser(explicit: Optional[str] = None) -> Optional[str]:
    """找本机可用的 Chrome/Edge；``explicit`` 给定时只用它（便于测试）。

    常见路径优先（Chrome 在 Edge 前：实测 headless 打印 Chrome ~3 s、Edge 冷启动
    可到 8~15 s），其次是 PATH 上的 ``chrome`` / ``msedge``，最后查注册表 App Paths。
    """
    if explicit:
        return os.path.abspath(explicit) if os.path.isfile(explicit) else None
    for path in _browser_path_candidates():
        try:
            if path and os.path.isfile(path) and os.path.getsize(path) > 0:
                return os.path.abspath(path)
        except OSError:
            continue
    return None


def pdf_print_command(
    browser: str,
    html_path: str,
    pdf_path: str,
    profile_dir: Optional[str] = None,
) -> List[str]:
    """拼 headless 打印命令（独立函数便于 selftest 断言参数顺序 / 形状）。"""
    command = [str(browser)]
    command.extend(PDF_PRINT_FLAGS)
    if profile_dir:
        command.append("--user-data-dir=%s" % profile_dir)
    command.append("--print-to-pdf=%s" % os.path.abspath(pdf_path))
    command.append(Path(os.path.abspath(html_path)).as_uri())
    return command


def generate_pdf(
    html_path: str,
    pdf_path: Optional[str] = None,
    browser: Optional[str] = None,
    timeout: float = PDF_PRINT_TIMEOUT_S,
) -> Dict[str, Any]:
    """用本机 Chrome/Edge headless 把 HTML 打印成 PDF（方案 A）。

    返回 ``{"ok": bool, "browser": ..., "pdf": ..., "error": ..., "command": [...]}``。
    页尺寸由打印 CSS ``@page{size:1600px 1000px}`` 决定；``--no-pdf-header-footer``
    去掉浏览器自带的页眉页脚。用临时 ``--user-data-dir`` 避免和用户正在运行的
    Chrome 抢 Profile。
    """
    source = os.path.abspath(html_path)
    target = os.path.abspath(pdf_path) if pdf_path else os.path.splitext(source)[0] + ".pdf"
    info: Dict[str, Any] = {
        "ok": False,
        "browser": None,
        "pdf": target,
        "error": "",
        "command": [],
    }
    if not os.path.isfile(source):
        info["error"] = "html-missing"
        return info
    chosen = find_pdf_browser(browser)
    if not chosen:
        info["error"] = "no-browser"
        return info
    info["browser"] = chosen
    try:
        with tempfile.TemporaryDirectory(prefix="flightlog-pdf-") as profile_dir:
            command = pdf_print_command(chosen, source, target, profile_dir)
            info["command"] = command
            try:
                os.remove(target)
            except OSError:
                pass
            try:
                subprocess.run(
                    command,
                    stdout=subprocess.DEVNULL,
                    stderr=subprocess.DEVNULL,
                    timeout=timeout,
                    check=False,
                )
            except subprocess.TimeoutExpired:
                info["error"] = "timeout"
                return info
            except OSError as exc:
                info["error"] = "spawn-failed: %s" % exc
                return info
    except OSError as exc:  # 临时目录建不出来
        info["error"] = "tempdir-failed: %s" % exc
        return info
    # Chrome 偶发在进程返回后才 flush 落盘：最多再等 5 s
    for _ in range(50):
        if os.path.isfile(target) and os.path.getsize(target) > 1024:
            break
        time.sleep(0.1)
    ok = os.path.isfile(target) and os.path.getsize(target) > 1024
    if ok:
        try:
            with open(target, "rb") as handle:
                ok = handle.read(5) == b"%PDF-"
        except OSError:
            ok = False
    info["ok"] = ok
    if ok:
        info["bytes"] = os.path.getsize(target)
    elif not info["error"]:
        info["error"] = "bad-pdf"
    return info


def inject_pdf_data_attr(html_text: str, pdf_name: str) -> str:
    """把预生成 PDF 的相对文件名写进 ``<body data-pdf="...">``。

    只改 **document body 标签**（用 ``<body...>`` 的第一个匹配），不能误改
    JS 注释 / 字符串里出现的 ``<body data-pdf="...">`` 文本。
    """
    if not pdf_name:
        return html_text
    escaped = html.escape(pdf_name, quote=True)
    match = re.search(r"<body(?P<attrs>[^>]*)>", html_text)
    if not match:
        return html_text
    attrs = match.group("attrs") or ""
    if re.search(r"\bdata-pdf\s*=", attrs):
        new_attrs = re.sub(
            r'\bdata-pdf\s*=\s*"[^"]*"', 'data-pdf="%s"' % escaped, attrs, count=1
        )
    else:
        new_attrs = attrs + ' data-pdf="%s"' % escaped
    return html_text[: match.start()] + "<body%s>" % new_attrs + html_text[match.end():]


def _pdf_vendor_libs() -> Optional[Tuple[str, str]]:
    """解码/校验内联 PDF 库（jsPDF UMD + html2canvas），失败返回 ``None``。"""
    if _PDF_VENDOR is None:
        return None
    try:
        jspdf = base64.b64decode(_PDF_VENDOR.JSPDF_B64)
        html2canvas = base64.b64decode(_PDF_VENDOR.HTML2CANVAS_B64)
    except Exception:
        return None
    expected = (
        (jspdf, _PDF_VENDOR.JSPDF_BYTES, _PDF_VENDOR.JSPDF_SHA256),
        (html2canvas, _PDF_VENDOR.HTML2CANVAS_BYTES, _PDF_VENDOR.HTML2CANVAS_SHA256),
    )
    for payload, size, digest in expected:
        if len(payload) != int(size):
            return None
        if hashlib.sha256(payload).hexdigest() != digest:
            return None
    try:
        return jspdf.decode("utf-8"), html2canvas.decode("utf-8")
    except UnicodeDecodeError:
        return None


def pdf_vendor_ready() -> bool:
    """方案 B 的内联库是否可用（解码 + 长度 + sha256 校验通过）。"""
    return _pdf_vendor_libs() is not None


def pdf_fallback_script() -> str:
    """方案 B 的内联 ``<script>`` 块（jsPDF + html2canvas，离线、无外链）。"""
    libs = _pdf_vendor_libs()
    if libs is None:
        return ""
    jspdf, html2canvas = libs

    def safe(js: str) -> str:
        return js.replace("</script", "<\\/script")

    version = getattr(_PDF_VENDOR, "JSPDF_VERSION", "")
    h2c_version = getattr(_PDF_VENDOR, "HTML2CANVAS_VERSION", "")
    return (
        '<script data-pdf-vendor="jspdf" data-pdf-vendor-version="%s">%s</script>\n'
        '<script data-pdf-vendor="html2canvas" data-pdf-vendor-version="%s">%s</script>\n'
        % (html.escape(str(version)), safe(jspdf),
           html.escape(str(h2c_version)), safe(html2canvas))
    )


def inject_pdf_fallback(html_text: str) -> str:
    """方案 B：把内联 jsPDF/html2canvas 注入 HTML（同时打 ``data-pdf-fallback`` 标记）。

    ``write_report`` 对每份报告都调用（不再只在预生成失败时）：``file://`` 下
    Chromium 拦 ``<a download>``，只有浏览器内逐页渲染才能真下载 PDF。
    """
    block = pdf_fallback_script()
    if not block:
        return html_text
    marker = "<script>window.__FLIGHTLOG__="
    body_marked = html_text
    # body 开标签现在带 data-export-profile / data-clarity / data-pdf 等属性，
    # 不能再用 replace("<body>")（会匹配不到）。
    body_match = re.search(r"<body(?P<attrs>[^>]*)>", body_marked)
    if body_match and "data-pdf-fallback=" not in (body_match.group("attrs") or ""):
        body_marked = (
            body_marked[: body_match.start()]
            + '<body%s data-pdf-fallback="inline">' % (body_match.group("attrs") or "")
            + body_marked[body_match.end():]
        )
    index = body_marked.find(marker)
    if index < 0:
        return body_marked
    return body_marked[:index] + block + body_marked[index:]


def _pdf_enabled(pdf: Optional[bool]) -> bool:
    """``pdf=None`` 自动（受 FLIGHTLOG_NO_PDF 控制），``True`` 强制、``False`` 关闭。"""
    if pdf is False:
        return False
    if pdf is None and pdf_disabled():
        return False
    return True


def _favicon_data_uri() -> str:
    """FlightLog icon as an inline data URI for the report browser tab (best effort)."""
    try:
        here = os.path.dirname(os.path.abspath(__file__))
        for rel in (os.path.join("assets", "flightlog-favicon.png"),
                    os.path.join("flightlog", "assets", "flightlog-favicon.png")):
            path = os.path.join(here, rel)
            if os.path.isfile(path):
                with open(path, "rb") as fh:
                    return "data:image/png;base64," + base64.b64encode(fh.read()).decode("ascii")
    except Exception:
        pass
    return ""


def inject_favicon(html_text: str) -> str:
    uri = _favicon_data_uri()
    if not uri:
        return html_text
    link = '<link rel="icon" type="image/png" href="%s">\n' % uri
    return html_text.replace('<meta charset="utf-8">', '<meta charset="utf-8">\n' + link, 1)


def write_report(
    model: LogModel,
    out_path: str,
    title: Optional[str] = None,
    theme: Optional[str] = None,
    limits: Optional[SpeedLimits] = None,
    pdf: Optional[bool] = None,
    status: Optional[Dict[str, Any]] = None,
    profile: Optional[str] = None,
    clarity: Optional[str] = None,
) -> str:
    """渲染并写盘（UTF-8，自动建目录），返回绝对路径。

    方案 B（内联 jsPDF + html2canvas）**始终**注入报告：Chromium 在 ``file://``
    页面里会拦截 ``<a download>``，只有浏览器内逐页渲染才能真下载 PDF。``pdf``
    只控制「要不要再预生成方案 A 的 PDF」：

    * ``None``（默认）= 自动：先试方案 A（本机 Edge/Chrome headless 预生成同名
      ``.pdf``，成功则写 ``<body data-pdf="...">``，http 场景直接下载）；找不到
      浏览器 / 失败不影响报告——file:// 下按钮照样在浏览器内生成；
    * ``True`` = 强制尝试方案 A（失败仍退 B）；
    * ``False`` = 跳过方案 A（selftest / 调试用），B 的库仍然内联。

    ``profile`` / ``clarity`` 是 A 预生成 PDF 用的默认档位与清晰度（横版高清 /
    竖版高清 / 标准减半），同时写进保存设置默认选项；HTML 里两版页面始终都在。

    ``status`` 非空时填入本次的报告状态（html / pdf / mode / browser / error /
    profile / clarity），供 ``launch.py`` / ``__main__.py`` 打印导出方式。
    """
    out_path = os.path.abspath(out_path)
    directory = os.path.dirname(out_path)
    if directory:
        os.makedirs(directory, exist_ok=True)
    active_profile = get_profile(profile)
    active_clarity = normalize_clarity(clarity)
    content = render_report(
        model, title=title, theme=theme, limits=limits,
        profile=active_profile.key, clarity=active_clarity,
    )
    # 始终内联方案 B：file:// 双击打开时也能真下载 report.pdf（不再只在 A 失败时注入）
    content = inject_pdf_fallback(content)
    content = inject_favicon(content)
    with open(out_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(content)

    info: Dict[str, Any] = {
        "html": out_path,
        "pdf": None,
        "mode": "html-only",
        "browser": None,
        "error": None,
        "profile": active_profile.key,
        "clarity": active_clarity,
    }
    if _pdf_enabled(pdf):
        pdf_path = os.path.splitext(out_path)[0] + ".pdf"
        browser = find_pdf_browser()
        result = generate_pdf(out_path, pdf_path, browser=browser)
        info["browser"] = result.get("browser")
        if result.get("ok"):
            info["pdf"] = pdf_path
            info["mode"] = "prebuilt"
            content = inject_pdf_data_attr(content, os.path.basename(pdf_path))
            with open(out_path, "w", encoding="utf-8", newline="\n") as handle:
                handle.write(content)
        else:
            # 预生成失败不影响 file:// 下载：vendor 已在页面里，按钮走浏览器内生成。
            info["error"] = result.get("error")
            info["mode"] = "inline" if pdf_vendor_ready() else "print"
    if status is not None:
        status.clear()
        status.update(info)
    return out_path
