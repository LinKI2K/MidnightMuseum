using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 「断网」阴间滤镜：纯 UGUI 全屏叠加（不依赖 URP 后处理设置，保证任何画质档都能跑）。
    /// 组成：青灰染色 + 暗角 + 滚动噪点 + 偶发画面横向抖动 + HUD 计时牌乱码 0.3s（每 2~4s 一次）。
    /// 仅作视觉/信息干扰，不改任何玩法数值。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class EerieOverlay : MonoBehaviour
    {
        public static EerieOverlay Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _root;
        private RawImage _noise;
        private RectTransform _noiseRt;
        private float _flickerTimer;
        private float _nextJitter;
        private float _jitterEnd;
        private float _nextGlitch;
        private float _glitchEnd;
        private Text _timerText;
        private readonly System.Random _rng = new System.Random(778899);

        private static readonly string JunkChars = "#%&@?!=+<>";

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
            if (_canvas != null) _canvas.enabled = true;
            _nextGlitch = Time.time + 1.5f;
            _nextJitter = Time.time + 2.2f;
            _jitterEnd = 0f;
            _glitchEnd = 0f;
        }

        public void Deactivate()
        {
            if (_canvas != null) _canvas.enabled = false;
            if (_root != null) _root.anchoredPosition = Vector2.zero;
        }

        private void Build()
        {
            GameObject canvasGo = new GameObject("EerieCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50; // 高于 HUD_Canvas(10)，低于结算层（若后续新增可再调）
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
            _noiseRt = _noise.rectTransform;
            Stretch(_noiseRt);
            _noise.uvRect = new Rect(0f, 0f, 10f, 6f);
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
            if (_canvas == null || !_canvas.enabled) return;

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
                bool bursting = Time.time < _jitterEnd;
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

            // 计时牌乱码：每 2~4s 持续 0.3s
            if (_timerText == null) ResolveTimerText();
            if (Time.time >= _nextGlitch)
            {
                _nextGlitch = Time.time + Random.Range(2f, 4f);
                _glitchEnd = Time.time + 0.3f;
            }
            if (_timerText != null && Time.time < _glitchEnd)
            {
                _timerText.text = Garble(_timerText.text);
            }
        }

        private void ResolveTimerText()
        {
            TimerCardView tv = FindObjectOfType<TimerCardView>();
            if (tv == null) return;
            Text[] texts = tv.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].name.ToLowerInvariant().Contains("value"))
                {
                    _timerText = texts[i];
                    return;
                }
            }
            if (texts.Length > 0) _timerText = texts[texts.Length - 1];
        }

        private string Garble(string src)
        {
            if (string.IsNullOrEmpty(src)) return src;
            char[] c = src.ToCharArray();
            for (int i = 0; i < c.Length; i++)
            {
                if (c[i] == ' ') continue;
                if (_rng.NextDouble() < 0.8)
                {
                    c[i] = _rng.NextDouble() < 0.5
                        ? JunkChars[_rng.Next(JunkChars.Length)]
                        : (char)('0' + _rng.Next(10));
                }
            }
            return new string(c);
        }
    }
}