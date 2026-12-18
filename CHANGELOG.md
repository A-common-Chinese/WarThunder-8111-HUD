## Unreleased — 填充面（filled）落地

- `HudDrawer` 真正消费 `HudPrim.Filled`：`Circle` → `FillEllipse`；闭合 `Polyline` / `Box` → `FigureBegin.Filled` + `FillGeometry`；open Polyline 不填充；fill-only（要填充+描边用两个 unit）。
- `Box` 新增 `filled` 支持；`Circle`/`Polyline` 既有 `filled` 键现在生效（此前 `Filled` 只进快照未绘制）；`Polyline.filled` 仅在 `closed=true` 时置位。
- 旧自定义 shape `circle`/`box`/闭合 `polyline` 支持 `filled` 参数；编辑器 Inspector 加「填充面（1/0）」；`HudDraw.Tape` 指针三角形变为实心（原本就 `Filled=true`）。
- MCP `KnownDataKeys`（Box.filled）/ guide / docs 补充；selftest 821/821；填充预览 `wt-hud-test/fill-preview2.png`（圆、矩形、五边形实心 + 描边对比）。

