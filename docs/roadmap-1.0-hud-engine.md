# WtHud 1.0：自定义 HUD 引擎路线图

## 1. 1.0 的目标

把 WtHud 从：

```text
一套可配置的 HUD
```

升级为：

```text
数据驱动的 HUD 引擎
```

1.0 不是“再加更多自定义模块”，而是完成下面这条链路：

```text
数据
→ 功能系统
→ 语义绘制单元
→ 表现层
→ 绘制层
```

并保证：

- 内置 HUD 全部走同一条链路
- 用户可以组合、替换和扩展功能显示
- 旧布局/旧配置可以迁移
- 行为、性能和视觉可回归测试
- 自定义层不包含敌方位置显示

## 2. 1.0 包含什么

### 引擎核心

- `HudUnit` 语义单元
- `HudFeature` 功能系统接口
- `HudPresentationLayer` 表现层
- `HudDraw` 通用绘制 API
- `HudBind` 数据到几何的绑定
- `HudAnimate` 时间动画
- `HudTransition` 状态过渡
- 功能注册表
- 单元查询与调试接口

### 内置功能迁移

- 编队
- 告警
- 导航
- 数据链
- 起落架/襟翼/减速板状态
- 数据块
- 姿态/速度/高度/航向等基础仪表

### 编辑器

- 功能单元树
- 单元属性检查器
- 数据绑定编辑
- 样式和动画配置
- 实机数据 / 回放数据预览
- 布局与功能配置分离
- 配置校验和迁移提示

### 配置

- `hud-layout.json`：视觉布局
- `hud-features.json`：功能单元组合
- `hud-color.json`：颜色
- `hud-text.json`：文本
- 独立 schema 版本与迁移器

### 1.0 不包含

- 任意 C# 脚本
- 不受信任的第三方插件
- 在线 HUD 商店
- 通用游戏 UI 框架
- 敌方位置/目标锁定/ESP
- 修改游戏内逻辑或自动化

## 3. 目标架构

```text
┌──────────────────────────────────────┐
│ Telemetry / Map / DataLink           │
│ 只提供原始数据                       │
└──────────────────┬───────────────────┘
                   ↓
┌──────────────────────────────────────┐
│ Feature Systems                      │
│ Formation / Warnings / Navigation    │
│ DataLink / Status / Attitude         │
│ 只产出 HudUnit，不产生像素           │
└──────────────────┬───────────────────┘
                   ↓
┌──────────────────────────────────────┐
│ HudPresentationLayer                 │
│ LayoutResolver                       │
│ StyleResolver                        │
│ AnimationResolver                    │
│ TransitionResolver                   │
│ AimResolver                          │
└──────────────────┬───────────────────┘
                   ↓
┌──────────────────────────────────────┐
│ HudDraw                              │
│ Tape / Ladder / Gauge / Bracket      │
│ Bar / Scale / Pointer / Text         │
└──────────────────┬───────────────────┘
                   ↓
┌──────────────────────────────────────┐
│ HudPrim → Direct2D                   │
└──────────────────────────────────────┘
```

## 4. 核心契约

### 4.1 HudUnit

```csharp
HudUnit
{
    Id;
    Source;        // formation / warnings / navigation
    Role;          // marker / guidance / readout
    Primitive;     // tape / ladder / gauge / bracket / text
    Data;          // 语义数据，不是像素
    Placement;     // topTape / center / bottom / custom
    StyleId;
    AnimationId;
    Visible;
}
```

要求：

- 单元 ID 稳定
- Data 只含语义字段
- 不携带像素坐标
- 不携带敌方位置
- 可被编辑器序列化

### 4.2 HudFeature

```csharp
interface IHudFeature
{
    string Id { get; }
    void Collect(HudFeatureContext ctx, HudUnitList output);
}
```

功能系统只负责：

- 读取数据
- 判定状态
- 产出单元

不负责：

- 像素坐标
- 颜色
- 字体
- 动画
- 布局

### 4.3 HudDraw

