using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 夜馆拉闸断电灯光过渡器：
    /// 拉下总闸后 1 秒内平滑过渡（暖灯全灭 → 冷月光 + 应急绿），吊灯灯泡自发光同步熄灭；
    /// 天窗 M_Glass_Moon、大钟暖白钟面、应急灯、大钟两侧壁灯保持常亮；室外广场灯保留微光。
    /// 灯泡熄灭通过 MaterialPropertyBlock 按实例控制，不污染共享材质资产，复位时可完整还原。
    /// </summary>
    public class NightLightingController : MonoBehaviour
    {
        public static NightLightingController Instance { get; private set; }

        public float transitionDuration = 1.0f;
        public float blackoutMoonIntensity = 0.28f;
        public float yardDimFactor = 0.22f;
        public Color blackoutAmbientColor = new Color(0.141f, 0.196f, 0.290f, 1f); // #24324A 断电冷青环境光
        public bool IsBlackout { get; private set; }

        private class LightTarget
        {
            public Light light;
            public float fromIntensity;
            public float onIntensity;
            public float offIntensity;
        }

        private class BulbTarget
        {
            public Renderer renderer;
            public int submeshIndex; // 多子网格模型仅控制 M_Lamp_Warm 所在子槽；-1 表示整渲染器
            public Color onEmission;
        }

        private readonly List<LightTarget> _lights = new List<LightTarget>();
        private readonly List<BulbTarget> _bulbs = new List<BulbTarget>();
        private MaterialPropertyBlock _mpb;
        private Coroutine _routine;
        private bool _collected;
        private float _factor;
        private Color _onAmbient;
        private bool _hasOnAmbient;

        private void Awake()
        {
            Instance = this;
            CollectTargets();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static NightLightingController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject lighting = GameObject.Find("Lighting");
            GameObject host = lighting != null ? lighting : new GameObject("Lighting");
            NightLightingController ctrl = host.GetComponent<NightLightingController>();
            if (ctrl == null) ctrl = host.AddComponent<NightLightingController>();
            Instance = ctrl;
            if (!ctrl._collected) ctrl.CollectTargets();
            return ctrl;
        }

        public void CollectTargets()
        {
            _lights.Clear();
            _bulbs.Clear();

            GameObject lightingGo = GameObject.Find("Lighting");
            if (lightingGo != null)
            {
                foreach (Light l in lightingGo.GetComponentsInChildren<Light>(true))
                {
                    if (l == null) continue;
                    // 应急组（含 3 盏应急绿 + 2 盏大钟常亮壁灯）完全不参与断电
                    if (IsUnderGroup(l.transform, "EmergencyLights")) continue;

                    float onI = l.intensity;
                    float offI = 0f;
                    if (l.type == LightType.Directional)
                    {
                        offI = blackoutMoonIntensity;
                    }
                    else if (IsUnderGroup(l.transform, "YardLights"))
                    {
                        offI = l.name == "Light_Guard" ? 0f : onI * yardDimFactor;
                    }
                    _lights.Add(new LightTarget { light = l, fromIntensity = onI, onIntensity = onI, offIntensity = offI });
                }
            }

            GameObject venue = GameObject.Find("Whitebox_Venue");
            Transform pendRoot = venue != null ? venue.transform.Find("Environment/Pendants") : null;
            if (pendRoot == null)
            {
                GameObject pGo = GameObject.Find("Pendants");
                if (pGo != null) pendRoot = pGo.transform;
            }
            CollectBulbsUnder(pendRoot, "Bulb");

            GameObject lampRootGo = GameObject.Find("LampPillars");
            Transform lampRoot = lampRootGo != null ? lampRootGo.transform : null;
            CollectBulbsUnder(lampRoot, "LampHead");

            _onAmbient = RenderSettings.ambientLight;
            _hasOnAmbient = true;
            _collected = true;
        }

        private void CollectBulbsUnder(Transform root, string prefix)
        {
            if (root == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    string matName = m != null ? m.name : "";
                    bool isWarmMat = matName == "M_Lamp_Warm";
                    bool isLegacyBulb = mats.Length == 1 && r.name.StartsWith(prefix);
                    if (!isWarmMat && !isLegacyBulb) continue;

                    bool duplicate = false;
                    for (int k = 0; k < _bulbs.Count; k++)
                    {
                        if (_bulbs[k].renderer == r && _bulbs[k].submeshIndex == i)
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    if (duplicate) continue;

                    Color em = m != null ? m.GetColor("_EmissionColor") : new Color(1f, 0.82f, 0.54f) * 2f;
                    _bulbs.Add(new BulbTarget { renderer = r, submeshIndex = i, onEmission = em });
                }
            }
        }

        private static bool IsUnderGroup(Transform t, string groupName)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (cur.name == groupName) return true;
                cur = cur.parent;
            }
            return false;
        }

        public void SetBlackout(bool blackout, bool instant = false)
        {
            IsBlackout = blackout;
            if (!_collected) CollectTargets();
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (instant || !isActiveAndEnabled || transitionDuration <= 0f)
            {
                _factor = blackout ? 1f : 0f;
                ApplyFactor(_factor);
            }
            else
            {
                float startFactor = _factor;
                float targetFactor = blackout ? 1f : 0f;
                _routine = StartCoroutine(FadeRoutine(startFactor, targetFactor));
            }
        }

        private IEnumerator FadeRoutine(float startFactor, float targetFactor)
        {
            float dur = Mathf.Max(0.05f, transitionDuration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float ease = k * k * (3f - 2f * k);
                _factor = Mathf.Lerp(startFactor, targetFactor, ease);
                ApplyFactor(_factor);
                yield return null;
            }
            _factor = targetFactor;
            ApplyFactor(_factor);
            _routine = null;
        }

        private void ApplyFactor(float blackoutFactor)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float k = Mathf.Clamp01(blackoutFactor);
            float bulbFactor = 1f - k;
            if (!_hasOnAmbient)
            {
                _onAmbient = RenderSettings.ambientLight;
                _hasOnAmbient = true;
            }
            RenderSettings.ambientLight = Color.Lerp(_onAmbient, blackoutAmbientColor, k);
            foreach (LightTarget lt in _lights)
            {
                if (lt.light == null) continue;
                lt.light.intensity = Mathf.Lerp(lt.onIntensity, lt.offIntensity, k);
                lt.light.enabled = !(lt.offIntensity == 0f && k >= 0.999f);
            }

            foreach (BulbTarget bt in _bulbs)
            {
                if (bt.renderer == null) continue;
                _mpb.Clear();
                _mpb.SetColor("_EmissionColor", bt.onEmission * bulbFactor);
                if (bt.submeshIndex >= 0 && bt.submeshIndex < bt.renderer.sharedMaterials.Length)
                    bt.renderer.SetPropertyBlock(_mpb, bt.submeshIndex);
                else
                    bt.renderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
