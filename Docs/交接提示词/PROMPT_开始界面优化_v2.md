# 《午夜跑路博物馆》开始界面优化方案 v2（对齐馆内 NPR 风格）

> 工程：`C:\Users\Administrator\Desktop\MidnightMuseum` ｜ 场景：`Assets\Scenes\MainMenu.unity`
> 生成器：`Assets\Editor\DeskMenuBuilder.cs`（`[InitializeOnLoad]`，BuildVersion=9）+ `LabelLogoSetup.cs`（`[InitializeOnLoad]`，自动贴美术字）
> 本版基于用户 2026-12-30 14:03 的调整（三张按钮已换美术字、标题已是美术字 Logo）更新，v1 已过时。

---

## 一、v2 相比 v1 的变化（先看这个）

**你这一轮已经做完的（从 v1 的 P0 里划掉）**
| 项 | 状态 |
|---|---|
| 按钮文字换成美术字 `UI_Label_StartGame/Gallery/Settings.png`（`Label_Logo` 子物体，SpriteRenderer） | ✅ 已完成（截图确认 图鉴/设置/开始游戏 已是手写美术字） |
| 标题用 `UI_Title_Logo.png` 美术字 + 木/黄牌底 | ✅ 已有（v1 时已存在） |
| `LabelLogoSetup` 自动保持美术字缩放/偏移 | ✅ 已加入，但见下方风险：**现在有两个 `[InitializeOnLoad]` 自动改菜单的场景脚本** |

**仍在原位的问题（v1 的 P0 里没做的）**
- 全部材质仍是 `Universal Render Pipeline/Unlit` 纯色；灯光仍只有 1 盏 0.4 弱平行光且不投影；场景无 Toon 材质、无后处理（Bloom/Vignette/ACES）。
- 道具仍是 Cube/Cylinder 积木（台灯/显示器/杯子/对讲机/手电）。
- 纸片按钮仍是等大纯色方块（`Paper` 单色），没有纸纹、没有层级、没有卷边。
- 相机仍是高俯视（y=2.55→看 0.78，FOV 45）；背景仍是黑墙 + `Desk_LightPool` 平涂椭圆。
- 无任何动效/音效。

---

## 二、本轮截图新暴露的 5 个问题（v2 新增，优先级最高，改动小）

1. **红章方块和红字“开始游戏”打架**：`Paper_StartGame/Seal` 是 `RedSeal` 同色小方块（0.12×0.05），正好压在红字左上角，看起来像把字裁掉一块。→ 换成 `Assets/UI/StartScene/Papers/T_Btn_RedStamp.png` 印章 Sprite（有边框、有印泥质感），移到纸片**右下角或右上角不压字**的位置，稍旋转 -8°；或干脆去掉。
2. **第 4 张空白纸 `DutyRoster` 像“空按钮”**：位于标题正下方、开始游戏/设置之间，0.56×0.32 米白纸无任何内容，玩家会以为是第 4 个入口。→ 三选一：① 移到桌面左后角当值班表，并贴上「值班表」小字/排班表图；② 撤掉；③ 改成“夜班提示卡”（写「00:00 闭馆 · 请勿离岗」），位置靠边不占按钮区。
3. **三张纸的偏移不统一**：`Label_Logo` 的 `logoOffset` 图鉴 (0.021, -0.032)、设置 (-0.013, -0.033)、开始游戏 (0, 0)，加上纸片本身旋转 8°/-9°/-2°，导致「图鉴」偏左上、「设置」偏右下、开始游戏居中 —— 手写随意感有了，但三张放在一起像摆歪。→ 建议统一“文字视觉中心 = 纸面中心”（微调三个 offset 让它居中即可，或三张纸统一轻微偏移方向）；开始游戏可故意略偏上留出右下角红章位。
4. **桌面光斑 `Desk_LightPool` 露出椭圆硬边**：截图里开始游戏纸后那圈黄褐色椭圆环就是它，平涂下像贴纸。→ 换成真 Spot 光后**直接删掉**这个圆柱薄片。
5. **「开始游戏」不够“主角”**：三张纸等大（0.62×0.36），开始游戏只在最右靠红字区分，视觉重量和图鉴/设置一样。→ 纸片改成**大中小**：开始游戏 0.72×0.42 且离相机最近最亮；图鉴/设置 0.58×0.34 左右后退半步。

