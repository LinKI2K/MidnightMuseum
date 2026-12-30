using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 「断网」阴间滤镜：纯 UGUI 全屏叠加（不依赖 URP 后处理设置，任何画质档都能跑）。
    /// 组成：青灰染色 + 暗角 + 滚动噪点 + 偶发画面横向抖动 + 偶发「断裂花屏」条带（随机位置/高度的噪点与纯色撕裂条、青品红错位条）。
    /// 不再接管计时牌（计时已改为指针秒表，无数字可乱码）。仅作视觉干扰，不改任何玩法数值。
    /// v_effects：Canvas 层级 9（低于 HUD_Canvas 10，滤镜只罩 3D 画面，不压暗秒表/准星/Toast）；
    /// 总闸断电期间滤镜与花屏整体关闭（断电冷调已足够，双重压暗影响逃跑），恢复供电且「断网」状态仍在时自动恢复。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class EerieOverlay : MonoBehaviour
    {
        public static EerieOverlay Instance { get; private set; }

        private const int BarCount = 7;

        private Canvas _canvas;
        private RectTransform _root;
        private RawImage _noise;
        private RawImage[] _bars;
        private RectTransform[] _barRts;

        private bool _intentActive; // 「断网」状态仍激活（与断电抑制区分开）
        private float _flickerTimer;
        private float _nextJitter;
        private float _jitterEnd;
        private float _nextTear;
        private float _tearEnd;
        private float _tearStep;
        private readonly System.Random _rng = new System.Random(778899);

        public static EerieOverlay Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("EerieOverlay");
            go.AddComponent<EerieOverlay>();
            return Instance;
        }

        public static void SetActive(bool on)
        {
            if (on)
            {
                EerieOverlay e = Ensure();
                if (e != null) e.Activate();
            }
            else if (Instance != null)
            {
                Instance.Deactivate();
            }
        }

        private void Awake()
        {
            Instance = this;
            Build();
            _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Activate()
        {
            _intentActive = true;
            if (_canvas != null) _canvas.enabled = true;
            _nextJitter = Time.time + 2.2f;
            _nextTear = Time.time + 2.0f;
            _jitterEnd = 0f;
            _tearEnd = 0f;
        }

        public void Deactivate()
        {
            _intentActive = false;
            SuppressVisual();
        }

        /// <summary>断电期间只关闭画面表现，不清除「断网」状态本身。</summary>
        private void SuppressVisual()
        {
            if (_canvas != null) _canvas.enabled = false;
            if (_root != null) _root.anchoredPosition = Vector2.zero;
            if (_bars != null)
                for (int i = 0; i < _bars.Length; i++)
                    if (_bars[i] != null) _bars[i].gameObject.SetActive(false);
        }

        private void Build()
        {
            GameObject canvasGo = new GameObject("EerieCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9; // 低于 HUD_Canvas(10)：滤镜只罩 3D 画面，秒表/准星/Toast 保持清晰；以后结算层请设 ≥20
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject rootGo = new GameObject("Root", typeof(RectTransform));
            rootGo.transform.SetParent(canvasGo.transform, false);
            _root = rootGo.GetComponent<RectTransform>();
            Stretch(_root);

            // 1) 青灰染色
            GameObject tintGo = new GameObject("Tint", typeof(RectTransform), typeof(Image));
            tintGo.transform.SetParent(_root, false);
            Image tint = tintGo.GetComponent<Image>();
            tint.color = new Color(0.05f, 0.15f, 0.12f, 0.27f);
            tint.raycastTarget = false;
            Stretch(tint.rectTransform);

            // 2) 暗角
            GameObject vigGo = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            vigGo.transform.SetParent(_root, false);
            RawImage vig = vigGo.GetComponent<RawImage>();
            vig.texture = BuildVignetteTexture(128);
            vig.color = new Color(0f, 0.02f, 0.01f, 0.85f);
            vig.raycastTarget = false;
            Stretch(vig.rectTransform);

            // 3) 滚动噪点
            GameObject noiseGo = new GameObject("Noise", typeof(RectTransform), typeof(RawImage));
            noiseGo.transform.SetParent(_root, false);
            _noise = noiseGo.GetComponent<RawImage>();
            _noise.texture = BuildNoiseTexture(96);
            _noise.color = new Color(0.72f, 0.95f, 0.85f, 0.10f);
            _noise.raycastTarget = false;
            Stretch(_noise.rectTransform);
            _noise.uvRect = new Rect(0f, 0f, 10f, 6f);

            // 4) 断裂花屏条带池（默认全部关闭，撕裂窗口内随机启用）
            _bars = new RawImage[BarCount];
            _barRts = new RectTransform[BarCount];
            for (int i = 0; i < BarCount; i++)
            {
                GameObject barGo = new GameObject("TearBar_" + i, typeof(RectTransform), typeof(RawImage));
                barGo.transform.SetParent(_root, false);
                RawImage bar = barGo.GetComponent<RawImage>();
                bar.raycastTarget = false;
                RectTransform rt = bar.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(0f, 12f);
                rt.anchoredPosition = Vector2.zero;
                barGo.SetActive(false);
                _bars[i] = bar;
                _barRts[i] = rt;
            }
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Texture2D BuildVignetteTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f);
                    float a = Mathf.Clamp01((d - 0.42f) / 0.58f);
                    a = a * a;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildNoiseTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            Color[] px = new Color[size * size];
            System.Random rng = new System.Random(13579);
            for (int i = 0; i < px.Length; i++)
            {
                float v = (float)rng.NextDouble();
                px[i] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void Update()
        {
            if (_canvas == null) return;

            // 断电联动（2026-12-30 对齐口径）：总闸拉下后关闭滤镜+花屏；恢复供电且状态仍在时自动回来
            NightLightingController lighting = NightLightingController.Instance;
            if (lighting != null && lighting.IsBlackout)
            {
                if (_canvas.enabled) SuppressVisual();
                return;
            }
            if (_intentActive && !_canvas.enabled) Activate();
            if (!_canvas.enabled) return;

            bool bursting = Time.time < _jitterEnd;

            // 噪点滚动 + 闪烁
            _flickerTimer -= Time.deltaTime;
            if (_flickerTimer <= 0f)
            {
                _flickerTimer = 0.07f;
                if (_noise != null)
                {
                    Rect uv = _noise.uvRect;
                    uv.x = (float)_rng.NextDouble();
                    uv.y = (float)_rng.NextDouble();
                    _noise.uvRect = uv;
                }
            }
            if (_noise != null)
            {
                float baseA = bursting ? 0.22f : 0.08f + 0.04f * Mathf.Sin(Time.time * 23f);
                Color c = _noise.color;
                c.a = baseA;
                _noise.color = c;
            }

            // 偶发横向抖动（每 3.5~6s，持续 0.14s）
            if (Time.time >= _nextJitter)
            {
                _nextJitter = Time.time + Random.Range(3.5f, 6f);
                _jitterEnd = Time.time + 0.14f;
            }
            if (_root != null)
            {
                if (Time.time < _jitterEnd)
                {
                    float amp = 10f + (float)_rng.NextDouble() * 16f;
                    float dir = _rng.NextDouble() < 0.5 ? -1f : 1f;
                    _root.anchoredPosition = new Vector2(dir * amp, Random.Range(-2f, 2f));
                }
                else if (_root.anchoredPosition != Vector2.zero)
                {
                    _root.anchoredPosition = Vector2.zero;
                }
            }

            // 断裂花屏：每 2.2~4.8s 抽一次，持续 0.10~0.24s，期间每 ~0.035s 重新随机条带
            if (Time.time >= _nextTear)
            {
                _nextTear = Time.time + Random.Range(2.2f, 4.8f);
                _tearEnd = Time.time + Random.Range(0.10f, 0.24f);
                _tearStep = 0f;
            }

            bool tearing = Time.time < _tearEnd;
            if (tearing && Time.time >= _tearStep)
            {
                _tearStep = Time.time + 0.035f;
                RefreshTearBars();
            }
            else if (!tearing)
            {
                for (int i = 0; i < _bars.Length; i++)
                    if (_bars[i] != null && _bars[i].gameObject.activeSelf) _bars[i].gameObject.SetActive(false);
            }
        }

        private void RefreshTearBars()
        {
            const float refHeight = 1080f;
            int active = 3 + _rng.Next(0, BarCount - 2); // 3~7 条
            for (int i = 0; i < _bars.Length; i++)
            {
                RawImage bar = _bars[i];
                if (bar == null) continue;
                if (i >= active)
                {
                    if (bar.gameObject.activeSelf) bar.gameObject.SetActive(false);
                    continue;
                }

                if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);

                bool thin = _rng.NextDouble() < 0.30;
                float h = thin ? (2f + (float)_rng.NextDouble() * 3f) : (10f + (float)_rng.NextDouble() * 70f);
                float y = (float)_rng.NextDouble() * refHeight;
                float offsetX = ((float)_rng.NextDouble() * 2f - 1f) * 180f;

                RectTransform rt = _barRts[i];
                rt.sizeDelta = new Vector2(0f, h);
                rt.anchoredPosition = new Vector2(offsetX, -y);

                int kind = _rng.Next(0, 5);
                if (kind == 0)            // 纯黑撕裂条
                {
                    bar.texture = null;
                    bar.color = new Color(0f, 0f, 0f, 0.92f);
                }
                else if (kind == 1)       // 青白过曝条
                {
                    bar.texture = null;
                    bar.color = new Color(0.72f, 1f, 0.96f, 0.78f);
                }
                else if (kind == 2)       // 品红错位条
                {
                    bar.texture = null;
                    bar.color = new Color(1f, 0.25f, 0.72f, 0.55f);
                }
                else                      // 横向拉丝噪点条
                {
                    bar.texture = _noise != null ? _noise.texture : BuildNoiseTexture(96);
                    bar.color = new Color(0.75f, 1f, 0.88f, 0.65f);
                    bar.uvRect = new Rect((float)_rng.NextDouble(), (float)_rng.NextDouble(), 26f, 0.9f);
                }
            }
        }
    }
}