```csharp
HudDraw.Tape(prims, tapeSpec);
HudDraw.Ladder(prims, ladderSpec);
HudDraw.Gauge(prims, gaugeSpec);
HudDraw.Bracket(prims, bracketSpec);
HudDraw.Bar(prims, barSpec);
HudDraw.Scale(prims, scaleSpec);
```

`Tape` 至少支持：

```text
orientation = vertical / horizontal
value / min / max
major / minor tick
labels
pointer
span
center / wrap
fade / clipping
```

### 4.4 HudBind / HudAnimate / HudTransition

```text
HudBind       数据 → 分数 → 像素偏移
HudAnimate    时间/条件 → 属性
HudTransition 状态 → 插值
```

不要合并成一个万能动画接口。

## 5. 配置模型

### 5.1 文件拆分

```text
hud-layout.json    布局、锚点、层级
hud-features.json  功能单元组合
hud-color.json     主题色
hud-text.json      文本覆盖
```

### 5.2 版本

```json
{
  "schemaVersion": 3
}
```

迁移规则：

```text
旧 layout module → 内置 feature adapter
不认识的字段保留或警告
迁移失败不覆盖原文件
```

### 5.3 用户自定义功能

1.0 先支持声明式组合：

```json
{
  "id": "myFormationStrip",
  "source": "formation",
  "units": [
    { "role": "marker", "primitive": "bracket", "placement": "topTape" },
    { "role": "readout", "primitive": "box", "placement": "bottom" }
  ]
}
```

不执行任意代码。

## 6. 里程碑

### M1：基础层（0.8）

目标：

- `HudDraw` 最小 API
- `HudUnit` / `HudFeatureContext`
- `HudPresentationLayer` 骨架
- 旧模块 adapter
- golden image 测试框架

退出条件：

- 旧布局渲染结果与 0.7.4 一致
- 编队辅助可以通过新链路输出并绘制
- 性能不低于 0.7.4

### M2：功能系统（0.9）

目标：

- 编队完整迁移
- 告警迁移
- 导航迁移
- 功能注册表
- `hud-features.json`
- 编辑器可查看功能单元

退出条件：

- 至少 3 个内置功能走新链路
- 旧配置自动迁移
- 瞄准模式行为一致
- 无回归失败

### M3：引擎化编辑器（0.9.x）

目标：

- 单元树
- 属性检查器
- 数据绑定编辑
- 样式/动画/条件编辑
- 回放预览
- 校验和错误定位

退出条件：

- 用户不写代码即可做出一个自定义功能组合
- 配置错误有明确位置和原因
- 预览与实机一致

### M4：1.0 稳定化

目标：

- API 冻结
- 文档
- 迁移工具
- 性能测试
- 视觉回归
- 发布包与升级路径

退出条件：

```text
旧配置可迁移
新配置可导出/导入
核心功能全部走引擎
无已知阻断问题
性能目标达标
```

## 7. 1.0 验收标准

### 功能

- [ ] 编队、告警、导航、状态、基础仪表全部通过 HudUnit 输出
- [ ] 内置功能不再在 HudGeometry 中直接绘制
- [ ] 瞄准模式由表现层统一处理
- [ ] 用户可以声明式组合一个新功能显示

### 兼容

- [ ] 0.7.x 的 layout/color/text 可迁移
- [ ] 旧 bundle 可导入
- [ ] 不认识的字段不会导致崩溃
- [ ] 迁移失败不破坏原配置

### 质量

- [ ] golden image 覆盖主要布局
- [ ] 功能单元快照测试
- [ ] schema 迁移测试
- [ ] 4K/1080p/多 DPI 测试
- [ ] 60 FPS 下无显著 CPU 回退
- [ ] 单元构建 p95 低于 2 ms（以 0.7.4 基线校准）

### 安全边界

- [ ] 自定义层不暴露敌方位置
- [ ] 表达式不能读取敌方坐标
- [ ] HudUnit 协议不携带敌方位置
- [ ] 插件（如果以后有）不能绕过该边界

## 8. 风险与对策

