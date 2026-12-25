# 组合图元（Composite Primitives）

> post-rc.4 初版。目标：把「可复用的图元组合」作为编辑器的一等公民，为以后用户自定义图元铺路。

## 概念

- **基础/参数化图元**：`Text`、`Line`、`Polyline`、`Circle`、`Arc`、`Box`、`Bracket`、`Marker`、`PlaneArrow`，以及 `Tape`、`Gauge`、`ArcTape`、`RingTape`、`Bar`、`ArcBand`、`Cross`。它们仍由引擎渲染。
- **组合图元**：一个具名定义（`HudCompositeDef`）= 有序的 `parts`，每个 part 是一个图元 + 相对偏移/缩放/颜色/文字/动画/data。
  - **静态组合**：由基础图元拼成；目前初版允许 part 使用任意非 `Group` 图元（含上述参数化图元），但**暂不允许嵌套组合**（part 不能是 `Group`）。
  - 动态参数化图元（`Tape`/`RingTape`/`Bar`…）暂时仍作为“内置参数化图元”参与组合，不强行拆成静态 JSON。
- **定义与实例分离**：
  - 定义：`hud-composites.json`（用户）或代码内置（官方 `namespace=official`）。
  - 实例：`HudUnit`，`Primitive=Group`，`data.compositeId / compositeVersion / compositeName / compositeNamespace`，`children` 是**展开后的部件**（`Anchor=Center`，offset 相对组合原点，`id = 实例 id + "." + part id`）。
  - 存储时组合图元**就是多个图元**：运行时只读 `Group` + `children`，不依赖 `hud-composites.json`；旧版本/缺定义时至少按普通 Group 渲染。
- **整体变换**：渲染器对带 `compositeId` 的 Group 做整体变换：`children` 的位置/缩放 = 组合 Group 的屏幕位置 + 部件局部 offset × 组合 scale；`Visible=false` / `visibleExpression` 控制整个实例。非组合的旧 Group 行为不变（子单元仍用各自锚点）。

## 文件与格式

`<data>\hud-composites.json`：

```json
{
  "schemaVersion": 1,
  "composites": [
    {
      "id": "user.my-warning.3f2a1b",
      "namespace": "user",
      "name": "我的告警标记",
      "description": "...",
      "author": "",
      "version": "1.0",
      "parts": [
        {
          "id": "x", "role": "Alert", "primitive": "Cross",
          "text": "", "offsetXDeg": 0, "offsetYDeg": -0.6, "scale": 1,
          "color": "#F87171", "animationId": "", "visible": true,
          "data": { "style": "x", "sizeDeg": "1.15", "showRing": "true" }
        },
        {
          "id": "label", "role": "Alert", "primitive": "Text",
          "text": "WARN", "offsetXDeg": 0, "offsetYDeg": 2.15, "scale": 1,
          "color": "#F87171", "data": { "fontScale": "0.8", "fontWeight": "Bold" }
        }
      ]
    }
  ]
}
```

- 官方定义内置在 `HudCompositeStore.OfficialDefinitions()`，不写入文件、不随包分发：
  - `official.warning-x`：`Cross` + `Text("WARN")` 告警标记
  - `official.value-tag`：深色 `Box` + 标签 + 实时数值（`textExpression: "ias"`）+ 单位
- 用户定义 id 形如 `user.<slug>.<6位随机>`；`namespace` 为 `user`。官方 id 以 `official.` 开头，不可被用户文件覆盖。
- 校验（`HudCompositeStore.Validate`）：id 唯一/非空、parts 非空 ≤128、part id 唯一、part 不能是 `Group`、offset/scale 有限、颜色 `#RRGGBB`/`#AARRGGBB`。

## 编辑器用法

`WtHud.Editor.exe` → 左侧 `HUD 单元` → 工具栏 **`组合图元…`**：

1. **保存选中为组合图元…**
   - 选中一个普通 Group：把它的子单元作为 parts（同锚点的相对偏移精确；混用锚点时按 1280×720 参考画布换算锚点差）。
   - 选中一个基础/参数化单元：变成单 part 组合。
   - 选中一个已是组合的实例：更新其用户定义（官方组合则自动另存为新的 `user.*` 定义，不改官方）。
   - 弹窗填名称/版本/作者/说明 → 写 `hud-composites.json`；当前单位立即变成组合实例（Group + 展开 parts + 元数据）。
2. **组合图元库**：列出官方 + 本机用户定义；**插入选中组合** → 在根列表新增一个 `comp.<name>.<rand>` 实例（`Anchor=Center`），可在“编辑选中…”里改整体位置/缩放。
3. **取消组合**：删除实例上的 `compositeId/Version/Name/Namespace`，保留展开的 children；之后就是普通 Group。
4. **编辑内部 part**：树里展开组合实例，选中子单元 → `编辑选中…`（可改颜色/文字/data/可见性）；或只改实例整体（Group 的 offset/scale）。改定义会按新定义重建所有同 id 实例的 children（实例级改动会被覆盖，弹窗说明）。
5. `AddUnitNode` 标题：组合实例显示 `[组合 · 名称 / Role]`；普通单元保持 `[Role / Primitive]`；详情里显示 `Composite: id · name · v版本 [namespace] · N parts`。

> 初版**没有参数（params）和实例级覆盖层**：part 数据是定义的一部分；实例级修改直接改展开 children，更新定义会用定义覆盖它们。后续再做 `params` + 实例覆盖 + 局部保留。

## 分享 / 打包

- `.wthudpkg` 的 `extras` 机制已把 `hud-composites.json` 纳入 `HudProjectStore.ExtraFileNames` / `CollectExtraFiles`：导出完整工程/单文件包时，本机用户定义整份随包；官方定义不打包（程序内置）。
- 导入包/工程时 `WriteExtraFiles` 写回 `hud-composites.json`；已有的 extras 流程也覆盖 `OfficialStyleApplier.ImportPackage/ImportFolder`。
- **当前简化**：整份用户 `hud-composites.json` 随包（含未被本布局引用的用户定义）；尚未做“仅打包被引用的非官方定义”的依赖闭包/版本冲突合并 UI。
- 运行期：`.wthudpkg` 里的组合实例本身已带展开 children；即使接收端没有定义文件也能渲染成 Group；只是编辑器里没有定义可编辑（仍可 `取消组合` 展开）。

## 限制 / 后续

- 不支持嵌套组合（part 不能是 Group）；不支持参数化定义（`params` / 实例参数覆盖）。
- 动态参数化图元尚未改造成内置组合 generator；本版组合可把它们当 part。
- 编辑器 UI 初版是 Hub 弹窗 + 树节点，不是画布级组合框/进入组编辑；实例级 part override 尚无独立存储层。
- `.wthudpkg` 是全量用户组合文件，不是依赖闭包；同 id 冲突/版本迁移 UI 未做。
- 旧版 `hud-modules.hudmodules` 自定义模块模板不走组合系统（仍是旧格式/元素级）。
