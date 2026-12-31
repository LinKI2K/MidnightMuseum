using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 秒表计时 HUD（场景常驻版）：
    /// 直接挂在场景里的 StopwatchTimer 根节点上，表盘（Dial）与指针（Needle）都是场景物体，
    /// 可在编辑器随时调整位置、尺寸、贴图，无需进 Play 才生成。
    /// 规则：指针旋转角度 = 360° × 剩余时间 / 总时长（120s 满格指 12 点，随时间顺时针扫完一圈为 0）。
    ///       剩余 ≤ warningSeconds 时指针染红闪烁 + 整个秒表轻微脉动（依然没有数字）。
    ///       Sweep（Radial360 填充的红色圆形 Image）随已流逝时间从 12 点起顺时针展开，
    ///       填满「指针划过的地方」，让时间流逝更直观。
    /// 依赖：MuseumGameState.Instance（读取 TimeRemaining / durationSeconds），不改任何计时逻辑。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class StopwatchTimerView : MonoBehaviour
    {
        [Header("告警")]
        [Tooltip("剩余时间低于该值（秒）时指针变红闪烁、表盘脉动")]
        public float warningSeconds = 15f;

        [Header("指针划过的红色扇区")]
        [Tooltip("从 12 点起顺时针展开的红色区域颜色与透明度")]
        public Color sweepColor = new Color(0.86f, 0.12f, 0.12f, 0.42f);
        [Tooltip("最后 warningSeconds 秒扇区闪烁时的透明度上限")]
        [Range(0f, 1f)]
        public float sweepWarningAlpha = 0.62f;

        [Header("引用（留空则自动找子物体 Dial / Needle / Sweep）")]
        [SerializeField] private RectTransform needleRt;
        [SerializeField] private Image needleImg;
        [SerializeField] private Image sweepImg;
        [SerializeField] private RectTransform rootRt;

        private MuseumGameState _game;
        private Color _needleBaseColor = Color.white;
        private Vector3 _rootBaseScale = Vector3.one;

        private void Awake()
        {
            ResolveRefs();
            if (rootRt != null) _rootBaseScale = rootRt.localScale;
        }

        /// <summary>补齐引用：Inspector 里没拖的话就按名字找子物体。</summary>
        private void ResolveRefs()
        {
            if (rootRt == null) rootRt = transform as RectTransform;
            if (needleRt == null)
            {
                Transform t = transform.Find("Needle");
                if (t != null) needleRt = t as RectTransform;
            }
            if (needleImg == null && needleRt != null) needleImg = needleRt.GetComponent<Image>();
            if (needleImg != null) _needleBaseColor = needleImg.color;
            if (sweepImg == null)
            {
                // Sweep 挂在 Dial 下，保证绘制顺序在表盘之上、指针之下
                Transform s = transform.Find("Dial/Sweep");
                if (s == null) s = transform.Find("Sweep");
                if (s != null) sweepImg = s.GetComponent<Image>();
            }
        }

        private void Update()
        {
            if (_game == null) _game = MuseumGameState.Instance != null ? MuseumGameState.Instance : FindObjectOfType<MuseumGameState>();
            if (_game == null || needleRt == null) return;

            if (rootRt == null || needleImg == null || sweepImg == null) ResolveRefs();

            float total = Mathf.Max(1f, _game.durationSeconds);
            float remain = Mathf.Clamp(_game.TimeRemaining, 0f, total + 8f);

            // 剩余越多指针越靠近 12 点正上方：120s 满格在 12 点，随时间流逝顺时针扫完一圈为 0
            float angle = 360f * (remain / total);
            needleRt.localEulerAngles = new Vector3(0f, 0f, angle);

            // 指针从 12 点起顺时针扫过的区域染红：已流逝比例 = 1 - 剩余比例
            bool warn = remain <= warningSeconds && remain > 0f;
            if (sweepImg != null)
            {
                sweepImg.fillAmount = Mathf.Clamp01(1f - remain / total);
                Color c = sweepColor;
                if (warn)
                    c.a = Mathf.Lerp(sweepColor.a, sweepWarningAlpha,
                        0.5f + 0.5f * Mathf.Sin(Time.time * 7f));
                sweepImg.color = c;
            }

            // 最后 15 秒：指针转红 + 表盘轻微脉动（依然没有数字）
            if (needleImg != null)
                needleImg.color = warn
                    ? Color.Lerp(_needleBaseColor, new Color(1f, 0.32f, 0.28f, 1f), 0.65f + 0.35f * Mathf.Sin(Time.time * 7f))
                    : _needleBaseColor;
            if (rootRt != null)
            {
                float s = warn ? 1f + 0.03f * Mathf.Sin(Time.time * 7f) : 1f;
                rootRt.localScale = new Vector3(_rootBaseScale.x * s, _rootBaseScale.y * s, _rootBaseScale.z);
            }
        }
    }
}
