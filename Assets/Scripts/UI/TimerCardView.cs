using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 独立 HUD 实例：闭馆倒计时牌。
    /// 文案、配色、告警阈值等全部暴露在 Inspector，修改 Prefab 或场景实例即可调整，无需改代码。
    /// </summary>
    public class TimerCardView : MonoBehaviour
    {
        [Header("组件引用")]
        [SerializeField] private Text labelText;
        [SerializeField] private Text valueText;

        [Header("文案与格式")]
        [SerializeField] private string label = "闭馆剩余";
        [SerializeField] private string timeFormat = "{0:00}:{1:00}";

        [Header("告警样式")]
        [SerializeField] private float warningSeconds = 30f;
        [SerializeField] private Color normalColor = new Color(0.17f, 0.17f, 0.17f, 1f);
        [SerializeField] private Color warningColor = new Color(0.88f, 0.28f, 0.28f, 1f);

        private void Reset()
        {
            if (labelText == null) labelText = transform.Find("TimerLabel")?.GetComponent<Text>();
            if (valueText == null) valueText = transform.Find("TimerValue")?.GetComponent<Text>();
            ApplyLabel();
        }

        private void OnValidate()
        {
            ApplyLabel();
        }

        private void ApplyLabel()
        {
            if (labelText != null) labelText.text = label;
        }

        public void SetTime(float seconds)
        {
            int sec = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            if (valueText != null)
            {
                valueText.text = string.Format(timeFormat, sec / 60, sec % 60);
                valueText.color = seconds <= warningSeconds ? warningColor : normalColor;
            }
        }
    }
}
