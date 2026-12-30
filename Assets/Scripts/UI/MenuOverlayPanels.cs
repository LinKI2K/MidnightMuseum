using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 开始界面「图鉴」「设置」面板重构（运行时自举，不改 MainMenu.unity、不改任何既有脚本）：
    ///   - 清空场景里旧的 3D 面板子物体（旧 TextMesh 在 URP 下用内置字体材质发灰看不清），
    ///     面板根物体只保留“开/关”状态，由 MainMenuController 照常 SetActive 切换；
    ///   - 监测到 panelGallery / panelSettings 被打开时，用与结算纸条同一套 UGUI 画风弹出纸条：
    ///       · 图鉴：白纸条 + 顶部复用的「图鉴」美术字 + 6 件核心展品图标（无任何文字，仅保留合上按钮）
    ///       · 设置：白纸条 + 顶部「设置」美术字 + 「音量」「鼠标灵敏度」两行 + [-][+] + 合上
    ///   - 所有文字用 ZCOOLKuaiLe（与开始界面/结算纸条同字系）+ 深墨色，UGUI 渲染不依赖 3D 字体 shader；
    ///   - 点「合上」/Esc → controller.OnClosePanel()；[-][+] → controller.AdjustVolume / AdjustSensitivity。
    /// 依赖资源（Resources）：Fonts/ZCOOLKuaiLe-Regular、UI/Ending/（纸纹、按钮纸纹、美术字、Icons）。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class MenuOverlayPanels : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        private enum Mode { None, Gallery, Settings }

        private const float FadeDuration = 0.16f;
        private const float PaperWidth = 880f;
        private const float PaperHeight = 660f;

        private static readonly Color Ink = new Color(0.17f, 0.17f, 0.17f, 1f);          // #2B2B2B
        private static readonly Color PaperCream = new Color(0.976f, 0.949f, 0.882f, 1f);
        private static readonly Color RedSeal = new Color(0.784f, 0.243f, 0.243f, 1f);    // #C83E3E
        private static readonly Color BtnYellow = new Color(1f, 0.86f, 0.56f, 1f);

        private const string KeySensitivity = "MM_MouseSensitivity";

        private static readonly string[] IconNames =
        {
            "UI_Icon_Ex01_XianYu", "UI_Icon_Ex02_Cactus", "UI_Icon_Ex03_Router",
            "UI_Icon_Ex04_Chicken", "UI_Icon_Ex05_Nugget", "UI_Icon_Ex06_NaiDan"
        };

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
            if (FindObjectOfType<MenuOverlayPanels>() != null) return;
            new GameObject("MenuOverlayPanels_Runtime").AddComponent<MenuOverlayPanels>();
        }

        // ---------------- 状态 ----------------
        private MainMenuController _controller;
        private Font _font;
        private Sprite _whiteSprite;
        private Sprite _paperSprite;
        private Sprite _cardSprite;
        private Sprite _labelGallery;
        private Sprite _labelSettings;
        private readonly Sprite[] _icons = new Sprite[6];

        private Image _backdrop;
        private CanvasGroup _galleryGroup;
        private CanvasGroup _settingsGroup;
        private RectTransform _galleryPaper;
        private RectTransform _settingsPaper;
        private Text _volText;
        private Text _sensText;

        private Mode _mode = Mode.None;
        private float _t;
        private bool _ready;

        private void Start()
        {
            _controller = FindObjectOfType<MainMenuController>();
            if (_controller == null) { enabled = false; return; }

            StripLegacyPanels();
            BuildUi();
            _ready = true;
            RefreshValues();
        }

        /// <summary>清空旧 3D 面板子物体：根物体保留为开关状态，不再渲染旧的发灰 TextMesh 面板。</summary>
        private void StripLegacyPanels()
        {
            GameObject[] panels = { _controller.panelGallery, _controller.panelSettings };
            for (int p = 0; p < panels.Length; p++)
            {
                GameObject panel = panels[p];
                if (panel == null) continue;
                for (int i = panel.transform.childCount - 1; i >= 0; i--)
                    Destroy(panel.transform.GetChild(i).gameObject);
            }
        }

        private void Update()
        {
            if (!_ready) return;

            bool g = _controller.panelGallery != null && _controller.panelGallery.activeSelf;
            bool s = _controller.panelSettings != null && _controller.panelSettings.activeSelf;
            Mode want = g ? Mode.Gallery : (s ? Mode.Settings : Mode.None);
            if (want != _mode) EnterMode(want);

            if (_mode == Mode.None) return;
            _t += Time.unscaledDeltaTime;
            Animate();
        }

        private void EnterMode(Mode want)
        {
            Mode prev = _mode;
            _mode = want;
            _t = 0f;

            if (_canvasGo == null) return;

            if (prev == Mode.Gallery && _galleryGroup != null)
            {
                _galleryGroup.gameObject.SetActive(false);
                _galleryGroup.alpha = 0f;
            }
            if (prev == Mode.Settings && _settingsGroup != null)
            {
                _settingsGroup.gameObject.SetActive(false);
                _settingsGroup.alpha = 0f;
            }

            if (want == Mode.Gallery && _galleryGroup != null)
            {
                _galleryGroup.gameObject.SetActive(true);
                _galleryGroup.alpha = 0f;
                _galleryGroup.interactable = false;
                _galleryGroup.blocksRaycasts = false;
            }
            else if (want == Mode.Settings && _settingsGroup != null)
            {
                _settingsGroup.gameObject.SetActive(true);
                _settingsGroup.alpha = 0f;
                _settingsGroup.interactable = false;
                _settingsGroup.blocksRaycasts = false;
                RefreshValues();
            }

            _backdrop.raycastTarget = want != Mode.None;
            if (want == Mode.None) _backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            else _backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0f);
        }

        private void Animate()
        {
            float p = Mathf.Clamp01(_t / FadeDuration);
            float pe = EaseOutCubic(p);
            _backdrop.color = new Color(0.02f, 0.02f, 0.03f, Mathf.SmoothStep(0f, 0.52f, p));

            CanvasGroup grp = _mode == Mode.Gallery ? _galleryGroup : _settingsGroup;
            RectTransform paper = _mode == Mode.Gallery ? _galleryPaper : _settingsPaper;
            if (grp == null || paper == null) return;

            grp.alpha = pe;
            bool interactive = p >= 1f;
            grp.interactable = interactive;
            grp.blocksRaycasts = interactive;
            paper.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, EaseOutBack(p));
            paper.anchoredPosition = new Vector2(0f, Mathf.Lerp(28f, 0f, pe));
        }

        // ---------------- 输入动作 ----------------
        private void OnCloseClicked()
        {
            if (_controller == null) return;
            FeedbackUtil.PlayLockedClick();
            _controller.OnClosePanel();
        }

        private void OnVolumeClicked(float delta)
        {
            if (_controller == null) return;
            FeedbackUtil.PlayLockedClick();
            _controller.AdjustVolume(delta);
            RefreshValues();
        }

        private void OnSensitivityClicked(float delta)
        {
            if (_controller == null) return;
            FeedbackUtil.PlayLockedClick();
            _controller.AdjustSensitivity(delta);
            RefreshValues();
        }

        private void OnButtonHover(bool hover)
        {
            if (_controller != null) _controller.SetPaperHover(hover);
        }

        private void RefreshValues()
        {
            if (_volText != null)
                _volText.text = Mathf.RoundToInt(Mathf.Clamp01(AudioListener.volume) * 100f) + "%";
            if (_sensText != null)
                _sensText.text = PlayerPrefs.GetFloat(KeySensitivity, 2f).ToString("0.0");
        }

        // ---------------- 构建 UI ----------------
        private GameObject _canvasGo;

        private void BuildUi()
        {
            _font = Resources.Load<Font>("Fonts/ZCOOLKuaiLe-Regular");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 32);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Texture2D whiteTex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(whiteTex, new Rect(0f, 0f, whiteTex.width, whiteTex.height), new Vector2(0.5f, 0.5f), 100f);
            _paperSprite = LoadSprite("UI/Ending/T_Paper_Note_White");
            _cardSprite = LoadSprite("UI/Ending/T_Btn_PaperCard");
            _labelGallery = LoadSprite("UI/Ending/UI_Label_Gallery");
            _labelSettings = LoadSprite("UI/Ending/UI_Label_Settings");
            for (int i = 0; i < 6; i++) _icons[i] = LoadSprite("UI/Ending/Icons/" + IconNames[i]);

            _canvasGo = new GameObject("MenuOverlayCanvas", typeof(RectTransform));
            Canvas canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            CanvasScaler scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            Transform root = _canvasGo.transform;

            // 半透明黑幕（拦截点击，关闭面板后不再挡点击）
            RectTransform blackRt = CreateRect("Backdrop", root);
            Stretch(blackRt);
            _backdrop = blackRt.gameObject.AddComponent<Image>();
            _backdrop.sprite = _whiteSprite;
            _backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            _backdrop.raycastTarget = false;

            BuildGallery(root);
            BuildSettings(root);

            _galleryGroup.gameObject.SetActive(false);
            _settingsGroup.gameObject.SetActive(false);
        }

        private void BuildGallery(Transform root)
        {
            RectTransform paper = CreatePaper(root, "GalleryOverlay", -2.0f, out CanvasGroup group);
            _galleryPaper = paper;
            _galleryGroup = group;

            // 顶部复用「图鉴」美术字
            CreateImage(paper, "Title_Gallery", _labelGallery, Color.white, new Vector2(0f, 220f), new Vector2(280f, 140f), true);

            // 分隔线
            CreateDivider(paper, "Divider", new Vector2(0f, 128f), new Vector2(760f, 3f), 0.28f);

            // 6 件核心展品图标（3 列 × 2 行，无文字）
            float[] xs = { -215f, 0f, 215f };
            float[] ys = { 30f, -128f };
            for (int i = 0; i < 6; i++)
            {
                float x = xs[i % 3];
                float y = ys[i / 3];
                Image icon = CreateImage(paper, "Icon_Ex0" + (i + 1), _icons[i], Color.white, new Vector2(x, y), new Vector2(144f, 144f), true);
                icon.raycastTarget = false;
            }

            // 合上（红章）
            CreateOverlayButton(paper, "Btn_Close", "合上", new Vector2(0f, -262f), new Vector2(250f, 74f),
                _whiteSprite, RedSeal, PaperCream, 38, OnCloseClicked);
        }

        private void BuildSettings(Transform root)
        {
            RectTransform paper = CreatePaper(root, "SettingsOverlay", 2.0f, out CanvasGroup group);
            _settingsPaper = paper;
            _settingsGroup = group;

            // 顶部「设置」美术字（与图鉴同风格，避免旧 3D 文字发灰）
            CreateImage(paper, "Title_Settings", _labelSettings, Color.white, new Vector2(0f, 222f), new Vector2(280f, 140f), true);
            CreateDivider(paper, "DividerTop", new Vector2(0f, 128f), new Vector2(760f, 3f), 0.28f);

            // 行 1：音量
            CreateText(paper, "Label_Volume", "音量", 42, Ink, new Vector2(-235f, 42f), new Vector2(270f, 64f), TextAnchor.MiddleLeft);
            _volText = CreateText(paper, "Value_Volume", "100%", 46, Ink, new Vector2(100f, 42f), new Vector2(200f, 64f), TextAnchor.MiddleCenter);
            CreateOverlayButton(paper, "Btn_VolumeDown", "-", new Vector2(255f, 42f), new Vector2(72f, 72f),
                _cardSprite, BtnYellow, Ink, 52, () => OnVolumeClicked(-0.1f));
            CreateOverlayButton(paper, "Btn_VolumeUp", "+", new Vector2(350f, 42f), new Vector2(72f, 72f),
                _cardSprite, BtnYellow, Ink, 52, () => OnVolumeClicked(0.1f));

            // 行 2：鼠标灵敏度
            CreateText(paper, "Label_Sensitivity", "鼠标灵敏度", 40, Ink, new Vector2(-235f, -58f), new Vector2(270f, 64f), TextAnchor.MiddleLeft);
            _sensText = CreateText(paper, "Value_Sensitivity", "2.0", 46, Ink, new Vector2(100f, -58f), new Vector2(200f, 64f), TextAnchor.MiddleCenter);
            CreateOverlayButton(paper, "Btn_SensDown", "-", new Vector2(255f, -58f), new Vector2(72f, 72f),
                _cardSprite, BtnYellow, Ink, 52, () => OnSensitivityClicked(-0.5f));
            CreateOverlayButton(paper, "Btn_SensUp", "+", new Vector2(350f, -58f), new Vector2(72f, 72f),
                _cardSprite, BtnYellow, Ink, 52, () => OnSensitivityClicked(0.5f));

            CreateDivider(paper, "DividerBottom", new Vector2(0f, -128f), new Vector2(760f, 2f), 0.20f);

            // 合上（红章）
            CreateOverlayButton(paper, "Btn_Close", "合上", new Vector2(0f, -240f), new Vector2(250f, 74f),
                _whiteSprite, RedSeal, PaperCream, 38, OnCloseClicked);
        }

        /// <summary>白纸条底板（阴影 + 纸纹 + CanvasGroup），返回纸条 RectTransform。</summary>
        private RectTransform CreatePaper(Transform root, string name, float roll, out CanvasGroup group)
        {
            RectTransform rt = CreateRect(name, root);
            AnchorCenter(rt, Vector2.zero, new Vector2(PaperWidth, PaperHeight));
            rt.localRotation = Quaternion.Euler(0f, 0f, roll);
            group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // 阴影（与结算纸条一致：按钮纸纹暗色投影，向右下偏移）
            RectTransform shadowRt = CreateRect("Shadow", rt);
            Stretch(shadowRt);
            shadowRt.anchoredPosition = new Vector2(14f, -16f);
            Image shadow = shadowRt.gameObject.AddComponent<Image>();
            shadow.sprite = _cardSprite != null ? _cardSprite : _whiteSprite;
            shadow.color = new Color(0f, 0f, 0f, 0.40f);
            shadow.raycastTarget = false;

            // 纸条
            RectTransform paperRt = CreateRect("Paper", rt);
            Stretch(paperRt);
            Image paperImg = paperRt.gameObject.AddComponent<Image>();
            paperImg.sprite = _paperSprite != null ? _paperSprite : _whiteSprite;
            paperImg.color = _paperSprite != null ? Color.white : PaperCream;
            paperImg.raycastTarget = true; // 吞掉纸条区域内的点击，避免穿透到 3D 按钮
            return rt;
        }

        private OverlayButton CreateOverlayButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
            Sprite bgSprite, Color bgColor, Color textColor, int fontSize, Action onClick)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = bgSprite != null ? bgSprite : _whiteSprite;
            img.color = bgColor;
            img.raycastTarget = true;

            OverlayButton btn = rt.gameObject.AddComponent<OverlayButton>();
            btn.bg = img;
            btn.normalColor = bgColor;
            btn.hoverColor = new Color(Mathf.Min(1f, bgColor.r * 1.12f), Mathf.Min(1f, bgColor.g * 1.12f), Mathf.Min(1f, bgColor.b * 1.12f), 1f);
            btn.pressColor = new Color(bgColor.r * 0.88f, bgColor.g * 0.88f, bgColor.b * 0.88f, 1f);
            btn.onClick = onClick;
            btn.onHover = OnButtonHover;

            Text text = CreateText(rt, "Text", label, fontSize, textColor, Vector2.zero, size, TextAnchor.MiddleCenter);
            text.raycastTarget = false;
            return btn;
        }

        private Image CreateImage(Transform parent, string name, Sprite sprite, Color color, Vector2 pos, Vector2 size, bool preserveAspect)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : _whiteSprite;
            img.color = color;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        private void CreateDivider(Transform parent, string name, Vector2 pos, Vector2 size, float alpha)
        {
            RectTransform rt = CreateRect(name, parent);
            AnchorCenter(rt, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            img.raycastTarget = false;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color,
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
            return text;
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem_MenuOverlay");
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
    }

    /// <summary>开始界面覆盖层面板按钮：悬停放大提亮 + 切悬停光标，按下回弹，点击回调。</summary>
    public class OverlayButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image bg;
        public Color normalColor = Color.white;
        public Color hoverColor = Color.white;
        public Color pressColor = Color.white;
        public float hoverScale = 1.05f;
        public Action onClick;
        public Action<bool> onHover;

        private bool _hover;
        private bool _down;
        private bool _interactive = true;

        public bool Interactive
        {
            get { return _interactive; }
            set
            {
                _interactive = value;
                if (!value) { _hover = false; _down = false; Apply(); }
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_interactive) return;
            _hover = true;
            Apply();
            if (onHover != null) onHover(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_interactive) return;
            _hover = false;
            _down = false;
            Apply();
            if (onHover != null) onHover(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_interactive) return;
            _down = true;
            Apply();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _down = false;
            Apply();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_interactive) return;
            _down = false;
            if (onClick != null) onClick();
        }

        private void OnDisable()
        {
            _hover = false;
            _down = false;
            transform.localScale = Vector3.one;
            Apply();
        }

        private void Update()
        {
            float target = !_interactive ? 1f : (_down ? 0.96f : (_hover ? hoverScale : 1f));
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }

        private void Apply()
        {
            if (bg == null) return;
            bg.color = !_interactive ? normalColor : (_down ? pressColor : (_hover ? hoverColor : normalColor));
        }
    }
}