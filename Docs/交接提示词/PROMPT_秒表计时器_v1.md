# PROMPT · 秒表计时器落地 v1（《午夜跑路博物馆》）

> 交接对象：负责 Unity 工程落地的 Agent / 自己照做
> 工程路径：`C:\Users\Administrator\Desktop\MidnightMuseum`（Unity 2022.3 / URP / 场景 `Assets\Scenes\Whitebox.unity`）
> 说明：本任务**独立于拾取效果系统**，可单独落地；只新增 1 个脚本 + 确认 2 张贴图，不改场景、不改 Prefab、不改现有脚本。

---

## 一、目标（一句话）

把 HUD 上的数字「闭馆剩余 04:00」计时牌换成**指针秒表**：只显示表盘 + 一根指针，不给任何数字读数，玩家只能靠指针位置估剩余时间（240 秒转一圈）。

## 二、规则口径（已和用户确认）

| 项 | 规则 |
|---|---|
| 显示形式 | 做旧金框纯白表盘 `UI_Clock_Dial` + 单根黑色指针 `UI_Clock_Hands`（指上、轴心居中，1024×1024 透明底） |
| 读数 | **没有任何数字 / 文字**，界面里也不显示「闭馆剩余」之类的字 |
| 指针角度 | `角度Z = 360° × 剩余秒数 ÷ 总时长`（总时长取 `MuseumGameState.durationSeconds`，默认 240s）：满格指 12 点，逆时针走完一圈即 0；吃到「补钙 +15s」时最多 255s，指针会略微越过 12 点 |
| 数据来源 | 直接读 `MuseumGameState.Instance.TimeRemaining`（每个 Update 刷新），不改任何计时/超时逻辑 |
| 告警 | 剩余 ≤30s：指针染红并闪烁 + 整个秒表轻微脉动（仍无数字） |
| 落位 | 找到旧的 `TimerCardView`，`SetActive(false)` 隐藏它，并把秒表放在**它原来的锚点与 anchoredPosition**（尺寸改为 190×190）；找不到旧计时牌时退化到 HUD 左上角 `(40,-40)` |
| 挂载方式 | **运行时自举**：`StopwatchBootstrap` 监听 `sceneLoaded`，进入 `Whitebox` 场景生成 `__StopwatchSystem`（挂 `StopwatchStarter`）→ `Start()` 里 `MuseumGameState.Instance` 就绪后调用 `StopwatchTimerView.Ensure()`；`MainMenu` 等其他场景不触发 |
| 资源兜底 | 运行时从 `Resources/UI/Clock/UI_Clock_Dial`、`UI_Clock_Hands` 读 `Texture2D` 后 `Sprite.Create`；读不到则用代码生成的圆形表盘 + 针形兜底，绝不空窗（会打一条 Warning 日志） |

## 三、资源状态（本轮已放好，落地前只需确认文件存在）

| 位置 | 文件 | 状态 |
|---|---|---|
| `Assets/UI/Clock/` | `UI_Clock_Dial.png`、`UI_Clock_Hands.png`、`UI_Clock_Preview.png`、`_align_clock.py` | ✅ 已用 12-29 的对齐脚本按原 URL 重新生成（1024×1024 透明底，圆心/轴心居中） |
| `Assets/Resources/UI/Clock/` | `UI_Clock_Dial.png`、`UI_Clock_Hands.png` | ✅ 已放副本（`Resources.Load<Texture2D>("UI/Clock/...")` 用，按默认 Texture 导入即可，不用改 Sprite 类型） |

> 回到 Unity 编辑器后先 Refresh（Ctrl+R）让 Unity 给 `Assets/Resources/...` 生成 `.meta` 并导入。

## 四、文件投放清单（相对工程根目录）

| 源文件（本目录 scripts\） | 目标路径 | 动作 | 说明 |
|---|---|---|---|
| `StopwatchTimerView.cs` | `Assets/Scripts/UI/StopwatchTimerView.cs` | **新增** | 含 3 个类：`StopwatchTimerView`（UI 构建/转针/告警）、`StopwatchStarter`、`StopwatchBootstrap`（场景自举） |

**不改任何已有文件。** 依赖的现有类型均为工程里已有：`MuseumGameState`、`GameHud`（找其子物体 `HUD_Canvas`）、`TimerCardView`。

> 如果拾取效果系统也已按 `PROMPT_拾取效果系统_v1.md` 落地：其 `PlayerEffects.cs` 已不再调用秒表，两者只用同一份 `StopwatchTimerView.cs`，互不冲突；`EerieOverlay` 也不再接管计时。