| 风险 | 对策 |
|---|---|
| HudGeometry 过大，迁移失控 | 采用绞杀者模式，一次迁一个功能 |
| 视觉回归 | golden image + 旧布局对照 |
| 配置不兼容 | schema 版本 + 迁移器 + 原文件备份 |
| 性能回退 | 单元复用、避免每帧分配、基准测试 |
| 编辑器变复杂 | 先做只读检查器，再做编辑 |
| 功能系统过度抽象 | 编队作为第一个真实试点，不先做通用框架 |
| 插件安全 | 1.0 不开放插件，只做声明式功能 |

## 9. 第一批任务

1. 定义 `HudUnit` / `HudFeature` / `HudPresentationLayer` 接口
2. 实现 `HudDraw.Tape(orientation)` 并迁移速度带/高度带
3. 建立 golden image 测试
4. 定义旧 layout module 到 unit 的 adapter
5. 编队辅助输出 `formation.markers/guidance/readout`
6. 表现层绘制编队单元
7. 编队配置迁移
8. 编辑器显示功能单元树
9. 加入 `hud-features.json` schema
10. 文档化引擎 API 和迁移规则

## 10. 建议的第一个可交付版本

不要先做“大引擎”。

先交付一个可验证的纵向切片：

```text
编队辅助
→ HudUnit
→ 表现层
→ HudDraw
→ 编辑器可见
```

只要这条链路跑通，1.0 的架构就成立了，其余功能按同一模式迁移。

## 11. 决策清单

在正式开工前需要确定：

1. `hud-features.json` 是否独立于 `hud-layout.json`
2. `HudUnit` 是否允许嵌套子单元
3. 旧 layout 是自动迁移还是只做 adapter
4. 1.0 是否包含声明式用户功能（建议包含）
5. 插件是否明确延后到 1.x
6. 编辑器是否继续 WPF
7. golden image 的基准分辨率和容差

## 12. 一句话路线

```text
先把绘制统一
再把功能变成单元
再把表现层统一
最后开放声明式自定义
插件和任意脚本全部延后
```

## 13. 当前进度（engine/1.0）

- [x] `HudUnit` / `HudFeature` / `HudFeatureRegistry`
- [x] `HudPresentationLayer` 最小实现
- [x] `HudDraw.Tape(orientation)`
- [x] 编队语义单元适配器
- [x] 引擎单元自检
- [x] `WtHud.exe enginepreview <out.png> [w] [h]` 预览命令
- [x] 编队单元接入实时 HUD（`WTHUD_ENGINE_FORMATION=1`，旧路径默认保留）
- [x] 旧模块 adapter
- [x] golden geometry 快照（HudPrimSnapshot）
- [x] 默认 HUD 与 0.7.4 的 PNG 对比脚本
- [ ] golden image / PNG 回归


## Recent user-build additions

- `hud-variables.json` user state + editor (`引擎 → 变量…`)
- MFD user bindings/actions + editor (`MFD 页面… → 绑定/动作…`)
- HudUnit expressions can read user variables
- HudUnit static color / StyleId / AnimationId serialization + editor
- Editor child-unit creation (`添加子单元`)
- Enemy boundary documented in `docs/engine-boundary.md` and covered by selftest


## Remaining-list completion

- Multiple custom feature packages via `hud-features.json.customFeatures`
- Binding expressions: `expression`, `condition`, `invert`, `ReadOnly`
- Action types: `Expression`, `OpenPage`, whitelisted `Command`
- Behavior registry/sandbox documentation (`docs/engine-behavior-registry.md`)
- Enemy boundary maintained (`docs/engine-boundary.md`)


## 1.0 goal revision (user)

The 1.0 goal is now:

- a highly customizable HUD engine built on the provided skeleton
- official built-ins must not display enemy positions
- the default skeleton keeps the full current-version functionality
- old HUD must also migrate into the engine framework and serve as customization examples

### Migration progress

- `HudLegacyModuleAdapter` now exports every legacy module as a semantic `HudUnit`
  (kind/group/slot expressions/visibility/style/animation metadata, known screen placement,
  module text labels).
