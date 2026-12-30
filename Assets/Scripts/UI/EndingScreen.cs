using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>结算评级：优秀员工 / 一般表现 / 上班摸鱼 / 路边一条。</summary>
    public enum EndingGrade
    {
        Excellent = 0, // 优秀员工
        Normal = 1,    // 一般表现
        Slacker = 2,   // 上班摸鱼
        Trash = 3      // 路边一条
    }

    /// <summary>
    /// 结算纸条（玩家回到保安室、MuseumGameState.EndGame 后自动播放）：
    ///   1) 冻结玩家、隐藏 HUD/秒表/鸡叫，显示鼠标；
    ///   2) 全屏缓缓变暗（1.6s）；
    ///   3) 一张值班鉴定纸条落下（白纸纹理 + 标题 Logo + 找回展品数 + 完成用时 + 6 个展品图标（未找回的变暗）+ 评语）；
    ///   4) 评级印章“盖”上去（优秀员工 红 / 一般表现 橙 / 上班摸鱼 蓝 / 路边一条 灰）；
    ///   5) 底部出现「返回值班台」按钮，点击（或回车）回到 MainMenu 开始界面。
    ///
    /// 全运行时自举（RuntimeInitializeOnLoadMethod），不改 GameScene、不改既有脚本；
    /// 只读取 MuseumGameState 的 CollectedCount / TimeRemaining / durationSeconds / TimerExpired / HasEnded。
    /// 依赖资源（已放在 Resources）：
    ///   Fonts/ZCOOLKuaiLe-Regular、UI/Ending/T_Paper_Note_White、UI/Ending/T_Btn_PaperCard、
    ///   UI/Ending/UI_Title_Logo、UI/Ending/Icons/UI_Icon_Ex01..06_*
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class EndingScreen : MonoBehaviour
    {
        public const string GameSceneName = "GameScene";
        public const string StartSceneName = "MainMenu";

        // ---------------- 评级阈值（秒）—— 想改难度只改这里 ----------------
        private const float ExcellentSixMaxElapsed = 180f;   // 6 件且 ≤180s → 优秀员工
        private const float ExcellentFiveMaxElapsed = 120f;  // 5 件且 ≤120s → 优秀员工
        private const float NormalThreeMaxElapsed = 90f;     // 3 件且 ≤90s  → 一般表现
        private const float SlackerOneMaxElapsed = 90f;      // 1 件且 ≤90s  → 上班摸鱼

        // ---------------- 时间轴（秒，unscaled） ----------------
        private const float FadeDuration = 1.60f;
        private const float PaperStart = 1.30f;
        private const float PaperDuration = 0.55f;
        private const float ContentStart = 1.90f;
        private const float ContentDuration = 0.40f;
        private const float StampStart = 2.35f;
        private const float StampDuration = 0.24f;
        private const float ButtonStart = 2.70f;
        private const float ButtonDuration = 0.30f;

        private const int ExhibitTotal = 6;
        private const float PaperWidth = 880f;
        private const float PaperHeight = 660f;
        private const float FadeAlpha = 0.94f;

        private static readonly Color InkColor = new Color(0.17f, 0.17f, 0.17f, 1f);        // #2B2B2B
        private static readonly Color InkSoft = new Color(0.23f, 0.18f, 0.14f, 1f);
        private static readonly Color BrownColor = new Color(0.42f, 0.31f, 0.23f, 1f);      // #6B4F3A
        private static readonly Color PaperCream = new Color(0.976f, 0.949f, 0.882f, 1f);   // #F9F2E1

        // ---------------- 自举 ----------------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttach(scene);
        }

        private static void TryAttach(Scene scene)
        {
            if (!scene.IsValid() || scene.name != GameSceneName) return;
            if (FindObjectOfType<EndingScreen>() != null) return;
            GameObject go = new GameObject("EndingScreen_Runtime");
            go.AddComponent<EndingScreen>();
        }

        // ---------------- 状态 ----------------
        private bool _triggered;
        private bool _uiReady;
        private bool _canClick;
        private bool _loading;
        private float _t;
        private bool _stampPlayed;

        private EndingGrade _grade;
        private int _collected;
        private int _collectedIconCount;
        private float _elapsed;
        private float _totalDuration = 240f;
        private bool[] _got = new bool[ExhibitTotal + 1];

        private Font _font;
        private Sprite _whiteSprite;

        private Image _black;
        private RectTransform _noteRt;
        private CanvasGroup _noteGroup;
        private CanvasGroup _contentGroup;
        private CanvasGroup _stampGroup;
        private RectTransform _stampRt;
        private EndingReturnButton _button;

        // ---------------- 轮询结束 ----------------
        private void Update()
        {
            if (!_triggered)
            {
                MuseumGameState gs = MuseumGameState.Instance != null ? MuseumGameState.Instance : FindObjectOfType<MuseumGameState>();
                if (gs != null && gs.HasEnded) Begin(gs);
                return;
            }

            _t += Time.unscaledDeltaTime;
            Animate();

            if (_canClick && !_loading && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                ReturnToStart();
        }

        // ---------------- 开始结算 ----------------
        private void Begin(MuseumGameState gs)
        {
            _triggered = true;
            _t = 0f;

            _totalDuration = Mathf.Max(1f, gs.durationSeconds);
            _collected = Mathf.Clamp(gs.CollectedCount, 0, ExhibitTotal);
            float remain = Mathf.Clamp(gs.TimeRemaining, 0f, _totalDuration + 15f);
            bool expired = gs.TimerExpired || remain <= 0.01f;
            _elapsed = expired ? _totalDuration : Mathf.Clamp(_totalDuration - Mathf.Min(remain, _totalDuration), 0f, _totalDuration);
            _grade = EvaluateGrade(_collected, _elapsed, expired);

            // 哪些展品找回了（用于 6 个图标明暗）
            _collectedIconCount = 0;
            _got = new bool[ExhibitTotal + 1];
            ExhibitPickup[] pickups = FindObjectsOfType<ExhibitPickup>(true);
            for (int i = 0; i < pickups.Length; i++)
            {
                ExhibitPickup p = pickups[i];
                if (p == null || !p.collected) continue;
                int idx = Mathf.Clamp(p.exhibitIndex, 1, ExhibitTotal);
                if (!_got[idx]) { _got[idx] = true; _collectedIconCount++; }
            }
            if (_collectedIconCount == 0 && _collected > 0)
                for (int i = 1; i <= _collected; i++) _got[i] = true;

            FreezeWorld();
            BuildUi();
            _uiReady = true;
            Animate();
        }

        /// <summary>冻结玩家控制并收起局内 HUD。</summary>
        private void FreezeWorld()
        {
            FirstPersonController[] fps = FindObjectsOfType<FirstPersonController>(true);
            for (int i = 0; i < fps.Length; i++) fps[i].enabled = false;

            PlayerInteraction[] pis = FindObjectsOfType<PlayerInteraction>(true);
            for (int i = 0; i < pis.Length; i++) pis[i].enabled = false;

            ChickenCluckSfx.StopIfAny();

            GameObject hud = GameObject.Find("HUD_Canvas");
            if (hud != null) hud.SetActive(false);
            GameObject stopwatch = GameObject.Find("StopwatchTimer");
            if (stopwatch != null) stopwatch.SetActive(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ---------------- 评级 ----------------
        /// <summary>
        /// 规则（先看找回件数，再看用时；倒计时归零算超时）：
        ///   优秀员工：6 件且 ≤180s；或 5 件且 ≤120s
        ///   一般表现：6 件（>180s）、4~5 件（未达优秀）、3 件且 ≤90s
        ///   上班摸鱼：2~3 件（未达一般）、1 件且 ≤90s；超时但找回 ≥2 件
        ///   路边一条：0 件；1 件且 >90s；超时且找回 ≤1 件
        /// </summary>
        public static EndingGrade EvaluateGrade(int collected, float elapsedSeconds, bool timerExpired)
        {
            if (timerExpired)
                return collected >= 2 ? EndingGrade.Slacker : EndingGrade.Trash;

            if (collected >= ExhibitTotal)
                return elapsedSeconds <= ExcellentSixMaxElapsed ? EndingGrade.Excellent : EndingGrade.Normal;
            if (collected == 5)
                return elapsedSeconds <= ExcellentFiveMaxElapsed ? EndingGrade.Excellent : EndingGrade.Normal;
            if (collected == 4)
                return EndingGrade.Normal;
            if (collected == 3)
                return elapsedSeconds <= NormalThreeMaxElapsed ? EndingGrade.Normal : EndingGrade.Slacker;
            if (collected == 2)
                return EndingGrade.Slacker;
            if (collected == 1)
                return elapsedSeconds <= SlackerOneMaxElapsed ? EndingGrade.Slacker : EndingGrade.Trash;
            return EndingGrade.Trash;
        }

        private static string GradeTitle(EndingGrade g)
        {
            switch (g)
            {
                case EndingGrade.Excellent: return "优秀员工";
                case EndingGrade.Normal: return "一般表现";
                case EndingGrade.Slacker: return "上班摸鱼";
                default: return "路边一条";
            }
        }

        private static string GradeComment(EndingGrade g)
        {
            switch (g)
            {
                case EndingGrade.Excellent: return "六件展品全部找回，闭馆前准时跑路，本月之星就是你。";
                case EndingGrade.Normal: return "活儿是干完了，就是有点拖，下个夜班再麻利点。";
                case EndingGrade.Slacker: return "展品没找回几件，倒是把整座博物馆逛了个遍。";
                default: return "两手空空回到保安室，今晚的绩效彻底没了。";
            }
        }

        private static Color GradeColor(EndingGrade g)
        {
            switch (g)
            {
                case EndingGrade.Excellent: return new Color(0.784f, 0.243f, 0.243f, 1f); // #C83E3E 印泥红
                case EndingGrade.Normal: return new Color(0.804f, 0.522f, 0.169f, 1f);    // #CD852B 橙金
                case EndingGrade.Slacker: return new Color(0.220f, 0.451f, 0.659f, 1f);   // #3873A8 冷蓝
                default: return new Color(0.400f, 0.400f, 0.420f, 1f);                    // #66666B 灰
            }
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        // ---------------- 构建 UI ----------------
        private void BuildUi()
        {
            _font = Resources.Load<Font>("Fonts/ZCOOLKuaiLe-Regular");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 32);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Texture2D whiteTex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(whiteTex, new Rect(0f, 0f, whiteTex.width, whiteTex.height), new Vector2(0.5f, 0.5f), 100f);

            Sprite paperSprite = LoadSprite("UI/Ending/T_Paper_Note_White");
            Sprite cardSprite = LoadSprite("UI/Ending/T_Btn_PaperCard");
            Sprite logoSprite = LoadSprite("UI/Ending/UI_Title_Logo");
            Sprite[] icons = new Sprite[ExhibitTotal];
            string[] iconNames =
            {
                "UI_Icon_Ex01_XianYu", "UI_Icon_Ex02_Cactus", "UI_Icon_Ex03_Router",
                "UI_Icon_Ex04_Chicken", "UI_Icon_Ex05_Nugget", "UI_Icon_Ex06_NaiDan"
            };
            for (int i = 0; i < ExhibitTotal; i++) icons[i] = LoadSprite("UI/Ending/Icons/" + iconNames[i]);

            // Canvas
            GameObject canvasGo = new GameObject("EndingCanvas", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500; // 高于 HUD(10) / 阴间滤镜(9) / 旧结算层
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            Transform root = canvasGo.transform;

            // 1) 全屏黑幕
            RectTransform blackRt = CreateRect("Black", root);
            Stretch(blackRt);
            _black = blackRt.gameObject.AddComponent<Image>();
            _black.sprite = _whiteSprite;
            _black.color = new Color(0.03f, 0.03f, 0.04f, 0f);
            _black.raycastTarget = true;

            // 2) 纸条根（中心，旋转 -2.2°）
            _noteRt = CreateRect("NoteRoot", root);
            AnchorCenter(_noteRt, new Vector2(0f, 0f), new Vector2(PaperWidth, PaperHeight));
            _noteRt.localRotation = Quaternion.Euler(0f, 0f, -2.2f);
            _noteGroup = _noteRt.gameObject.AddComponent<CanvasGroup>();
            _noteGroup.alpha = 0f;
            _noteGroup.interactable = false;
            _noteGroup.blocksRaycasts = false;

            // 2a) 纸条投影
            RectTransform shadowRt = CreateRect("Shadow", _noteRt);
            Stretch(shadowRt);
            shadowRt.anchoredPosition = new Vector2(14f, -16f);
            Image shadow = shadowRt.gameObject.AddComponent<Image>();
            shadow.sprite = cardSprite != null ? cardSprite : _whiteSprite;
            shadow.color = new Color(0f, 0f, 0f, 0.40f);
            shadow.raycastTarget = false;

            // 2b) 纸条底
            RectTransform paperRt = CreateRect("Paper", _noteRt);
            Stretch(paperRt);
            Image paperImg = paperRt.gameObject.AddComponent<Image>();
            paperImg.sprite = paperSprite != null ? paperSprite : _whiteSprite;
            paperImg.color = paperSprite != null ? Color.white : PaperCream;
            paperImg.raycastTarget = false;

            // 2c) 标题 Logo
            if (logoSprite != null)
            {
                RectTransform logoRt = CreateRect("TitleLogo", _noteRt);
                AnchorCenter(logoRt, new Vector2(0f, 248f), new Vector2(400f, 100f));
                Image logo = logoRt.gameObject.AddComponent<Image>();
                logo.sprite = logoSprite;
                logo.preserveAspect = true;
                logo.color = new Color(1f, 1f, 1f, 0.96f);
                logo.raycastTarget = false;
            }

            // 2d) 副标题
            RectTransform subRt = CreateText(_noteRt, "SubTitle", "夜班值班鉴定表", 32, BrownColor,
                new Vector2(0f, 180f), new Vector2(700f, 46f), TextAnchor.MiddleCenter);
            subRt.localRotation = Quaternion.Euler(0f, 0f, 0f);

            // 2e) 分隔线
            CreateDivider(_noteRt, "DividerTop", new Vector2(0f, 150f), new Vector2(720f, 3f), 0.30f);

            // 3) 内容组（统计 + 图标 + 评语）
            RectTransform contentRt = CreateRect("Content", _noteRt);
            Stretch(contentRt);
            _contentGroup = contentRt.gameObject.AddComponent<CanvasGroup>();
            _contentGroup.alpha = 0f;
            _contentGroup.interactable = false;
            _contentGroup.blocksRaycasts = false;

            // 3a) 统计两行
            CreateText(contentRt, "Label_Exhibits", "找回展品", 36, InkSoft, new Vector2(-292f, 102f), new Vector2(260f, 50f), TextAnchor.MiddleLeft);
            CreateText(contentRt, "Value_Exhibits", _collected + " / " + ExhibitTotal, 40, InkColor, new Vector2(292f, 102f), new Vector2(260f, 50f), TextAnchor.MiddleRight);
            CreateText(contentRt, "Label_Time", "完成用时", 36, InkSoft, new Vector2(-292f, 46f), new Vector2(260f, 50f), TextAnchor.MiddleLeft);
            CreateText(contentRt, "Value_Time", FormatTime(_elapsed), 40, InkColor, new Vector2(292f, 46f), new Vector2(260f, 50f), TextAnchor.MiddleRight);

            // 3b) 6 个展品图标：找回了=原色，没找回=淡灰剪影
            for (int i = 0; i < ExhibitTotal; i++)
            {
                RectTransform iconRt = CreateRect("Icon_0" + (i + 1), contentRt);
                float x = (-2.5f + i) * 112f;
                AnchorCenter(iconRt, new Vector2(x, -24f), new Vector2(92f, 92f));
                Image icon = iconRt.gameObject.AddComponent<Image>();
                icon.sprite = icons[i] != null ? icons[i] : _whiteSprite;
                icon.preserveAspect = true;
                bool got = _got[i + 1];
                icon.color = got ? Color.white : new Color(0.25f, 0.22f, 0.20f, 0.16f);
                icon.raycastTarget = false;
            }

            // 3c) 分隔线 + 评语
            CreateDivider(contentRt, "DividerMid", new Vector2(0f, -88f), new Vector2(720f, 2f), 0.22f);
            RectTransform commentRt = CreateText(contentRt, "Comment", GradeComment(_grade), 38, InkSoft,
                new Vector2(0f, -144f), new Vector2(810f, 58f), TextAnchor.MiddleCenter);
            Text comment = commentRt.GetComponent<Text>();
            comment.horizontalOverflow = HorizontalWrapMode.Wrap;
            comment.verticalOverflow = VerticalWrapMode.Overflow;
            comment.resizeTextForBestFit = true;
            comment.resizeTextMinSize = 24;
            comment.resizeTextMaxSize = 38;

            // 4) 评级印章（右下，斜盖）
            Color gradeColor = GradeColor(_grade);
            _stampRt = CreateRect("Stamp", _noteRt);
            AnchorCenter(_stampRt, new Vector2(196f, -246f), new Vector2(296f, 100f));
            _stampRt.localRotation = Quaternion.Euler(0f, 0f, -8f);
            _stampGroup = _stampRt.gameObject.AddComponent<CanvasGroup>();
            _stampGroup.alpha = 0f;
            _stampGroup.interactable = false;
            _stampGroup.blocksRaycasts = false;

            Image stampFrame = _stampRt.gameObject.AddComponent<Image>();
            stampFrame.sprite = _whiteSprite;
            stampFrame.color = new Color(gradeColor.r, gradeColor.g, gradeColor.b, 0.94f);
            stampFrame.raycastTarget = false;

            RectTransform stampInnerRt = CreateRect("Inner", _stampRt);
            Stretch(stampInnerRt);
            stampInnerRt.offsetMin = new Vector2(5f, 5f);
            stampInnerRt.offsetMax = new Vector2(-5f, -5f);
            Image stampInner = stampInnerRt.gameObject.AddComponent<Image>();
            stampInner.sprite = _whiteSprite;
            stampInner.color = new Color(0.976f, 0.949f, 0.882f, 0.96f);
            stampInner.raycastTarget = false;

            CreateText(_stampRt, "StampText", GradeTitle(_grade), 54, gradeColor,
                new Vector2(0f, 0f), new Vector2(286f, 92f), TextAnchor.MiddleCenter).GetComponent<Text>().fontStyle = FontStyle.Bold;

            // 5) 返回按钮（纸条下方，无旋转）
            RectTransform btnRt = CreateRect("Btn_Return", root);
            AnchorCenter(btnRt, new Vector2(0f, -430f), new Vector2(360f, 88f));
            CanvasGroup btnGroup = btnRt.gameObject.AddComponent<CanvasGroup>();
            btnGroup.alpha = 0f;
            btnGroup.interactable = false;
            btnGroup.blocksRaycasts = false;

            Image btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.sprite = cardSprite != null ? cardSprite : _whiteSprite;
            btnImg.color = Color.white;
            btnImg.raycastTarget = true;

            _button = btnRt.gameObject.AddComponent<EndingReturnButton>();
            _button.target = btnImg;
            _button.group = btnGroup;
            _button.onClick = ReturnToStart;

            RectTransform btnTextRt = CreateText(btnRt, "Text", "返回值班台", 40, InkColor,
                new Vector2(0f, 0f), new Vector2(340f, 84f), TextAnchor.MiddleCenter);
            btnTextRt.GetComponent<Text>().raycastTarget = false;

            // 6) 按钮下方小提示
            RectTransform hintRt = CreateText(root, "Hint", "点击按钮或按 Enter 返回开始界面", 24, new Color(0.86f, 0.84f, 0.78f, 0.72f),
                new Vector2(0f, -502f), new Vector2(520f, 34f), TextAnchor.MiddleCenter);
            hintRt.GetComponent<Text>().raycastTarget = false;
            hintRt.gameObject.name = "Hint_Text";
            hintRt.SetParent(btnRt.parent, false);
            // 提示跟随按钮一起淡入：挂到按钮 CanvasGroup 不可行（不同父），改为稍后随按钮透明度手动控制
            _hintGroup = hintRt.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.alpha = 0f;
            _hintGroup.blocksRaycasts = false;
            _hintGroup.interactable = false;
        }

        private CanvasGroup _hintGroup;

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem_Ending");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private static Sprite LoadSprite(string resPath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        private static void AnchorCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private RectTransform CreateText(Transform parent, string name, string content, int fontSize, Color color,
            Vector2 pos, Vector2 size, TextAnchor alignment)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.text = content;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return rt;
        }

        private void CreateDivider(Transform parent, string name, Vector2 pos, Vector2 size, float alpha)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = new Color(InkColor.r, InkColor.g, InkColor.b, alpha);
            img.raycastTarget = false;
        }

        // ---------------- 动画 ----------------
        private void Animate()
        {
            if (!_uiReady) return;

            // 1) 黑幕缓暗
            float blackA = Mathf.SmoothStep(0f, FadeAlpha, Mathf.Clamp01(_t / FadeDuration));
            _black.color = new Color(0.03f, 0.03f, 0.04f, blackA);

            // 2) 纸条落下
            float p = Mathf.Clamp01((_t - PaperStart) / PaperDuration);
            float pe = EaseOutCubic(p);
            _noteGroup.alpha = pe;
            _noteRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(72f, 0f, pe));
            _noteRt.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, EaseOutBack(p));

            // 3) 统计/图标/评语淡入
            float c = Mathf.Clamp01((_t - ContentStart) / ContentDuration);
            _contentGroup.alpha = EaseOutCubic(c);

            // 4) 盖章
            float s = Mathf.Clamp01((_t - StampStart) / StampDuration);
            if (_t >= StampStart && !_stampPlayed)
            {
                _stampPlayed = true;
                PlayStampSound();
            }
            _stampGroup.alpha = Mathf.Clamp01(s * 2.5f);
            _stampRt.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, EaseOutCubic(s));

            // 5) 按钮淡入 + 可点击
            float b = Mathf.Clamp01((_t - ButtonStart) / ButtonDuration);
            float be = EaseOutCubic(b);
            if (_button != null && _button.group != null)
            {
                _button.group.alpha = be;
                _button.group.interactable = b >= 1f;
                _button.group.blocksRaycasts = b >= 1f;
                _button.gameObject.transform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, be) * _button.HoverScale;
            }
            if (_hintGroup != null) _hintGroup.alpha = be * 0.9f;
            if (b >= 1f && !_canClick) _canClick = true;

            // 6) 纸条轻微呼吸（进场完成后）
            if (_t > ButtonStart + ButtonDuration)
            {
                float bob = Mathf.Sin((_t - ButtonStart - ButtonDuration) * 1.3f) * 2.5f;
                _noteRt.anchoredPosition = new Vector2(0f, bob);
            }
        }

        private void PlayStampSound()
        {
            switch (_grade)
            {
                case EndingGrade.Excellent:
                    FeedbackUtil.PlayChime(6);
                    FeedbackUtil.PlayChime(4);
                    break;
                case EndingGrade.Trash:
                    FeedbackUtil.PlayBuzz();
                    break;
                default:
                    FeedbackUtil.PlayLockedClick();
                    break;
            }
        }

        private static float EaseOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float inv = x - 1f;
            return 1f + c3 * inv * inv * inv + c1 * inv * inv;
        }

        // ---------------- 返回开始界面 ----------------
        public void ReturnToStart()
        {
            if (_loading) return;
            _loading = true;
            FeedbackUtil.PlaySlide();
            SceneManager.LoadScene(StartSceneName, LoadSceneMode.Single);
        }
    }

    /// <summary>结算纸条的「返回值班台」按钮：悬停放大提亮、按下回弹、点击回调；不可点时忽略。</summary>
    public class EndingReturnButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action onClick;
        public Graphic target;
        public CanvasGroup group;
        public Color normalColor = Color.white;
        public Color hoverColor = new Color(1f, 0.93f, 0.74f, 1f);
        public Color pressColor = new Color(0.93f, 0.86f, 0.68f, 1f);

        private bool _hover;
        private bool _down;

        /// <summary>当前悬停缩放系数（供外层动画叠加，避免互相覆盖 localScale）。</summary>
        public float HoverScale
        {
            get
            {
                bool active = group == null || group.interactable;
                if (!active) return 1f;
                return _down ? 0.97f : (_hover ? 1.05f : 1f);
            }
        }

        private bool Active
        {
            get { return group == null || group.interactable; }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Active) return;
            _hover = true;
            ApplyColor();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false;
            _down = false;
            ApplyColor();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Active) return;
            _down = true;
            ApplyColor();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _down = false;
            ApplyColor();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Active) return;
            _down = false;
            if (onClick != null) onClick();
        }

        private void ApplyColor()
        {
            if (target == null) return;
            if (!Active) { target.color = normalColor; return; }
            target.color = _down ? pressColor : (_hover ? hoverColor : normalColor);
        }
    }
}