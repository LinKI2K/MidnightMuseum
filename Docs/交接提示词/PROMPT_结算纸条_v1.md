# 《午夜跑路博物馆》结算纸条（到达保安室 → 评级 → 返回开始界面）落地说明 v1

> 状态：**已直接落到工程**（无需再执行 Editor 菜单、不改 `GameScene.unity`、不改任何既有脚本）。
> 工程：`C:\Users\Administrator\Desktop\MidnightMuseum`（Unity 2022.3.15f1c1 / URP 14.0.9）
> 触发：玩家从主大门回到保安室 → `EscapeExitTrigger` 调 `MuseumGameState.EndGame()` → `HasEnded = true` → 本结算自动播放。

---

## 一、落地文件清单

### 新增（所有改动仅此 1 个脚本 + 1 组 Resources 资源）
| 路径 | 说明 |
|---|---|
| `Assets\Scripts\UI\EndingScreen.cs` | 结算全流程：自举、冻结玩家、黑幕、纸条、评级、印章、按钮、返回 `MainMenu`（含 `EndingReturnButton` 指针交互类、`EndingGrade` 枚举） |
| `Assets\Resources\UI\Ending\T_Paper_Note_White.png` | 纸条纸纹（复制自 `Assets\UI\StartScene\Papers\`） |
| `Assets\Resources\UI\Ending\T_Btn_PaperCard.png` | 纸条投影 & 按钮纸纹 |
| `Assets\Resources\UI\Ending\UI_Title_Logo.png` | 纸条顶部标题 Logo |
| `Assets\Resources\UI\Ending\Icons\UI_Icon_Ex01..06_*.png` | 6 件核心展品图标（找回=原色，没找回=淡灰剪影） |
| `Assets\Resources\Fonts\ZCOOLKuaiLe-Regular.ttf`（+ `OFL_ZCOOLKuaiLe.txt`） | 纸条统一字体（与开始界面美术字同字系） |

> 为什么要复制到 `Resources`：结算界面是**纯运行时自举**（`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` + `sceneLoaded` 监听），不依赖场景挂引用，所以不需要动你手改过的 `GameScene.unity`；字体/贴图用 `Resources.Load` 取。原 `Assets\UI\StartScene\*`、`Assets\Fonts\*` 保持原样未动。

### 未改动
- `GameScene.unity` / `MainMenu.unity` / 既有全部脚本（`MuseumGameState.EndGame()` 仍是原来的 Toast 逻辑，结算层只是**监听** `HasEnded`）。
- 场景里 `EscapeExitTrigger` 的武装逻辑（总闸拉下后激活）保持不变。

---

## 二、玩家看到的流程（时间轴，unscaled time，不受暂停影响）

| 时间 | 画面 | 实现点 |
|---|---|---|
| t=0 | 玩家控制立刻冻结、鼠标显示、准星/秒表/鸡叫停掉 | `FreezeWorld()`：`FirstPersonController.enabled=false`、`PlayerInteraction.enabled=false`、`ChickenCluckSfx.StopIfAny()`、隐藏 `HUD_Canvas` 与 `StopwatchTimer`、`Cursor.lockState=None; visible=true` |
| 0 → 1.6s | 全屏**缓缓变暗**（黑幕 alpha 0→0.94，SmoothStep） | Canvas `EndingCanvas`（Overlay，`sortingOrder=500`，高于 HUD 10 / 阴间滤镜 9） |
| 1.3 → 1.85s | **纸条落下**：从上方 72px 落到位、缩放 0.88→1 带一点回弹、旋转 -2.2°，带投影 | `PaperStart/PaperDuration`，`EaseOutBack` |
| 1.9 → 2.3s | 纸条内容淡入：**找回展品 n/6**、**完成用时 mm:ss**、**6 个展品图标**（找回过亮的，没找回只剩淡灰剪影）、**一句评语** | `_contentGroup` CanvasGroup 淡入 |
| 2.35 → 2.6s | **评级印章盖上去**（从 2.4 倍缩回 1 倍，-8° 斜盖） | 印章颜色随评级变化；同时播占位音（优秀=双声 Chime，一般/摸鱼=盖章 click，路边一条= Buzz） |
| 2.7 → 3.0s | 纸条下方出现 **「返回值班台」纸片按钮** + 小字提示「点击按钮或按 Enter 返回开始界面」 | 悬停放大 1.05 + 变暖色，按下 0.97 回弹 |
| 3.0s 之后 | 纸条轻微上下呼吸，等玩家点击 | 按钮可点（CanvasGroup `interactable/blocksRaycasts` 打开） |
| 点击 / Enter | 播占位滑动声 → `SceneManager.LoadScene("MainMenu")` | `ReturnToStart()`，与 `MainMenuController` 的 `VenueScene="GameScene"` 成对 |

纸条版面（参考分辨率 1920×1080，CanvasScaler Match 0.5，880×660 白纸居中）：
```
            [ 午夜跑路博物馆 标题 Logo ]
                 夜班值班鉴定表
        ─────────────────────────────
        找回展品                    n / 6
        完成用时                    mm:ss
        [icon1][icon2][icon3][icon4][icon5][icon6]
        ─────────────────────────────
            （一句评语）
                              ┌──────────┐
                              │ 优 秀 员 工 │ ← -8° 彩色印章
                              └──────────┘
                 [ 返回值班台 ]   （纸条下方，无旋转）
              点击按钮或按 Enter 返回开始界面
