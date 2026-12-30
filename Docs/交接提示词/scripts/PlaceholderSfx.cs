using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 占位音效工具（正式素材到位前先顶着用；找到同名 Resources 素材会自动替换，无需改代码）。
    /// 约定：把素材丢到下面路径即可覆盖占位合成音：
    ///   Assets/Resources/Audio/SFX/FakeFail              ← 假奶蛋拾取「这是假的」提示音
    ///   Assets/Resources/Audio/Chicken/ChickenCrow       ← 白羽鸡拾取瞬间的长鸣
    ///   Assets/Resources/Audio/Chicken/Clucks/*（任意多个）← 白羽鸡循环鸡叫（随机抽一条播）
    /// </summary>
    public static class PlaceholderSfx
    {
        public const string FakeFailResourcePath = "Audio/SFX/FakeFail";

        /// <summary>假奶蛋：两段下行锯齿「嗡——嗡——」，一听就知道“不对”。无外部素材时实时合成。</summary>
        public static void PlayFakeFail()
        {
            if (Application.isPlaying == false) return;
            AudioClip clip = Resources.Load<AudioClip>(FakeFailResourcePath);
            if (clip == null) clip = BuildFakeFailPlaceholder();
            if (clip == null) return;

            GameObject go = new GameObject("OneShot_FakeFail");
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = 0.85f;
            src.Play();
            Object.Destroy(go, clip.length + 0.2f);
        }

        private static AudioClip BuildFakeFailPlaceholder()
        {
            const int sr = 44100;
            float dur = 0.34f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] d = new float[len];

            // 两段：0.00–0.15 (300→220Hz) 与 0.17–0.33 (240→150Hz)，方波味 + 低通
            float[] starts = { 0f, 0.17f };
            float[] durs = { 0.15f, 0.16f };
            float[] f0 = { 300f, 240f };
            float[] f1 = { 220f, 150f };
            float lp = 0f;

            for (int s = 0; s < 2; s++)
            {
                int a = Mathf.RoundToInt(starts[s] * sr);
                int n = Mathf.RoundToInt(durs[s] * sr);
                for (int i = 0; i < n && a + i < len; i++)
                {
                    float t = i / (float)sr;
                    float p = t / durs[s];
                    float freq = Mathf.Lerp(f0[s], f1[s], p);
                    float ph = 2f * Mathf.PI * freq * t;
                    float w = Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 3f) * 0.22f + Mathf.Sin(ph * 5f) * 0.1f;
                    float env = Mathf.Clamp01(t / 0.006f) * Mathf.Clamp01((1f - p) * 5f);
                    lp = Mathf.Lerp(lp, w, 0.5f);
                    d[a + i] += lp * env * 0.5f;
                }
            }

            for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            AudioClip clip = AudioClip.Create("MM_FakeFailPlaceholder", len, 1, sr, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}