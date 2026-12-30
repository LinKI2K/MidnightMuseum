using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 开始界面值班桌右侧老电脑（Decor_OldPC）屏幕雪花效果（运行时自举，不改 MainMenu.unity、不改任何材质资产）：
    ///   - 把 Decor_OldPC 上使用 M_Emissive_Green 的最大渲染器（即显示器屏幕）换成运行时 URP/Unlit 材质；
    ///   - 每帧用代码生成 160×120 黑白雪花贴图（Point 采样，18fps 随机抖动刷新，低对比柔和版）并叠加：
    ///       基础黑白雪花 → 自下而上滚动亮带 → 偶发横向撕裂 → 每 4.5~9s 一次 0.08~0.16s 花屏突发
    ///       （1~2 条亮带/暗条/偏色条 + 轻微色散彩边 + 偶尔错位小块）→ 每 14~28s 一次单帧变暗/变亮 → 整体亮度微闪；
    ///   - 退出场景时恢复原材质并销毁运行时材质与贴图。
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class MenuMonitorStatic : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        // ---- 可调参数 ----
        private const int W = 160;                 // 贴图宽（越大雪花越细）
        private const int H = 120;                 // 贴图高
        private const float FrameInterval = 1f / 18f; // 降低刷新率，减少频闪刺激
        private const float RollRowsPerFrame = 1.5f; // 滚动亮带速度（行/帧）
        private const float RollBandWidth = 8f;      // 滚动亮带半宽（行）
        private const float RollStrength = 0.16f;    // 滚动亮带提亮强度（0.1~0.3 较柔和）
        private const float BurstMinInterval = 4.5f, BurstMaxInterval = 9.0f;
        private const float BurstMinDuration = 0.08f, BurstMaxDuration = 0.16f;
        private const float FlashMinInterval = 14f, FlashMaxInterval = 28f;
        private const float FlashDarkLevel = 0.10f, FlashBrightLevel = 0.78f; // 闪黑/闪白不拉满
        private const float Fringe = 1f;             // 色散像素偏移
        private const bool EnableColorFringe = true; // 花屏突发时的色散彩边

        // ---- 自举 ----
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttach(scene);
        }

        private static void TryAttach(Scene scene)
        {
            if (!scene.IsValid() || scene.name != MenuSceneName) return;
            if (FindObjectOfType<MenuMonitorStatic>() != null) return;
            new GameObject("MenuMonitorStatic_Runtime").AddComponent<MenuMonitorStatic>();
        }

        // ---- 状态 ----
        private Renderer _screen;
        private Material[] _originalMaterials;
        private Material _runtimeMaterial;
        private Texture2D _tex;
        private Color32[] _pixels;
        private float[] _gray;
        private byte[] _rowMode;   // 0 普通 / 1 亮噪声 / 2 暗条虚线 / 3 红偏色 / 4 青偏色
        private byte[] _rowTint;   // 0 无 / 1 红 / 2 青
        private readonly List<Block> _blocks = new List<Block>();
        private struct Block { public int x0, x1, y0, y1; public bool bright; }

        private uint _seed = 0x9E3779B9u;
        private float _nextFrameTime;
        private float _rollPos;
        private float _nextBurstAt;
        private float _burstUntil;
        private float _nextFlashAt;
        private int _flashFramesLeft;
        private float _flashValue;

        private void Start()
        {
            _tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            _tex.name = "MM_MonitorSnow_Runtime";
            _tex.wrapMode = TextureWrapMode.Clamp;
            _tex.filterMode = FilterMode.Point;
            _tex.anisoLevel = 0;
            _pixels = new Color32[W * H];
            _gray = new float[W * H];
            _rowMode = new byte[H];
            _rowTint = new byte[H];

            if (!AcquireScreen())
            {
                enabled = false;
                return;
            }

            float t = Time.unscaledTime;
            _nextFrameTime = t;
            _nextBurstAt = t + 1.0f;
            _nextFlashAt = t + 5.0f;
            _rollPos = 0f;
            _seed ^= (uint)(DateTime.Now.Ticks & 0xFFFFFFFF);
            if (_seed == 0u) _seed = 0x1234567u;

            GenerateFrame(t);
            Upload();
            PushToScreen();
        }

        private void OnDestroy()
        {
            if (_screen != null && _originalMaterials != null) _screen.sharedMaterials = _originalMaterials;
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
            if (_tex != null) Destroy(_tex);
        }

        private bool AcquireScreen()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            if (shader == null)
            {
                Debug.LogWarning("[MenuMonitorStatic] 未找到可用 Unlit Shader，跳过电脑雪花效果。");
                return false;
            }
            _runtimeMaterial = new Material(shader);
            _runtimeMaterial.name = "MM_MonitorSnow_Runtime";
            if (_runtimeMaterial.HasProperty("_BaseMap")) _runtimeMaterial.SetTexture("_BaseMap", _tex);
            if (_runtimeMaterial.HasProperty("_MainTex")) _runtimeMaterial.SetTexture("_MainTex", _tex);
            if (_runtimeMaterial.HasProperty("_BaseColor")) _runtimeMaterial.SetColor("_BaseColor", Color.white);
            if (_runtimeMaterial.HasProperty("_Color")) _runtimeMaterial.SetColor("_Color", Color.white);
            _runtimeMaterial.mainTexture = _tex;
            _runtimeMaterial.enableInstancing = false;

            // 先看 Decor_OldPC；找不到再全场景兜底
            GameObject pc = GameObject.Find("Decor_OldPC");
            bool found = pc != null && PickScreen(pc.GetComponentsInChildren<Renderer>(true), out _screen);
            if (!found) found = PickScreen(FindObjectsOfType<Renderer>(), out _screen);
            if (!found)
            {
                Debug.LogWarning("[MenuMonitorStatic] 未找到老电脑屏幕（M_Emissive_Green 渲染器），跳过雪花效果。");
                return false;
            }

            Material[] mats = _screen.sharedMaterials;
            _originalMaterials = (Material[])mats.Clone();
            for (int i = 0; i < mats.Length; i++)
            {
                if (IsScreenMaterial(mats[i])) mats[i] = _runtimeMaterial;
            }
            _screen.sharedMaterials = mats;
            return true;
        }

        private static bool PickScreen(Renderer[] renderers, out Renderer best)
        {
            best = null;
            float bestVol = -1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                bool hit = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (IsScreenMaterial(mats[m])) { hit = true; break; }
                }
                if (!hit) continue;
                Vector3 s = r.bounds.size;
                float vol = Mathf.Abs(s.x * s.y * s.z);
                if (vol > bestVol) { bestVol = vol; best = r; }
            }
            return best != null;
        }

        private static bool IsScreenMaterial(Material m)
        {
            if (m == null) return false;
            string n = m.name;
            return n.IndexOf("Emissive_Green", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("MonitorScreen", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("ScreenGlow", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---- 每帧更新 ----
        private void Update()
        {
            if (!enabled || _tex == null) return;
            float t = Time.unscaledTime;
            if (t < _nextFrameTime) return;
            // 帧间隔带 ±15% 随机抖动，避免恒定 24fps 的机械感
            _nextFrameTime = t + FrameInterval * (0.85f + R() * 0.30f);

            GenerateFrame(t);
            Upload();
            PushToScreen();
        }

        private void Upload()
        {
            _tex.SetPixels32(_pixels);
            _tex.Apply(false, false);
        }

        private void PushToScreen()
        {
            if (_runtimeMaterial == null || _tex == null) return;
            if (_runtimeMaterial.HasProperty("_BaseMap")) _runtimeMaterial.SetTexture("_BaseMap", _tex);
            if (_runtimeMaterial.HasProperty("_MainTex")) _runtimeMaterial.SetTexture("_MainTex", _tex);
        }

        // ---- 生成单帧 ----
        private void GenerateFrame(float t)
        {
            // 1) 信号丢失闪黑/闪白（整屏纯色 1~2 帧）
            if (_flashFramesLeft > 0)
            {
                byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(_flashValue * 255f), 0, 255);
                Color32 c = new Color32(v, v, v, 255);
                for (int i = 0; i < _pixels.Length; i++) _pixels[i] = c;
                _flashFramesLeft--;
                return;
            }
            if (t >= _nextFlashAt)
            {
                _flashFramesLeft = 1; // 只闪 1 帧
                _flashValue = R() < 0.7f ? FlashDarkLevel : FlashBrightLevel;
                _nextFlashAt = t + FlashMinInterval + R() * (FlashMaxInterval - FlashMinInterval);
                GenerateFrame(t);
                return;
            }

            // 2) 花屏突发窗口
            if (t >= _nextBurstAt)
            {
                _burstUntil = t + BurstMinDuration + R() * (BurstMaxDuration - BurstMinDuration);
                _nextBurstAt = _burstUntil + BurstMinInterval + R() * (BurstMaxInterval - BurstMinInterval);
            }
            bool burst = t < _burstUntil;

            // 3) 每帧行模式表
            for (int y = 0; y < H; y++) { _rowMode[y] = 0; _rowTint[y] = 0; }
            _blocks.Clear();
            int bandCount = burst ? 1 + (int)(R() * 2f) : (R() < 0.04f ? 1 : 0);
            for (int b = 0; b < bandCount; b++)
            {
                int y0 = (int)(R() * H);
                int h = 3 + (int)(R() * 14f);
                float pick = R();
                byte mode;
                if (pick < 0.42f) mode = 1;            // 亮噪声条
                else if (pick < 0.74f) mode = 2;       // 暗条夹虚线
                else if (pick < 0.88f) mode = 3;       // 红偏色条
                else mode = 4;                          // 青偏色条
                for (int k = 0; k < h; k++)
                {
                    int y = (y0 + k) % H;
                    _rowMode[y] = mode;
                    if (mode == 3) _rowTint[y] = 1;
                    else if (mode == 4) _rowTint[y] = 2;
                }
            }
            if (burst && R() < 0.6f)
            {
                int blockCount = 1;
                for (int b = 0; b < blockCount; b++)
                {
                    Block blk;
                    int bw = 12 + (int)(R() * 30f);
                    int bh = 6 + (int)(R() * 14f);
                    blk.x0 = (int)(R() * (W - bw));
                    blk.x1 = blk.x0 + bw;
                    blk.y0 = (int)(R() * (H - bh));
                    blk.y1 = blk.y0 + bh;
                    blk.bright = R() < 0.5f;
                    _blocks.Add(blk);
                }
            }

            // 4) 滚动亮带位置
            _rollPos -= RollRowsPerFrame;
            if (_rollPos < 0f) _rollPos += H;
            int rollRow = (int)_rollPos;

            // 5) 逐像素生成灰度 0..1
            float global = 0.93f + R() * 0.07f;          // 整体亮度微闪（柔和）
            bool scanline = R() < 0.04f;
            int scanRow = scanline ? (int)(R() * H) : -1;

            for (int y = 0; y < H; y++)
            {
                byte mode = _rowMode[y];
                int dd = y - rollRow;
                if (dd < -H / 2) dd += H; else if (dd > H / 2) dd -= H;
                float rollBoost = Mathf.Exp(-(float)(dd * dd) / (2f * RollBandWidth * RollBandWidth));

                int rowOff = y * W;
                for (int x = 0; x < W; x++)
                {
                    float n = R();
                    float g;
                    // 基础黑白雪花：深灰为底，白色为点缀（对比度调柔和）
                    if (n < 0.12f) g = 0.78f + R() * 0.12f;          // 亮白点
                    else if (n < 0.50f) g = 0.12f + R() * 0.22f;     // 深灰点
                    else g = 0.32f + R() * 0.30f;                    // 中灰点

                    g *= global;

                    if (mode == 1) g = 0.55f + R() * 0.22f;          // 亮噪声条（不刺眼）
                    else if (mode == 2)                              // 暗条夹虚线
                    {
                        bool dash = ((x + y * 3) % 11) < 2;
                        g = dash ? 0.60f + R() * 0.16f : 0.10f + R() * 0.06f;
                    }

                    if (rollBoost > 0.01f) g += rollBoost * RollStrength * (0.6f + R() * 0.4f); // 滚动亮带柔和提亮

                    if (y == scanRow) g = 0.80f;                     // 偶发单行亮线（柔和）

                    if (_blocks.Count > 0)
                    {
                        for (int bi = 0; bi < _blocks.Count; bi++)
                        {
                            Block blk = _blocks[bi];
                            if (x >= blk.x0 && x < blk.x1 && y >= blk.y0 && y < blk.y1)
                            {
                                g = blk.bright ? (0.58f + R() * 0.18f) : ((R() < 0.14f) ? 0.72f : 0.12f);
                                break;
                            }
                        }
                    }

                    if (g < 0f) g = 0f; else if (g > 1f) g = 1f;
                    _gray[rowOff + x] = g;
                }
            }

            // 6) 灰度 → RGB（花屏突发时叠加水平色散彩边，平时纯黑白）
            int fringe = EnableColorFringe && burst ? Mathf.Max(1, Mathf.RoundToInt(Fringe)) : 0;
            for (int y = 0; y < H; y++)
            {
                int rowOff = y * W;
                byte tint = _rowTint[y];
                for (int x = 0; x < W; x++)
                {
                    float g = _gray[rowOff + x];
                    float r, gg, bb;
                    if (fringe > 0)
                    {
                        int xm = x - fringe < 0 ? 0 : x - fringe;
                        int xp = x + fringe >= W ? W - 1 : x + fringe;
                        r = _gray[rowOff + xm];
                        gg = g;
                        bb = _gray[rowOff + xp];
                    }
                    else { r = gg = bb = g; }

                    if (tint == 1) { r = g; gg = g * 0.32f; bb = g * 0.38f; }       // 红偏色条
                    else if (tint == 2) { r = g * 0.30f; gg = g; bb = g * 0.92f; }  // 青偏色条

                    _pixels[rowOff + x] = new Color32(ToByte(r), ToByte(gg), ToByte(bb), 255);
                }
            }
        }

        private static byte ToByte(float v)
        {
            int i = (int)(v * 255f + 0.5f);
            return (byte)(i < 0 ? 0 : (i > 255 ? 255 : i));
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