---

## 三、剩余优化方案（P0 必做 / P1 加分 / P2 可选）

### P0 · 必做（做完就“像同一个游戏”）

**1）渲染统一：接回馆内 NPR 管线（最大头，v1 原样保留）**
- 材质：`Assets/Materials/Menu/M_*.mat` 从 Unlit 改为工程 Toon 材质 / URP Lit（参照 `Assets/Rendering/Toon/MM_ToonCharacter.shader`、`MMToonArchitect.InstallArchitecture`），接受光照与实时阴影。
- 灯光重做（馆内供电态经验）：
  - 台灯：朝下 **Spot** `#FFD08A`，角度 ~65°，Range 4~5，Soft Shadow，强度按 0.6m 距离调（绝不是吊灯的 45，量级约 3~6，实机截图校准）；
  - 冷月光：Directional `#BFD7EA`，强度 0.35~0.5，从左后墙“窗”方向来，可配百叶条纹；
  - 环境光暖灰 `#6E6152`；删 `Desk_LightPool`。
- 后处理：与馆内同款 Global Volume：Bloom(1.0/0.25) + Vignette(0.25) + ACES；确认 `MM_PainterlyFeature` 若为全局挂 `ForwardRenderer.asset` 则菜单不用重复，否则菜单场景补挂（先检查是否已生效，避免叠加过曝）。

**2）桌面道具换成馆内现成 FBX（0 新建模）**
| 位置 | 现在 | 换成（`Assets/Models/Decor/`） |
|---|---|---|
| 左后主灯 | 圆柱台灯 | `Decor_01_DeskLamp.fbx` 加班台灯（暖光主光源就架在它身上） |
| 右后屏幕 | 方块显示器 | `Decor_14_OldPC.fbx` 老式电脑，屏贴 `Assets/UI/StartScene/Screen/T_Monitor_CCTV.png`（监控画面，冷色发亮） |
| 左前/前景 | 白圆柱杯 | `Decor_04_CoffeeCup.fbx` 巨型咖啡杯（前景遮挡，拉纵深） |
| 右前小物 | 黑方块对讲机 + 手电 | `Decor_15_CrackPhone.fbx` 碎屏手机 / `Decor_16_PowerBank.fbx` 1% 充电宝（有梗、尺寸小） |
| 桌角 | — | 可加 `Decor_03_ClockMachine.fbx` 打卡机，呼应“设置=值班登记” |

**3）按钮纸片升级（美术字已完成，只差“纸”）**
- `PaperMesh` 用 `Assets/UI/StartScene/Papers/T_Btn_PaperCard.png` 或 `T_Paper_Note_Yellow/White/Blue.png` 做纸纹贴图（建议开始游戏用 Yellow、图鉴 White、设置 Blue，和 `UILandingSetup.ApplyToScene` 原本的分配一致），纸下加一张半透明黑色 AO 软影 Quad（或贴图自带）；
- 尺寸层级：开始游戏 0.72×0.42 最近；图鉴 0.58×0.34 左后；设置 0.58×0.34 右后（具体坐标见实现节）；
- 纸边加卷角/微翘（角上一条 0.3cm 小三角或整体 1° 弧度），红章换 `T_Btn_RedStamp.png` 落右下角；
- 美术字 Sprite 保持现有 `Label_Logo`（`sortingOrder=0`），只需确认纸纹换上去后字仍有足够对比度（米白纸 + 黑描边字 OK；黄纸 + 红字 OK）。

**4）相机与构图**
- 机位降到“坐在值班台前”：俯角 30~35°，FOV 38~42，相机 x 偏 +0.18 做 3/4；前景（咖啡杯/纸片）→ 中景（三张纸）→ 背景（台灯、老电脑、软木板墙）三层。
- 背景黑墙 → 软木板墙：贴 `T_Paper_Note_Yellow/White/Blue.png` 若干便签 + 排班表；v1 提的窗+应急灯留 P1。
- 标题牌：保留现在的位置与 `UI_Title_Logo`，只把底 `PaperAccent` 换暗木/做旧金属材质 + 受光，Bloom 让黄字微发光；可在下方加小副标「夜班保安值班台 · 00:00 闭馆后」。

