using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 局内 HUD：中心准星（倒计时用场景常驻秒表 StopwatchTimerView）。
    /// 2026-12-30 按用户要求移除全部文字提示：交互提示（按 E …）与 Toast 文案均不再显示；
    /// 按 E 交互逻辑保留在 PlayerInteraction，Toast 数据链保留在 MuseumGameState（当前无人渲染，以后补文案从这里接回）。
    /// CanvasScaler 1920×1080 / Match 0.5。
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        [Header("旧版资源（仅供尚未拆分的覆盖层使用）")]
        public Font font;
        public Sprite panelSprite;

        private Canvas _canvas;

        private void Start()
        {
            BuildHud();
        }

        /// <summary>创建覆盖层：中心准星。文字层（PromptPanel / ToastText）已全部移除。</summary>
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

            // 屏幕中心准星（黑底白点）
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
        }
    }
}
