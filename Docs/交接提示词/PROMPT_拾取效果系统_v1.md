# PROMPT · 核心展品拾取效果系统 v1（《午夜跑路博物馆》）

> 交接对象：负责 Unity 工程落地的 Agent / 自己照做
> 工程路径：`C:\Users\Administrator\Desktop\MidnightMuseum`（Unity 2022.3 / URP / 场景 `Assets/Scenes/Whitebox.unity`）
> 配套脚本：本目录下 `scripts\`（直接复制 / 覆盖，无需改场景）

---

## 一、目标（一句话）

6 件核心展品拾取后各触发一个**永久叠加**的「打工人症状」，只靠脚本运行时自举，不改场景、不新增美术/音频素材。

## 二、最终确认的效果口径（已和用户对齐，不得擅改）

| # | 展品（Root 名） | 状态名 | 效果（本局内永久生效、可叠加） |
|---|---|---|---|
| 01 | `Exhibit_01_XianYuWang` 咸鱼王 | 咸鱼跃 | 移速 **×0.6**；跳跃高度 ×2.5（基础 1.2m → **3.0m**，能跳上展台、翻隔离柱，头碰过梁/吊顶由 CharacterController 自动顶住） |
| 02 | `Exhibit_02_SighCactus` 叹气仙人掌 | 逆骨 | **仅 WASD 前后左右全反**；鼠标视角不反，E 交互与跳跃正常 |
| 03 | `Exhibit_03_Router` 冒烟 Wi-Fi 路由器 | 断网 | 全屏阴间滤镜：青灰染色 + 暗角 + 滚动噪点 + 偶发横向抖动；**HUD 计时牌每 2~4s 乱码 0.3s**；不改任何玩法数值 |
| 04 | `Exhibit_04_WhiteChicken` 一只白羽鸡 | 鸡叫 | 拾取瞬间一声长鸣「喔喔喔——」，之后**每 2.5~5s 随机一声鸡叫（音高 ±15%）无限循环**，直到本局重置；音效由代码合成（`AudioClip.Create`），不引入外部素材 |
| 05 | `Exhibit_05_BittenNugget` 被咬了一口的鸡块 | 打鸡血 | 移速 **×1.7**；起步加速 0.45s、松手滑行 0.90s（脚底抹油刹不住）；与咸鱼跃叠乘 0.6 × 1.7 ≈ 1.02 |
| 06 | `Exhibit_06_NaiDan` 奶蛋（后台真身） | 补钙 | 时间 **+15s**（上限 240+15）。**真身只在后台原位**；**前厅另有 3 个假奶蛋**：外观同款模型+同款假展台，但无灯柱 / 无展牌 / 无围栏 / 颜色偏灰；交互提示与真品同为 `按 E 找回「奶蛋」`；拾取后 Toast「假的！这不是真奶蛋（时间 -5 秒）」、时间 **-5s**、假身消失、不计入收集数 |

叠加规则：全部永久保留到本局结束；移速/跳跃按乘法；其余为开关或一次性触发。三结局规则、240s 限时、展品/电闸/门锁逻辑均不变。

## 三、文件投放清单（相对工程根目录）

**新增 5 个文件，放到 `Assets/Scripts/`：**

| 源文件（本目录 scripts\） | 目标路径 | 作用 |
|---|---|---|
| `PlayerEffects.cs` | `Assets/Scripts/Gameplay/PlayerEffects.cs` | 效果状态机 + 场景自举（`EffectSystemStarter` / `EffectSystemBootstrap`） |
| `EerieOverlay.cs` | `Assets/Scripts/Gameplay/EerieOverlay.cs` | 「断网」UGUI 全屏滤镜 + 计时牌乱码 |
| `ChickenCluckSfx.cs` | `Assets/Scripts/Gameplay/ChickenCluckSfx.cs` | 「鸡叫」合成音效循环 |
| `FakeNaiDanPickup.cs` | `Assets/Scripts/Interaction/FakeNaiDanPickup.cs` | 假奶蛋交互组件（实现 `IInteractable`） |
| `FakeNaiDanSpawner.cs` | `Assets/Scripts/Gameplay/FakeNaiDanSpawner.cs` | 运行时在前厅生成 3 个假奶蛋 |

**替换 2 个已有文件（先备份原文件为 `*.bak`）：**

| 源文件 | 目标路径 | 改动 |
|---|---|---|
| `FirstPersonController.cs` | `Assets/Scripts/Player/FirstPersonController.cs` | 水平速度改为带加速/减速的惯性模型（默认 0.06/0.08s 手感与原版一致）；读取 `PlayerEffects` 的倍率/反转；跳跃乘高度 |
| `MuseumGameState.cs` | `Assets/Scripts/Gameplay/MuseumGameState.cs` | 新增 `AddTime(float)`；`ResetAll()` 追加 `PlayerEffects.ResetIfAny()` 与 `FakeNaiDanSpawner.ResetAll()` |

> 如工程里这两个文件已被其他 Agent 改过，请以当前文件为基线合并本清单中的增量，不要整文件盲覆盖。

## 四、运行时行为（全部自举，场景零改动）

1. 进入 `Whitebox` 场景 → `EffectSystemBootstrap` 监听 `sceneLoaded` → 生成 `__EffectSystem`（挂 `EffectSystemStarter`）。
2. `Start()`：挂 `PlayerEffects` 并订阅 `ExhibitPickup.Picked`；调 `FakeNaiDanSpawner.SpawnAll()`。
3. 假奶蛋候选点（按顺序取前 3 个净空点，落点前做 0.62m 半径 `OverlapSphere` 净空检查，被占自动顺延）：
   - `(-18.8, 0, 0.6)` 左北房
   - `(13.4, 0, -1.6)` 右北房
   - `(17.5, 0, -5.5)` 右外大房
   - 备选：`(-18.8, 0, -13.2)` 左南房、`(6.2, 0, -5.6)` 中庭
   - Console 出现 `[FakeNaiDanSpawner] 已在前厅放置 3 个假奶蛋。` 为正常；出现「顺延 / 仅放置了」需按日志换点。
4. 假奶蛋根物体名 `FakeNaiDan_01..03`，不参与 `MuseumGameState.RecountExhibits()`（它只认 `ExhibitPickup`）。
5. 滤镜是自建 Canvas（sortingOrder 50，高于 `HUD_Canvas` 的 10），不挡射线（所有图层 `raycastTarget=false`）。
6. `MainMenu` 等其他场景不触发任何逻辑（按场景名 `Whitebox` 过滤）。

## 五、验收清单（逐条进 Play 模式验证）

1. 进游戏 → Console 有「已在前厅放置 3 个假奶蛋」；跑一圈左北/右北/右外大房能看到 3 个奶蛋：**没有灯柱、没有展牌、没有围栏、颜色略灰**。
2. 按 E 拾取任一假奶蛋 → Toast「假的！这不是真奶蛋（时间 -5 秒）」，倒计时立刻少 5 秒，HUD 计数不增加，假身消失。
3. 拾取任意展品 → 先弹「已找回…」，随后被对应状态 Toast 覆盖（如「获得状态「逆骨」…」）。
4. 拾取仙人掌后：W 往后、S 往前、A 往右、D 往左；鼠标环视正常；E / 空格正常。
5. 拾取路由器后：画面青灰+暗角+噪点，计时牌每几秒乱码 0.3s 左右并自动恢复；其他数值不变。
6. 拾取白羽鸡后：立刻一声长鸣，之后每隔几秒随机鸡叫一声，持续不断；`ResetAll()` 后停止。
7. 拾取咸鱼王后：走/跑都变慢（×0.6）；空格能跳到约 3.0m（能站上 0.9m 展台）；在低天花板房间头会被顶住不穿模。
8. 拾取鸡块后：速度明显变快（×1.7），松手会滑一段约 0.9s、起步约 0.45s 才到全速；再拾取咸鱼王后速度恢复到约 1.02×，且保留 3.0m 高跳。
9. 拾取后台真奶蛋 → 时间 +15s（上限 255s），不再扣时间。
10. 调 `MuseumGameState.ResetAll()` → 所有效果清零（速度/跳跃/反转/滤镜/鸡叫/时间），3 个假奶蛋重新出现。
11. 返回主菜单再进 `Whitebox` 重开一局 → 一切正常，无重复生成（场景内只应有 3 个 `FakeNaiDan_0x`）。

## 六、可调参数（都在脚本顶部常量里）

| 参数 | 位置 | 默认值 |
|---|---|---|
| 咸鱼减速倍率 / 跳跃高度倍率 | `PlayerEffects.XianYuSlowMul / XianYuJumpHeightMul` | 0.6 / 2.5（1.2m→3.0m） |
| 鸡血增速倍率 / 加速时间 / 滑行时间 | `PlayerEffects.NuggetSpeedMul / NuggetAccelTime / NuggetDecelTime` | 1.7 / 0.45s / 0.90s |
| 真奶蛋加时 / 假奶蛋扣时 | `PlayerEffects.RealNaiDanBonusSeconds`、`FakeNaiDanPickup.penaltySeconds` | 15s / 5s |
| 鸡叫间隔 | `ChickenCluckSfx.Update` 中 `Random.Range(2.5f, 5.0f)` | 2.5~5s |
| 滤镜强度（染色/暗角/噪点/抖动） | `EerieOverlay.Build()/Update()` 内颜色与幅度 | 见脚本 |
| 假奶蛋点位 | `FakeNaiDanSpawner.Candidates` | 5 个候选，取前 3 个净空 |

## 七、回滚

```powershell
$root = 'C:\Users\Administrator\Desktop\MidnightMuseum'
# 删除新增 5 个脚本
Remove-Item "$root\Assets\Scripts\Gameplay\PlayerEffects.cs","$root\Assets\Scripts\Gameplay\EerieOverlay.cs","$root\Assets\Scripts\Gameplay\ChickenCluckSfx.cs","$root\Assets\Scripts\Gameplay\FakeNaiDanSpawner.cs","$root\Assets\Scripts\Interaction\FakeNaiDanPickup.cs" -ErrorAction SilentlyContinue
# 还原被替换的 2 个文件（实施前先备份为 .bak）
Move-Item "$root\Assets\Scripts\Player\FirstPersonController.cs.bak" "$root\Assets\Scripts\Player\FirstPersonController.cs" -Force
Move-Item "$root\Assets\Scripts\Gameplay\MuseumGameState.cs.bak" "$root\Assets\Scripts\Gameplay\MuseumGameState.cs" -Force
```

## 八、注意

- 复制后若 Unity 报编译错，优先检查是否同时存在旧的同名类（例如工程里已有别的 `PlayerEffects` / `EerieOverlay`）。
- `EerieOverlay` 的 `sortingOrder=50` 会盖在 HUD 上；如果后续加了结算面板，结算 Canvas 排序值请设为 >50。
- 滤镜使用 `TimerCardView` 下名字含 `value` 的 Text 做乱码替换，若 HUD Prefab 改过命名需同步改 `ResolveTimerText()`。
- 咸鱼王跳跃巡游若后续另行接入，不改本系统；它与本系统没有代码耦合。