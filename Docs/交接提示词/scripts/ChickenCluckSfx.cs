using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 「鸡叫」：拾取白羽鸡后循环播放的鸡叫音效。
    /// 素材优先级：
    ///   1) Resources/Audio/Chicken/ChickenCrow            —— 拾取瞬间的长鸣（可选）
    ///   2) Resources/Audio/Chicken/Clucks/*（任意多条）    —— 循环「咯咯」随机抽一条（可选）
    ///   3) 找不到素材 → 用代码合成的占位鸡叫（AudioClip.Create）
    /// 拾取后先一声长鸣，之后每 2.5~5s 随机一声鸡叫（音高 ±15%）无限循环，直到本局重置。
    /// </summary>
    public class ChickenCluckSfx : MonoBehaviour
    {
        public static ChickenCluckSfx Instance { get; private set; }

        private AudioSource _src;
        private AudioClip _crowClip;
        private AudioClip[] _cluckClips;
        private bool _looping;
        private float _nextCluckTime;

        private static AudioClip s_Crow;
        private static AudioClip[] s_Clucks;

        public static ChickenCluckSfx Ensure()
        {
            if (Instance != null) return Instance;
            FirstPersonController fpc = FindObjectOfType<FirstPersonController>();
            GameObject host = fpc != null ? fpc.gameObject : new GameObject("ChickenSfxHost");
            ChickenCluckSfx c = host.GetComponent<ChickenCluckSfx>();
            if (c == null) c = host.AddComponent<ChickenCluckSfx>();
            return c;
        }

        public static void StopIfAny()
        {
            if (Instance == null) return;
            Instance._looping = false;
            if (Instance._src != null) Instance._src.Stop();
        }

        private void Awake()
        {
            Instance = this;
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f; // 2D，永远贴在耳边
            _src.loop = false;
            _src.volume = 1f;
            LoadClips();
            _crowClip = s_Crow;
            _cluckClips = s_Clucks;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static void LoadClips()
        {
            if (s_Crow != null && s_Clucks != null && s_Clucks.Length > 0) return;

            // 1) 正式素材（可选覆盖）
            AudioClip crowRes = Resources.Load<AudioClip>("Audio/Chicken/ChickenCrow");
            AudioClip[] cluckRes = Resources.LoadAll<AudioClip>("Audio/Chicken/Clucks");

            // 2) 占位合成
            s_Crow = crowRes != null ? crowRes : BuildCrowClip();
            if (cluckRes != null && cluckRes.Length > 0) s_Clucks = cluckRes;
            else s_Clucks = new[] { BuildCluckClip() };
        }

        /// <summary>拾取瞬间的「喔喔喔——」。</summary>
        public void PlayCrow()
        {
            if (_src == null || _crowClip == null) return;
            _src.pitch = 1f;
            _src.PlayOneShot(_crowClip, 0.9f);
        }

        /// <summary>开始无限循环「咯咯」。</summary>
        public void StartLoop()
        {
            _looping = true;
            _nextCluckTime = Time.time + 1.4f;
        }

        private void Update()
        {
            if (!_looping || _src == null || _cluckClips == null || _cluckClips.Length == 0) return;
            if (Time.time < _nextCluckTime) return;
            AudioClip clip = _cluckClips[Random.Range(0, _cluckClips.Length)];
            if (clip == null) return;
            _src.pitch = Random.Range(0.85f, 1.18f);
            _src.PlayOneShot(clip, 0.62f);
            _nextCluckTime = Time.time + Random.Range(2.5f, 5.0f);
        }

        // —— 占位合成音（正式素材到位前先顶着用）——

        private static AudioClip BuildCluckClip()
        {
            const int sr = 44100;
            float dur = 0.46f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] d = new float[len];
            System.Random rng = new System.Random(20261230);

            // 两个音节：短-稍长
            float[] starts = { 0.02f, 0.21f };
            float[] durs = { 0.13f, 0.20f };
            float[] baseF = { 640f, 560f };
            float lp = 0f;

            for (int s = 0; s < 2; s++)
            {
                int a = Mathf.RoundToInt(starts[s] * sr);
                int n = Mathf.RoundToInt(durs[s] * sr);
                for (int i = 0; i < n && a + i < len; i++)
                {
                    float t = i / (float)sr;
                    float p = t / durs[s];
                    float attack = Mathf.Clamp01(t / 0.006f);
                    float decay = Mathf.Exp(-t * (s == 0 ? 16f : 11f));
                    float env = attack * decay * Mathf.Clamp01((1f - p) * 6f);

                    // 音高先扬后落
                    float f = baseF[s] * (1f + 0.28f * Mathf.Exp(-t * 28f) - 0.12f * p);
                    float ph = 2f * Mathf.PI * f * t;
                    float tone = Mathf.Sin(ph) * 0.55f + Mathf.Sin(ph * 2f) * 0.28f + Mathf.Sin(ph * 3f) * 0.14f;

                    // 喉音颤动（~55Hz 幅度调制）+ 一点噪声
                    float throat = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 55f * t + s);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.20f;

                    lp = Mathf.Lerp(lp, (tone * throat + noise), 0.35f);
                    d[a + i] += lp * env * 0.55f;
                }
            }

            for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            AudioClip clip = AudioClip.Create("MM_ChickenCluckPlaceholder", len, 1, sr, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip BuildCrowClip()
        {
            const int sr = 44100;
            float dur = 1.05f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] d = new float[len];

            // 四段音高轮廓（喔-喔-喔——）
            float[] segT = { 0.00f, 0.17f, 0.42f, 0.70f, 1.02f };
            float[] segF0 = { 480f, 640f, 720f, 470f };
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                int seg = 0;
                for (int k = 0; k < 4; k++) if (t >= segT[k]) seg = k;
                float localT = t - segT[seg];
                float segLen = segT[seg + 1] - segT[seg];
                float p = Mathf.Clamp01(localT / segLen);
                float f0 = Mathf.Lerp(segF0[seg], segF0[Mathf.Min(seg + 1, 3)], p) * (1f + 0.03f * Mathf.Sin(2f * Mathf.PI * 22f * t));
                float ph = 2f * Mathf.PI * Mathf.Clamp(f0, 120f, 1400f) * t;
                float tone = Mathf.Sin(ph) * 0.55f + Mathf.Sin(ph * 2f) * 0.30f + Mathf.Sin(ph * 3f) * 0.15f;
                float env = Mathf.Clamp01(localT / 0.02f) * Mathf.Clamp01((segLen - localT) / 0.05f);
                float grain = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 38f * t);
                lp = Mathf.Lerp(lp, tone * grain, 0.4f);
                d[i] = lp * env * 0.55f;
            }

            for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            AudioClip clip = AudioClip.Create("MM_ChickenCrowPlaceholder", len, 1, sr, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}