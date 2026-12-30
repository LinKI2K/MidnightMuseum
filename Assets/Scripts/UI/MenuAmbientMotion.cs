using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 开始界面环境动效（运行时自举，不改 MainMenu.unity、不改任何既有脚本）：
    ///   1) 台灯呼吸：Light_DeskSpot / Light_LampFill 强度缓慢起伏 + 偶发接触不良轻闪；
    ///   2) 相机生命感：轻微手持呼吸 + 鼠标视差（朝鼠标方向偏移 1~2°）+ 静置几秒后缓慢推近；
    ///   3) 咖啡热气：马克杯口 5 个程序化柔白气团缓慢上升、左右轻摆、渐淡；
    ///   4) 光柱灰尘：台灯光锥内 26 颗暖色微尘缓慢漂浮、明暗呼吸。
    /// 全部对象在退出场景时恢复（相机位姿 / 灯光强度 / 运行时网格与贴图销毁）。
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public class MenuAmbientMotion : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        // ---- 可调参数 ----
        private const float CamMouseYaw = 2.0f;          // 鼠标视差最大偏航（度）
        private const float CamMousePitch = 1.25f;       // 鼠标视差最大俯仰（度）
        private const float CamBreathPos = 0.007f;       // 手持呼吸位移幅度（米）
        private const float CamBreathRot = 0.10f;        // 手持呼吸角度幅度（度）
        private const float CamIdleDelay = 3.5f;         // 鼠标静止多久后开始推近（秒）
        private const float CamDollyDistance = 0.14f;    // 推近距离（米）
        private const float LampBreathAmp = 0.055f;      // 台灯呼吸幅度（相对基础强度）
        private const float LampFlickerDepth = 0.22f;    // 接触不良轻闪最大降幅
        private const int DustCount = 26;
        private const int SteamCount = 5;

        private static readonly Color DustColor = new Color(1f, 0.84f, 0.58f, 1f);
        private static readonly Color SteamColor = new Color(1f, 0.96f, 0.90f, 1f);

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
            if (FindObjectOfType<MenuAmbientMotion>() != null) return;
            new GameObject("MenuAmbientMotion_Runtime").AddComponent<MenuAmbientMotion>();
        }

        // ---- 状态 ----
        private MainMenuController _controller;
        private Camera _cam;
        private Vector3 _camBasePos;
        private Quaternion _camBaseRot;
        private float _yaw, _pitch, _dolly;
        private Vector3 _lastMousePx;
        private float _lastMouseMoveTime;

        private Light _spot, _fill;
        private float _spotBase, _fillBase;
        private float _nextFlickerAt, _flickerUntil, _flickerDuration;

        private Transform _moteRoot;
        private Mesh _mesh;
        private Material _mat;
        private Texture2D _dustTex;
        private MeshRenderer _mr;

        private const int MaxQuads = DustCount + SteamCount;
        private readonly Vector3[] _verts = new Vector3[MaxQuads * 4];
        private readonly Color32[] _cols = new Color32[MaxQuads * 4];
        private readonly Vector2[] _uvs = new Vector2[MaxQuads * 4];
        private readonly int[] _tris = new int[MaxQuads * 6];

        private struct Dust
        {
            public Vector3 p0, p1;      // 起止点（沿漂移方向）
            public float life, dur;     // 当前寿命 / 总时长
            public float size;          // 基础尺寸
            public float phase;         // 摇摆相位
            public float flick;         // 明暗闪烁相位
        }
        private Dust[] _dust;

        private struct Puff
        {
            public Vector3 origin;      // 杯口中心
            public float dur, phase;    // 单团总时长 / 相位
            public float radius;        // 起始半径
            public float swayPhase;
        }
        private Puff[] _puffs;

        private Vector3 _lightOrigin, _lightFwd, _lightRight, _lightUp;
        private Vector3 _cupTop;
        private bool _ready;
        private uint _seed = 0x85EBCA6Bu;

        private void Start()
        {
            _controller = FindObjectOfType<MainMenuController>();
            if (_controller == null) { enabled = false; return; }

            _cam = _controller.menuCamera != null ? _controller.menuCamera : Camera.main;
            if (_cam != null)
            {
                _camBasePos = _cam.transform.position;
                _camBaseRot = _cam.transform.rotation;
            }
            _lastMousePx = Input.mousePosition;
            _lastMouseMoveTime = Time.unscaledTime;

            SetupLamp();
            SetupMesh();
            SetupParticles();

            float t = Time.unscaledTime;
            _nextFlickerAt = t + 6f + R() * 6f;
            _ready = true;
        }

        private void OnDestroy()
        {
            if (_cam != null)
            {
                _cam.transform.position = _camBasePos;
                _cam.transform.rotation = _camBaseRot;
            }
            if (_spot != null) _spot.intensity = _spotBase;
            if (_fill != null) _fill.intensity = _fillBase;
            if (_moteRoot != null) Destroy(_moteRoot.gameObject);
            if (_mesh != null) Destroy(_mesh);
            if (_mat != null) Destroy(_mat);
            if (_dustTex != null) Destroy(_dustTex);
        }

        // ---------------- 初始化 ----------------
        private void SetupLamp()
        {
            GameObject spotGo = GameObject.Find("Menu_Lighting/Light_DeskSpot");
            if (spotGo == null) spotGo = GameObject.Find("Light_DeskSpot");
            if (spotGo != null)
            {
                _spot = spotGo.GetComponent<Light>();
                if (_spot != null)
                {
                    _spotBase = _spot.intensity;
                    _lightOrigin = spotGo.transform.position;
                    _lightFwd = spotGo.transform.forward;
                    _lightRight = spotGo.transform.right;
                    _lightUp = spotGo.transform.up;
                }
            }
            GameObject fillGo = GameObject.Find("Menu_Lighting/Light_LampFill");
            if (fillGo == null) fillGo = GameObject.Find("Light_LampFill");
            if (fillGo != null)
            {
                _fill = fillGo.GetComponent<Light>();
                if (_fill != null) _fillBase = _fill.intensity;
            }
        }

        private void SetupMesh()
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            if (sh == null) return;

            _dustTex = MakeSoftTexture(32, 2.2f);

            _mat = new Material(sh);
            _mat.name = "MM_AmbientMotes_Runtime";
            _mat.mainTexture = _dustTex;
            _mat.renderQueue = 3100;

            GameObject go = new GameObject("AmbientMotes_Runtime");
            _moteRoot = go.transform;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            _mr = go.AddComponent<MeshRenderer>();
            _mesh = new Mesh();
            _mesh.name = "MM_AmbientMotes_Mesh";
            _mesh.MarkDynamic();
            mf.sharedMesh = _mesh;
            _mr.sharedMaterial = _mat;
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            _mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _mr.sortingOrder = 5;

            for (int q = 0; q < MaxQuads; q++)
            {
                int v = q * 4;
                int ti = q * 6;
                _tris[ti + 0] = v; _tris[ti + 1] = v + 1; _tris[ti + 2] = v + 2;
                _tris[ti + 3] = v; _tris[ti + 4] = v + 2; _tris[ti + 5] = v + 3;
                _uvs[v + 0] = new Vector2(0, 0);
                _uvs[v + 1] = new Vector2(1, 0);
                _uvs[v + 2] = new Vector2(1, 1);
                _uvs[v + 3] = new Vector2(0, 1);
            }
            _mesh.vertices = _verts;
            _mesh.uv = _uvs;
            _mesh.colors32 = _cols;
            _mesh.triangles = _tris;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 12f);
        }

        private Texture2D MakeSoftTexture(int size, float falloffPow)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.name = "MM_SoftDot_Runtime";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = Mathf.Pow(a, falloffPow);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void SetupParticles()
        {
            // 咖啡杯口：用杯子渲染器包围盒顶面中心
            GameObject cup = GameObject.Find("Decor_CoffeeCup");
            if (cup != null)
            {
                Renderer r = cup.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    Bounds b = r.bounds;
                    _cupTop = new Vector3(b.center.x, b.max.y - 0.012f, b.center.z);
                }
            }
            _puffs = new Puff[SteamCount];
            for (int i = 0; i < SteamCount; i++)
            {
                _puffs[i].origin = _cupTop + new Vector3((R() - 0.5f) * 0.03f, 0f, (R() - 0.5f) * 0.03f);
                _puffs[i].dur = 3.4f + R() * 1.8f;
                _puffs[i].phase = R() * 5f;
                _puffs[i].radius = 0.022f + R() * 0.012f;
                _puffs[i].swayPhase = R() * 6.28f;
            }

            // 台灯光柱内的微尘
            _dust = new Dust[DustCount];
            bool haveBeam = _spot != null;
            for (int i = 0; i < DustCount; i++)
            {
                Vector3 a, b;
                if (haveBeam)
                {
                    a = SampleBeamPoint(0.26f, 1.02f);
                    b = SampleBeamPoint(0.26f, 1.02f);
                }
                else
                {
                    a = new Vector3(UnityEngine.Random.Range(-0.2f, 1.0f), UnityEngine.Random.Range(0.84f, 1.28f), UnityEngine.Random.Range(-0.3f, 0.4f));
                    b = a + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(-0.04f, 0.06f), UnityEngine.Random.Range(-0.06f, 0.06f));
                }
                _dust[i].p0 = a;
                _dust[i].p1 = b;
                _dust[i].dur = 6f + R() * 6f;
                _dust[i].life = R() * _dust[i].dur;
                _dust[i].size = 0.010f + R() * 0.014f;
                _dust[i].phase = R() * 6.28f;
                _dust[i].flick = 0.6f + R() * 1.6f;
            }
        }

        private Vector3 SampleBeamPoint(float minU, float maxU)
        {
            float u = minU + R() * (maxU - minU);
            float maxR = 0.05f + 0.26f * u;
            float r = Mathf.Sqrt(R()) * maxR;
            float ang = R() * 6.2831853f;
            Vector3 p = _lightOrigin + _lightFwd * u + _lightRight * (Mathf.Cos(ang) * r) + _lightUp * (Mathf.Sin(ang) * r);
            if (p.y < 0.83f) p.y = 0.83f + R() * 0.04f;
            return p;
        }

        // ---------------- 每帧更新 ----------------
        private void Update()
        {
            if (!_ready) return;
            float t = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            bool panelOpen = _controller != null &&
                ((_controller.panelGallery != null && _controller.panelGallery.activeSelf) ||
                 (_controller.panelSettings != null && _controller.panelSettings.activeSelf));

            UpdateCamera(t, dt, panelOpen);
            UpdateLamp(t);
            if (_mesh != null) RebuildMotes(t);
        }

        // 1) 相机：手持呼吸 + 鼠标视差 + 静置推近
        private void UpdateCamera(float t, float dt, bool panelOpen)
        {
            if (_cam == null) return;

            Vector3 mp = Input.mousePosition;
            if ((mp - _lastMousePx).sqrMagnitude > 0.01f)
            {
                _lastMousePx = mp;
                _lastMouseMoveTime = t;
            }

            float mx = 0f, my = 0f;
            Rect pr = _cam.pixelRect;
            if (pr.width > 1f && pr.height > 1f)
            {
                mx = Mathf.Clamp(((mp.x - pr.x) / pr.width) * 2f - 1f, -1f, 1f);
                my = Mathf.Clamp(((mp.y - pr.y) / pr.height) * 2f - 1f, -1f, 1f);
            }

            float gain = panelOpen ? 0.25f : 1f;
            float idle = t - _lastMouseMoveTime;
            float idlePush = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((idle - CamIdleDelay) / 5f)) * CamDollyDistance * gain;

            float k = 1f - Mathf.Exp(-2.4f * dt);
            _yaw = Mathf.Lerp(_yaw, mx * CamMouseYaw * gain, k);
            _pitch = Mathf.Lerp(_pitch, -my * CamMousePitch * gain, k);
            _dolly = Mathf.Lerp(_dolly, idlePush, 1f - Mathf.Exp(-1.6f * dt));

            // 手持呼吸
            float bx = CamBreathPos * Mathf.Sin(t * 0.37f);
            float by = CamBreathPos * Mathf.Sin(t * 0.55f + 0.8f);
            float bPitch = CamBreathRot * Mathf.Sin(t * 0.44f + 0.3f);
            float bYaw = CamBreathRot * 0.8f * Mathf.Sin(t * 0.29f + 1.7f);
            float bRoll = CamBreathRot * 0.7f * Mathf.Sin(t * 0.33f + 0.5f);

            _cam.transform.position = _camBasePos + _camBaseRot * new Vector3(bx, by, _dolly);
            _cam.transform.rotation = _camBaseRot * Quaternion.Euler(_pitch + bPitch, _yaw + bYaw, bRoll);
        }

        // 2) 台灯：缓慢呼吸 + 偶发接触不良轻闪
        private void UpdateLamp(float t)
        {
            float mult = 1f
                + LampBreathAmp * Mathf.Sin(t * 1.208f)              // 约 5.2s 周期
                + LampBreathAmp * 0.4f * Mathf.Sin(t * 3.70f + 1.1f); // 叠加一点不规则

            if (t >= _nextFlickerAt && t >= _flickerUntil)
            {
                _flickerDuration = 0.14f + R() * 0.26f;
                _flickerUntil = t + _flickerDuration;
                _nextFlickerAt = _flickerUntil + 8f + R() * 9f;
            }
            if (t < _flickerUntil && _flickerDuration > 0.001f)
            {
                float prog = 1f - (_flickerUntil - t) / _flickerDuration;
                float env = Mathf.Sin(Mathf.Clamp01(prog) * Mathf.PI);
                float buzz = Mathf.Abs(Mathf.Sin(t * 47f)) * 0.6f + Mathf.Abs(Mathf.Sin(t * 83f + 1.3f)) * 0.4f;
                mult -= LampFlickerDepth * env * (0.45f + 0.55f * buzz);
            }

            if (_spot != null) _spot.intensity = _spotBase * mult;
            if (_fill != null) _fill.intensity = _fillBase * (1f + (mult - 1f) * 0.6f);
        }

        // 3)+4) 重建微尘与热气的公告板网格
        private void RebuildMotes(float t)
        {
            if (_cam == null || _dust == null || _puffs == null) return;
            Vector3 camRight = _cam.transform.right;
            Vector3 camUp = _cam.transform.up;
            int q = 0;

            // 灰尘与热气共用同一张柔边圆点贴图（热气用更大的尺寸和更淡的透明度），顶点色控制颜色与透明度
            for (int i = 0; i < DustCount; i++)
            {
                Dust d = _dust[i];
                d.life += Time.unscaledDeltaTime;
                if (d.life >= d.dur)
                {
                    d.life = 0f;
                    d.dur = 6f + R() * 6f;
                    if (_spot != null) d.p0 = SampleBeamPoint(0.26f, 1.02f);
                }
                _dust[i] = d;

                float u = Mathf.Clamp01(d.life / d.dur);
                Vector3 pos = Vector3.Lerp(d.p0, d.p1, u);
                pos.x += Mathf.Sin(t * 0.31f + d.phase) * 0.018f;
                pos.y += Mathf.Sin(t * 0.24f + d.phase * 1.7f) * 0.012f + u * 0.015f;
                pos.z += Mathf.Cos(t * 0.27f + d.phase * 0.9f) * 0.015f;

                float fade = Mathf.Sin(u * Mathf.PI);
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * d.flick + d.phase * 3.1f);
                float alpha = Mathf.Clamp01(0.5f * fade * twinkle);
                float size = d.size * (0.75f + 0.5f * u);
                WriteQuad(q++, pos, size, camRight, camUp, DustColor, alpha);
            }

            for (int i = 0; i < SteamCount; i++)
            {
                Puff p = _puffs[i];
                float cyc = (t + p.phase) % p.dur;
                float u = cyc / p.dur;
                float rise = 0.05f + u * 0.24f;
                float sway = Mathf.Sin(u * 4.2f + p.swayPhase) * 0.045f * u;
                Vector3 pos = p.origin + new Vector3(sway, rise, Mathf.Cos(u * 3.1f + p.swayPhase) * 0.02f * u);
                float alpha = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.2f) * 0.20f;
                float size = Mathf.Lerp(p.radius * 2.2f, 0.13f, u);
                WriteQuad(q++, pos, size, camRight, camUp, SteamColor, alpha);
            }

            _mesh.vertices = _verts;
            _mesh.colors32 = _cols;
        }

        private void WriteQuad(int q, Vector3 center, float size, Vector3 right, Vector3 up, Color color, float alpha)
        {
            int v = q * 4;
            Vector3 r = right * (size * 0.5f);
            Vector3 u = up * (size * 0.5f);
            _verts[v + 0] = center - r - u;
            _verts[v + 1] = center + r - u;
            _verts[v + 2] = center + r + u;
            _verts[v + 3] = center - r + u;
            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
            Color32 c = new Color32(
                (byte)Mathf.RoundToInt(color.r * 255f),
                (byte)Mathf.RoundToInt(color.g * 255f),
                (byte)Mathf.RoundToInt(color.b * 255f), a);
            _cols[v + 0] = c; _cols[v + 1] = c; _cols[v + 2] = c; _cols[v + 3] = c;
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