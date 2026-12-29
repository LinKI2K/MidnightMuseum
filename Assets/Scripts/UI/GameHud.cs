using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 局内 HUD：闭馆倒计时、已找回 X/6 与 6 枚展品图标、中心准星、交互提示与 Toast 提示条。
    /// 字体、纸质底图与展品图标由 Editor 脚本从项目 UI 资产自动绑定，CanvasScaler 1920×1080 / Match 0.5。
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        [Header("旧版资源（仅供尚未拆分的覆盖层使用）")]
        public Font font;
        public Sprite panelSprite;

        [Header("独立 HUD Prefab 实例（在 Inspector 调整各块 UI）")]
        [SerializeField] private TimerCardView timerCard;
        [SerializeField] private CollectCardView collectCard;
        [SerializeField] private ControlsHintView controlsHint;

        private MuseumGameState _game;
        private PlayerInteraction _player;
        private Text _promptText;
        private GameObject _promptPanel;
        private Text _toastText;
        private Canvas _canvas;

        /// <summary>由 MuseumAssetSetup 装配独立 HUD Prefab 实例时绑定。</summary>
        public void BindViews(TimerCardView timer, CollectCardView collect, ControlsHintView hint)
        {
            timerCard = timer;
            collectCard = collect;
            controlsHint = hint;
        }

        private void Start()
        {
            _game = FindObjectOfType<MuseumGameState>();
            BuildHud();
            if (timerCard == null || collectCard == null || controlsHint == null)
                Debug.LogWarning("[GameHud] 存在未绑定的独立 HUD 实例，请检查 Assets/UI/HUD 下的 Prefab 是否已装配。");
        }

        private void Update()
        {
            if (_game == null) _game = FindObjectOfType<MuseumGameState>();
            if (_player == null) _player = FindObjectOfType<PlayerInteraction>();

            if (timerCard != null && _game != null)
                timerCard.SetTime(_game.TimeRemaining);

            if (collectCard != null && _game != null)
                collectCard.SetProgress(_game.CollectedCount, _game.totalExhibits, FindObjectsOfType<ExhibitPickup>());

            string prompt = _player != null ? _player.CurrentPrompt : null;
            bool showPrompt = !string.IsNullOrEmpty(prompt);
            if (_promptPanel != null && _promptPanel.activeSelf != showPrompt)
                _promptPanel.SetActive(showPrompt);
            if (showPrompt && _promptText != null)
                _promptText.text = prompt;

            if (_toastText != null)
            {
                string toast = _game != null ? _game.ToastMessage : null;
                bool showToast = !string.IsNullOrEmpty(toast);
                if (_toastText.gameObject.activeSelf != showToast)
                    _toastText.gameObject.SetActive(showToast);
                if (showToast) _toastText.text = toast;
            }
        }

        /// <summary>
        /// 仅创建尚未拆分为 Prefab 的覆盖层（准星 / 交互提示 / Toast）。
        /// 倒计时牌、找回计数卡、操作提示条已拆为 Assets/UI/HUD 下的独立 Prefab 实例。
        /// </summary>
        private void BuildHud()
        {
            Transform canvasT = transform.Find("HUD_Canvas");
            GameObject canvasGo = canvasT != null ? canvasT.gameObject : new GameObject("HUD_Canvas", typeof(RectTransform));
            if (canvasT == null) canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            if (_canvas == null) _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Font uiFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 3. 屏幕中心准星
            GameObject crossBg = new GameObject("CrosshairBg", typeof(RectTransform), typeof(Image));
            crossBg.transform.SetParent(_canvas.transform, false);
            Image cb = crossBg.GetComponent<Image>();
            cb.color = new Color(0f, 0f, 0f, 0.55f);
            cb.raycastTarget = false;
            cb.rectTransform.anchorMin = cb.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cb.rectTransform.sizeDelta = new Vector2(10f, 10f);

            GameObject crossDot = new GameObject("CrosshairDot", typeof(RectTransform), typeof(Image));
            crossDot.transform.SetParent(_canvas.transform, false);
            Image cd = crossDot.GetComponent<Image>();
            cd.color = Color.white;
            cd.raycastTarget = false;
            cd.rectTransform.anchorMin = cd.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cd.rectTransform.sizeDelta = new Vector2(5f, 5f);

            // 4. 中下：准星交互提示
            RectTransform promptRt = MakePanel(_canvas.transform, "PromptPanel", panelSprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -84f), new Vector2(760f, 86f), new Vector2(0.5f, 1f));
            _promptPanel = promptRt.gameObject;
            _promptText = MakeText(promptRt, "PromptText", "按 E …", uiFont, 34, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, new Color(0.16f, 0.16f, 0.16f));
            Stretch(_promptText.rectTransform, 16, 8, 16, 8);
            _promptPanel.SetActive(false);

            // 5. 准星上方：Toast 事件提示
            GameObject toastGo = new GameObject("ToastText", typeof(RectTransform), typeof(Text), typeof(Outline));
            toastGo.transform.SetParent(_canvas.transform, false);
            _toastText = toastGo.GetComponent<Text>();
            _toastText.font = uiFont;
            _toastText.fontSize = 32;
            _toastText.alignment = TextAnchor.MiddleCenter;
            _toastText.color = new Color(1f, 0.92f, 0.55f, 1f);
            _toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _toastText.verticalOverflow = VerticalWrapMode.Overflow;
            Outline o = toastGo.GetComponent<Outline>();
            o.effectColor = new Color(0.1f, 0.1f, 0.1f, 0.95f);
            o.effectDistance = new Vector2(2f, -2f);
            _toastText.rectTransform.anchorMin = _toastText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _toastText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _toastText.rectTransform.sizeDelta = new Vector2(1300f, 90f);
            _toastText.rectTransform.anchoredPosition = new Vector2(0f, 76f);
            _toastText.raycastTarget = false;
            toastGo.SetActive(false);
        }

        private static RectTransform MakePanel(Transform parent, string name, Sprite sprite,
            Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            if (sprite != null) img.sprite = sprite;
            img.color = sprite != null ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.96f, 0.94f, 0.86f, 0.9f);
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        private static Text MakeText(Transform parent, string name, string content, Font font, int size,
            TextAnchor align, Vector2 pos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Outline o = go.GetComponent<Outline>();
            o.effectColor = new Color(1f, 1f, 1f, 0.6f);
            o.effectDistance = new Vector2(1f, -1f);
            t.rectTransform.anchoredPosition = pos;
            if (sizeDelta != Vector2.zero) t.rectTransform.sizeDelta = sizeDelta;
            return t;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
