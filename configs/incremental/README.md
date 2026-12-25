# 官方增量 HUD 布局（extras-only overlay）

这里放**只追加、不替换**的官方 HUD 增量包：只包含 `hud-units.json` / `hud-variables.json` / 可选 `hud-features.json`，**不含** `.hudlayout` / `.hudmodules` 等布局或模块文件。它们通过 ID/键合并进当前工程，不动用户的布局、模块、摆放和主题，因而可以作为“按 ID 合并”的示范。

当前官方增量：

| 目录 | 作用 | 目标布局 | 合并内容 |
|---|---|---|---|
| `terrain-impact/` | 地形撞击告警的大 Cross（X 形、无圆环、屏幕正中 y≈296、按 TAS 动态加大阈值（>600 km/h 每 100 km/h +0.35 s）、随 TTI 越近闪越快、≤2 s 常亮） | 布局1（`classic`） | `units[]` 按 `id`（`official.terrain-impact.cross`）；`variables` 按 key local-first；`features.custom=true` |

## 安装

随 TerrainKit 一起装（推荐；默认与地形 MFD 增量菜单一并合并）：

```powershell
python terrain_pool.py mfd --data <data> --pool <terrain> --install
# 或首次向导 first-run（默认也会合并 overlay）；--no-overlay 可跳过
```

手工安装/单独更新：

```powershell
WtHud.exe overlayimport "<kit>\incremental\terrain-impact" "<data>"
```

`WtHud.exe overlayimport` 规则（`Program.Overlay.cs`）：

1. 拒绝包含 `*.hudlayout` / `*.hudmodules` / `hud-layout.json` 的文件夹——完整官方风格走「导入布局」，不在这里静默覆盖布局；
2. `hud-units.json`：按 `units[].id` 合并；同 ID 的包内 unit 更新、本地独有 unit 保留；重复导入幂等（不会重复添加）；
3. `hud-variables.json`：**local-first**，只补缺失 key，绝不覆盖用户已改的开关/n/Δ；
4. `hud-features.json` + 强制 `features.custom=true`（1.0 下写入 `hud-bus.json`）；
5. 不写 `hud-layout.hudlayout` / `hud-modules.hudmodules`；备份到 `data\backup-overlay-YYYYMMDD-HHMMSS\`；输出 added/updated/kept 统计。

## 为什么是 extras-only

现有官方风格（`configs/styles/布局1|布局2|FFR-31MR/D`）是整套 layout + modules + color 的替换导入；`hud-units.json`（按 `units[].id`）、`hud-variables.json`/`hud-features.json`（按 key）本来就有按 ID/键合并的通道。告警视觉只新增一个 Cross unit，不需要改布局1 的 19 个模块/placement，所以做成 extras-only overlay 风险最小，也最直观地展示“因为 ID 所以能合并、本地独有保留、重复导入幂等”。

其它配置（MFD 页/自定义设置）的官方增量走 `WtHud.exe mfdimport`（`mfd-terrain.json`，官方根 ID `000000000000.00000000`，按 ID 判定合并）；两者是独立的增量通道，地形伴侣安装时一起装。
