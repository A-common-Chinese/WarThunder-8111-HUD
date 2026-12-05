# WtHud 0.6 自定义配置

0.6 起 HUD 的布局、数据表达式、文本、字体/颜色和机型配置档拆成独立 JSON，
不再往 `hud-config.json` 里混。本文是文件结构和可编辑字段的说明。

## 文件

| 文件 | 内容 |
|---|---|
| `hud-config.json` | 原有设置（单位、按键、校准、录制、面板…），0.6 不新增字段 |
| `hud-layout.json` | 大模块/区域/模块结构、偏移、缩放、显隐、表达式、样式绑定、机型 profiles |
| `hud-text.json` | 标签/单位/告警文案覆盖（全局 + 机型覆盖） |
| `hud-theme.json` | 主题：字体族、字号、字重、颜色 token |

首次运行会自动生成三个默认文件；坏文件会保留 `.bad` 并只回退该文件。

## 层级

```text
大模块 top / middle / bottom
  → 区域 left / center / right
    → 叶子模块（数值类 / 动画类）
      → 元素 / 槽位（表达式 / 文本 / 显隐 / 样式）
```

默认归属：

```text
top.center      bankScale, heading
middle.left     speedTape（含 accel 元素）
middle.center   pitchLadder, horizon, fpm, noseRef, speedAlerts
middle.right    altTape（含 climbRate 元素）
bottom.left     dataBlock
bottom.center   bottomAlerts, edgeReturn
bottom.right    navFriendly, navEnemy, navUnits
```

`top.left` / `top.right` 空置，后续可放新模块。

## 布局字段

```json
{
  "groups": {
    "middle": {
      "anchor": "Center",
      "offset": { "x": 0, "y": 0 },
      "scale": 1.0,
      "scaleMode": "Uniform",
      "visibility": { "expression": "inflight" },
      "regions": {
        "left": { "offset": { "x": 0, "y": 0 }, "scale": 1.0 }
      }
    }
  },
  "modules": {
    "speedTape": {
      "kind": "ScaleTape",
      "group": "middle.left",
      "offset": { "x": 0, "y": 0 },
      "scale": 1.0
    }
  }
}
```

- `offset` 单位是 **HUD 度数**，默认 0 = 不改 0.5.12 原位置
- `scale` 默认 1；姿态/矢量/滚转梯/航向带建议只用统一缩放
- 可见性按 `group → region → module → slot` 相乘，全局隐藏（U/视角/地图）优先

## 槽位与表达式

```json
"dataBlock": {
  "elements": {
    "g": {
      "text": { "literal": "G" },
      "slots": {
        "value": { "expression": "round(ny, 1)" }
      },
      "visibility": { "expression": "ny > 0.1" }
    }
  }
}
```

字段名见 `HudFields`：`ias` / `tas` / `mach` / `alt` / `vy` / `aoa` / `aos` /
`ny` / `gLoad` / `pitch` / `bank` / `heading` / `fuel` / `fuelFrac` / `radioAlt` /
`gear` / `flaps` / `airbrake` / `vne` / `turnRate` / `flightPathAngle` / `elapsed`、
布尔 `valid` / `inflight` / `hasHeading` / `hasNativeAttitude`、文本 `vehicle`。

函数：`abs floor ceil sqrt sign min max clamp pow round if fmt str upper lower len`。
运算符：`+ - * / %`、比较、`&& || !`、三元 `? :`。没有赋值/循环/反射/IO。

动画类只允许数据源 + 变换参数：

```json
"pitchLadder": {
  "slots": {
    "source": { "expression": "pitch" },
    "gain": { "expression": "1.0" },
    "offset": { "expression": "0" }
  }
}
```

支持 `pitchLadder` / `horizon` 的 pitch 源、`bankScale` 的 bank 源；
`smoothTau` 已预留，当前后处理不做时间平滑。

## 显隐与文本

```json
"visibility": { "default": true, "expression": "inflight" }
```

