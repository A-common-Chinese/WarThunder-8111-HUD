# WtHud v0.6.1 发布说明

2026-12-06 · 正式版

> 0.6 自定义版本：独立 WPF 编辑器、蓝图风界面、三套配色、预设与热重载。
> 本版提供免安装与安装器两种分发。

---

## 一、下载

| 下载 | 内容 | 大小 |
|---|---|---|
| `WtHud-0.6.1-portable-win-x64.zip` | 免安装版，自带运行时 | 70.7 MB |
| `WtHud-0.6.1-setup.exe` | 安装器版，按用户安装，需要 .NET 8 Desktop Runtime x64 | 6.25 MB |

**SHA-256**

```text
WtHud-0.6.1-portable-win-x64.zip
4383A6B6702D8D5DE7B029A1EDEF9295DE0C832F84DE558DDCB8C928663DEB99

WtHud-0.6.1-setup.exe
00615640A8381651BA5D61CB687551BD22586349ED0F8A1DDB282CF02B4E70C3
```

解析器/日志工具没有代码改动，不提供新的 tools 包；继续使用 `WtHud-0.5.12-tools.zip`。

---

## 二、独立编辑器

编辑器不再是主程序里的一个窗口，而是独立进程：

```text
WtHud.exe           HUD / MFD
WtHud.Editor.exe    自定义编辑器
WtHud.Core.dll      共享配置与表达式
```

- `WtHud.exe customedit` 启动独立编辑器
- MFD「显示 → 布局微调 → 高级自定义」同样启动它
- 不启动 HUD 也能改配置
- 编辑器支持 `--dir` 指定配置目录
- 编辑器保存后通过命名事件通知运行中的 HUD 热重载

## 三、WPF 蓝图风界面

- 纯蓝图蓝背景 + 低对比网格
- 方角面板、青蓝结构线
- 编号分区：内容 / 位置 / 显示 / 外观 / 高级
- 左侧树加载真实布局
- 右侧可编辑：偏移、缩放、显隐、标签、公式、颜色
- 全部文本、全局主题内嵌页签
- 预设载入并应用、保存配置文件

## 四、颜色与文本

- 主题包含全部内置颜色 token：
  `hud / ink / accent / muted / warn / danger / info / success / white / green / red / orange / yellow / cyan`
- 随包附带三套预设：
  - `默认 绿色`
  - `默认 紫色`
  - `默认 黄色`
- 另附官方布局预设：`官方 紧凑` / `官方 极简`
- 也可直接使用 `三套默认配色-hud-theme.json`
- 数据块/告警状态色、模块整体颜色继续可用

## 五、编辑时不再被 HUD 遮挡

- 从 MFD 打开编辑器时自动隐藏 F1 面板
- 编辑期间隐藏 HUD 叠加层
- 调试「显示全部元素」强制绘制也会被抑制
- 编辑器关闭后恢复 MFD / HUD

## 六、验证

```text
WtHud.exe selftest
```

**667 PASS / 0 FAIL**

- 便携版和安装版均做了启动验证
- 安装器已做静默安装测试