```

---

## 三、评级规则（数量 + 用时；倒计时归零记「超时」）

数据来源：`MuseumGameState.CollectedCount`、`TimeRemaining`、`durationSeconds`、`TimerExpired`。
- 完成用时 = `durationSeconds - min(TimeRemaining, durationSeconds)`（开过「补钙」+15s 不会算成负时间；倒计时归零则直接记 240s）
- 图标明暗取 `ExhibitPickup.exhibitIndex` 1~6 对应 `UI_Icon_Ex01..06`

**判定表（先看找回件数，再看用时）**

| 等级 | 条件 | 印章色 | 评语 |
|---|---|---|---|
| **优秀员工** | 6 件且 ≤180s；或 5 件且 ≤120s | 印泥红 `#C83E3E` | 六件展品全部找回，闭馆前准时跑路，本月之星就是你。 |
| **一般表现** | 6 件（>180s）；或 4~5 件（未达优秀）；或 3 件且 ≤90s | 橙金 `#CD852B` | 活儿是干完了，就是有点拖，下个夜班再麻利点。 |
| **上班摸鱼** | 2~3 件（未达一般）；或 1 件且 ≤90s；超时且找回 ≥2 件 | 冷蓝 `#3873A8` | 展品没找回几件，倒是把整座博物馆逛了个遍。 |
| **路边一条** | 0 件；或 1 件且 >90s；超时且找回 ≤1 件 | 灰 `#66666B` | 两手空空回到保安室，今晚的绩效彻底没了。 |

**想改难度/阈值**：只改 `EndingScreen.cs` 顶部 4 个常量：
```csharp
ExcellentSixMaxElapsed  = 180f;  // 6 件满分线
ExcellentFiveMaxElapsed = 120f;  // 5 件也可评优秀
NormalThreeMaxElapsed   = 90f;   // 3 件保底「一般」
SlackerOneMaxElapsed    = 90f;   // 1 件在 90s 内算「上班摸鱼」
```
评语/颜色改 `GradeComment()` / `GradeColor()`；时间轴与时长改 `FadeDuration / PaperStart / ContentStart / StampStart / ButtonStart` 等常量。

---

## 四、验证清单

1. **总流程**：进入 `GameScene` → 拉左右分闸 → 拉总闸（逃生门/保安室触发武装）→ 走回保安室 → 画面缓暗（约1.6s）→ 纸条落下 → 内容出现 → 印章盖下 → 出现「返回值班台」按钮 → 点击 → 回到 `MainMenu` 开始界面（光标可见、可点开始游戏）。
2. **冻结**：结算期间 WASD/鼠标/空格/E 均无效；准星与秒表消失；背景不再有鸡叫循环；鼠标箭头可见，按钮 hover 变暖色并放大。
3. **评级四档**（可用临时改 `totalExhibits`/或 Debug 直接调 `EndingScreen.EvaluateGrade` 校验逻辑；实机抽 2 档即可）：
   | 场景 | 期望 |
   |---|---|
   | 6/6 且用时 150s | 优秀员工（红章） |
   | 5/6 且用时 100s | 优秀员工 |
   | 6/6 且用时 200s | 一般表现 |
   | 4/6 任意用时 | 一般表现 |
   | 2/6 或 3/6 慢速 | 上班摸鱼 |
   | 0/6 | 路边一条（灰章 + Buzz 音） |
   | 倒计时归零后回保安室、找回 ≥2 件 | 上班摸鱼 |
   | 倒计时归零后回保安室、找回 ≤1 件 | 路边一条 |
