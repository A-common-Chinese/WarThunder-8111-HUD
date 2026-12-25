# 布局1 瞄准态：机头基准双横杠随俯仰梯一起下移

2026-12-26 修复。现象：布局1（经典瞄准布局）进入瞄准态时，俯仰梯与地平线都按 `aimDropDeg`（默认 5°）下移，但中间那对短横杠（`noseRef` 机头基准 / 姿态参考）留在原地，看起来像是被落在上面；用户要求让它们跟俯仰梯一起下移。

## 原因

- `src/WarThunderHud/Engine/EngineAttitudeFeature.cs` 的经典分支在 `EmitLine` 里只给 `kind is "ladder" or "horizon"` 叠加 `LadderAimOffsetYDeg`：
  ```csharp
  CenterOffsetYDeg + a.Y + (kind is "ladder" or "horizon" ? LadderAimOffsetYDeg : 0.0)
  ```
- 布局1的 `pitchLadder` 模块同时绘制俯仰梯和 `noseRef` 双横杠（`ShowNoseRef = On("show_nose_ref", true)`）；`horizon` 是独立模块，已带 aim drop。因此 `noseRef` 是唯一没有随动的一组。
- 之前注释写的是“旧经典瞄准布局下移俯仰梯、机头基准保持固定”，本次按需求改为**整组姿态图形一起下移**。

## 修复

```csharp
CenterOffsetYDeg + a.Y + (kind is "ladder" or "horizon" or "noseRef" ? LadderAimOffsetYDeg : 0.0)
```

- 只影响经典（`TargetStyle == false`）路径：布局1的俯仰梯（rungs/hooks/labels）、地平线、`noseRef` 两横杠一起下移 `aimDropDeg × aimBlend`（默认 5°）。
- 目标布局（布局2，`TargetStyle == true` → `CollectTarget`）走 `LineUnit`，不经过该死代码，行为不变（其机头基准本来就随目标基准定位）。
- 垂直偏移只加在 Y；水平位置、长度、线宽不变；`aimDropDeg` 仍可配置（默认 5）。

## 验证（1280×720 `preview`，布局1，pitch=8°、bank=24°）

从 `WT_PREVIEW_DUMP=1` 的图元坐标（y 轴向下）：

| 图元 | 普通态 y | 瞄准态 y（修复前） | 瞄准态 y（修复后） | 位移 |
|---|---:|---:|---:|---:|
| `engine.attitude.ladder.5.0.0` | 379.2 | 459.2 | 459.2 | +80 px = 5° |
| `engine.attitude.horizon.0.0.0` | 459.2 | 539.2 | 539.2 | +80 px = 5° |
| `engine.attitude.noseRef.0.0.0` | 331.2 | **331.2（不动）** | **411.2** | +80 px = 5° |
| `engine.attitude.noseRef.0.1.0` | 331.2 | **331.2（不动）** | **411.2** | +80 px = 5° |

对比图：`docs/screenshots/layout1-aim-noseref-before-after.png`（左：修复前，短横杠留在上方；右：修复后，短横杠与梯级/地平线一起下移，落在 FPM 两侧）。

![布局1 瞄准态修复前后](<D:\Documents\deepseek-harness\default-workspace\wt-hud\docs\screenshots\layout1-aim-noseref-before-after.png>)

- 新增 selftest：`layout1 aim: nose-ref two bars drop with ladder rungs and horizon (5°)`（同时断言两条 `noseRef`、`ladder.5`、`horizon` 在 `LadderAimOffsetYDeg=5` 时 Y 位移均为 5°）；`WtHud.exe selftest` **1003 PASS / 0 FAIL**。
- 修改文件：`src/WarThunderHud/Engine/EngineAttitudeFeature.cs`、`src/WarThunderHud/Engine/HudProjectRenderer.cs`（注释）、`src/WarThunderHud/Program.SelfTest.cs`；`wt-hud-test` 已重新部署 WtHud.exe/dll。