```json
"text": { "literal": "燃油" }
"text": { "expression": "'IAS ' + fmt(ias, 0) + ' km/h'" }
```

`hud-text.json` 优先于模块内 `text`：

```json
{
  "texts": {
    "dataBlock.g.label": "重量",
    "navFriendly.value": "AF"
  },
  "overrides": {
    "f16": { "dataBlock.g.label": "G" }
  }
}
```

## 样式

```json
"style": {
  "fontFamily": "Consolas",
  "fontSize": 18,
  "fontWeight": "Bold",
  "italic": false,
  "color": "danger",
  "opacity": 0.9
}
```

颜色可用主题 token（`hud/ink/accent/muted/warn/danger…`）、内置名或 `#RRGGBB`。
`hud` / `warn` / `danger` 已绑定 HUD 默认主色、警告色和危险色；模块级和槽位级颜色覆盖优先。

`hud` 是 HUD 主色（默认绿色），`warn`/`danger` 分别控制警告和危险状态色。

## 机型配置档

```json
"profiles": [
  { "id": "default", "match": ["*"] },
  { "id": "f16", "match": ["f_16c*"], "theme": "dark",
    "modules": { "dataBlock": { "offset": { "x": 1, "y": 0 } } } }
]
```

匹配优先级：精确机型 > 前缀/后缀通配 > `*`。进对局换机型时自动切换，
配置档只覆盖自己声明的字段，其余继承默认。

## 编辑器

- 游戏内 MFD：**显示 → 布局微调 → 高级自定义**
- 命令行：`WtHud.exe customedit`
- 离线检查：`WtHud.exe customdump [目录] [机型]`
- 离线预览：`WtHud.exe preview out.png 1280 720`

编辑器左侧树选择区块/区域/模块/元素/槽位；右侧默认是「编辑」页，跟随选择显示：

- 位置、缩放、显隐
- 文本覆盖与显示公式
- 颜色（主题 token 或 `#RRGGBB`）
- 模块整体颜色、状态颜色槽

高级页签：

- **全部文本（高级）**：完整 `hud-text.json` 列表，可批量改/删
- **全局主题（高级）**：字体、字号、颜色 token；可新建/复制/删除主题

保存会原子写回三个 JSON；预览命令也会加载并应用这三份配置。

## 用户预设

预设保存在 exe 同目录的 `presets/` 文件夹，每个文件一个完整预设：

```text
presets/
  F-16 深色.wthud-preset.json
  极简.wthud-preset.json
```

文件包含 `layout` / `text` / `theme` 三份配置和名称、创建时间。
首次运行会自动生成 **`默认.wthud-preset.json`**，用于改坏后手动恢复；
它不能删除，也不能被同名覆盖。
**预设不携带「按机型分配」**：`profiles` 和 `text.overrides` 会被剔除；
加载时保留当前机型分配，只替换布局/表达式/全局文本/主题。

保存至本机设置是另一条路径：编辑器底部 **保存至本机设置** 会把三个 JSON（含 profiles）一起写回，
这是完整的本机配置；预设只用于导入其中一部分。

编辑器顶部有预设栏：

- **刷新**：重新扫描 `presets/`
- **保存为配置文件**：把当前布局/文本/主题打包（不含机型分配）
- **载入**：载入到编辑器，点顶部「保存至本机设置」后生效
- **加载并应用**：立即写回三个 JSON 并刷新 HUD
- **删除**：删除选中的预设文件

预设是普通 JSON，可以直接复制给别人；放到对方 `presets/` 下刷新即可。

## 命令行

```text
WtHud.exe customedit                  # 打开编辑器
WtHud.exe customdump [目录] [机型]     # 离线检查结构与表达式
WtHud.exe preview out.png 1280 720    # 按当前自定义配置离线渲染
```

## 默认文件

首次运行会在 exe 同目录生成：

```text
hud-layout.json
hud-text.json
hud-theme.json
presets/        （第一次保存配置文件时创建）
```

