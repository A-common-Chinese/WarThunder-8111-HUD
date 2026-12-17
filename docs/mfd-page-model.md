# MFD Page Model（引擎文档驱动）

## 现状（1.0）

MFD（F1 交互面板）的页面**全部**由引擎页面文档 `mfd-pages.json`（`WtHud.Core.Engine.HudPageDocument`）
定义，运行时不再用代码页面做叠加：`MfdPageRenderer.BuildEffective` 从文档构建菜单页和子页；
代码只保留 `MfdPages`/`MfdPageRegistry` 作为**绑定/动作/动态行注册表**与默认种子。交互与 WinForms
绘制保持不变。

```text
mfd-pages.json              # 引擎文档：全部页面 + 子页 + 行 + 用户绑定/动作
mfd-catalog.json            # 可复用行目录（编辑器“新增行”）
  pages[]                   # 12 个顶层页 + 14 个子页（共 26 页；229 行，动态行不计）
    id, titleKey, titleText, menuKey, menuText, menuHintKey, parentTitleKey,
    noCache, builderKey, items[]
  bindings[] / actions[]    # 用户变量绑定/动作（表达式/Condition/OpenPage/Command）
```

- 顶层页：`父标题为空` 的 12 页；子页通过父行 `subPageId` 到达，不作为菜单项。
- 行 id：`<pageId>.<labelKey>.<index>`；子页 id：`<itemId>.sub`；子页行 id 用子页 id 前缀。
- 静态行：`bindingKey` / `actionId` / `subPageId` 指向 `MfdPageRegistry` / 用户绑定动作；
  运行时还原成带委托的 `MfdItem`，行为与迁移前一致。
- 动态页（`NoCache`）：`builderKey` 指向注册的构建器，行在进入时实时生成；文档只保留
  页面元数据/位置。当前动态页：
  - `page.airframe`：机型列表来自当前 `AirframeDb` + 每机型覆盖；
  - `datalink.conn...cfgInbox...` / `datalink.cfg...cfgInbox...`：接收配置列表来自数据链；
  - `ConfigConfirm`：由收到配置的闭包生成（不静态导出，随 inbox 构建）。
- 无固定行的特殊页（`Snapshots` / `FlightLog`）在文档中保留页面元数据（`page.snapshots` /
  `page.flightlog`），列表/图表仍由专门页面绘制；`LiveCount` 由注册表提供。

## 运行时

```text
MfdFrameForm
  └─ MfdPageRenderer.BuildEffective(dataDir)
       ├─ HudPageDocument.Load(mfd-pages.json)
       ├─ 缺失 → MfdPageDocumentAdapter.Export(MfdPages.Build()) 并写盘
       ├─ 旧版部分文档 → 补齐缺失内置页/子页；动态页设 builderKey 并清空旧静态行；
       │                 备份 mfd-pages.json.bak 后写回
       └─ 顶层页从文档构建；SubPage 委托按 subPageId 解析（静态文档页 / builder）
```

- 文档缺失时运行时/编辑器自动生成并保存完整默认文档（不再要求手动 `mfdpageexport`）。
- 文档非法（JSON/校验失败）时回退到内置页，不覆盖用户文件；校验使用目录 `KnownKeys`，
  修复了此前 `mfdpageexport` 把变量表当 binding 目录导致的误报。
- `MfdFrameForm` 继续每 500 ms 轮询 `mfd-pages.json` / `hud-variables.json` 的 stamp 并热重建。

## 编辑器

- `MFD 页面` 标签：首次打开自动生成完整 `mfd-pages.json`；可编辑全部顶层页 + 子页
  （`ParentTitleKey` 保留层级；动态页 `builderKey` 保留）。
- `运行时设置（MFD）` 标签：同样调用 `MfdPageRenderer.BuildEffective`，与 F1 面板同一份文档。
- `mfd-catalog.json` 随安装/发布发放；缺失时回退到当前文档行。

## 命令

```powershell
WtHud.exe mfdpageexport mfd-pages.json    # 26 pages / 229 items，校验 0 错误
WtHud.exe mfdcatalog mfd-catalog.json     # 229 entries，校验 0 错误
WtHud.exe mfdpreview out.png <view>       # 菜单/模块/子页/确认/编辑/快照/记录/帮助等
```

## 兼容与边界

- 旧版 `mfd-pages.json`（仅 12 个顶层页、或自定义覆盖页）会被补齐为完整文档；用户自定义页、
  行顺序和标签覆盖保留，缺失的内置页/子页追加在后。
- 行为（开关读写、动作、动态列表）仍由 `MfdPageRegistry` / `MfdRuntimeHost` 提供，不序列化委托。
- 敌方/目标数据仍不在 MFD 页面文档中被用户编辑。
- 旧 `MfdPages` 代码页保留为注册表与默认种子；运行时从文档构建，不再叠加代码页。
