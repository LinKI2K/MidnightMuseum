using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 自制合成音效与粒子反馈工具（不依赖外部音频素材，满足素材来源规范）。
    /// </summary>
    public static class FeedbackUtil
    {
        private static readonly Color[] ConfettiPalette =
        {
            new Color(0.95f, 0.78f, 0.29f), // 暖黄
            new Color(0.90f, 0.28f, 0.28f), // 红章红
            new Color(0.49f, 0.95f, 0.75f), // 应急绿
            new Color(0.35f, 0.72f, 0.95f), // 亮蓝
            new Color(0.91f, 0.50f, 0.64f), // 粉
            new Color(0.97f, 0.97f, 0.95f)  // 米白
        };

        public static void PlayChime(int pitchIndex)
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.26f);
            float[] data = new float[len];
            float f0 = 520f + Mathf.Clamp(pitchIndex, 1, 6) * 65f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 16f) * Mathf.Min(1f, t * 400f);
                float freq = t < 0.05f ? f0 * (1f + t * 6f) : f0 * 1.3f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * t)) * env * 0.25f;
            }
            PlayClip(data, sr, "MM_PickupChime");
        }

        public static void PlayBuzz()
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.32f);
            float[] data = new float[len];
            var rng = new System.Random(1234);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 300f);
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                data[i] = (sq * 0.4f + noise) * env * 0.22f;
            }
            PlayClip(data, sr, "MM_SwitchBuzz");
        }

        public static void PlaySlide()
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.75f);
            float[] data = new float[len];
            var rng = new System.Random(4321);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.75f) * Mathf.PI) * 0.25f;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.06f);
                float thud = Mathf.Sin(2f * Mathf.PI * 65f * t) * Mathf.Exp(-t * 18f) * 0.5f;
                data[i] = (lp + thud) * env;
            }
            PlayClip(data, sr, "MM_DoorSlide");
        }

        public static void PlayLockedClick()
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.12f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 45f) * Mathf.Min(1f, t * 600f);
                data[i] = Mathf.Sin(2f * Mathf.PI * (t < 0.05f ? 210f : 150f) * t) * env * 0.35f;
            }
            PlayClip(data, sr, "MM_LockedClick");
        }

        private static void PlayClip(float[] samples, int sampleRate, string clipName)
        {
            if (Application.isPlaying == false) return;
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            GameObject go = new GameObject("OneShot_" + clipName);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.Play();
            Object.Destroy(go, clip.length + 0.2f);
        }

        public static void SpawnBurst(Vector3 worldPos, Material material, int count, float speed, bool confetti)
        {
            if (Application.isPlaying == false) return;
            GameObject go = new GameObject(confetti ? "FX_PickupConfetti" : "FX_SwitchSpark");
            go.transform.position = worldPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.duration = 1.0f;
            main.loop = false;
            main.startLifetime = confetti ? new ParticleSystem.MinMaxCurve(0.9f, 1.5f) : new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = confetti ? new ParticleSystem.MinMaxCurve(0.05f, 0.1f) : new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = confetti ? 1.1f : 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            if (material != null)
            {
                pr.sharedMaterial = material;
            }
            else
            {
                Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s != null) pr.sharedMaterial = new Material(s);
            }

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.startColor = confetti
                    ? ConfettiPalette[i % ConfettiPalette.Length]
                    : (i % 3 == 0 ? new Color(1f, 1f, 0.85f) : new Color(1f, 0.78f, 0.22f));
                ps.Emit(ep, 1);
            }
            Object.Destroy(go, 3f);
        }
    }
}
