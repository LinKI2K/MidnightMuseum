using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 秒表计时 HUD（场景常驻版）：
    /// 直接挂在场景里的 StopwatchTimer 根节点上，表盘（Dial）与指针（Needle）都是场景物体，
    /// 可在编辑器随时调整位置、尺寸、贴图，无需进 Play 才生成。
    /// 规则：指针旋转角度 = 360° × 剩余时间 / 总时长（240s 满格指 12 点，随时间顺时针扫完一圈为 0）。
    ///       剩余 ≤ warningSeconds 时指针染红闪烁 + 整个秒表轻微脉动（依然没有数字）。
    /// 依赖：MuseumGameState.Instance（读取 TimeRemaining / durationSeconds），不改任何计时逻辑。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class StopwatchTimerView : MonoBehaviour
    {
        [Header("告警")]
        [Tooltip("剩余时间低于该值（秒）时指针变红闪烁、表盘脉动")]
        public float warningSeconds = 30f;

        [Header("引用（留空则自动找子物体 Dial / Needle）")]
        [SerializeField] private RectTransform needleRt;
        [SerializeField] private Image needleImg;
        [SerializeField] private RectTransform rootRt;

        private MuseumGameState _game;
        private Color _needleBaseColor = Color.white;

        private void Awake()
        {
            ResolveRefs();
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
        }

        private void Update()
        {
            if (_game == null) _game = MuseumGameState.Instance != null ? MuseumGameState.Instance : FindObjectOfType<MuseumGameState>();
            if (_game == null || needleRt == null) return;

            if (rootRt == null || needleImg == null) ResolveRefs();

            float total = Mathf.Max(1f, _game.durationSeconds);
            float remain = Mathf.Clamp(_game.TimeRemaining, 0f, total + 15f);

            // 剩余越多指针越靠近 12 点正上方：240s 满格在 12 点，随时间流逝顺时针扫完一圈为 0
            float angle = 360f * (remain / total);
            needleRt.localEulerAngles = new Vector3(0f, 0f, angle);

            // 最后 30 秒：指针转红 + 表盘轻微脉动（依然没有数字）
            bool warn = remain <= warningSeconds && remain > 0f;
            if (needleImg != null)
                needleImg.color = warn
                    ? Color.Lerp(_needleBaseColor, new Color(1f, 0.32f, 0.28f, 1f), 0.65f + 0.35f * Mathf.Sin(Time.time * 7f))
                    : _needleBaseColor;
            if (rootRt != null)
            {
                float s = warn ? 1f + 0.03f * Mathf.Sin(Time.time * 7f) : 1f;
                rootRt.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
