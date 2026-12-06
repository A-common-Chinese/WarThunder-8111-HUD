# WtHud 设计 Token

适用范围：自定义编辑器（WPF）、MFD（GDI+ 自绘）、后续新增界面。
HUD 本体（Direct2D）暂不直接引用本文，但仍应保持相近的语义色。

唯一实现：`src/WarThunderHud/UI/DesignTokens.cs`

## 使用规则

1. 界面代码不直接写颜色值、字号、间距、圆角
2. 只引用语义 token，不引用“红/绿/蓝”这类字面名
3. WPF 使用 `DesignTokens.Colors.X.Hex` 或 `ColorConverter`
4. MFD 使用 `DesignTokens.Colors.X.ToDrawingColor()`
5. 新增视觉值前，先确认现有 token 是否够用

## 颜色

### 底色层级

| Token | 值 | 用途 |
|---|---|---|
| `WindowBackground` | `#0B0C10` | 窗口外/最底层 |
| `Window` | `#15181E` | 主窗口背景 |
| `TitleBar` | `#1A1E25` | 标题栏 |
| `Header` | `#171B22` | 顶部操作区 |
| `Panel` | `#171B22` | 主面板 |
| `PanelAlt` | `#1B2028` | 卡片/折叠段 |
| `Input` | `#11151B` | 输入框、下拉框 |
| `Raised` | `#20252E` | 按钮、标签页底 |
| `RaisedHover` | `#262C37` | 按钮悬停 |
| `Selection` | `#1C352C` | 树/表格选中行 |
| `SelectionBorder` | `#55D6A2` | 选中行左侧强调 |

### 边框

| Token | 值 | 用途 |
|---|---|---|
| `Border` | `#252B35` | 面板外框 |
| `BorderStrong` | `#303746` | 输入框/按钮边框 |
| `Divider` | `#2A303A` | 分隔线 |

### 文字

| Token | 值 | 用途 |
|---|---|---|
| `Text` | `#E6EDF3` | 主文字 |
| `TextSecondary` | `#AAB6C6` | 次级文字/标签 |
| `TextMuted` | `#6F7B8A` | 说明/占位 |
| `TextDisabled` | `#66717E` | 禁用 |
| `TextInverse` | `#0D2018` | 强调色按钮上的文字 |

### 语义色

| Token | 值 | 用途 |
|---|---|---|
| `Accent` | `#55D6A2` | 主操作、选中、确认 |
| `AccentHover` | `#6FE3B3` | 主操作悬停 |
| `AccentPressed` | `#45BF8F` | 主操作按下 |
| `Warning` | `#FFB347` | 警告 |
| `Danger` | `#FF5A3C` | 危险/删除 |
| `Success` | `#55D6A2` | 成功/通过 |
| `Info` | `#8FC6E8` | 信息/链接 |

## 字体

| Token | 值 | 用途 |
|---|---|---|
| `UiFont` | `Microsoft YaHei UI` | 界面文字 |
| `MonoFont` | `Consolas` | 公式、Key、JSON |
| `Caption` | 11 | 辅助说明 |
| `Body` | 12 | 正文/字段 |
| `BodyLarge` | 13 | 列表项 |
| `SectionTitle` | 14 | 折叠段标题 |
| `DialogTitle` | 18 | 弹窗标题 |
| `PageTitle` | 24 | 页面主标题 |

字号在 WPF 中为 DIP；MFD 使用 GDI+ 时要按 DPI 换算。

## 间距

| Token | 值 |
|---|---|
| `Xs` | 4 |
| `Sm` | 8 |
| `Md` | 12 |
| `Lg` | 16 |
| `Xl` | 24 |
| `Xxl` | 32 |

## 圆角

| Token | 值 | 用途 |
|---|---|---|
| `Field` | 6 | 输入框 |
| `Button` | 8 | 按钮/标签页 |
| `Panel` | 10 | 面板/卡片 |
| `Window` | 16 | 主窗口 |

## 布局

| Token | 值 | 用途 |
|---|---|---|
| `TitleBarHeight` | 40 | 标题栏 |
| `HeaderHeight` | 88 | 顶部操作区 |
| `StatusBarHeight` | 36 | 状态栏 |
| `TreeWidth` | 320 | 左侧树默认宽度 |
| `TreeMinWidth` | 240 | 树最小宽度 |
| `TreeMaxWidth` | 420 | 树最大宽度 |
| `SplitterWidth` | 5 | 分隔条 |
| `InspectorMinWidth` | 560 | 检查器最小宽度 |

## WPF 资源映射

后续在 `Themes/Colors.xaml` 中生成：

```xml
<SolidColorBrush x:Key="WindowBrush"
                 Color="{x:Static ui:DesignTokens.Colors.Window}" />
```

由于 `UiColor` 不是 WPF `Color`，实际实现使用转换器或构建时生成 Brush 资源；界面不直接手写十六进制。

## MFD 映射

```csharp
var bg = DesignTokens.Colors.Panel.ToDrawingColor();
using var brush = new SolidBrush(bg);
```

MFD 目前的部分颜色仍为旧值，后续按语义逐个替换，不做一次性重写。

## 规则

- 同一个语义只允许一个 token
- 禁止在页面里出现 `Color.FromArgb(...)` 或 `#XXXXXX`
- 状态色必须走语义 token，不按“看起来差不多”临时选色
- 调色板变更只改 `DesignTokens.cs` 和本文档