- `engineexamples` generates editable examples: legacy mapping, formation, tapes, showcase.
- `showcase` is a complete editable starting HUD using all engine primitives, expressions and
  user variables.
- Full visual migration of every legacy module through `HudDraw` is still in progress;
  default rendering remains the legacy path and keeps `default HUD parity OK`.


## Heading tape migration

- `EngineHeadingFeature` emits a wrapping horizontal heading tape (wrap = 360).
- `HudDraw.Tape` supports `Wrap` for cyclic scales.
- Old heading renderer remains default; `WTHUD_ENGINE_HEADING=1` or `heading` feature switch
  selects the engine path.
- Editor feature window exposes the `heading` switch.
- Preview verified: heading tape 245..305 with 275 value box; default parity remains OK.


## FPM migration

- `EngineFpmFeature` emits circle + three line units.
- `HudPresentationLayer` now supports `Circle` and `Polyline` primitives.
- Old FPM path remains default; `WTHUD_ENGINE_FPM=1` or `fpm` switch selects engine.
- Editor feature window exposes the `fpm` switch.


## Bank scale migration

- `EngineBankScaleFeature` emits ticks/labels/pointer/value/sign units.
- Engine path uses the legacy raw `snapshot.BankDeg ?? 0` source for compatibility.
- Preview parity: old vs engine bank scale is pixel-identical (`diff_pixels=0`).
- FPM migration is also pixel-identical after applying calibrated center offsets
  (`CenterOffsetX/Y` and `LayoutOffsetYDeg`).
- `WTHUD_ENGINE_BANK=1` or `bankScale` switch selects the engine path; old path remains default.


## Attitude migration

- `EngineAttitudeFeature` emits pitch-ladder rungs/hooks/labels, horizon segments and
  nose-reference lines as HudUnits.
- `HudPresentationLayer` now honors text `align` and line `lineWidth` data.
- `WTHUD_ENGINE_ATTITUDE=1` / `attitude` switch selects the engine path.
- Preview old-vs-engine difference is now `diff_pixels=0` (nose ref/horizon line widths were
  not applied by the presentation layer; fixed). Default parity remains OK.


## Engine animation

- `HudAnimate` resolves `HudUnit.AnimationId` via shared presets (blink/pulse/keyframes).
- Presentation applies per-unit alpha/offset/scale to that unit's primitives.
- `HudPresentationContext.AnimationTimeSeconds` supports deterministic tests.
- Group children animate independently; fixed the group+animation double-add crash.


## Heading tape parity

- `EngineHeadingFeature` now mirrors legacy tape geometry: axis, 10-degree ticks,
  30-degree major labels (`00` style), current mark, 3-digit current heading and optional
  target mark.
- Preview old-vs-engine difference is now `diff_pixels=0` after fixing the heading font
  context (`font=0.72*px`, `fontSmall=0.55*px`).
- `HudDraw.Tape` keeps `Wrap` support for custom cyclic tapes.


## Bottom status migration

- `EngineStatusFeature` emits gear/flaps/airbrake boxes, BINGO/AOA, terrain boxes, notice and
  config-debug lines as Box/Text units.
- `alerts` now only owns speed alerts; `status` owns `bottomAlerts` (avoids duplicate boxes).
- Preview parity: `gear` variant `diff_pixels=0`; `cfg` variant `diff_pixels=0`.
- `WTHUD_ENGINE_STATUS=1` / `status` switch selects the engine path.


## Data block parity

- `EngineDataBlockFeature` now mirrors legacy row layout: G / AOA / FUEL (endurance) / ALT /
  optional GRID, label/value alignment, colors and row height.
- Uses calibrated center + `DataBlockScale` / `DataBlockOffsetY` / blend.
- Preview old-vs-engine data block is pixel-identical (`diff_pixels=0`).


## Alerts/status parity

- `EngineAlertFeature` now mirrors legacy REDUCE SPEED / STALL boxes (fixed width, .92 font,
  250/220 ms blink, tape-column positions).
