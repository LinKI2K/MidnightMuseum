# PROMPT · 核心展品拾取效果系统 v2.0（《午夜跑路博物馆》）

> 交接对象：负责 Unity 工程落地的 Agent
> 工程路径：`C:\Users\Administrator\Desktop\MidnightMuseum`
> 引擎：Unity 2022.3.15f1c1（URP） / 场景：`Assets\Scenes\Whitebox.unity`（核对时编辑器正打开该场景）
> 配套脚本：本目录 `scripts\`（**6 个新脚本可直接复制；2 个整文件替换；秒表脚本以工程现有版本为准，禁止用 `scripts\` 里的同名文件覆盖**）
> v2.0（2026-12-30）：按工程当前状态重构 v1.1，修掉了会导致返工/回退的 4 处问题，详见「修订摘要」。

---

## 0. 修订摘要（相对 v1.1 的变化）

| # | v1.1 原写法 | v2.0 改为 | 依据（工程现状核对） |
|---|---|---|---|
| 1 | 第四节把 `StopwatchTimerView.cs` 列为「新增 7 个脚本」之一 | 秒表脚本**已在工程中**（`Assets\Scripts\UI\StopwatchTimerView.cs`，2026-12-30 09:58 版），**保持不动**；本次只新增 6 个脚本 | `scripts\StopwatchTimerView.cs` 是旧版（逆时针说明、中心 pivot、无调试键）；工程版更新（顺时针、沿用计时牌 pivot、带 F9/F10 调试键）。覆盖 = 回退已确认成果 |
| 2 | 秒表「逆时针走完一圈 = 0」 | **顺时针**走完一圈（12→3→6→9→12） | 工程现有版本已按用户确认改为顺时针 |
| 3 | 第八节回滚命令 `Remove-Item` 列表含 `StopwatchTimerView.cs` | 回滚**不删**秒表脚本；并先备份 `.bak`（工程里目前没有任何 `.bak`） | 删掉它会让工程丢秒表、数字牌重新显示 |
| 4 | `FakeNaiDanSpawner.FindPedestalMaterial()` 直接取 `Pedestal_06` 第一个 Renderer 的 `sharedMaterial` | 改为遍历子 Renderer、跳过 TextMeshPro 字体材质，取带 `_BaseColor/_Color` 的台身材质；取不到返回 null（Cube 保留默认白材质兜底） | `P_Whitebox_Pedestal.prefab` 里明确挂材质的子件是 `NameplateTMP`（TMP 字体材质），存在取错材质的风险 |
| 5 | `EerieOverlay` 滤镜 Canvas `sortingOrder = 50`（压在 HUD 10 之上） | 改为 **`9`**（在 `HUD_Canvas` 10 之下）：滤镜只罩 3D 画面，不压暗秒表/准星/Toast；以后结算层请设 ≥20 | 验收第 7 条要求「秒表不受影响」 |
| 6 | 验收第 12 条要求调 `MuseumGameState.ResetAll()`，但工程里无任何调用入口 | 替换版 `MuseumGameState.ResetAll()` 上加一行 `[ContextMenu("ResetAll（调试）")]`，Play 时在 Inspector 点组件三点菜单即可触发 | 全工程无人调用 `ResetAll()` |
| 7 | 资源准备称 `Resources\Audio\Chicken\` 等为空目录 | 实测 `Chicken\Clucks` 子目录**不存在**（只有 `Chicken`、`SFX`），实施时需新建 `Assets\Resources\Audio\Chicken\Clucks\` | 目录核对结果；代码对空目录有容错（退回合成音），但投放位要建好 |
| 8 | 未提实施环境 | 投放脚本前**先退出 Play 模式**；替换 2 个文件前先备份 `.bak` | Unity 正在运行且开着 `Whitebox`；日志里已有 `[WhiteboxBuilder] 生成失败: ... during play mode` 的误触记录 |

已核对**没问题、可照原样沿用**的部分：6 件展品根名与 `exhibitIndex` 1–6 场景内一致；`ExhibitPickup.Picked` / `displayName` / `collected` / `ResetPickup()` 齐全；工程内 `FirstPersonController.cs`、`MuseumGameState.cs` 均为未改动的旧版（交接包版本是它们的超集，整文件替换安全）；`PlayerSpawner` 只用到 `walkSpeed / runSpeed / Teleport / cameraTransform`，新版全部保留；`Exhibit_06_NaiDan` 下确有名为 `Model` 的子物体（FBX 实例被重命名），本地坐标 (0,0,0)，假奶蛋克隆后放在 y=0.9 的假台面上，位置正确；秒表两张 PNG 已导入 `Resources\UI\Clock\`；场景运行时能 `GameObject.Find("Pedestal_06")`（预制体实例的名字覆盖）。

---

## 一、目标（一句话）

6 件核心展品拾取后各触发一个**永久叠加**的「打工人症状」；HUD 计时改为指针秒表（**工程已完成**）；其余全部运行时自举，不新增音频/模型素材、不改场景、不改 Prefab。

---

## 二、最终确认的口径（不得擅改）

| # | 展品（Root 名） | 状态名 | 效果（本局内永久生效、可叠加） |
|---|---|---|---|
| 01 | `Exhibit_01_XianYuWang` 咸鱼王 | 咸鱼跃 | 移速 **×0.6**；跳跃高度 ×2.5（基础 1.2m → **3.0m**，可跳上 0.9m 展台、翻隔离柱；低顶房间由 CharacterController 顶住） |
| 02 | `Exhibit_02_SighCactus` 叹气仙人掌 | 逆骨 | **仅 WASD 前后左右全反**；鼠标视角不反；E 交互与跳跃正常 |
| 03 | `Exhibit_03_Router` 冒烟 Wi-Fi 路由器 | 断网 | 全屏阴间滤镜：青灰染色 + 暗角 + 滚动噪点 + 偶发横向抖动；**断裂花屏**：每 2.2~4.8s 抽一次、持续 0.10~0.24s，随机位置闪过 3~7 条横向撕裂条（黑条 / 青白过曝条 / 品红错位细条 / 横向拉丝噪点条，带水平错位）。不改任何玩法数值；**不接管计时** |
| 04 | `Exhibit_04_WhiteChicken` 一只白羽鸡 | 鸡叫 | 拾取瞬间一声长鸣「喔喔喔——」，之后**每 2.5~5s 随机一声鸡叫（音高 ±15%）无限循环**直到本局重置。占位合成音；用户后续丢素材到 `Assets/Resources/Audio/Chicken/ChickenCrow.(wav/ogg/mp3)` 替换长鸣、`Assets/Resources/Audio/Chicken/Clucks/` 任意多条替换循环「咯咯」（随机抽播），代码自动优先用素材、找不到才用合成占位 |
| 05 | `Exhibit_05_BittenNugget` 被咬了一口的鸡块 | 打鸡血 | 移速 **×1.7**；起步加速 0.45s、松手滑行 0.90s（脚底抹油刹不住）；与咸鱼跃叠乘 0.6 × 1.7 ≈ 1.02（叠加时滑行惯性保留） |
| 06 | `Exhibit_06_NaiDan` 奶蛋（后台真身） | 补钙 + 真假奶蛋 | 真身在后台原位：拾取 **+15s**（上限 240+15=255）。**前厅另有 3 个假奶蛋**：同款模型 + 同款色假展台，但**无灯柱 / 无展牌 / 无围栏 / 颜色偏灰**；交互提示与真品同为 `按 E 找回「奶蛋」`；拾取后**不显示任何文字**，只播「假提示音」（占位合成、二段下行锯齿音，可用 `Assets/Resources/Audio/SFX/FakeFail.(wav/ogg/mp3)` 替换）+ 彩纸炸开消散 + 时间 **-5s**，不计入收集数 |

### HUD 计时：指针秒表（**工程已落地，本次不再改**）

- `Assets\Scripts\UI\StopwatchTimerView.cs` 已含 `StopwatchTimerView` + `StopwatchStarter` + `StopwatchBootstrap`，进入 `Whitebox` 场景自动创建，`FindObjectOfType<TimerCardView>(true)` 找到旧数字计时牌并隐藏，沿用其锚点 / pivot / 坐标，表盘 190×190。
- 表盘 `UI_Clock_Dial` + 单根 `UI_Clock_Hands`，从 `Resources/UI/Clock/...` 读取（已导入），读不到时用代码生成圆形表盘+指针兜底。
- **无任何数字读数**：指针角度 = `360° × 剩余时间 ÷ 总时长`，满 240s 指 12 点，随时间**顺时针**扫完一圈（12→3→6→9→12）；+15s 奖励会略过 12 点。
- 最后 30 秒：指针转红闪烁 + 表盘轻微脉动。
- 工程版里带 `#if UNITY_EDITOR` 的临时调试键：**F9 = +15s、F10 = -5s**（反射改 `TimeRemaining`）。验收期间保留用来加速验证；**全部验收通过后删除** `Update()` 里 F9/F10 两行、`DebugAdjustTime` 方法以及顶部 `using System.Reflection;`（`using System;` 若不再使用也一并删）。

