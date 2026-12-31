using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 首局「夜班交接便签」（在 MainMenu 场景内弹出）：
    ///   玩家每次点击开始游戏后，画面先缓缓转暗，再从上方划入一张与结算「值班鉴定表」
    ///   同画风的白纸条；点纸条上的红章「接班」按钮后，才跳转到 GameScene。
    ///
    ///   全运行时自举（RuntimeInitializeOnLoadMethod），不改 MainMenu.unity / GameScene.unity，
    ///   不碰任何手动摆放的场景物体，只通过 MainMenuController.OnStartGame 介入跳转时机。
    ///
    ///   依赖资源（与结算纸条 / 菜单面板共用）：
    ///     Fonts/ZCOOLKuaiLe-Regular、UI/Ending/UI_Title_Logo、
    ///     UI/Ending/T_Paper_Note_White、UI/Ending/T_Btn_PaperCard
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class IntroNote : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        // ---------------- 时间轴（秒，unscaled） ----------------
        private const float FadeDuration = 0.65f;
        private const float PaperStart = 0.35f;
        private const float PaperDuration = 0.65f;
        private const float ContentStart = 0.95f;
        private const float ContentDuration = 0.40f;
        private const float ButtonStart = 1.35f;
        private const float ButtonDuration = 0.30f;

        private const float PaperWidth = 880f;
        private const float PaperHeight = 660f;
        private const float FadeAlpha = 0.90f;
        private const float PaperEnterY = 1120f;

        private static readonly Color InkColor = new Color(0.17f, 0.17f, 0.17f, 1f);          // #2B2B2B
        private static readonly Color BrownColor = new Color(0.42f, 0.31f, 0.23f, 1f);        // #6B4F3A
        private static readonly Color PaperCream = new Color(0.976f, 0.949f, 0.882f, 1f);     // #F9F2E1
        private static readonly Color RedSeal = new Color(0.784f, 0.243f, 0.243f, 1f);        // #C83E3E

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
            if (!scene.IsValid() || scene.name != MenuSceneName) return;
            if (FindObjectOfType<IntroNote>() != null) return;
            new GameObject("IntroNote_Runtime").AddComponent<IntroNote>();
        }

        // ---------------- 状态 ----------------
        private MainMenuController _controller;
        private Action _onConfirm;
        private bool _playing;
        private bool _confirmed;
        private float _t;

        private Canvas _canvas;
        private Image _black;
        private RectTransform _noteRt;
        private CanvasGroup _noteGroup;
        private CanvasGroup _contentGroup;
        private CanvasGroup _buttonGroup;
        private OverlayButton _confirmButton;

        private void Awake()
        {
            _controller = FindObjectOfType<MainMenuController>();
            BuildUi();
        }

        /// <summary>由 MainMenuController.OnStartGame 调用：显示交接便签，点「接班」后执行 onConfirm。</summary>
        public void Show(Action onConfirm)
        {
            _onConfirm = onConfirm;
            _playing = true;
            _confirmed = false;
            _t = 0f;
            if (_canvas != null) _canvas.enabled = true;
            _buttonGroup.interactable = false;
            _buttonGroup.blocksRaycasts = false;
            if (_confirmButton != null) _confirmButton.Interactive = false;
            Animate();
            if (_controller != null) _controller.KeepCursorVisible();
        }

        private void Update()
        {
            if (!_playing || _confirmed) return;

            _t += Time.unscaledDeltaTime;
            Animate();

            // 菜单静默 3 秒会自动隐藏光标；便签展示期间保持可见，不覆盖按钮悬停时的手型光标
            if (_controller != null) _controller.KeepCursorVisible();
        }

        // ---------------- 确认接班 ----------------
        private void OnConfirmClicked()
        {
            if (!_playing || _confirmed) return;
            if (_confirmButton != null && !_confirmButton.Interactive) return;

            _confirmed = true;
            _buttonGroup.interactable = false;
            _buttonGroup.blocksRaycasts = false;
            if (_confirmButton != null) _confirmButton.Interactive = false;

            // 红章「咚」先落地，再留 0.24 秒让声音走完才切进 GameScene
            if (MenuAudio.Instance != null) MenuAudio.Instance.PlayConfirmStamp();
            else FeedbackUtil.PlayLockedClick();

            Action cb = _onConfirm;
            _onConfirm = null;
            if (cb != null)
            {
                if (isActiveAndEnabled) StartCoroutine(InvokeAfter(0.24f, cb));
                else cb.Invoke();
            }
        }

        private static IEnumerator InvokeAfter(float delay, Action cb)
        {
            float t = 0f;
            while (t < delay)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (cb != null) cb.Invoke();
        }

        private void OnButtonHover(bool hover)
        {
            if (_controller != null) _controller.SetPaperHover(hover);
        }

        // ---------------- 构建 UI ----------------
        private void BuildUi()
        {
            Font font = Resources.Load<Font>("Fonts/ZCOOLKuaiLe-Regular");
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 32);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Texture2D whiteTex = Texture2D.whiteTexture;
            Sprite whiteSprite = Sprite.Create(whiteTex, new Rect(0f, 0f, whiteTex.width, whiteTex.height), new Vector2(0.5f, 0.5f), 100f);
            Sprite paperSprite = LoadSprite("UI/Ending/T_Paper_Note_White");
            Sprite cardSprite = LoadSprite("UI/Ending/T_Btn_PaperCard");
            Sprite logoSprite = LoadSprite("UI/Ending/UI_Title_Logo");

            GameObject canvasGo = new GameObject("IntroCanvas", typeof(RectTransform));
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500; // 高于 HUD(10) / 菜单覆盖层面板(200)，与 EndingScreen 同级
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            Transform root = canvasGo.transform;

            // 1) 全屏黑幕（吞掉 3D 菜单按钮点击，避免穿透）
            RectTransform blackRt = CreateRect("Black", root);
            Stretch(blackRt);
            _black = blackRt.gameObject.AddComponent<Image>();
            _black.sprite = whiteSprite;
            _black.color = new Color(0.03f, 0.03f, 0.04f, 0f);
            _black.raycastTarget = true;

            // 2) 纸条根（中心，旋转 -2.2°，与结算纸条一致）
            _noteRt = CreateRect("NoteRoot", root);
            AnchorCenter(_noteRt, new Vector2(0f, PaperEnterY), new Vector2(PaperWidth, PaperHeight));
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
            shadow.sprite = cardSprite != null ? cardSprite : whiteSprite;
            shadow.color = new Color(0f, 0f, 0f, 0.40f);
            shadow.raycastTarget = false;

            // 2b) 白纸底
            RectTransform paperRt = CreateRect("Paper", _noteRt);
            Stretch(paperRt);
            Image paperImg = paperRt.gameObject.AddComponent<Image>();
            paperImg.sprite = paperSprite != null ? paperSprite : whiteSprite;
            paperImg.color = paperSprite != null ? Color.white : PaperCream;
            paperImg.raycastTarget = true; // 吞掉纸条区域内的点击

            // 2c) 标题美术字（复用结算纸条的 Logo）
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
            CreateText(_noteRt, "SubTitle", "夜班交接 · 别把东西弄丢", 32, BrownColor,
                new Vector2(0f, 180f), new Vector2(720f, 46f), TextAnchor.MiddleCenter, font);

            // 2e) 分隔线（与结算纸条同一条）
            CreateDivider(_noteRt, "DividerTop", new Vector2(0f, 150f), new Vector2(720f, 3f), 0.30f, whiteSprite, InkColor);

            // 3) 正文 + 落款（整体淡入）
            RectTransform contentRt = CreateRect("Content", _noteRt);
            Stretch(contentRt);
            _contentGroup = contentRt.gameObject.AddComponent<CanvasGroup>();
            _contentGroup.alpha = 0f;
            _contentGroup.interactable = false;
            _contentGroup.blocksRaycasts = false;

            const string body =
                "六件展品散在展厅里，闭馆之前找回来，走近了对着它按 E。\n" +
                "两侧分闸都拉下，后台的门才肯开；最后拉总闸，大门会重新放你出去。\n" +
                "钟走到头之前，记得回保安室打卡。";

            RectTransform bodyRt = CreateRect("BodyText", contentRt);
            AnchorCenter(bodyRt, new Vector2(0f, -10f), new Vector2(760f, 300f));
            Text bodyText = bodyRt.gameObject.AddComponent<Text>();
            bodyText.font = font;
            bodyText.fontSize = 32;
            bodyText.lineSpacing = 1.42f;
            bodyText.text = body;
            bodyText.color = InkColor;
            bodyText.alignment = TextAnchor.UpperLeft;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.supportRichText = false;
            bodyText.raycastTarget = false;

            CreateText(contentRt, "Signature", "——上一班", 30, BrownColor,
                new Vector2(290f, -160f), new Vector2(240f, 50f), TextAnchor.MiddleRight, font);

            // 4) 纸条上的「接班」红章按钮（复用菜单面板同款 OverlayButton）
            RectTransform btnRt = CreateRect("Btn_Confirm", _noteRt);
            AnchorCenter(btnRt, new Vector2(0f, -245f), new Vector2(250f, 76f));
            Image btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.sprite = whiteSprite;
            btnImg.color = RedSeal;
            btnImg.raycastTarget = true;

            _confirmButton = btnRt.gameObject.AddComponent<OverlayButton>();
            _confirmButton.bg = btnImg;
            _confirmButton.normalColor = RedSeal;
            _confirmButton.hoverColor = new Color(0.878f, 0.318f, 0.318f, 1f);
            _confirmButton.pressColor = new Color(0.68f, 0.20f, 0.20f, 1f);
            _confirmButton.onClick = OnConfirmClicked;
            _confirmButton.onHover = OnButtonHover;
            _confirmButton.Interactive = false;

            _buttonGroup = btnRt.gameObject.AddComponent<CanvasGroup>();
            _buttonGroup.alpha = 0f;
            _buttonGroup.interactable = false;
            _buttonGroup.blocksRaycasts = false;

            RectTransform btnTextRt = CreateText(btnRt, "Text", "接班", 38, PaperCream,
                Vector2.zero, new Vector2(240f, 72f), TextAnchor.MiddleCenter, font);
            btnTextRt.GetComponent<Text>().raycastTarget = false;

            _canvas.enabled = false; // 保持 IntroNote 组件 active，便于 FindObjectOfType 找到
        }

        // ---------------- 动画 ----------------
        private void Animate()
        {
            float blackP = Mathf.Clamp01(_t / FadeDuration);
            _black.color = new Color(0.03f, 0.03f, 0.04f, Mathf.SmoothStep(0f, FadeAlpha, blackP));

            float p = Mathf.Clamp01((_t - PaperStart) / PaperDuration);
            float pe = EaseOutCubic(p);
            _noteGroup.alpha = pe;
            // 父级 CanvasGroup 必须放开射线，否则纸条上的「接班」按钮收不到点击
            _noteGroup.interactable = p >= 1f;
            _noteGroup.blocksRaycasts = p >= 1f;
            // 从屏幕上方划入，带一点纸张倾斜回正与轻微缩放，手感对齐结算纸条
            _noteRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(PaperEnterY, 0f, pe));
            _noteRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-7.5f, -2.2f, pe));
            _noteRt.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, pe);

            float c = Mathf.Clamp01((_t - ContentStart) / ContentDuration);
            _contentGroup.alpha = EaseOutCubic(c);

            float b = Mathf.Clamp01((_t - ButtonStart) / ButtonDuration);
            float be = EaseOutCubic(b);
            _buttonGroup.alpha = be;
            bool interactive = b >= 1f;
            _buttonGroup.interactable = interactive;
            _buttonGroup.blocksRaycasts = interactive;
            if (_confirmButton != null) _confirmButton.Interactive = interactive;
        }

        // ---------------- 工具 ----------------
        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem_IntroNote");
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

        private static RectTransform CreateText(Transform parent, string name, string content, int fontSize, Color color,
            Vector2 pos, Vector2 size, TextAnchor alignment, Font font)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = font;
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

        private static void CreateDivider(Transform parent, string name, Vector2 pos, Vector2 size, float alpha,
            Sprite whiteSprite, Color inkColor)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = whiteSprite;
            img.color = new Color(inkColor.r, inkColor.g, inkColor.b, alpha);
            img.raycastTarget = false;
        }

        private static float EaseOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }
    }
}
