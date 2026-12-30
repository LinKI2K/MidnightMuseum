# PROMPT · 核心展品拾取效果系统 v1.1（《午夜跑路博物馆》）

> 交接对象：负责 Unity 工程落地的 Agent / 自己照做
> 工程路径：`C:\Users\Administrator\Desktop\MidnightMuseum`（Unity 2022.3 / URP / 场景 `Assets\Scenes\Whitebox.unity`）
> 配套脚本：本目录下 `scripts\`（复制 / 覆盖即可，**不改场景、不改 Prefab**）
> v1.1 修订（2026-12-30，按用户确认）：① 计时从数字「计时牌」改为**指针秒表**（无数字，只能估测）；② 「断网」去掉计时牌乱码，改为阴间滤镜 + **断裂花屏**；③ 白羽鸡鸡叫改为占位合成音（可放素材覆盖）；④ 假奶蛋**不弹任何文字 Toast**，改为播占位音效提示「假的」，仍 -5 秒。

---

## 一、目标（一句话）

6 件核心展品拾取后各触发一个**永久叠加**的「打工人症状」；HUD 计时改为指针秒表；全部运行时自举，不新增音频/模型素材（秒表贴图沿用 2026-12-29 已定稿的 `UI_Clock_Dial / UI_Clock_Hands`）。

## 二、最终确认的口径（已和用户对齐，不得擅改）

| # | 展品（Root 名） | 状态名 | 效果（本局内永久生效、可叠加） |
|---|---|---|---|
| 01 | `Exhibit_01_XianYuWang` 咸鱼王 | 咸鱼跃 | 移速 **×0.6**；跳跃高度 ×2.5（基础 1.2m → **3.0m**，可跳上展台、翻隔离柱；头碰过梁/吊顶由 CharacterController 自动顶住） |
| 02 | `Exhibit_02_SighCactus` 叹气仙人掌 | 逆骨 | **仅 WASD 前后左右全反**；鼠标视角不反；E 交互与跳跃正常 |
| 03 | `Exhibit_03_Router` 冒烟 Wi-Fi 路由器 | 断网 | 全屏阴间滤镜：青灰染色 + 暗角 + 滚动噪点 + 偶发横向抖动；**加上「断裂花屏」**：每 2.2~4.8s 抽一次、持续 0.10~0.24s，屏幕随机位置闪过 3~7 条横向撕裂条（黑条 / 青白过曝条 / 品红错位细条 / 横向拉丝噪点条，带水平错位）。**不再**接管计时。不改任何玩法数值 |
| 04 | `Exhibit_04_WhiteChicken` 一只白羽鸡 | 鸡叫 | 拾取瞬间一声长鸣「喔喔喔——」，之后**每 2.5~5s 随机一声鸡叫（音高 ±15%）无限循环**直到本局重置。**音效为占位合成音**，用户后续自行找素材：丢到 `Assets/Resources/Audio/Chicken/ChickenCrow.(wav/ogg/mp3)` 替换长鸣、丢到 `Assets/Resources/Audio/Chicken/Clucks/` 任意多条替换循环「咯咯」（随机抽播），代码自动优先用素材、找不到才用合成占位 |
| 05 | `Exhibit_05_BittenNugget` 被咬了一口的鸡块 | 打鸡血 | 移速 **×1.7**；起步加速 0.45s、松手滑行 0.90s（脚底抹油刹不住）；与咸鱼跃叠乘 0.6 × 1.7 ≈ 1.02 |
| 06 | `Exhibit_06_NaiDan` 奶蛋（后台真身） | 补钙 + 真假奶蛋 | 真身只在后台原位：拾取 **+15s**（上限 240+15）。**前厅另有 3 个假奶蛋**：同款模型+同款色假展台，但**无灯柱 / 无展牌 / 无围栏 / 颜色偏灰**；交互提示与真品同为 `按 E 找回「奶蛋」`；拾取后**不显示任何文字**，只播「假提示音」（占位合成、二段下行锯齿音，用户后续可放 `Assets/Resources/Audio/SFX/FakeFail.(wav/ogg/mp3)` 替换）+ 彩纸炸开消散 + 时间 **-5s**，不计入收集数 |

### HUD 计时：数字计时牌 → 指针秒表（v1.1）

- 找到旧 `TimerCardView` 并**隐藏**（`SetActive(false)`），在它原来的锚点位置放一个 190×190 的指针秒表（`StopwatchTimerView`，自建 UGUI，不依赖 Prefab）。
- 表盘 `UI_Clock_Dial`（做旧金框 + 纯白盘面）+ 单根 `UI_Clock_Hands`（黑色指针，指上，hub 居中）。
- **无任何数字读数**：指针角度 = `360° × 剩余时间 ÷ 总时长`（满 240s 指 12 点，逆时针走完一圈 = 0；+15s 奖励会略微过 12 点）。玩家只能看指针位置估时间。
- 最后 30 秒：指针转红闪烁 + 表盘轻微脉动（仍无数字）。
- 贴图从 `Resources/UI/Clock/UI_Clock_Dial` 与 `Resources/UI/Clock/UI_Clock_Hands` 加载（已由本轮放入工程，见第三节）；找不到时用代码生成的圆形表盘+指针兜底，不空窗。

叠加规则：全部永久保留到本局结束；移速/跳跃按乘法；其余为开关或一次性触发。三结局规则、240s 限时、展品/电闸/门锁逻辑均不变。

## 三、资源准备（本轮已替你放好，落地前先确认存在）

| 位置 | 文件 | 说明 |
|---|---|---|
| `Assets/UI/Clock/` | `UI_Clock_Dial.png`、`UI_Clock_Hands.png`、`UI_Clock_Preview.png`、`_align_clock.py` | 用 12-29 的对齐脚本重新生成的定稿秒表素材（1024×1024 透明底、圆心/轴心居中） |
| `Assets/Resources/UI/Clock/` | `UI_Clock_Dial.png`、`UI_Clock_Hands.png` | 同一份贴图的副本，供 `Resources.Load<Texture2D>("UI/Clock/...")` 运行时读取（Unity 默认按 Texture 导入即可，无需改 Sprite 类型） |
| `Assets/Resources/Audio/Chicken/`、`Assets/Resources/Audio/SFX/` | （空目录） | 用户后续补素材的投放位：`ChickenCrow`、`Clucks/*`、`SFX/FakeFail` |

> 若 Unity 尚未刷新 `Resources` 目录：回到编辑器点一下 Refresh（Ctrl+R）让 Unity 生成 .meta 并导入即可。

## 四、文件投放清单（相对工程根目录）

**新增 7 个脚本：**

| 源文件（本目录 scripts\） | 目标路径 | 作用 |
|---|---|---|
| `PlayerEffects.cs` | `Assets/Scripts/Gameplay/PlayerEffects.cs` | 效果状态机 + 场景自举（`EffectSystemStarter` / `EffectSystemBootstrap`） |
| `EerieOverlay.cs` | `Assets/Scripts/Gameplay/EerieOverlay.cs` | 「断网」UGUI 全屏滤镜 + 断裂花屏条带（不含计时逻辑） |
| `ChickenCluckSfx.cs` | `Assets/Scripts/Gameplay/ChickenCluckSfx.cs` | 「鸡叫」占位合成音 + Resources 素材覆盖 |
| `PlaceholderSfx.cs` | `Assets/Scripts/Gameplay/PlaceholderSfx.cs` | 假奶蛋「假提示音」占位合成 + Resources 覆盖 |
| `StopwatchTimerView.cs` | `Assets/Scripts/UI/StopwatchTimerView.cs` | 指针秒表 HUD（自带 `StopwatchBootstrap` 独立自举，不依赖本系统，可单独落地） |
| `FakeNaiDanPickup.cs` | `Assets/Scripts/Interaction/FakeNaiDanPickup.cs` | 假奶蛋交互（无文字，只音效 + -5s） |
| `FakeNaiDanSpawner.cs` | `Assets/Scripts/Gameplay/FakeNaiDanSpawner.cs` | 运行时在前厅生成 3 个假奶蛋 |

**替换 2 个已有文件（先备份原文件为 `*.bak`）：**

| 源文件 | 目标路径 | 改动 |
|---|---|---|
| `FirstPersonController.cs` | `Assets/Scripts/Player/FirstPersonController.cs` | 水平速度改为带加速/减速的惯性模型（默认 0.06/0.08s 手感与原版一致）；读取 `PlayerEffects` 倍率/反转；跳跃乘高度 |
| `MuseumGameState.cs` | `Assets/Scripts/Gameplay/MuseumGameState.cs` | 新增 `AddTime(float)`；`ResetAll()` 追加 `PlayerEffects.ResetIfAny()` 与 `FakeNaiDanSpawner.ResetAll()` |

> 如这两个文件已被其他 Agent 改过，请以当前文件为基线合并增量，不要整文件盲覆盖。

## 五、运行时行为（自举，场景零改动）

1. 进入 `Whitebox` 场景 → `EffectSystemBootstrap` 监听 `sceneLoaded` → 生成 `__EffectSystem`（挂 `EffectSystemStarter`）。
2. `Start()`：挂 `PlayerEffects` 并订阅 `ExhibitPickup.Picked` → `FakeNaiDanSpawner.SpawnAll()`。秒表另由 `StopwatchBootstrap`（同一个 `StopwatchTimerView.cs`）独立自举，详见 `PROMPT_秒表计时器_v1.md`。
3. 假奶蛋候选点（按顺序取前 3 个净空点，落点前 0.62m 半径 `OverlapSphere` 净空检查，被占自动顺延）：
   - `(-18.8, 0, 0.6)` 左北房
   - `(13.4, 0, -1.6)` 右北房
   - `(17.5, 0, -5.5)` 右外大房
   - 备选：`(-18.8, 0, -13.2)` 左南房、`(6.2, 0, -5.6)` 中庭
   - Console 出现 `[FakeNaiDanSpawner] 已在前厅放置 3 个假奶蛋。` 为正常；出现「顺延 / 仅放置了」需按日志换点。
4. 假奶蛋根物体名 `FakeNaiDan_01..03`，不参与 `MuseumGameState.RecountExhibits()`（只认 `ExhibitPickup`）。
5. 滤镜无文字元素：自建 Canvas sortingOrder 50（高于 `HUD_Canvas` 10），全部图层 `raycastTarget=false`，不挡准星射线。
6. `MainMenu` 等其他场景不触发（按场景名 `Whitebox` 过滤）。
7. 咸鱼王跳跃巡游若后续另行接入，与本系统无代码耦合。

## 六、验收清单（逐条进 Play 模式验证）

1. 进游戏：旧的数字「闭馆剩余 04:00」计时牌消失，原位置出现**表盘+指针秒表**，没有任何数字；等 10 秒指针明显转动（240s 一圈，逆时针）。
2. 剩余 ≤30s 时指针转红闪 + 表盘轻微脉动；时间到 0 后正常触发原超时逻辑。
3. Console 有「已在前厅放置 3 个假奶蛋」；跑一圈左北/右北/右外大房能看到 3 个奶蛋：**没有灯柱、没有展牌、没有围栏、颜色略灰**。
4. 按 E 拾取任一假奶蛋：**屏幕不出现任何文字 Toast**，只听到占位「假提示音」，彩纸炸开消失，倒计时（看秒表指针）越过约 5 秒，HUD 计数不增加。
5. 拾取后台真奶蛋：Toast「获得状态「补钙」：时间 +15 秒（真奶蛋）」，秒表指针微微过 12 点。
6. 拾取仙人掌：W 往后、S 往前、A 往右、D 往左；鼠标环视正常；E / 空格正常。
7. 拾取路由器：画面青灰+暗角+噪点，并每隔几秒出现一次 0.1~0.25s 的**横向撕裂条/花屏**；秒表不受影响（不会再乱码）。
8. 拾取白羽鸡：立刻一声长鸣（占位合成音），之后每隔几秒随机鸡叫（占位）；`ResetAll()` 后停止。往 `Resources/Audio/Chicken/Clucks/` 丢 1 条以上音频再进 Play，应改用该素材，不再用合成音。
9. 拾取咸鱼王：走/跑都 ×0.6；空格能跳到约 3.0m（可站上 0.9m 展台）；低天花板房间会被顶住不穿模。
10. 拾取鸡块：速度 ×1.7，松手滑行约 0.9s、起步约 0.45s 到全速；再拾取咸鱼王后速度回到约 1.02×，且保留 3.0m 高跳。
11. 拾取顺序与 Toast：每件拾取后「已找回…」会被对应状态 Toast 覆盖（假奶蛋除外，静默）。
12. 调 `MuseumGameState.ResetAll()` → 所有效果清零（速度/跳跃/反转/滤镜+花屏/鸡叫/时间），3 个假奶蛋重新出现，秒表回到满格。
13. 回主菜单再进 `Whitebox` 重开 → 一切正常，场景内只应有 3 个 `FakeNaiDan_0x`，秒表只有 1 个。

## 七、可调参数

| 参数 | 位置 | 默认值 |
|---|---|---|
| 咸鱼减速倍率 / 跳跃高度倍率 | `PlayerEffects.XianYuSlowMul / XianYuJumpHeightMul` | 0.6 / 2.5（1.2m→3.0m） |
| 鸡血增速倍率 / 加速时间 / 滑行时间 | `PlayerEffects.NuggetSpeedMul / NuggetAccelTime / NuggetDecelTime` | 1.7 / 0.45s / 0.90s |
| 真奶蛋加时 / 假奶蛋扣时 | `PlayerEffects.RealNaiDanBonusSeconds`、`FakeNaiDanPickup.penaltySeconds` | 15s / 5s |
| 鸡叫间隔 | `ChickenCluckSfx.Update` 的 `Random.Range(2.5f, 5.0f)` | 2.5~5s |
| 秒表尺寸 / 告警阈值 | `StopwatchTimerView.stopwatchSize / warningSeconds` | 190 / 30s |
| 滤镜染色/暗角/噪点/抖动 | `EerieOverlay.Build() / Update()` | 见脚本 |
| 断裂花屏频率/时长/条数 | `EerieOverlay.Update` 的 `Random.Range(2.2f, 4.8f)`、`0.10~0.24f`、`BarCount=7` | 见脚本 |
| 假奶蛋点位 | `FakeNaiDanSpawner.Candidates` | 5 个候选，取前 3 个净空 |

## 八、回滚

```powershell
$root = 'C:\Users\Administrator\Desktop\MidnightMuseum'
# 删除新增 7 个脚本
Remove-Item "$root\Assets\Scripts\Gameplay\PlayerEffects.cs","$root\Assets\Scripts\Gameplay\EerieOverlay.cs","$root\Assets\Scripts\Gameplay\ChickenCluckSfx.cs","$root\Assets\Scripts\Gameplay\PlaceholderSfx.cs","$root\Assets\Scripts\Gameplay\FakeNaiDanSpawner.cs","$root\Assets\Scripts\UI\StopwatchTimerView.cs","$root\Assets\Scripts\Interaction\FakeNaiDanPickup.cs" -ErrorAction SilentlyContinue
# 还原被替换的 2 个文件（实施前先备份为 .bak）
Move-Item "$root\Assets\Scripts\Player\FirstPersonController.cs.bak" "$root\Assets\Scripts\Player\FirstPersonController.cs" -Force
Move-Item "$root\Assets\Scripts\Gameplay\MuseumGameState.cs.bak" "$root\Assets\Scripts\Gameplay\MuseumGameState.cs" -Force
```

## 九、注意

- 复制后若 Unity 报编译错，优先检查是否同时存在旧的同名类（例如工程里已有别的 `PlayerEffects` / `EerieOverlay`）。
- `StopwatchTimerView` 通过 `FindObjectOfType<TimerCardView>(true)` 找旧计时牌并隐藏；若以后计时牌 Prefab 改名/换类，请同步改 `Build()` 里的查找逻辑。
- 秒表贴图读取路径是 `Resources/UI/Clock/UI_Clock_Dial` 与 `UI_Clock_Hands`；如改名，改 `EnsureSprites()`。
- 假奶蛋与白羽鸡的音效在无素材时用合成占位（`ChickenCluckSfx`、`PlaceholderSfx`，文件名带 `Placeholder`），用户后续把素材丢进第三节的 Resources 目录即自动生效，不需要改代码。
- 滤镜 Canvas sortingOrder=50 会盖在 HUD 上；后续若加结算面板，结算 Canvas 排序值请设为 >50。