叠加规则：全部永久保留到本局结束；移速/跳跃按乘法；其余为开关或一次性触发。三结局规则、240s 限时、展品/电闸/门锁逻辑均不变。

---

## 三、项目现状核对（2026-12-30）

| 项 | 现状 | 本方案怎么用 |
|---|---|---|
| 6 件展品根节点 | `Exhibits` 下 `Exhibit_01_XianYuWang`…`Exhibit_06_NaiDan`，挂 `ExhibitPickup`（`exhibitIndex` 1–6 与表格一一对应），模型子物体名 `Model`（FBX 实例，本地坐标 0） | 无需改场景；`FakeNaiDanSpawner` 克隆的就是 `Model` |
| 核心展台 | `Pedestals_Collectible` 下 `Pedestal_01..06`（`P_Whitebox_Pedestal` 预制体实例，运行时对象名就是 `Pedestal_06`） | `FindPedestalMaterial()` 用修正版（见 §4.3） |
| 玩家 | `PlayerSpawner`（ExecutionOrder -100）在 `Awake` 从 `Resources/P_FirstPersonPlayer` 生成，并覆盖 `walkSpeed=5 / runSpeed=8` | 移速按 5 / 8 乘倍率：咸鱼跃 3.0 / 4.8，打鸡血 8.5 / 13.6 |
| HUD | `GameHud` 在场景内，`HUD_Canvas` sortingOrder=10；计时牌 `TimerCardView` 为独立 Prefab 实例 | 秒表已隐藏它；GameHud 启动有一条既有警告 `[GameHud] 存在未绑定的独立 HUD 实例`，与本系统无关，不要动 |
| 秒表 | `Assets\Scripts\UI\StopwatchTimerView.cs` 已存在（顺时针、沿用计时牌 pivot、F9/F10 调试键）；`Assets\Resources\UI\Clock\` 两张 PNG 已导入；日志无报错 | **不要覆盖**；只做 §4.4 的收尾清理 |
| 资源目录 | `Assets\Resources\UI\Clock\` 已有贴图；`Assets\Resources\Audio\Chicken\`、`...\SFX\` 存在，`Chicken\Clucks` **不存在** | 实施时新建 `Assets\Resources\Audio\Chicken\Clucks\` |
| 交接包脚本 | `Docs\交接提示词\scripts\` 9 个 .cs：6 个新增 + `FirstPersonController.cs`、`MuseumGameState.cs`（对工程旧版的超集）+ `StopwatchTimerView.cs`（**旧版，弃用**） | 照 §4 投放 |
| 编辑器 | Unity 2022.3.15f1c1 正在运行并打开 `Whitebox` 场景，日志无 `error CS` | **先退出 Play 模式再投放** |

---

## 四、文件投放清单（相对工程根目录）

> 顺序：先退出 Play 模式 → 备份 2 个待覆盖文件为 `*.bak` → 新建 `Clucks` 目录 → 复制 6 个新脚本 → 覆盖 2 个文件 → 做 §4.2~4.4 的小改 → 回 Unity 等自动重编译。

### 4.1 新增 6 个脚本（源：本目录 `scripts\`）

| 源文件 | 目标路径 | 作用 |
|---|---|---|
| `PlayerEffects.cs` | `Assets/Scripts/Gameplay/PlayerEffects.cs` | 效果状态机 + 场景自举（`EffectSystemStarter` / `EffectSystemBootstrap`） |
| `EerieOverlay.cs` | `Assets/Scripts/Gameplay/EerieOverlay.cs` | 「断网」全屏滤镜 + 断裂花屏条带（**复制后按 §4.2 改一行**） |
| `ChickenCluckSfx.cs` | `Assets/Scripts/Gameplay/ChickenCluckSfx.cs` | 「鸡叫」占位合成音 + Resources 素材覆盖 |
| `PlaceholderSfx.cs` | `Assets/Scripts/Gameplay/PlaceholderSfx.cs` | 假奶蛋「假提示音」占位合成 + Resources 覆盖 |
| `FakeNaiDanPickup.cs` | `Assets/Scripts/Interaction/FakeNaiDanPickup.cs` | 假奶蛋交互（无文字，只音效 + -5s） |
| `FakeNaiDanSpawner.cs` | `Assets/Scripts/Gameplay/FakeNaiDanSpawner.cs` | 运行时在前厅生成 3 个假奶蛋（**复制后按 §4.3 换一个方法**） |

**不要复制** `scripts\StopwatchTimerView.cs`（工程已有更新版）。

### 4.1b 替换 2 个已有文件（先备份为 `.bak`）

| 源文件 | 目标路径 | 改动 |
|---|---|---|
| `FirstPersonController.cs` | `Assets/Scripts/Player/FirstPersonController.cs` | 水平速度改为带加速/减速的惯性模型（默认 0.06/0.08s 手感与原版一致）；读取 `PlayerEffects` 倍率/反转；跳跃乘高度 |
| `MuseumGameState.cs` | `Assets/Scripts/Gameplay/MuseumGameState.cs` | 新增 `AddTime(float)`；`ResetAll()` 追加 `PlayerEffects.ResetIfAny()` 与 `FakeNaiDanSpawner.ResetAll()`（**替换后按 §4.4 加一行 `[ContextMenu]`**） |

两文件已核对为工程现版的超集，直接覆盖即可；若覆盖前发现文件与上表描述不符（被其他 Agent 改过），按增量合并，不要盲覆盖。

### 4.2 `EerieOverlay.cs`：滤镜层级 50 → 9

`Build()` 里把

```csharp
_canvas.sortingOrder = 50; // 高于 HUD_Canvas(10)，低于结算层（若后续新增请设为 >50）
```

改为

```csharp
_canvas.sortingOrder = 9; // 低于 HUD_Canvas(10)：滤镜只罩 3D 画面，秒表/准星/Toast 保持清晰；以后结算层请设 ≥20
```

### 4.3 `FakeNaiDanSpawner.cs`：替换 `FindPedestalMaterial()`

把原方法整段替换为：

```csharp
private static Material FindPedestalMaterial()
{
    string[] names = { "Pedestal_06", "Pedestal_01" };
    for (int i = 0; i < names.Length; i++)
    {
        GameObject go = GameObject.Find(names[i]);
        if (go == null) continue;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material mat = r.sharedMaterial;
            if (mat == null || mat.shader == null) continue;
            string sh = mat.shader.name;
            if (sh.Contains("TextMeshPro") || sh.Contains("TMP")) continue;              // 跳过铭牌字体材质
            if (mat.HasProperty("_BaseColor") || mat.HasProperty("_Color")) return mat;   // 台身素体材质
        }
    }
    return null; // 找不到时假展台保留 CreatePrimitive 默认白材质
}
```

其余逻辑不动（`Model` 查找、克隆、0.9 偏移、灰度 `_BaseColor=0.62`、净空检查、5 个候选点）。

### 4.4 `MuseumGameState.cs` 与 `StopwatchTimerView.cs` 的小改

1. `MuseumGameState.cs`：`public void ResetAll()` 上方加一行，便于 Play 时从 Inspector 触发验收第 12 条（保留不影响构建）：
   ```csharp
   [ContextMenu("ResetAll（调试）")]
   public void ResetAll()
   ```
2. `StopwatchTimerView.cs`：**验收阶段不动**（F9/F10 继续当调试键用）；全部验收通过后按 §2 最后一段清理调试代码。

### 4.5 新建素材投放目录

```
Assets\Resources\Audio\Chicken\Clucks\      ← 新建空目录（放循环「咯咯」素材，任意多条）
```

已有：`Assets\Resources\Audio\Chicken\`、`Assets\Resources\Audio\SFX\`、`Assets\Resources\UI\Clock\`（两张 PNG）。

---

## 五、运行时行为（自举，场景零改动）

1. 进入 `Whitebox` → `EffectSystemBootstrap` 监听 `sceneLoaded` → 生成 `__EffectSystem`（挂 `EffectSystemStarter`）；秒表另由 `StopwatchBootstrap` 生成 `__StopwatchSystem`，互不依赖。
2. `EffectSystemStarter.Start()`：挂 `PlayerEffects` 并订阅 `ExhibitPickup.Picked` → `FakeNaiDanSpawner.SpawnAll()`。
3. 假奶蛋候选点（按顺序取前 3 个净空点，落点上方 1.1m 处半径 0.62m `OverlapSphere` 净空检查，被占自动顺延）：
   - `(-18.8, 0, 0.6)` 左北房
   - `(13.4, 0, -1.6)` 右北房
   - `(17.5, 0, -5.5)` 右外大房
   - 备选：`(-18.8, 0, -13.2)` 左南房、`(6.2, 0, -5.6)` 中庭
   - Console 出现 `[FakeNaiDanSpawner] 已在前厅放置 3 个假奶蛋。` 为正常；出现「顺延 / 仅放置了」需按日志换点。
4. 假奶蛋根物体名 `FakeNaiDan_01..03`，不参与 `MuseumGameState.RecountExhibits()` 与 `CollectCardView`（只认 `ExhibitPickup`）。
5. 滤镜 Canvas sortingOrder=9（HUD 之下），全部图层 `raycastTarget=false`，不挡准星射线。
6. `MainMenu` 等其他场景不触发（按场景名 `Whitebox` 过滤）。
7. Toast 顺序：`MuseumGameState` 先显示「已找回「X」（n/6）」，随后 `PlayerEffects` 的「获得状态…」Toast 覆盖它（验收第 11 条）；假奶蛋 Toast 保持沉默。

---

## 六、验收清单（逐条进 Play 模式验证，F9/F10 可加速）

1. 进游戏：旧的数字「闭馆剩余 04:00」计时牌消失，原位置出现**表盘+指针秒表**，没有任何数字；等 10 秒指针明显转动（240s 一圈，**顺时针**）。
2. 剩余 ≤30s 时指针转红闪 + 表盘轻微脉动；时间到 0 后正常触发原超时逻辑（可用 F10 逼近）。
3. Console 有「已在前厅放置 3 个假奶蛋」；跑一圈左北/右北/右外大房能看到 3 个奶蛋：**没有灯柱、没有展牌、没有围栏、颜色略灰、假展台与真展台同色系**（不出现铭牌字色/白色块）。
4. 按 E 拾取任一假奶蛋：**屏幕不出现任何文字 Toast**，只听到占位「假提示音」，彩纸炸开消失，倒计时（看秒表指针）越过约 5 秒，HUD 计数不增加。
5. 拾取后台真奶蛋：Toast「获得状态「补钙」：时间 +15 秒（真奶蛋）」，秒表指针微微过 12 点（用 F9 可提前观察）。
6. 拾取仙人掌：W 往后、S 往前、A 往右、D 往左；鼠标环视正常；E / 空格正常。
7. 拾取路由器：画面青灰+暗角+噪点，并每隔几秒出现一次 0.1~0.25s 的**横向撕裂条/花屏**；秒表、准星、Toast 保持清晰不被压暗。
8. 拾取白羽鸡：立刻一声长鸣（占位合成音），之后每隔几秒随机鸡叫（占位）；`ResetAll()` 后停止。往 `Resources/Audio/Chicken/Clucks/` 丢 1 条以上音频再进 Play，应改用该素材，不再用合成音。
9. 拾取咸鱼王：走/跑都 ×0.6；空格能跳到约 3.0m（可站上 0.9m 展台）；低天花板房间会被顶住不穿模。
10. 拾取鸡块：速度 ×1.7，松手滑行约 0.9s、起步约 0.45s 到全速；再拾取咸鱼王后速度回到约 1.02×，且保留 3.0m 高跳。
11. 拾取顺序与 Toast：每件拾取后「已找回…」会被对应状态 Toast 覆盖（假奶蛋除外，静默）。
12. Play 中选中 `MuseumGameState` → 组件菜单点 `ResetAll（调试）` → 所有效果清零（速度/跳跃/反转/滤镜+花屏/鸡叫/时间），3 个假奶蛋重新出现，秒表回到满格。
13. 回主菜单再进 `Whitebox` 重开 → 一切正常，场景内只应有 3 个 `FakeNaiDan_0x`，秒表只有 1 个。

---

## 七、可调参数

| 参数 | 位置 | 默认值 |
|---|---|---|
| 咸鱼减速倍率 / 跳跃高度倍率 | `PlayerEffects.XianYuSlowMul / XianYuJumpHeightMul` | 0.6 / 2.5（1.2m→3.0m） |
| 鸡血增速倍率 / 加速时间 / 滑行时间 | `PlayerEffects.NuggetSpeedMul / NuggetAccelTime / NuggetDecelTime` | 1.7 / 0.45s / 0.90s |
| 真奶蛋加时 / 假奶蛋扣时 | `PlayerEffects.RealNaiDanBonusSeconds`、`FakeNaiDanPickup.penaltySeconds` | 15s / 5s（加时上限 `durationSeconds+15`） |
| 鸡叫间隔 | `ChickenCluckSfx.Update` 的 `Random.Range(2.5f, 5.0f)` | 2.5~5s |
| 秒表尺寸 / 告警阈值 | `StopwatchTimerView.stopwatchSize / warningSeconds` | 190 / 30s |
| 滤镜染色/暗角/噪点/抖动 | `EerieOverlay.Build() / Update()` | 见脚本 |
| 断裂花屏频率/时长/条数 | `EerieOverlay.Update` 的 `Random.Range(2.2f, 4.8f)`、`0.10~0.24f`、`BarCount=7` | 见脚本 |
| 滤镜 Canvas 排序 | `EerieOverlay.Build()` 的 `sortingOrder` | **9**（HUD 10 之下） |
| 假奶蛋点位 | `FakeNaiDanSpawner.Candidates` | 5 个候选，取前 3 个净空 |

---

## 八、回滚（先备份 `.bak` 再实施）

```powershell
$root = 'C:\Users\Administrator\Desktop\MidnightMuseum'