## 五、实现要点（脚本内部已写好，便于排查）

1. `Awake → Build()`：
   - `FindObjectOfType<TimerCardView>(true)` → 抄下 `anchorMin` 与 `anchoredPosition`（pivot 固定取中心 0.5,0.5）→ 隐藏它；
   - 找 `GameHud` 下的 `HUD_Canvas` 当父节点（找不到就自建 `StopwatchCanvas`，overlay、sortingOrder 11、CanvasScaler 1920×1080 / match 0.5）；
   - 建 `StopwatchTimer`（190×190）→ 子物体 `Dial`（Image，preserveAspect）→ 子物体 `Needle`（Image，四边拉满、pivot 中心，靠 `localEulerAngles.z` 旋转）。
2. `Update()`：
   - `total = durationSeconds`，`remain = Clamp(TimeRemaining, 0, total+15)`，`angle = 360 × remain / total` → `_needleRt.localEulerAngles = (0,0,angle)`；
   - 剩余 ≤30s：`needle.color` 在白色与红之间按 `sin(t×7)` 脉动；`_root.localScale` 在 1 与 1.03 之间同步脉动；
   - 超时（`TimerExpired`）后 `TimeRemaining=0`，指针指 0/12 点位置，原超时 Toast 逻辑不受影响。
3. `[DefaultExecutionOrder(20)]` 保证在 `GameHud.Update`（默认 0，会把时间写进已被隐藏的旧计时牌）之后刷新，互不干扰。
4. `OnDestroy` 置空单例，避免切场景/重开后重复创建。

## 六、验收清单（进 Play 模式逐条验）

1. 进 `Whitebox`：原来的数字计时牌（「闭馆剩余 04:00」）**消失**；同一位置出现表盘+指针秒表，屏幕上没有任何计时数字。
2. 站 10 秒：指针逆时针转过约 15°（240s 一圈 = 每秒 1.5°）。
3. 吃后台真奶蛋 / 调 `AddTime(+15)`：指针略过 12 点（剩余 255s → 382.5°）。
4. 调 `AddTime(-5)` 或等时间到 ≤30s：指针变红脉动、表盘轻微放大缩小。
5. 等或把 `durationSeconds` 临时调小到 0 触发超时：指针回到 12 点位置，原「闭馆警报响起…」Toast 正常弹出。
6. 调 `MuseumGameState.ResetAll()`：秒表指针回到满格。
7. 回主菜单再进 `Whitebox`：场景里只有 1 个 `__StopwatchSystem`、1 个 `StopwatchTimerView`（Console 无重复创建/空引用报错）。
8. 临时把 `Assets/Resources/UI/Clock/` 改名再 Play：Console 出现 `[StopwatchTimerView] 缺少 Resources/UI/Clock 下的秒表贴图，已使用代码兜底图形。` 且仍能显示兜底表盘+指针（验完改回来）。

## 七、可调参数

| 参数 | 位置 | 默认 |
|---|---|---|
| 秒表尺寸 | `StopwatchTimerView.stopwatchSize` | 190 |
| 告警阈值（秒） | `StopwatchTimerView.warningSeconds` | 30 |
| 指针角度公式 | `StopwatchTimerView.Update` 的 `360f * (remain / total)` | 逆时针一圈 |
| 贴图读取路径 | `StopwatchTimerView.EnsureSprites` | `UI/Clock/UI_Clock_Dial`、`UI/Clock/UI_Clock_Hands` |

## 八、回滚

```powershell
Remove-Item 'C:\Users\Administrator\Desktop\MidnightMuseum\Assets\Scripts\UI\StopwatchTimerView.cs' -ErrorAction SilentlyContinue
# 旧的数字计时牌从未被删除/修改，删掉脚本即恢复原状；Resources/UI/Clock 下两张副本可留可删
```

## 九、注意

- 如果以后把「连数字计时牌都删掉」而不是隐藏，请同步改 `Build()` 里的 `TimerCardView` 查找段：找不到时会退到左上角 (40,-40)，需要手动调锚点。
- `GameHud` 仍在每帧对已隐藏的 `timerCard.SetTime()` 写旧文本，这在 Unity 里无害，不需要改 `GameHud.cs`。
- 秒表不处理暂停/结算弹窗；后续加结算层时把它的 Canvas sortingOrder 设为 >50（滤镜层是 50）。
- 贴图在 `Resources` 下会随包体进游戏，两张 PNG 合计约 620KB，可接受；若在意包体，可改为由场景/Inspector 引用，但要相应改 `EnsureSprites()` 与装配流程。