4. **版面**：纸条不遮标题/印章不压评语；展品图标找回=彩色、未找回=淡灰；用时显示为 `mm:ss`；按钮不压纸条；1920×1080 与 16:9 窗口都正常。
5. **重启复玩**：点返回后 `MainMenu` → 开始游戏 → 再次到达保安室，结算仍能正常触发一次（静态事件用 `-=` 再 `+=` 防重复订阅；`EndingScreen_Runtime` 不 DontDestroyOnLoad，随场景销毁）。
6. **控制台**：无报错、无空引用（若 `Resources` 缺图会退回纯色纸 + 系统字体，仍可显示）。

---

## 五、说明与边界

- **不改你的场景/既有脚本**：没有挂任何组件到 `GameScene`，没有动 `MuseumGameState.EndGame()` 的原 Toast 文案；以后想从超时直接进结算，只要在需要的地方调用 `EndGame()` 即可被本流程接管（超时规则已内置）。
- **`sortingOrder=500`** 高于所有已知层（HUD 10、阴间滤镜 9、旧结算预留 ≥20），即使带着「断网花屏」滤镜结算，黑幕也会把它压暗；花屏条带若仍在黑幕上层显示属于预期（如需结算时彻底关掉滤镜，可在 `FreezeWorld()` 里加 `if (PlayerEffects.Instance != null) PlayerEffects.Instance.ResetAllEffects();`）。
- **字体/图复用说明**：`ZCOOLKuaiLe-Regular.ttf`（OFL 协议，已附带 `OFL_ZCOOLKuaiLe.txt`）从 `Assets/Fonts` 复制到 `Resources/Fonts`，字体内容与开始界面一致；图标/纸纹/Logo 全部来自工程已有 AI 自制资源。
- **资源体积**：新增 Resources 约 4 MB（字体 1.5MB + 贴图 ~2.5MB）。
- **回退**：删除 `Assets\Scripts\UI\EndingScreen.cs`（及其 .meta）与 `Assets\Resources\UI\Ending`、`Assets\Resources\Fonts` 三处即完全还原，其余工程零改动。
- **扩展点**：`EndingScreen.EvaluateGrade(int, float, bool)` 是 `public static`，后续做「图鉴收集进度」「成就」「记录最佳评级到 PlayerPrefs」可直接复用；按钮点击回调 `_button.onClick = ReturnToStart` 可换成别的跳转（例如直接回 Whitebox 重开）。

---

## 六、给后续 Agent 的提示词（如需继续迭代）

> 工程 `C:\Users\Administrator\Desktop\MidnightMuseum`（Unity 2022.3 / URP），游戏《午夜跑路博物馆》已有结算纸条脚本 `Assets\Scripts\UI\EndingScreen.cs`：到达保安室 `MuseumGameState.HasEnded` 后自动在黑幕上显示纸条（找回展品 n/6、用时 mm:ss、6 图标、评语、四档评级印章「优秀员工/一般表现/上班摸鱼/路边一条」）和「返回值班台」按钮（返回 `MainMenu`）。请在此基础上【你的需求】，约束：
> 1) 不改 `GameScene.unity` 的摆放/不改用户手改场景；2) 结算继续运行时自举（RuntimeInitializeOnLoadMethod），现有 `[InitializeOnLoad]` 脚本 `DeskMenuBuilder`/`LabelLogoSetup`/`WhiteboxBuilder` 的版本号与 EditorPrefs 不得改动；3) 评级规则在 `EvaluateGrade()` 与顶部阈值常量；4) 改完必须实际进 GameScene 触发到结算并截图验收，全部 UI 文字不得出现默认点阵字体。