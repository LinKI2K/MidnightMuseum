using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 独立 HUD 实例：已找回计数 + 6 枚展品图标。
    /// 计数格式、图标尺寸/间距、亮灰配色均在 Inspector 调整；图标排布点右键菜单「应用图标排布」即时生效。
    /// </summary>
    public class CollectCardView : MonoBehaviour
    {
        [Header("组件引用")]
        [SerializeField] private Text countText;
        [SerializeField] private Image[] iconImages = new Image[6];

        [Header("文案与配色")]
        [SerializeField] private string countFormat = "已找回 {0} / {1}";
        [SerializeField] private Color collectedColor = Color.white;
        [SerializeField] private Color lockedColor = new Color(0.55f, 0.55f, 0.55f, 0.38f);

        [Header("图标排布")]
        [SerializeField] private Vector2 iconSize = new Vector2(64f, 64f);
        [SerializeField] private float iconSpacing = 70f;
        [SerializeField] private float iconBottomOffset = 10f;

        private void Reset()
        {
            if (countText == null) countText = transform.Find("CountLabel")?.GetComponent<Text>();
            if (iconImages == null || iconImages.Length == 0)
            {
                iconImages = new Image[6];
                for (int i = 0; i < 6; i++)
                    iconImages[i] = transform.Find("Icon_" + (i + 1))?.GetComponent<Image>();
            }
            ApplyIconLayout();
        }

        public void SetProgress(int collected, int total, ExhibitPickup[] pickups)
        {
            if (countText != null)
                countText.text = string.Format(countFormat, collected, total);

            if (iconImages == null || pickups == null) return;
            foreach (ExhibitPickup p in pickups)
            {
                int idx = p.exhibitIndex - 1;
                if (idx >= 0 && idx < iconImages.Length && iconImages[idx] != null)
                    iconImages[idx].color = p.collected ? collectedColor : lockedColor;
            }
        }

        [ContextMenu("应用图标排布")]
        public void ApplyIconLayout()
        {
            if (iconImages == null) return;
            for (int i = 0; i < iconImages.Length; i++)
            {
                Image img = iconImages[i];
                if (img == null) continue;
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = iconSize;
                rt.anchoredPosition = new Vector2((i - (iconImages.Length - 1) * 0.5f) * iconSpacing, iconBottomOffset);
            }
        }
    }
}