**5）字体统一**
- 面板内部（`Value_Volume` / `Value_Sensitivity` / 图鉴 6 条 / 面板 Header / ＋－合上按钮）仍是 TextMesh 默认字体。`UILandingSetup.ApplyToScene`（菜单：`Tools/午夜跑路博物馆/UI落地/2 创建专用材质并应用到场景`）已经写好了“字体替换 + 贴图挂接 + 6 个图鉴图标 + 光标”的整套步骤——**它可以直接跑一次**，会把新字体、图鉴图标、红章、CCTV 贴图一次性挂上；跑完再和本轮的美术字标签对照，别让它把 `Label_Logo` 改回去（脚本里对 `Text_Label` 做了 `FindOptional`，不会覆盖 `Label_Logo`，安全）。

### P1 · 加分（“活起来”）
1. **秒表道具**：桌面右前放馆内同款做旧金框秒表（`Assets/UI/Clock/UI_Clock_Dial.png` + `UI_Clock_Hands.png`），指针实时走秒，直接呼应馆内 HUD 秒表；也可在背景墙挂大钟。
2. **Idle 微动**：台灯灯罩亮度呼吸 ±5%；老电脑屏幕噪点滚动/轻微闪烁；纸角轻微起伏（rotation ±0.5° 低频）；窗光/百叶光条缓慢偏移。
3. **Hover / Click**：悬停纸片抬起 2cm + 倾斜 2° + 纸下阴影加深 + 红章弹一下 + 轻翻纸声（沿用占位合成音方案 `Resources/Audio/SFX/` 可覆盖）；点开始游戏 → 红章重盖 + 0.35s 相机推近 + 黑场过渡再进 `Whitebox`（在 `MainMenuController` 里加过渡协程）。
4. **入场动画**：0.8s，相机 z+0.25 缓推到位、灯光 60%→100%、三张纸从上方 5cm 缓落带一点回弹。
5. **声音**：深夜值班底噪（空调低鸣 + 远处钟摆）+ 翻纸 + 盖章；先合成占位，后续换素材。

### P2 · 可选
- 标题牌下加操作提示「鼠标左键选择 · Esc 合上」；
- 图鉴/设置面板改成真实档案夹开合（封面翻转动画）；
- 悬停彩蛋：图鉴纸面浮现 6 个展品小图标（`Assets/UI/StartScene/Icons/UI_Icon_Ex01..06`）；设置纸 → 打卡机响一声。

---

## 四、实现路径与拆解（更新版）

⚠️ **现在有两个带 `[InitializeOnLoad]` 的菜单场景脚本**：`DeskMenuBuilder`（BuildVersion=9，自动 `NewScene` 重建 `MainMenu.unity`）和 `LabelLogoSetup`（自动往场景补 `Label_Logo`）。动手前：
1. 备份 `Assets/Scenes/MainMenu.unity`；
2. 把两个脚本的 `[InitializeOnLoad]` 自动触发**停掉或保持 EditorPrefs 版本号只增不降**（别清 EditorPrefs，否则下次开工程会被 `DeskMenuBuilder` 换回 `NewScene`，你 14:03 的调整就没了）；
3. 推荐改法：**新建独立的 `MenuPolishSetup.cs`（仅 MenuItem，手动执行）**，一次只改一个方面，每一步 `Undo` 可回退；而不是继续升 `DeskMenuBuilder` 版本整场景重建。若坚持走生成器，则升 v10 前必须确认上述两条。

新增/修改清单：
- `Assets/Editor/MenuPolishSetup.cs`（新）：① `ApplyToonAndLights()` 换材质/灯光/后处理/删 `Desk_LightPool`；② `SwapPropsToDecor()` 用 `Decor_01/03/04/14/15/16` 替换积木道具；③ `ApplyPaperLook()` 换纸纹/红章/尺寸层级/清理 `DutyRoster`；④ `ReframeCamera()` 调整机位与背景软木板。
- `Assets/Scripts/UI/PaperButton.cs`：hover 加旋转/缩放、投影、盖章动画、点击音；保留 `PaperAction` 枚举与 `hoverLift=0.022` 兜底不动。
- `Assets/Scripts/UI/MenuIdleAnimator.cs`（新）：相机入场、灯闪、屏幕噪点、秒表指针、纸角呼吸。
- `Assets/Scripts/UI/MainMenuController.cs`：只加开始游戏黑场过渡（可选）；`PlayerPrefs` 键 `MM_Volume` `MM_MouseSensitivity` 不动。
- `LabelLogoSetup.cs`：如果美术字位置微调后仍被它覆盖，把它改成只补缺不覆盖（或把最终 offset 写回它）。

