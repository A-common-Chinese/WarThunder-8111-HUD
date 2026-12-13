# HUD 动画 / 绘制 API 重构备忘

## 目标

把 HUD 里的“动画”拆成可复用的绘制、动画、过渡三层，避免一个巨型 `HudAnimation` API。

## 三层

### 1. HudDraw

通用绘制函数：

```csharp
HudDraw.Tape(...)
HudDraw.Bar(...)
HudDraw.Ladder(...)
HudDraw.Gauge(...)
HudDraw.Bracket(...)
HudDraw.Scale(...)
HudDraw.Pointer(...)
```

`Tape` 必须支持：

```text
orientation = vertical / horizontal
value / min / max
tick / major tick
span
pointer
labels
center / wrap
fade / end caps
```

这样：

```text
speedTape  -> vertical
altTape    -> vertical
bankTape   -> horizontal
```

### 2. HudBind

数据到几何的绑定，不是时间动画：

```text
Fraction(value, min, max)
Pixels(fraction, span)
Wrap(angle)
Clamp(value)
```

### 3. HudAnimate

时间动画修饰器：

```text
Opacity
OffsetX / OffsetY
Scale
Rotation
Color
Sweep
```

触发：

```text
always
expression
value range
event
visibility
```

时间轴：

```text
blink
pulse
keyframes
easing
```

### 4. HudTransition

状态之间的过渡：

```text
normal -> aim
visible -> hidden
formation -> normal
```

## 迁移顺序

1. `HudDraw.Tape(orientation)`
2. `HudDraw.Ladder`
3. `HudDraw.Gauge`（复用现有环形仪表）
4. `HudAnimate` 统一模块 / 部件 / 槽位
5. `HudTransition` 统一瞄准模式
6. 内置模块逐步改用 HudDraw，不一次性重写

## 不做的设计

```text
一个万能 HudAnimation 接口
把所有 if/else、动画、数据绑定塞在一起
```

## 后续用途

- 滚转梯改成横向刻度带
- 俄式 HUD
- 其他风格复用同一套刻度/指针/动画
- 编队显示复用 tape / bracket 图元
