using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 局内自适应背景音乐（运行时自举，不改 GameScene.unity）：
    ///   基础层 BGM_Game_Loop：80 BPM「夜班巡逻爵士」，40 小节 = 119.75s 无缝循环（末尾 0.25s 交叉淡化回卷），进场景 1.0s 淡入；
    ///   紧张层 BGM_Game_Tension：4 小节 = 12.0s 循环（心跳底鼓 + 秒针 + 拨弦固定音型 + 冷色长音 + 噪声上升），
    ///       剩余时间 ≤ tensionThresholdSeconds（默认 15s，与 StopwatchTimerView.warningSeconds 一致）时 0.4s 淡入，
    ///       回到 15s 以上（真奶蛋 +8s）0.5s 淡出；归零超时后保持紧张层；
    ///   总闸断电（NightLightingController.IsBlackout）：两层低通到 650Hz 且音量 ×0.75（0.8s 过渡）；
    ///   结算（MuseumGameState.HasEnded）：1.0s 淡出并暂停，给盖章音让路；ResetAll 复位后自动恢复。
    /// 素材缺失时静默降级（只打一条 Warning，不影响其它系统）。
    /// 素材由 .workbuddy/audio_gen/make_game_bgm.py 生成，报告见 report_game_bgm.json。
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class GameMusic : MonoBehaviour
    {
        public const string GameSceneName = "GameScene";
        private const string ResBase = "Audio/Game/BGM_Game_Loop";
        private const string ResTension = "Audio/Game/BGM_Game_Tension";

        [Header("音量（素材 RMS：基础层 -22.2 dBFS / 紧张层 -19.0 dBFS）")]
        [Tooltip("基础层有效响度约 -24.3 dBFS（主菜单 BGM 约 -20 dBFS，给搞怪音效留余量）")]
        public float baseVolume = 0.78f;
        [Tooltip("紧张层有效响度约 -23.1 dBFS（比基础层高约 1.2 dB）")]
        public float tensionVolume = 0.62f;

        [Header("淡入淡出（秒）")]
        public float fadeInSeconds = 1.0f;
        public float tensionFadeInSeconds = 0.4f;
        public float tensionFadeOutSeconds = 0.5f;
        public float endingFadeSeconds = 1.0f;

        [Header("紧张层触发")]
        [Tooltip("剩余时间低于等于该值（秒）时淡入紧张层；与 StopwatchTimerView.warningSeconds 默认值同源")]
        public float tensionThresholdSeconds = 15f;

        [Header("总闸断电")]
        public float blackoutDuck = 0.75f;
        public float blackoutLowPassHz = 650f;
        public float blackoutFadeSeconds = 0.8f;

        private const float OpenLowPassHz = 22000f;

        private AudioSource _base;
        private AudioSource _tension;
        private AudioLowPassFilter _baseLp;
        private AudioLowPassFilter _tensionLp;

        private float _baseGain;        // 基础层淡入 0..1
        private float _tensionGain;     // 紧张层淡入淡出 0..1
        private float _blackout;        // 断电低通/压低 0..1
        private float _endingFade = 1f; // 结算淡出 1..0
        private bool _ending;
        private bool _pausedForEnding;
        private bool _logged;

        private void Awake()
        {
            AudioClip baseClip = Resources.Load<AudioClip>(ResBase);
            AudioClip tensionClip = Resources.Load<AudioClip>(ResTension);

            if (baseClip == null)
            {
                Debug.LogWarning("[GameMusic] 缺少素材 Resources/" + ResBase + "，局内 BGM 跳过。");
                enabled = false;
                return;
            }

            _base = CreateSource("Base", baseClip, 48);
            _baseLp = _base.gameObject.AddComponent<AudioLowPassFilter>();
            ConfigureLowPass(_baseLp);
            _base.Play();

            if (tensionClip != null)
            {
                // 一直循环但音量为 0：触发时直接淡入，避免临时 Play 造成相位/起音不齐
                _tension = CreateSource("Tension", tensionClip, 50);
                _tensionLp = _tension.gameObject.AddComponent<AudioLowPassFilter>();
                ConfigureLowPass(_tensionLp);
                _tension.Play();
            }
        }

        private AudioSource CreateSource(string name, AudioClip clip, int priority)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f; // 2D
            src.volume = 0f;
            src.priority = priority;
            src.clip = clip;
            return src;
        }

        private static void ConfigureLowPass(AudioLowPassFilter lp)
        {
            lp.cutoffFrequency = OpenLowPassHz;
            lp.lowpassResonanceQ = 1.0f;
            lp.enabled = true;
        }

        private void Update()
        {
            if (_base == null) return;

            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);

            MuseumGameState gs = MuseumGameState.Instance;
            if (gs == null) gs = FindObjectOfType<MuseumGameState>();

            // —— 结算状态（HasEnded）与 ResetAll 复位 ——
            bool ended = gs != null && gs.HasEnded;
            if (ended) _ending = true;
            else if (_ending)
            {
                _ending = false;
                _endingFade = 1f;
                if (_pausedForEnding)
                {
                    _pausedForEnding = false;
                    _base.UnPause();
                    if (_tension != null) _tension.UnPause();
                }
            }

            // 基础层淡入
            _baseGain = Mathf.MoveTowards(_baseGain, 1f, dt / Mathf.Max(0.01f, fadeInSeconds));

            // 紧张层：剩余 ≤ 阈值时淡入，回升（真奶蛋 +8s）或结算时淡出
            float tensionTarget = (!_ending && gs != null && gs.TimeRemaining <= tensionThresholdSeconds) ? 1f : 0f;
            float tensionRate = tensionTarget > _tensionGain
                ? 1f / Mathf.Max(0.01f, tensionFadeInSeconds)
                : 1f / Mathf.Max(0.01f, tensionFadeOutSeconds);
            _tensionGain = Mathf.MoveTowards(_tensionGain, tensionTarget, dt * tensionRate);

            // 总闸断电：低通 + 压低（应急供电/旧收音机没电感）
            NightLightingController nlc = NightLightingController.Instance;
            float blackoutTarget = (nlc != null && nlc.IsBlackout) ? 1f : 0f;
            _blackout = Mathf.MoveTowards(_blackout, blackoutTarget, dt / Mathf.Max(0.01f, blackoutFadeSeconds));

            // 结算淡出 → 暂停
            if (_ending)
            {
                _endingFade = Mathf.MoveTowards(_endingFade, 0f, dt / Mathf.Max(0.01f, endingFadeSeconds));
                if (_endingFade <= 0.0001f && !_pausedForEnding)
                {
                    _pausedForEnding = true;
                    _base.Pause();
                    if (_tension != null) _tension.Pause();
                }
            }
            else
            {
                _endingFade = Mathf.MoveTowards(_endingFade, 1f, dt / Mathf.Max(0.01f, endingFadeSeconds));
            }

            // 应用音量与低通
            float duck = Mathf.Lerp(1f, blackoutDuck, _blackout);
            _base.volume = Mathf.Clamp01(baseVolume * _baseGain * _endingFade * duck);
            if (_tension != null)
                _tension.volume = Mathf.Clamp01(tensionVolume * _tensionGain * _endingFade * duck);

            float cutoff = Mathf.Pow(10f, Mathf.Lerp(Mathf.Log10(OpenLowPassHz), Mathf.Log10(Mathf.Max(20f, blackoutLowPassHz)), _blackout));
            if (_baseLp != null) _baseLp.cutoffFrequency = cutoff;
            if (_tensionLp != null) _tensionLp.cutoffFrequency = cutoff;

            if (!_logged)
            {
                _logged = true;
                Debug.Log("[GameMusic] base=" + (_base != null && _base.clip != null)
                    + " tension=" + (_tension != null)
                    + " listener=" + (FindObjectOfType<AudioListener>() != null)
                    + " baseLen=" + _base.clip.length.ToString("0.00") + "s"
                    + " tensionLen=" + (_tension != null ? _tension.clip.length.ToString("0.00") + "s" : "-"));
            }
        }
    }

    /// <summary>进入 GameScene 时自动挂上 GameMusic（与 EffectSystemBootstrap 同模式，不改场景）。</summary>
    public static class GameMusicBootstrap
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
            if (scene.name != GameMusic.GameSceneName) return;
            if (UnityEngine.Object.FindObjectOfType<GameMusic>() != null) return;
            new GameObject("__GameMusic").AddComponent<GameMusic>();
        }
    }
}