**建议按钮新坐标（相机 (0.18, 2.15, 2.30) → look (0, 0.80, 0.05)，FOV 40，俯角约 30°，供参考按实机微调）**
| 按钮 | 尺寸 | 位置 | 旋转 |
|---|---|---|---|
| Paper_StartGame | 0.72×0.42 | (-0.62, 0.82, 0.30) | (20, 6, -2) |
| Paper_Gallery | 0.58×0.34 | (0.60, 0.82, 0.05) | (20, -8, 2) |
| Paper_Settings | 0.58×0.34 | (-0.05, 0.82, 0.62) | (20, -3, 3) |
> 旧坐标 (-0.72, 0.82, 0.18) / (0.68, 0.82, 0.12) / (-0.02, 0.82, 0.50)，上面只是把 Start 放大拉近放左前成为主体、Gallery/Settings 后退。

---

## 五、验收清单（v2）

1. 并排看开始界面与馆内截图：受光、明暗渐变、暖/冷双色光、后处理（微泛光+暗角）一致，不再有任何 Unlit 平涂块（`Desk_LightPool` 已删）。
2. 桌面道具为馆内 FBX（台灯/老电脑+监控屏/咖啡杯/碎屏手机或充电宝），有投影与受光。
3. 三张纸有纸纹、大小层级分明，第一眼落在「开始游戏」；红章是印章图且不压字；空白 `DutyRoster` 不再像空按钮（移位加字或删除）。
4. 美术字仍是 `Label_Logo`（没被 `Text_Label` 覆盖也没被 `LabelLogoSetup` 改歪）；三个标签视觉居中于各自纸面。
5. 面板内字体统一（跑 `UILandingSetup` 第 2 步后）：无默认点阵字；图鉴 6 条 + 6 个图标、音量/灵敏度数值、＋－合上文字都正常显示；面板开关正常。
6. 交互回归全过：开始→`Whitebox`、图鉴/设置开关、Esc 合上、音量/灵敏度 ∓ 生效并写入 `PlayerPrefs`（`MM_Volume` `MM_MouseSensitivity`）。
7. 16:9 letterbox 正常，1920×1080 与 4:3 窗口文字不出框；光标 default/hover 正常。
8. 重新打开工程，`MainMenu.unity` 没有被 `DeskMenuBuilder` / `LabelLogoSetup` 自动重写（备份 hash 一致或只有预期改动）。

## 六、风险提醒

- **两个自动脚本**：`DeskMenuBuilder`（NewScene 重建）+ `LabelLogoSetup`（只补标签）都在 `[InitializeOnLoad]`；清理 EditorPrefs / 改代码导致版本回落会触发整场景重建，把你的调整覆盖。改前备份、改后确认。
- **字体/贴图落地**：`UILandingSetup.ApplyToScene` 会把 `Paper_StartGame/PaperMesh` 换成 `M_UI_Note_Yellow` 等（Unlit 贴图材质）；若之后统一走 Lit/Toon，这些材质要再转一次，别两套混用。
- **URP 近距 Spot 强度**：别照抄吊灯的 45；按实机曝光调，避免桌面过曝/字发白。
- **FBX 比例**：20 件装饰展品原为展台比例（巨型咖啡杯直径 0.5m），上桌要缩放并摆边缘，锚点在底；道具要去碰撞/不挡按钮射线（`PhysicsRaycaster` 靠 Collider 点击）。
- **美术字 Sprite 的 sorting**：全在 `sortingOrder=0`，换纸纹后若出现字被纸纹盖住，给 `Label_Logo` 提 `sortingOrder=1`（同层按 renderer 顺序，稳妥起见设 1）。