# 实施前备份（只备份被整文件替换的 2 个）
Copy-Item "$root\Assets\Scripts\Player\FirstPersonController.cs" "$root\Assets\Scripts\Player\FirstPersonController.cs.bak" -Force
Copy-Item "$root\Assets\Scripts\Gameplay\MuseumGameState.cs" "$root\Assets\Scripts\Gameplay\MuseumGameState.cs.bak" -Force

# 回滚：只删本次新增的 6 个脚本（不要动 StopwatchTimerView.cs）
Remove-Item "$root\Assets\Scripts\Gameplay\PlayerEffects.cs","$root\Assets\Scripts\Gameplay\EerieOverlay.cs","$root\Assets\Scripts\Gameplay\ChickenCluckSfx.cs","$root\Assets\Scripts\Gameplay\PlaceholderSfx.cs","$root\Assets\Scripts\Gameplay\FakeNaiDanSpawner.cs","$root\Assets\Scripts\Interaction\FakeNaiDanPickup.cs" -ErrorAction SilentlyContinue
# 还原被替换的 2 个文件
Move-Item "$root\Assets\Scripts\Player\FirstPersonController.cs.bak" "$root\Assets\Scripts\Player\FirstPersonController.cs" -Force
Move-Item "$root\Assets\Scripts\Gameplay\MuseumGameState.cs.bak" "$root\Assets\Scripts\Gameplay\MuseumGameState.cs" -Force
```

回滚后：秒表照常工作（工程自带版本），数字计时牌恢复显示，其他场景不受影响。

---

## 九、注意

- **先退出 Play 再投放脚本**；复制完回 Unity 等域重载/重编译。
- 若 Unity 报编译错，优先查是否同时存在同名类（工程目前已确认没有 `PlayerEffects / EerieOverlay / ChickenCluckSfx / PlaceholderSfx / FakeNaiDanPickup / FakeNaiDanSpawner`）。
- `StopwatchTimerView` 通过 `FindObjectOfType<TimerCardView>(true)` 找旧计时牌并隐藏；若以后计时牌 Prefab 改名/换类，请同步改 `Build()` 里的查找逻辑。
- 秒表贴图读取路径是 `Resources/UI/Clock/UI_Clock_Dial` 与 `UI_Clock_Hands`；如改名，改 `EnsureSprites()`。
- 假奶蛋与白羽鸡的音效无素材时用合成占位（`ChickenCluckSfx`、`PlaceholderSfx`），把素材丢进 `Resources/Audio/...` 即自动生效，不改代码；`Clucks` 目录需先建。
- 滤镜 Canvas 排序=9（HUD 10 之上才对玩家可见的提示类不要低于 9；以后结算面板请设 ≥20）。
- 本方案不动 `GameHud`、`TimerCardView`、`ExhibitPickup`、场景与 Prefab；`GameHud` 那条既有的「未绑定独立 HUD 实例」警告不属于本次范围。
- 已知环境记录：编辑器日志里出现过 `[WhiteboxBuilder] 生成失败: ... during play mode`，属误在 Play 中触发场景重建，不在本系统范围；做验收时别点场景构建菜单。