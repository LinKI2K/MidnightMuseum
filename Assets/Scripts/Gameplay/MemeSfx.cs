using System.Collections.Generic;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 搞怪音效统一播放入口（局内「打工人症状」拾取音、拉总闸爆炸、结算盖章音）。
    /// 素材放在 Resources/Audio/Meme/&lt;Name&gt;（扩展名不限），缺文件时返回 false 由调用方决定回退，
    /// 不影响原有 FeedbackUtil 合成音。全部为 2D 一次性播放，不随距离衰减。
    /// 宿主物体 __MemeSfx 在首次播放时自建、跟随当前场景，离开场景自动销毁。
    /// </summary>
    public static class MemeSfx
    {
        public const string ResourceRoot = "Audio/Meme/";

        // —— Resources/Audio/Meme/ 下的资源名 ——
        public const string Boom = "Boom";                     // 爆炸：拉下总闸全馆断电
        public const string DolphinZombie = "DolphinZombie";   // 海豚僵尸：路由器「断网」阴间滤镜
        public const string Amagi = "Amagi";                   // 啊马gi：咸鱼王「咸鱼跃」
        public const string Mambo = "Mambo";                   // 曼波额啊：仙人掌「逆骨」方向反转
        public const string Cheer = "Cheer";                   // 欢呼：鸡块「打鸡血」
        public const string CheerShort = "CheerShort";         // 欢呼2：结算「一般表现」
        public const string KidsCheer = "KidsCheer";           // 儿童欢呼：结算「优秀员工」
        public const string Laugh = "Laugh";                   // 唐笑（已归一化）：结算「上班摸鱼」
        public const string LaughSlow = "LaughSlow";           // 慢放唐笑：结算「路边一条」

        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private static AudioSource _source;

        /// <summary>
        /// 播放一条搞怪音效。返回 false 表示素材缺失或不在运行态，调用方可回退旧音效。
        /// delaySeconds &gt; 0 或 pitch != 1 时走独立临时 AudioSource，避免影响共享源的其它 one-shot。
        /// </summary>
        public static bool Play(string clipName, float volume = 0.85f, float delaySeconds = 0f, float pitch = 1f)
        {
            if (Application.isPlaying == false) return false;
            AudioClip clip = Load(clipName);
            if (clip == null) return false;

            volume = Mathf.Clamp01(volume);
            pitch = Mathf.Max(0.01f, pitch);

            if (delaySeconds > 0f || !Mathf.Approximately(pitch, 1f))
            {
                GameObject go = new GameObject("OneShot_Meme_" + clipName);
                AudioSource one = go.AddComponent<AudioSource>();
                one.playOnAwake = false;
                one.spatialBlend = 0f;
                one.loop = false;
                one.volume = volume;
                one.pitch = pitch;
                one.clip = clip;
                if (delaySeconds > 0f) one.PlayDelayed(delaySeconds);
                else one.Play();
                Object.Destroy(go, delaySeconds + clip.length / pitch + 0.2f);
                return true;
            }

            AudioSource src = EnsureSource();
            if (src == null) return false;
            src.PlayOneShot(clip, volume);
            return true;
        }

        private static AudioClip Load(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            AudioClip clip;
            if (Cache.TryGetValue(clipName, out clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>(ResourceRoot + clipName);
            if (clip != null) Cache[clipName] = clip;
            return clip;
        }

        private static AudioSource EnsureSource()
        {
            if (_source != null) return _source;
            GameObject host = GameObject.Find("__MemeSfx");
            if (host == null) host = new GameObject("__MemeSfx");
            _source = host.GetComponent<AudioSource>();
            if (_source == null) _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.loop = false;
            _source.volume = 1f;
            return _source;
        }
    }
}
