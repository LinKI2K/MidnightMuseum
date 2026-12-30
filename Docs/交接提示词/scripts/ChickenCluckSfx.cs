using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 「鸡叫」：拾取白羽鸡后循环播放的鸡叫音效。沿用项目规范——全部由代码合成（AudioClip.Create），不引入外部音频素材。
    /// 拾取瞬间先来一声长鸣「喔喔喔——」，随后每隔 2.5~5s 随机播一次「咯咯」短叫（音高 ±15%），永不停止，直到本局重置。
    /// </summary>
    public class ChickenCluckSfx : MonoBehaviour
    {
        public static ChickenCluckSfx Instance { get; private set; }

        private AudioSource _src;
        private AudioClip _cluckClip;
        private AudioClip _crowClip;
        private bool _looping;
        private float _nextCluckTime;

        private static AudioClip s_Cluck;
        private static AudioClip s_Crow;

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
            if (s_Cluck == null) s_Cluck = BuildCluckClip();
            if (s_Crow == null) s_Crow = BuildCrowClip();
            _cluckClip = s_Cluck;
            _crowClip = s_Crow;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            if (!_looping || _src == null || _cluckClip == null) return;
            if (Time.time < _nextCluckTime) return;
            _src.pitch = Random.Range(0.85f, 1.18f);
            _src.PlayOneShot(_cluckClip, 0.62f);
            _nextCluckTime = Time.time + Random.Range(2.5f, 5.0f);
        }

        // —— 程序化合成 ——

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
            AudioClip clip = AudioClip.Create("MM_ChickenCluck", len, 1, sr, false);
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
            AudioClip clip = AudioClip.Create("MM_ChickenCrow", len, 1, sr, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}