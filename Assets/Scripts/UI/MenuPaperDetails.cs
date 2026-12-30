using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 开始界面纸片细节动效（运行时自举，不改 MainMenu.unity）：
    ///   1) 墙上便签翘角：每 4.5~11 秒随机挑一张便签，以某个角为轴轻轻掀起并向镜头方向翘出、抖两下再落回；
    ///      台灯接触不良变暗的瞬间，墙上的便签集体微微发颤（像光影晃动带起纸角）；
    ///   2) 纸片按钮悬停增强：把三张主纸片的 PaperButton 悬停参数调大（抬得更高、前倾更明显、放大更多）；
    ///      待机浮动与红章脉动由 PaperButton 自身的 Ambient Idle 参数控制。
    /// 退出场景时恢复所有便签原始位姿。
    /// </summary>
    [DefaultExecutionOrder(-33)]
    public class MenuPaperDetails : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        // ---- 可调参数 ----
        private const float NotePeelMaxY = 8.5f;      // 翘角最大偏航角（度，越大越翘）
        private const float NotePeelMaxX = 5.5f;      // 翘角最大俯仰角（度）
        private const float NoteFlutterMinGap = 4.5f; // 两次翘角最短间隔
        private const float NoteFlutterMaxGap = 11f;

        // 纸片按钮悬停增强（运行时覆盖场景序列化值）
        private const float HoverLift = 0.048f;
        private const float HoverScale = 1.065f;
        private const float HoverTiltX = -7.5f;
        private const float HoverTint = 1.16f;

        // ---- 自举 ----
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TryAttach(scene); }

        private static void TryAttach(Scene scene)
        {
            if (!scene.IsValid() || scene.name != MenuSceneName) return;
            if (FindObjectOfType<MenuPaperDetails>() != null) return;
            new GameObject("MenuPaperDetails_Runtime").AddComponent<MenuPaperDetails>();
        }

        // ---- 便签状态 ----
        private class Note
        {
            public Transform tr;
            public Vector3 basePos;
            public Quaternion baseRot;
            public float w, h;
            public float phase;
            public float nextAt;
            public bool active;
            public float lt, dur, peakY, peakX;
            public bool sx, sy;
        }

        private Note[] _notes = new Note[0];
        private Light _spot;
        private float _spotRef = 5f;
        private uint _seed = 0x2545F491u;

        private void Start()
        {
            StrengthenPaperHover();
            CollectNotes();

            GameObject spotGo = GameObject.Find("Menu_Lighting/Light_DeskSpot");
            if (spotGo == null) spotGo = GameObject.Find("Light_DeskSpot");
            if (spotGo != null)
            {
                _spot = spotGo.GetComponent<Light>();
                if (_spot != null) _spotRef = _spot.intensity;
            }

            float t = Time.unscaledTime;
            for (int i = 0; i < _notes.Length; i++)
            {
                _notes[i].phase = R() * 6.2831853f;
                _notes[i].nextAt = t + 2.5f + i * 1.3f + R() * 3.5f;
                _notes[i].sx = R() < 0.5f;
                _notes[i].sy = R() < 0.5f;
            }
        }

        private void OnDestroy()
        {
            if (_notes == null) return;
            for (int i = 0; i < _notes.Length; i++)
            {
                Note n = _notes[i];
                if (n == null || n.tr == null) continue;
                n.tr.localPosition = n.basePos;
                n.tr.localRotation = n.baseRot;
            }
        }

        // ---------------- 初始化 ----------------
        private void StrengthenPaperHover()
        {
            PaperButton[] buttons = FindObjectsOfType<PaperButton>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                PaperButton b = buttons[i];
                if (b == null) continue;
                bool main = b.action == PaperButton.PaperAction.StartGame
                         || b.action == PaperButton.PaperAction.Gallery
                         || b.action == PaperButton.PaperAction.Settings;
                if (!main) continue;
                b.hoverLift = HoverLift;
                b.hoverScale = HoverScale;
                b.hoverTiltX = HoverTiltX;
                b.hoverTint = HoverTint;
                if (b.action == PaperButton.PaperAction.StartGame)
                {
                    b.idleFloatAmplitude = 0.011f;
                    b.idleTiltDegrees = 1.6f;
                }
                else
                {
                    b.idleFloatAmplitude = 0.008f;
                    b.idleTiltDegrees = 1.3f;
                }
            }
        }

        private void CollectNotes()
        {
            GameObject env = GameObject.Find("Menu_Environment");
            Transform root = env != null ? env.transform.Find("Wall_Notes") : null;
            if (root == null) root = GameObject.Find("Wall_Notes") != null ? GameObject.Find("Wall_Notes").transform : null;
            if (root == null) return;

            int count = 0;
            for (int i = 0; i < root.childCount; i++)
            {
                if (root.GetChild(i).name.StartsWith("Note_")) count++;
            }
            _notes = new Note[count];
            int idx = 0;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform tr = root.GetChild(i);
                if (!tr.name.StartsWith("Note_")) continue;
                _notes[idx] = new Note
                {
                    tr = tr,
                    basePos = tr.localPosition,
                    baseRot = tr.localRotation,
                    w = tr.localScale.x,
                    h = tr.localScale.y
                };
                idx++;
            }
        }

        // ---------------- 每帧 ----------------
        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // 台灯变暗量（呼吸幅度 ±5.5% 不触发，阈值取 10%）
            float dim = 0f;
            if (_spot != null)
            {
                if (_spot.intensity > _spotRef) _spotRef = _spot.intensity;
                dim = Mathf.Clamp01((_spotRef * 0.90f - _spot.intensity) / (_spotRef * 0.14f));
            }

            for (int i = 0; i < _notes.Length; i++)
            {
                Note n = _notes[i];
                if (n == null || n.tr == null) continue;

                if (!n.active && t >= n.nextAt)
                {
                    n.active = true;
                    n.lt = 0f;
                    n.dur = 1.5f + R() * 0.9f;
                    n.peakY = (5.5f + R() * 3.0f);   // 5.5~8.5°
                    n.peakX = (3.0f + R() * 2.5f);   // 3.0~5.5°
                    n.sx = R() < 0.5f;
                    n.sy = R() < 0.5f;
                }

                float env = 0f;
                if (n.active)
                {
                    n.lt += dt;
                    const float rise = 0.30f;
                    float fall = 0.85f;
                    float hold = Mathf.Max(0.2f, n.dur - rise - fall);
                    if (n.lt < rise)
                    {
                        float u = n.lt / rise;
                        env = u * u * (3f - 2f * u);
                    }
                    else if (n.lt < rise + hold)
                    {
                        float lt2 = n.lt - rise;
                        float block = Mathf.Exp(-lt2 * 3.5f) * 0.6f;
                        env = 1f + (0.10f + block) * Mathf.Sin(lt2 * 26f + n.phase);
                    }
                    else if (n.lt < n.dur)
                    {
                        float u = (n.lt - (rise + hold)) / fall;
                        float inv = 1f - u;
                        env = inv * inv * (3f - 2f * inv);
                    }
                    else
                    {
                        n.active = false;
                        env = 0f;
                        n.nextAt = t + NoteFlutterMinGap + R() * (NoteFlutterMaxGap - NoteFlutterMinGap);
                    }
                }

                // 台灯变暗时便签跟着轻颤（幅度很小）
                float shiverY = 0f, shiverX = 0f;
                if (dim > 0.015f)
                {
                    shiverY = dim * 2.6f * (0.55f + 0.45f * Mathf.Sin(t * 41f + n.phase * 2f));
                    shiverX = dim * 1.8f * (0.55f + 0.45f * Mathf.Sin(t * 36f + n.phase * 1.4f));
                }

                float ay = env * n.peakY + shiverY;
                float ax = env * n.peakX + shiverX;

                if (Mathf.Abs(ay) < 0.001f && Mathf.Abs(ax) < 0.001f)
                {
                    n.tr.localPosition = n.basePos;
                    n.tr.localRotation = n.baseRot;
                    continue;
                }

                // 以某角为铰链：绕本地 X/Y 轴旋转，使对角向镜头方向（本地 +Z）翘起
                Vector3 pivot = new Vector3((n.sx ? 1f : -1f) * n.w * 0.5f, (n.sy ? 1f : -1f) * n.h * 0.5f, 0f);
                float thX = -(n.sy ? 1f : -1f) * ax;
                float thY = (n.sx ? 1f : -1f) * ay;
                Quaternion delta = Quaternion.Euler(thX, thY, 0f);
                Vector3 offset = n.baseRot * (pivot - delta * pivot);
                n.tr.localPosition = n.basePos + offset;
                n.tr.localRotation = n.baseRot * delta;
            }
        }

        private float R()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return (_seed & 0xFFFFFFu) / 16777216f;
        }
    }
}