- `EngineStatusFeature` uses the 2-arg pixel box width for PULL UP / SINK RATE / NOTICE.
- Debug early paths (`OnlyAlerts` / `OnlyConfigBoxes`) now honor engine alert/status flags.
- Preview variants `speed`, `stall`, `stallaoa`, `pullup`, `pullupall`, `sink`, `bingo`,
  `aoa`, `gear`, `cfg`: old-vs-engine `diff_pixels=0`.


## Navigation migration

- `EngineNavigationFeature` mirrors legacy `NavLayout`: friendly row, enemy-row offset, unit
  rows (font * 0.92, 1.45 deg spacing), and the edge-return box (pixel box width, 320 ms blink).
- Enemy airfield text is not emitted by the feature; only its row-offset effect is kept so
  the built-in hardcoded enemy path remains the sole owner of that text.
- Default preview old-vs-engine is pixel-identical (`diff_pixels=0`).


## Speed/altitude tape parity

- `EngineLegacyTapeFeature` mirrors legacy `AddSpeedTape` / `AddAltTape`: aligned 50/100 km/h
  ticks, 100/200 m ticks, center-label skip, boxed value, ACC/MACH, V/S, trend bars, radar
  altitude (`RA`), unit caps labels and calibrated center/layout offsets.
- `EngineTapeFeature` remains the generic `HudDraw.Tape` path for custom HUDs/examples.
- Preview old-vs-engine: default, `all`, `ra10` are all `diff_pixels=0`.


## Formation marker migration

- `LegacyFormationFeature` mirrors `AddFormationAssist`: on-tape triangles, off-tape edge
  arrows, range labels, lane collision assignment and above-tape placement.
- Formation guidance and lead-speed readout still come from the legacy guidance path for
  now; `formation` preview is pixel-identical (`diff_pixels=0`).


## Edge visibility + engine visibility filter

- `HudCustomizationRenderer.FilterVisible` applies module visibility to engine prims without
  re-applying layout transforms (engine features already place themselves).
- Engine navigation tags friendly/units/edge prims with `navFriendly` / `navUnits` /
  `edgeReturn` module ids; layout visibility (`edgeReturn: false`) now hides engine edge too.
- `edge` preview is now `diff_pixels=0`; the earlier mismatch was the layout's visibility
  expression, not a geometry difference.


## Wingman guidance migration

- `LegacyFormationGuidanceFeature` migrates the wingman guidance path: guide circle, turn
  direction, range/target range, throttle action, lead-rate/over-G, target bank, notice and
  hint/link lines.
- Engine tape supports `TargetSpeedKmh` (target triangle + delta text) and formation accel
  width/amber zero.
- Engine formation guidance sets `FormationTargetKmh` when the legacy readout still owns the
  tapes.
- Formation preview is `diff_pixels=4` (guide-circle antialias); lead-role status rows,
  turn-assist band and vertical guidance remain on the legacy guidance path for now.


## Lead / turn-assist / vertical guidance migration

- `LegacyFormationGuidanceFeature` now also covers lead status (`LeadStatusMain/Sub`),
  `LeadWingRows`, lead speed bars (`FormationBarScale` speed/accel bars), target-bank line,
  `TurnAssistBand`, vertical cues (including priority/far-range) and hint/link lines.
- Formation preview: `diff_pixels=4` (wingman guide circle antialias);
  `turnassist`: 47 px (accel pointer antialias); `lead` / `vertical`: 0.


## Full legacy engine profile and acceptance

- `legacyEngine` / `WTHUD_ENGINE_HUD=1` enables every migrated module; editor checkbox added.
- Engine modules are gated to respect `OnlyAlerts`, `OnlyConfigBoxes`, `FormationOnly` and
  `FormationAssist` early paths so debug/formation previews do not get duplicate modules.
- `scripts/check-engine-parity.ps1` compares old vs full-engine previews across 16 variants:
  default/edge/gear/cfg/speed/pullup/pullupall/sink/bingo/aoa/ra10/all = 0;
  formation = 8, turnassist = 47, stall = 71, splash = 212 (anti-alias).
- Acceptance checklist: `docs/1.0-acceptance.md` (historical, removed from current tree in v1.0.3; see git history).
