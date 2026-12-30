# 《午夜跑路博物馆》开始界面「图鉴」「设置」重构 v1

> 状态：**已直接落工程**（运行时自举，不改 `MainMenu.unity`、不改任何既有脚本）。
> 新增：`Assets\Scripts\UI\MenuOverlayPanels.cs`；Resources 追加 `UI_Label_Gallery.png` / `UI_Label_Settings.png`（复制自 `Assets\UI\StartScene\Logo\`）。
> 复用已有：`Resources\Fonts\ZCOOLKuaiLe-Regular.ttf`、`Resources\UI\Ending\`（纸纹 `T_Paper_Note_White`、按钮纸纹 `T_Btn_PaperCard`、`Icons\UI_Icon_Ex01..06_*`）。

---

## 一、问题与思路

**旧实现问题（截图 1、2）**：两个面板是场景里的 3D 板子 + 旧 `TextMesh`（内置 `LegacyRuntime.ttf` 字体材质 `fileID:10100`）。在 URP 下该内置文字材质渲染发灰、细字在浅纸上糊成一片（“音量 100%”“鼠标灵敏度 2.0”“展品图鉴 6 条”都看不清），只有红底白字“合上”还能认。

**重构思路**：直接复用结算纸条（图三）同一套 **UGUI + ZCOOLKuaiLe 深墨字**画风做两个弹出式纸条，文字由 UGUI 渲染，不再碰 3D 字体 shader。

**不碰场景的做法（自举）**：
- `MenuOverlayPanels` 用 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` + `sceneLoaded` 在 `MainMenu` 场景自动挂载；
- `Start()` 里把 `MainMenuController.panelGallery / panelSettings` 的**子物体清空**（旧 3D 板子/旧 TextMesh/旧按钮不再显示），面板根物体只留作“开 / 关”状态；
- 每帧监测两个根物体的 `activeSelf`：点 3D 纸片「图鉴」/「设置」→ `MainMenuController.OnOpenGallery/OnOpenSettings` 照常 `SetActive(true)` → 覆盖层弹出对应纸条；点「合上」或按 Esc → `controller.OnClosePanel()` → 根物体 `SetActive(false)` → 覆盖层收起，主菜单纸片与铭牌照常恢复。
- 主菜单 `MainMenuController`、`PaperButton`、`DeskMenuBuilder`、`MenuPolishSetup` 等**一行未改**；`textVolume / textSensitivity` 指向的旧 TextMesh 被销毁后，`RefreshLabels()` 原有 `!= null` 保护自动跳过，不会空引用。

---

## 二、两个面板的新样子

### 1）图鉴（对照结算纸条 / 图三）
- 半透明黑幕淡入（0.52 / 0.16s）+ 白纸条下落回弹（缩放 0.94→1，-2° 微斜 + 投影，尺寸 880×660 @1920×1080）。
- 顶部：复用 `UI_Label_Gallery.png`「图鉴」美术字（280×140，保持比例）。
- 一条细分隔线。
- 下方：**只有 6 件核心展品图标**，3 列 × 2 行，144×144，原色完整展示，**图鉴内没有任何说明文字/编号/条目**：
  ```
  [咸鱼王]   [叹气仙人掌]   [冒烟路由器]
  [白羽鸡]   [被咬的鸡块]   [奶蛋]
  ```
- 底部仅保留红色「合上」按钮（悬停放大 1.05 + 提亮，点击播占位 click 并合上）。

### 2）设置（修掉发灰文字）
- 同款白纸条（+2° 微斜），顶部复用 `UI_Label_Settings.png`「设置」美术字。
- 两行清晰排版（ZCOOLKuaiLe，深墨 `#2B2B2B`，UGUI 渲染，不再受 3D 字材质影响）：

| 行 | 标签 | 数值 | 按钮 |
|---|---|---|---|
| 1 | 音量（42px） | `100%`（46px，居中） | `-` / `+`（72×72 暖黄纸卡，52px 墨字） |
| 2 | 鼠标灵敏度（40px） | `2.0`（46px，居中） | `-` / `+` |

- 按钮逻辑不变：直接调用 `MainMenuController.AdjustVolume(±0.1f)` / `AdjustSensitivity(±0.5f)`，每次点击后从 `AudioListener.volume` 与 `PlayerPrefs["MM_MouseSensitivity"]` 刷新显示（与旧逻辑/持久化完全一致，范围沿用控制器原有限制：音量 0~1、灵敏度 0.5~5）。
- 底部细分隔线 + 红色「合上」按钮。

**交互细节**：悬停调用 `controller.SetPaperHover(true)` 切悬停光标并保持光标可见；点击用 `FeedbackUtil.PlayLockedClick()` 占位音；纸条区域 `raycastTarget=true` 拦截点击，半透明黑幕挡 3D 背景点击；`Esc` 走控制器原有关闭逻辑。

---

## 三、验证清单

1. 进入 `MainMenu`，点「图鉴」：黑幕淡入 → 白纸条弹出：顶部是「图鉴」美术字，下方 6 个展品图标彩色清晰，无任何文字条目；点「合上」或按 Esc 关闭；关闭后主菜单三张纸片/铭牌正常恢复。
2. 点「设置」：白纸条顶部「设置」美术字；「音量 100%」「鼠标灵敏度 2.0」深墨字清晰不发灰、不糊；点 `-`/`+` 数值实时变化（音量每次 ±10%，灵敏度每次 ±0.5，范围 0.5~5），重启/再次打开设置数值保持；点「合上」/Esc 关闭。
3. 悬停按钮：指针切为悬停光标且不自动隐藏，按钮放大提亮；移出恢复。
4. 控制台无报错、无空引用；回 `GameScene` 再返回 `MainMenu`，图鉴/设置仍正常（静态事件 `-=` 再 `+=`，自举对象随场景销毁重建）。
5. 1920×1080 与 16:9 窗口下纸条居中、文字不出纸面；4:3 窗口下覆盖层铺满屏幕、内容按 CanvasScaler 适配。

## 四、回退

删除 `Assets\Scripts\UI\MenuOverlayPanels.cs`（及其 .meta）与 `Assets\Resources\UI\Ending\UI_Label_Gallery.png`、`UI_Label_Settings.png`（及 .meta）即可；`MainMenu.unity` 与所有既有脚本从未改动，旧 3D 面板自动回来。

## 五、以后想调

全部在 `MenuOverlayPanels.cs`：
- 纸张大小：`PaperWidth / PaperHeight`（880×660）；
- 图鉴图标大小/位置：`BuildGallery()` 里的 `144f`、`xs = {-215, 0, 215}`、`ys = {30, -128}`；
- 设置两行位置与字号：`BuildSettings()` 里的坐标、`42f / 46f` 字号；
- 想换文案/加回说明：改 `BuildGallery()` 里的 `CreateText(...)` 即可（字体已统一 ZCOOLKuaiLe + 墨色）。
