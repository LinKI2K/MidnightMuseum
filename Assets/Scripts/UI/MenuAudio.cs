using System.Collections;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 主菜单三层声音（常驻 MainMenu 场景的 Audio_Menu 物体，编辑期即存在）：
    ///   ① BGM 循环：旧收音机里的慢摇爵士（占位）。打开图鉴/设置面板时压低 4 dB；
    ///      点「开始游戏」后 0.8 秒淡出 + 低通，像把收音机关掉。
    ///   ② 值班室底噪循环：空调/机箱低鸣 + 远处钟摆 + CRT 电流声 + 远处偶发一声。
    ///   ③ 一次性交互音效：翻纸沙、纸面笃、红章咚、档案夹开合、打卡机铃、旋钮咔（全部干声短音）。
    ///
    /// 音量滑条改的是 AudioListener.volume（MainMenuController 已有），这里不再重复接线。
    /// 正式曲/正式音效到位后：替换 Resources 下的同名文件即可；或在 Audio_Menu 的 Inspector 里直接换 clips 引用。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MenuAudio : MonoBehaviour
    {
        public static MenuAudio Instance { get; private set; }

        [Header("Sources（Audio_Menu 下的常驻子物体，留空则按名字查找）")]
        public AudioSource bgmSource;
        public AudioSource ambSource;
        public AudioSource sfxSource;

        [Header("Clips（留空按 Resources 路径兜底加载）")]
        public AudioClip bgmClip;
        public AudioClip ambClip;
        public AudioClip hoverClip;
        public AudioClip paperTapClip;
        public AudioClip stampClip;
        public AudioClip folderOpenClip;
        public AudioClip folderCloseClip;
        public AudioClip punchClockClip;
        public AudioClip knobClip;

        [Header("音量与手感")]
        [Tooltip("正式 BGM 本身较响（约 -10.5 LUFS），0.46 与占位期有效响度基本齐平，可按手感微调")]
        [Range(0f, 1f)] public float bgmVolume = 0.46f;
        [Range(0f, 1f)] public float ambVolume = 0.85f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Tooltip("图鉴/设置面板打开时 BGM 压低的分贝数")]
        public float panelDuckDb = -4f;
        [Tooltip("点「开始游戏」后 BGM 淡出 + 低通（关收音机）的时间（秒）")]
        public float radioOffSeconds = 0.8f;
        [Tooltip("悬停翻纸音的最小间隔（秒），避免连续悬停刷屏")]
        public float hoverMinInterval = 0.07f;
        [Tooltip("启动时在 Console 打印一次音频源状态（排查用，平时关掉）")]
        public bool debugLog = false;

        private const string ResBgm = "Audio/Menu/BGM_Menu_MainLoop";
        private const string ResAmb = "Audio/Menu/Amb_DeskRoom_Placeholder";
        private const string ResHover = "Audio/SFX/Menu_PaperHover";
        private const string ResTap = "Audio/SFX/Menu_PaperTap";
        private const string ResStamp = "Audio/SFX/Menu_Stamp";
        private const string ResFolderOpen = "Audio/SFX/Menu_FolderOpen";
        private const string ResFolderClose = "Audio/SFX/Menu_FolderClose";
        private const string ResPunchClock = "Audio/SFX/Menu_PunchClock";
        private const string ResKnob = "Audio/SFX/Menu_Knob";

        private AudioLowPassFilter _bgmLowPass;
        private bool _panelOpen;
        private bool _radioOff;
        private float _lastHoverTime = -10f;
        private float _lastKnobTime = -10f;
        private Coroutine _radioOffRoutine;

        private void Awake()
        {
            Instance = this;

            if (bgmSource == null) bgmSource = FindOrCreateSource("BGM");
            if (ambSource == null) ambSource = FindOrCreateSource("Ambience");
            if (sfxSource == null) sfxSource = FindOrCreateSource("SFX");

            if (bgmClip == null) bgmClip = Resources.Load<AudioClip>(ResBgm);
            if (ambClip == null) ambClip = Resources.Load<AudioClip>(ResAmb);
            if (hoverClip == null) hoverClip = Resources.Load<AudioClip>(ResHover);
            if (paperTapClip == null) paperTapClip = Resources.Load<AudioClip>(ResTap);
            if (stampClip == null) stampClip = Resources.Load<AudioClip>(ResStamp);
            if (folderOpenClip == null) folderOpenClip = Resources.Load<AudioClip>(ResFolderOpen);
            if (folderCloseClip == null) folderCloseClip = Resources.Load<AudioClip>(ResFolderClose);
            if (punchClockClip == null) punchClockClip = Resources.Load<AudioClip>(ResPunchClock);
            if (knobClip == null) knobClip = Resources.Load<AudioClip>(ResKnob);

            ConfigureLoopSource(bgmSource, bgmClip, bgmVolume);
            ConfigureLoopSource(ambSource, ambClip, ambVolume);

            if (sfxSource != null)
            {
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.volume = 1f;
            }

            if (bgmSource != null)
            {
                _bgmLowPass = bgmSource.GetComponent<AudioLowPassFilter>();
                if (_bgmLowPass == null) _bgmLowPass = bgmSource.gameObject.AddComponent<AudioLowPassFilter>();
                _bgmLowPass.cutoffFrequency = 22000f;
                _bgmLowPass.lowpassResonanceQ = 0.7f;
            }

            _panelOpen = false;
            _radioOff = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying) bgmSource.Play();
            if (ambSource != null && ambSource.clip != null && !ambSource.isPlaying) ambSource.Play();

            if (debugLog)
            {
                Debug.Log("[MenuAudio] bgmPlaying=" + (bgmSource != null && bgmSource.isPlaying)
                    + " ambPlaying=" + (ambSource != null && ambSource.isPlaying)
                    + " bgmVol=" + (bgmSource != null ? bgmSource.volume : -1f)
                    + " listener=" + (FindObjectOfType<AudioListener>() != null)
                    + " bgm=" + (bgmClip != null ? bgmClip.name + "(" + bgmClip.length.ToString("0.00") + "s)" : "null")
                    + " clips=" + (ambClip != null) + "/" + (stampClip != null));
            }
        }

        private void Update()
        {
            if (bgmSource == null || _radioOff) return;
            float target = _panelOpen ? bgmVolume * Mathf.Pow(10f, panelDuckDb / 20f) : bgmVolume;
            float step = Time.unscaledDeltaTime * 1.4f;
            bgmSource.volume = Mathf.MoveTowards(bgmSource.volume, target, step);
        }

        // ---------------- 由 MainMenuController / PaperButton / IntroNote 调用 ----------------

        /// <summary>悬停纸片：翻纸「沙」，带随机音高与最小间隔节流。</summary>
        public void PlayPaperHover()
        {
            float now = Time.unscaledTime;
            if (now - _lastHoverTime < hoverMinInterval) return;
            _lastHoverTime = now;
            PlaySfx(hoverClip, 0.55f, Random.Range(0.95f, 1.05f));
        }

        /// <summary>点「开始游戏」：纸面笃 + 红章咚（全菜单最重的一记）。</summary>
        public void PlayStartStamp()
        {
            PlayLayered(paperTapClip, 0.50f, stampClip, 1.00f, 0.98f, 1.03f);
        }

        /// <summary>交接便签上的红章「接班」：稍轻、稍高一点的一记，避免与开始那记完全重复。</summary>
        public void PlayConfirmStamp()
        {
            PlayLayered(paperTapClip, 0.45f, stampClip, 0.82f, 1.03f, 1.08f);
        }

        /// <summary>打开图鉴：纸面笃 + 档案夹翻开与橡皮筋。</summary>
        public void PlayFolderOpen()
        {
            PlayLayered(paperTapClip, 0.45f, folderOpenClip, 0.90f, 0.98f, 1.04f);
        }

        /// <summary>合上文件夹。</summary>
        public void PlayFolderClose()
        {
            PlayLayered(paperTapClip, 0.40f, folderCloseClip, 0.90f, 0.97f, 1.03f);
        }

        /// <summary>打开设置：纸面笃 + 打卡机「咔哒」+ 铃。</summary>
        public void PlayPunchClock()
        {
            PlayLayered(paperTapClip, 0.42f, punchClockClip, 0.92f, 0.97f, 1.04f);
        }

        /// <summary>± 调节：老式旋钮「咔」，正负方向音高略有区别。</summary>
        public void PlayKnob(int direction)
        {
            float now = Time.unscaledTime;
            if (now - _lastKnobTime < 0.045f) return;
            _lastKnobTime = now;
            PlaySfx(knobClip, 0.75f, 1f + (direction >= 0 ? 0.04f : -0.04f));
        }

        /// <summary>图鉴/设置面板开合时压低或恢复 BGM。</summary>
        public void SetPanelOpen(bool open)
        {
            _panelOpen = open;
        }

        /// <summary>点「开始游戏」：BGM 淡出并低通（关掉收音机），底噪同时轻压一档，留给交接便签。</summary>
        public void BeginRadioOff()
        {
            if (_radioOff) return;
            _radioOff = true;
            _panelOpen = false;

            if (bgmSource == null)
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                bgmSource.Stop();
                bgmSource.volume = 0f;
                return;
            }

            if (_radioOffRoutine != null) StopCoroutine(_radioOffRoutine);
            _radioOffRoutine = StartCoroutine(RadioOffRoutine());
        }

        private IEnumerator RadioOffRoutine()
        {
            float duration = Mathf.Max(0.05f, radioOffSeconds);
            float startBgmVol = bgmSource.volume;
            float startAmbVol = ambSource != null ? ambSource.volume : 0f;
            float startCut = _bgmLowPass != null ? Mathf.Clamp(_bgmLowPass.cutoffFrequency, 100f, 22000f) : 22000f;
            float endCut = 380f;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float e = k * k * (3f - 2f * k);
                bgmSource.volume = Mathf.Lerp(startBgmVol, 0f, e);
                if (_bgmLowPass != null)
                {
                    float logCut = Mathf.Lerp(Mathf.Log10(startCut), Mathf.Log10(endCut), k);
                    _bgmLowPass.cutoffFrequency = Mathf.Pow(10f, logCut);
                }
                if (ambSource != null) ambSource.volume = Mathf.Lerp(startAmbVol, ambVolume * 0.55f, e);
                yield return null;
            }

            if (bgmSource != null)
            {
                bgmSource.volume = 0f;
                bgmSource.Stop();
            }
            if (_bgmLowPass != null) _bgmLowPass.cutoffFrequency = 22000f;
            _radioOffRoutine = null;
        }

        // ---------------- 内部工具 ----------------

        private void ConfigureLoopSource(AudioSource src, AudioClip clip, float volume)
        {
            if (src == null) return;
            if (clip != null) src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.priority = 32;
            src.volume = volume;
        }

        private AudioSource FindOrCreateSource(string childName)
        {
            Transform t = transform.Find(childName);
            if (t == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(transform, false);
                t = go.transform;
            }
            AudioSource src = t.GetComponent<AudioSource>();
            if (src == null) src = t.gameObject.AddComponent<AudioSource>();
            return src;
        }

        private void PlayLayered(AudioClip first, float firstVol, AudioClip second, float secondVol, float pitchMin, float pitchMax)
        {
            if (sfxSource == null) return;
            sfxSource.pitch = Random.Range(pitchMin, pitchMax);
            if (first != null) sfxSource.PlayOneShot(first, firstVol * sfxVolume);
            if (second != null) sfxSource.PlayOneShot(second, secondVol * sfxVolume);
        }

        private void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume * sfxVolume);
        }
    }
}
