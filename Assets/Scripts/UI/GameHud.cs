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
        public Font font;
        public Sprite panelSprite;
        public Sprite[] exhibitIcons = new Sprite[6];

        private MuseumGameState _game;
        private PlayerInteraction _player;
        private Text _timerText;
        private Text _countText;
        private Text _promptText;
        private GameObject _promptPanel;
        private Text _toastText;
        private Image[] _iconImages;
        private Canvas _canvas;

        private void Start()
        {
            _game = FindObjectOfType<MuseumGameState>();
            BuildHud();
        }

        private void Update()
        {
            if (_game == null) _game = FindObjectOfType<MuseumGameState>();
            if (_player == null) _player = FindObjectOfType<PlayerInteraction>();

            if (_timerText != null && _game != null)
            {
                int sec = Mathf.CeilToInt(Mathf.Max(0f, _game.TimeRemaining));
                _timerText.text = string.Format("{0:00}:{1:00}", sec / 60, sec % 60);
                _timerText.color = _game.TimeRemaining <= 30f ? new Color(0.88f, 0.28f, 0.28f) : new Color(0.17f, 0.17f, 0.17f);
            }

            if (_countText != null && _game != null)
                _countText.text = string.Format("已找回 {0} / {1}", _game.CollectedCount, _game.totalExhibits);

            if (_iconImages != null)
            {
                ExhibitPickup[] pickups = FindObjectsOfType<ExhibitPickup>();
                foreach (ExhibitPickup p in pickups)
                {
                    int idx = p.exhibitIndex - 1;
                    if (idx >= 0 && idx < _iconImages.Length && _iconImages[idx] != null)
                        _iconImages[idx].color = p.collected ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.38f);
                }
            }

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

        private void BuildHud()
        {
            GameObject canvasGo = new GameObject("HUD_Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Font uiFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. 左上：闭馆倒计时牌
            RectTransform timerCard = MakePanel(_canvas.transform, "TimerCard", panelSprite,
                new Vector2(0f, 1f), new Vector2(36f, -32f), new Vector2(320f, 104f), new Vector2(0f, 1f));
            RectTransform labelRt = MakeText(timerCard, "TimerLabel", "闭馆剩余", uiFont, 24, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, new Color(0.4f, 0.35f, 0.32f)).rectTransform;
            labelRt.anchorMin = new Vector2(0f, 0f);
            labelRt.anchorMax = new Vector2(0.42f, 1f);
            labelRt.offsetMin = new Vector2(24f, 8f);
            labelRt.offsetMax = Vector2.zero;
            _timerText = MakeText(timerCard, "TimerValue", "04:00", uiFont, 46, TextAnchor.MiddleRight,
                Vector2.zero, Vector2.zero, new Color(0.17f, 0.17f, 0.17f));
            _timerText.rectTransform.anchorMin = new Vector2(0.42f, 0f);
            _timerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerText.rectTransform.offsetMin = new Vector2(0f, 8f);
            _timerText.rectTransform.offsetMax = new Vector2(-22f, -8f);

            // 2. 右上：找回计数 + 6 枚展品图标
            RectTransform countCard = MakePanel(_canvas.transform, "CollectCard", panelSprite,
                new Vector2(1f, 1f), new Vector2(-36f, -32f), new Vector2(460f, 146f), new Vector2(1f, 1f));
            _countText = MakeText(countCard, "CountLabel", "已找回 0 / 6", uiFont, 38, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, new Color(0.17f, 0.17f, 0.17f));
            Stretch(_countText.rectTransform, 0, 74, 0, 0);

            _iconImages = new Image[6];
            for (int i = 0; i < 6; i++)
            {
                GameObject iconGo = new GameObject("Icon_" + (i + 1), typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(countCard, false);
                Image img = iconGo.GetComponent<Image>();
                img.sprite = exhibitIcons != null && i < exhibitIcons.Length ? exhibitIcons[i] : null;
                img.preserveAspect = true;
                img.color = new Color(0.55f, 0.55f, 0.55f, 0.38f);
                img.raycastTarget = false;
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(64f, 64f);
                rt.anchoredPosition = new Vector2((i - 2.5f) * 70f, 10f);
                _iconImages[i] = img;
            }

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

            // 6. 左下：操作提示
            Text hint = MakeText(_canvas.transform, "ControlsHint",
                "WASD 移动  |  Shift 冲刺  |  空格 跳跃  |  对准展品按 E 找回  |  ESC 释放鼠标",
                uiFont, 22, TextAnchor.LowerLeft, Vector2.zero, Vector2.zero, new Color(0.96f, 0.96f, 0.96f, 0.9f));
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0f, 0f);
            hint.rectTransform.pivot = new Vector2(0f, 0f);
            hint.rectTransform.sizeDelta = new Vector2(1100f, 40f);
            hint.rectTransform.anchoredPosition = new Vector2(36f, 28f);
            Outline hintOutline = hint.GetComponent<Outline>();
            if (hintOutline != null)
            {
                hintOutline.effectColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
                hintOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            hint.color = new Color(1f, 1f, 1f, 0.95f);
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
