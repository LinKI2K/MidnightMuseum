using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 秒表计时 HUD（替换原来的数字「计时牌」）：
    /// 只显示表盘 + 一根指针，不给任何数字读数，玩家只能看指针位置估剩余时间。
    /// 规则：指针旋转角度 = 360° × 剩余时间 / 总时长（240s 正好逆时针转一圈；+15s 奖励会略微过 12 点）。
    /// 素材：优先读 Resources/UI/Clock/UI_Clock_Dial 与 UI_Clock_Hands（1024×1024 透明底、圆心居中）；
    ///       找不到时用代码生成的圆形表盘 + 指针兜底，保证不空窗。
    /// 运行时自建，并把旧的数字计时牌（TimerCardView）隐藏。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class StopwatchTimerView : MonoBehaviour
    {
        public static StopwatchTimerView Instance { get; private set; }

        public float stopwatchSize = 190f;
        public float warningSeconds = 30f;

        private MuseumGameState _game;
        private RectTransform _root;
        private RectTransform _needleRt;
        private Image _needleImg;
        private static Sprite s_Dial;
        private static Sprite s_Needle;

        public static StopwatchTimerView Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("StopwatchTimerView");
            return go.AddComponent<StopwatchTimerView>();
        }

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            Transform parent = null;
            Vector2 anchor = new Vector2(0f, 1f);
            Vector2 pivot = new Vector2(0f, 1f);
            Vector2 anchoredPos = new Vector2(40f, -40f);

            // 1) 先把原来的数字计时牌藏起来，并沿用它的位置
            TimerCardView card = FindObjectOfType<TimerCardView>(true);
            if (card != null)
            {
                RectTransform crt = card.GetComponent<RectTransform>();
                if (crt != null)
                {
                    anchor = crt.anchorMin;
                    pivot = new Vector2(0.5f, 0.5f);
                    anchoredPos = crt.anchoredPosition;
                }
                card.gameObject.SetActive(false);
            }

            // 2) 找到 HUD 画布
            GameHud hud = FindObjectOfType<GameHud>();
            if (hud != null)
            {
                Transform t = hud.transform.Find("HUD_Canvas");
                if (t != null) parent = t;
            }
            if (parent == null)
            {
                GameObject canvasGo = new GameObject("StopwatchCanvas", typeof(RectTransform));
                Canvas c = canvasGo.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 11;
                CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920f, 1080f);
                cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                cs.matchWidthOrHeight = 0.5f;
                parent = canvasGo.transform;
            }

            // 3) 秒表根节点
            GameObject rootGo = new GameObject("StopwatchTimer", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = _root.anchorMax = anchor;
            _root.pivot = pivot;
            _root.anchoredPosition = anchoredPos;
            Vector2 size = new Vector2(stopwatchSize, stopwatchSize);
            _root.sizeDelta = size;

            EnsureSprites();
            Sprite dialSprite = s_Dial;
            Sprite needleSprite = s_Needle;

            // 4) 表盘
            GameObject dialGo = new GameObject("Dial", typeof(RectTransform), typeof(Image));
            dialGo.transform.SetParent(_root, false);
            Image dial = dialGo.GetComponent<Image>();
            dial.sprite = dialSprite;
            dial.preserveAspect = true;
            dial.raycastTarget = false;
            Stretch(dial.rectTransform);

            // 5) 指针（绕表盘圆心旋转）
            GameObject needleGo = new GameObject("Needle", typeof(RectTransform), typeof(Image));
            needleGo.transform.SetParent(_root, false);
            _needleImg = needleGo.GetComponent<Image>();
            _needleImg.sprite = needleSprite;
            _needleImg.preserveAspect = true;
            _needleImg.raycastTarget = false;
            _needleRt = _needleImg.rectTransform;
            Stretch(_needleRt);
            _needleRt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void EnsureSprites()
        {
            if (s_Dial != null && s_Needle != null) return;

            Texture2D dialTex = Resources.Load<Texture2D>("UI/Clock/UI_Clock_Dial");
            Texture2D needleTex = Resources.Load<Texture2D>("UI/Clock/UI_Clock_Hands");

            if (dialTex != null)
                s_Dial = Sprite.Create(dialTex, new Rect(0f, 0f, dialTex.width, dialTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (needleTex != null)
                s_Needle = Sprite.Create(needleTex, new Rect(0f, 0f, needleTex.width, needleTex.height), new Vector2(0.5f, 0.5f), 100f);

            if (s_Dial == null || s_Needle == null)
            {
                Debug.LogWarning("[StopwatchTimerView] 缺少 Resources/UI/Clock 下的秒表贴图，已使用代码兜底图形。");
                if (s_Dial == null) s_Dial = BuildFallbackDial();
                if (s_Needle == null) s_Needle = BuildFallbackNeedle();
            }
        }

        private static Sprite BuildFallbackDial()
        {
            const int n = 256;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color[] px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    if (d > 0.96f) px[y * n + x] = new Color(0f, 0f, 0f, 0f);
                    else if (d > 0.86f) px[y * n + x] = new Color(0.55f, 0.42f, 0.2f, 1f);
                    else px[y * n + x] = new Color(0.97f, 0.96f, 0.92f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildFallbackNeedle()
        {
            const int n = 256;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color[] px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float t = (y - c) / c;                 // 0..1 向上
                    float halfW = Mathf.Lerp(0.045f, 0.012f, Mathf.Clamp01(t)) * n;
                    bool onNeedle = t > -0.06f && t < 0.78f && Mathf.Abs(x - c) <= halfW;
                    px[y * n + x] = onNeedle ? new Color(0.08f, 0.08f, 0.1f, 1f) : new Color(0f, 0f, 0f, 0f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        private void Update()
        {
            if (_game == null) _game = MuseumGameState.Instance != null ? MuseumGameState.Instance : FindObjectOfType<MuseumGameState>();
            if (_game == null || _needleRt == null) return;

            float total = Mathf.Max(1f, _game.durationSeconds);
            float remain = Mathf.Clamp(_game.TimeRemaining, 0f, total + 15f);

            // 剩余越多指针越靠右上方：240s 满格在 12 点，逆时针走完一圈为 0
            float angle = 360f * (remain / total);
            _needleRt.localEulerAngles = new Vector3(0f, 0f, angle);

            // 最后 30 秒：指针转红 + 表盘轻微脉动（依然没有数字）
            bool warn = remain <= warningSeconds && remain > 0f;
            if (_needleImg != null)
                _needleImg.color = warn
                    ? Color.Lerp(Color.white, new Color(1f, 0.32f, 0.28f, 1f), 0.65f + 0.35f * Mathf.Sin(Time.time * 7f))
                    : Color.white;
            if (_root != null)
            {
                float s = warn ? 1f + 0.03f * Mathf.Sin(Time.time * 7f) : 1f;
                _root.localScale = new Vector3(s, s, 1f);
            }
        }
    }

    /// <summary>独立自举：进入 Whitebox 场景自动挂 StopwatchTimerView（不依赖勾选场景物体，也不依赖拾取效果系统）。</summary>
    public class StopwatchStarter : MonoBehaviour
    {
        private void Start()
        {
            if (MuseumGameState.Instance == null) return;
            StopwatchTimerView.Ensure();
        }
    }

    public static class StopwatchBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Whitebox") return;
            if (GameObject.Find("__StopwatchSystem") != null) return;
            GameObject go = new GameObject("__StopwatchSystem");
            go.AddComponent<StopwatchStarter>();
        }
    }
}