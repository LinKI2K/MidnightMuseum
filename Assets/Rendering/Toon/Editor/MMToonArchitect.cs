using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MidnightMuseum.Rendering;

namespace MidnightMuseum.Rendering.Editor
{
    /// <summary>
    /// NPR 架构安装 / 单件验证 / 回滚工具。
    /// 所有新增资产收敛在 Assets/Rendering/Toon/，不改动 WhiteboxBuilder 与场景生成流程。
    /// </summary>
    public static class MMToonArchitect
    {
        private const string Root = "Assets/Rendering/Toon";
        private const string GeneratedMatDir = Root + "/Materials/Generated";
        private const string ForwardRendererPath = "Assets/Settings/ForwardRenderer.asset";
        private const string SwapMapPath = Root + "/swap_map.json";
        private const string CharShaderName = "MidnightMuseum/Toon/Character";
        private const string PainterlyShaderName = "Hidden/MidnightMuseum/Painterly";

        [Serializable]
        private class SwapEntry
        {
            public string rendererPath;
            public int slot;
            public string originalGuid;
            public string toonMatPath;
        }

        [Serializable]
        private class SwapMap
        {
            public List<SwapEntry> entries = new List<SwapEntry>();
        }

        // ------------------------------------------------------------------
        // 1. 安装架构
        // ------------------------------------------------------------------
        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/1. 安装架构（材质 + Feature + 管线）")]
        public static void InstallArchitecture()
        {
            Shader charShader = Shader.Find(CharShaderName);
            Shader painterShader = Shader.Find(PainterlyShaderName);
            if (charShader == null || painterShader == null)
            {
                Debug.LogError("[MMToonArchitect] 着色器未编译成功，请先让 Unity 完成脚本/Shader 编译再执行。");
                return;
            }

            EnsureFolder(Root + "/Materials");
            EnsureFolder(GeneratedMatDir);

            Material charMat = EnsureMaterial(Root + "/Materials/MM_ToonCharacter.mat", charShader);
            ConfigureCharacterMaterial(charMat, false);

            Material sceneMat = EnsureMaterial(Root + "/Materials/MM_ToonScene.mat", charShader);
            ConfigureCharacterMaterial(sceneMat, true);

            Material painterMat = EnsureMaterial(Root + "/Materials/MM_Painterly.mat", painterShader);
            painterMat.SetFloat("_KuwaharaRadius", 2f);
            painterMat.SetFloat("_PosterizeLevels", 8f);
            painterMat.SetFloat("_PosterizeAmount", 0.25f);
            painterMat.SetColor("_ShadowTint", new Color(0.141f, 0.196f, 0.290f, 1f));
            painterMat.SetFloat("_ShadowTintAmount", 0.2f);
            painterMat.SetFloat("_LineThickness", 1.8f);
            painterMat.SetFloat("_DepthFalloff", 45f);
            painterMat.SetFloat("_DepthThreshold", 0.02f);
            painterMat.SetFloat("_NormalThreshold", 0.9f);
            painterMat.SetFloat("_UseNormals", 1f);
            painterMat.SetVector("_MM_TexelSize", new Vector4(1f / 1280f, 1f / 720f, 1280f, 720f));
            painterMat.SetColor("_LineColor", new Color(0.165f, 0.137f, 0.125f, 0.85f));
            EditorUtility.SetDirty(painterMat);

            AttachFeature(painterMat);
            ConfigureUrpAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MMToonArchitect] 架构安装完成：MM_ToonCharacter / MM_ToonScene / MM_Painterly + MM_PainterlyFeature + URP 管线开关。");
        }

        private static void ConfigureCharacterMaterial(Material m, bool isScene)
        {
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_EmissionStrength", 0f);
            m.SetFloat("_ToonCutoff", isScene ? 0.55f : 0.50f);
            m.SetFloat("_BandSoftness", 0.04f);
            m.SetFloat("_ShadowsFloor", isScene ? 0.38f : 0.32f);
            m.SetFloat("_ExtraBandThickness", 0.18f);
            m.SetColor("_ShadowTintColor", new Color(0.141f, 0.196f, 0.290f, 1f));
            m.SetFloat("_AmbientMix", 0.5f);
            m.SetColor("_MainLightTint", new Color(1f, 0.957f, 0.878f, 1f));
            m.SetColor("_SpecularColor", new Color(1f, 0.914f, 0.769f, 1f));
            m.SetFloat("_SpecularStrength", isScene ? 0f : 0.35f);
            m.SetFloat("_SpecularPower", 48f);
            m.SetFloat("_SpecCutoff", 0.5f);
            m.SetFloat("_StrokesSize", 0.06f);
            m.SetFloat("_StrokesAngle", 35f);
            m.SetFloat("_SpecularNoiseSize", 0.09f);
            m.SetColor("_RimColor", new Color(1f, 0.914f, 0.769f, 1f));
            m.SetFloat("_RimStrength", isScene ? 0f : 0.35f);
            m.SetFloat("_RimPower", 4f);
            m.SetFloat("_StrongRimStrength", isScene ? 0f : 0.25f);
            m.SetFloat("_AdditionalLightCutoff", 0.55f);
            m.SetFloat("_AdditionalLightStrength", isScene ? 0.35f : 0.5f);
            m.SetFloat("_ReceiveShadows", 1f);

            if (isScene)
            {
                m.DisableKeyword("_BANDS3");
                m.DisableKeyword("_SPECMODE_B");
            }
            else
            {
                m.EnableKeyword("_BANDS3");
                m.DisableKeyword("_SPECMODE_B"); // 默认 A 笔触
            }
            EditorUtility.SetDirty(m);
        }

        private static void AttachFeature(Material painterMat)
        {
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ForwardRendererPath);
            if (renderer == null)
            {
                Debug.LogError("[MMToonArchitect] 找不到 " + ForwardRendererPath);
                return;
            }

            SerializedObject so = new SerializedObject(renderer);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            if (features == null || map == null)
            {
                Debug.LogError("[MMToonArchitect] ForwardRenderer 缺少 m_RendererFeatures / m_RendererFeatureMap 字段。");
                return;
            }

            MM_PainterlyFeature existing = null;
            for (int i = 0; i < features.arraySize; i++)
            {
                ScriptableRendererFeature f = features.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererFeature;
                if (f is MM_PainterlyFeature) { existing = (MM_PainterlyFeature)f; break; }
            }

            if (existing != null)
            {
                existing.settings.material = painterMat;
                EditorUtility.SetDirty(existing);
                Debug.Log("[MMToonArchitect] 已更新现有的 MM_PainterlyFeature。");
            }
            else
            {
                MM_PainterlyFeature feature = ScriptableObject.CreateInstance<MM_PainterlyFeature>();
                feature.name = "MM_PainterlyFeature";
                feature.settings.material = painterMat;
                AssetDatabase.AddObjectToAsset(feature, renderer);
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                EditorUtility.SetDirty(feature);
                Debug.Log("[MMToonArchitect] 已挂载 MM_PainterlyFeature 到 ForwardRenderer.asset。");
            }
            EditorUtility.SetDirty(renderer);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureUrpAssets()
        {
            // 画质已固定为单档 High（QualitySettings 只保留 High，Medium/Low 资产已删除）
            string path = "Assets/Settings/UniversalRP-HighQuality.asset";
            {
                UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null)
                {
                    Debug.LogError("[MMToonArchitect] 找不到 " + path);
                    return;
                }
                SerializedObject so = new SerializedObject(asset);

                // 描边必需深度；不使用 _CameraOpaqueTexture，关闭以避免多余 CopyColor
                SetInt(so, "m_RequireDepthTexture", 1);
                SetInt(so, "m_RequireOpaqueTexture", 0);
                // MSAA 与屏幕空间描边易出脏线，统一关闭，抗锯齿交给相机 SMAA/FXAA
                SetInt(so, "m_MSAA", 1);

                SetInt(so, "m_ColorGradingMode", 1); // HDR
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 8); // 保持 8，确保应急绿不被裁掉
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        // ------------------------------------------------------------------
        // 2. 单件最小验证：白羽鸡（Exhibit_04_WhiteChicken）
        // ------------------------------------------------------------------
        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/2. 单件验证：白羽鸡换 Toon 材质")]
        public static void SwapWhiteChickenForValidation()
        {
            Shader charShader = Shader.Find(CharShaderName);
            if (charShader == null)
            {
                Debug.LogError("[MMToonArchitect] 主着色器未编译成功。");
                return;
            }

            GameObject host = GameObject.Find("Exhibit_04_WhiteChicken");
            if (host == null)
            {
                foreach (GameObject go in UnityEngine.Object.FindObjectsOfType<GameObject>())
                {
                    if (go.name.Contains("WhiteChicken") || go.name.Contains("Exhibit_04")) { host = go; break; }
                }
            }
            if (host == null)
            {
                Debug.LogError("[MMToonArchitect] 场景中找不到白羽鸡（Exhibit_04_WhiteChicken）。");
                return;
            }

            SwapMap map = LoadSwapMap();
            int changed = 0;
            foreach (Renderer r in host.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material orig = mats[i];
                    if (orig == null || IsExcluded(orig.name)) continue;

                    SwapEntry entry = new SwapEntry
                    {
                        rendererPath = GetHierarchyPath(r.transform),
                        slot = i,
                        originalGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(orig))
                    };
                    if (string.IsNullOrEmpty(entry.originalGuid)) continue;

                    Material toon = GetOrCreateToonVariant(orig, charShader);
                    mats[i] = toon;
                    entry.toonMatPath = AssetDatabase.GetAssetPath(toon);
                    map.entries.Add(entry);
                    changed++;
                }
                r.sharedMaterials = mats;
            }

            SaveSwapMap(map);
            EditorSceneManager.MarkSceneDirty(host.scene);
            Debug.Log("[MMToonArchitect] 白羽鸡已替换 " + changed + " 个纯色槽为 Toon 材质，映射表已保存到 " + SwapMapPath + "。");
        }

        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/3. 一键还原材质")]
        public static void RestoreMaterials()
        {
            SwapMap map = LoadSwapMap();
            if (map.entries.Count == 0)
            {
                Debug.Log("[MMToonArchitect] 映射表为空，无需还原。");
                return;
            }
            int total = map.entries.Count;
            int restored = 0;
            foreach (SwapEntry e in map.entries)
            {
                GameObject go = GameObject.Find(e.rendererPath);
                if (go == null) continue;
                Renderer r = go.GetComponent<Renderer>();
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                string origPath = AssetDatabase.GUIDToAssetPath(e.originalGuid);
                Material orig = AssetDatabase.LoadAssetAtPath<Material>(origPath);
                if (orig == null || e.slot < 0 || e.slot >= mats.Length) continue;
                mats[e.slot] = orig;
                r.sharedMaterials = mats;
                restored++;
            }
            map.entries.Clear();
            SaveSwapMap(map);
            Debug.Log("[MMToonArchitect] 已还原 " + restored + "/" + total + " 个材质槽（映射表已清空）。");
        }

        // ------------------------------------------------------------------
        // 5. P2：夜馆后处理 Volume + 相机 SMAA
        // ------------------------------------------------------------------
        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/5. P2：夜馆 Volume + 相机 SMAA")]
        public static void ConfigureP2PostProcessing()
        {
            string profilePath = "Assets/Settings/MuseumNightVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                Debug.LogError("[MMToonArchitect] 找不到 " + profilePath);
                return;
            }

            // 清掉历史遗留的空槽（{fileID: 0}），否则 VolumeProfile.TryGet 会 NRE
            profile.components.RemoveAll(c => c == null);

            // Neutral Tonemapping：保住色带层次，不做风格化对比度增强
            Tonemapping tm = GetOrAddComponent<Tonemapping>(profile);
            tm.mode.overrideState = true;
            tm.mode.value = TonemappingMode.Neutral;

            // Bloom：只让应急绿/自发光溢光，避免整体糊
            Bloom bloom = GetOrAddComponent<Bloom>(profile);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.9f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.35f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.45f;
            bloom.clamp.overrideState = true;
            bloom.clamp.value = 65f;
            bloom.tint.overrideState = true;
            bloom.tint.value = new Color(1f, 1f, 1f, 1f);

            // 白平衡：断电夜偏冷月光（Day 档可另行建 Profile，这里只管夜馆）
            WhiteBalance wb = GetOrAddComponent<WhiteBalance>(profile);
            wb.temperature.overrideState = true;
            wb.temperature.value = -12f;
            wb.tint.overrideState = true;
            wb.tint.value = 0f;

            // 暗角 + 轻微胶片颗粒
            Vignette vg = GetOrAddComponent<Vignette>(profile);
            vg.color.overrideState = true;
            vg.color.value = new Color(0f, 0f, 0f, 1f);
            vg.center.overrideState = true;
            vg.center.value = new Vector2(0.5f, 0.5f);
            vg.intensity.overrideState = true;
            vg.intensity.value = 0.32f;
            vg.smoothness.overrideState = true;
            vg.smoothness.value = 0.4f;
            vg.rounded.overrideState = true;
            vg.rounded.value = false;

            FilmGrain fg = GetOrAddComponent<FilmGrain>(profile);
            fg.intensity.overrideState = true;
            fg.intensity.value = 0.22f;
            fg.response.overrideState = true;
            fg.response.value = 0.8f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets(); // VolumeProfile.Add 的子资产必须落盘，否则域重载后丢失

            // 全部场景相机：SMAA(High) + 后处理 + HDR
            int cams = 0, smaaSet = 0;
            foreach (Camera c in UnityEngine.Object.FindObjectsOfType<Camera>(true))
            {
                cams++;
                UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderPostProcessing = true;
                EditorUtility.SetDirty(data);
                smaaSet++;
            }

            Debug.Log("[MMToonArchitect] P2 完成：Volume 已填 Neutral/Bloom(0.9/0.35)/白平衡(-12)/Vignette(0.32)/FilmGrain(0.22)；相机 " + smaaSet + "/" + cams + " 已设 SMAA+后处理。");
        }

        private static T GetOrAddComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T comp;
            if (!profile.TryGet(out comp))
            {
                comp = profile.Add<T>();
            }
            // VolumeProfile.Add 不会把组件写入资产文件，必须手动 AddObjectToAsset，否则序列化后变 {fileID: 0}
            if (!AssetDatabase.Contains(comp))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            comp.active = true;
            EditorUtility.SetDirty(comp);
            return comp;
        }

        // ------------------------------------------------------------------
        // 4. 诊断
        // ------------------------------------------------------------------
        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/4. 输出架构诊断")]
        public static void Diagnose()
        {
            int lights = UnityEngine.Object.FindObjectsOfType<Light>().Length;
            int probes = UnityEngine.Object.FindObjectsOfType<LightProbeGroup>().Length;
            int cameras = 0, smaa = 0;
            foreach (Camera c in UnityEngine.Object.FindObjectsOfType<Camera>())
            {
                cameras++;
                UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
                if (data != null && data.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing) smaa++;
            }
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ForwardRendererPath);
            int features = renderer != null && renderer.rendererFeatures != null ? renderer.rendererFeatures.Count : -1;
            bool hasPainter = false;
            if (renderer != null && renderer.rendererFeatures != null)
                foreach (var f in renderer.rendererFeatures) if (f is MM_PainterlyFeature) hasPainter = true;

            Debug.Log("[MMToonArchitect] 诊断：灯光=" + lights + " LightProbeGroup=" + probes +
                      " Feature数=" + features + " MM_PainterlyFeature=" + hasPainter +
                      " 相机=" + cameras + "(SMAA=" + smaa + ")" +
                      " 主Shader=" + (Shader.Find(CharShaderName) != null) +
                      " 后处理Shader=" + (Shader.Find(PainterlyShaderName) != null));
        }

        // ------------------------------------------------------------------
        // 6. P3：全馆批量替换材质（URP Lit 纯色 → Toon，排除灯泡/玻璃/应急等）
        // ------------------------------------------------------------------
        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/6. P3：全馆批量替换材质")]
        public static void BatchReplaceAllMaterials()
        {
            Shader charShader = Shader.Find(CharShaderName);
            if (charShader == null)
            {
                Debug.LogError("[MMToonArchitect] 主着色器未编译成功。");
                return;
            }

            SwapMap map = LoadSwapMap();
            int changed = 0, skippedExcluded = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.GetComponentInParent<Canvas>() != null) continue; // UI 不参与
                Material[] mats = r.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material orig = mats[i];
                    if (orig == null) continue;
                    if (orig.name.StartsWith("MM_Toon_")) continue; // 已是变体
                    if (IsExcluded(orig.name)) { skippedExcluded++; continue; }
                    if (!orig.shader.name.StartsWith("Universal Render Pipeline/Lit")) continue; // 只换纯色 URP Lit

                    string path = GetHierarchyPath(r.transform);
                    bool duplicated = false;
                    foreach (SwapEntry e in map.entries)
                    {
                        if (e.rendererPath == path && e.slot == i) { duplicated = true; break; }
                    }
                    if (duplicated) continue;

                    SwapEntry entry = new SwapEntry
                    {
                        rendererPath = path,
                        slot = i,
                        originalGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(orig))
                    };
                    if (string.IsNullOrEmpty(entry.originalGuid)) continue;

                    Material toon = GetOrCreateToonVariant(orig, charShader);
                    // 展品类走带高光/边缘光的参数，其余（墙面/地面/家具）走场景参数
                    bool isExhibit = orig.name.Contains("Ex");
                    ConfigureCharacterMaterial(toon, !isExhibit);
                    toon.SetColor("_BaseColor", orig.HasProperty("_BaseColor") ? orig.GetColor("_BaseColor") : Color.white);
                    EditorUtility.SetDirty(toon);

                    mats[i] = toon;
                    entry.toonMatPath = AssetDatabase.GetAssetPath(toon);
                    map.entries.Add(entry);
                    changed++;
                    dirty = true;
                }
                if (dirty) r.sharedMaterials = mats;
            }

            SaveSwapMap(map);
            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log("[MMToonArchitect] P3 批量替换完成：" + changed + " 个材质槽换 Toon，跳过排除名单 " + skippedExcluded + " 次；映射表已保存。");
        }

        // ------------------------------------------------------------------
        // 7. 修复：恢复场景供电灯光（断电态误保存后的一键恢复）
        // ------------------------------------------------------------------
        /// <summary>WhiteboxBuilder 的原始灯光定义（名字 → 供电强度）。断电只改 intensity/enabled，其余参数不动。</summary>
        private static readonly Dictionary<string, float> PoweredIntensities = new Dictionary<string, float>
        {
            { "Light_Key", 0.75f },          // Directional 月光主光
            { "Light_Atrium_01", 5.0f }, { "Light_Atrium_02", 5.0f }, { "Light_Atrium_03", 5.0f },
            { "Light_ClockWash", 12f },
            { "Light_Spot_01", 32f }, { "Light_Spot_02", 32f }, { "Light_Spot_03", 32f }, { "Light_Spot_04", 32f },
            { "Light_Spot_05", 32f }, { "Light_Spot_06", 32f }, { "Light_Spot_07", 32f }, { "Light_Spot_08", 32f },
            { "Light_Gallery_01", 1.8f }, { "Light_Gallery_02", 1.8f }, { "Light_Gallery_03", 1.8f }, { "Light_Gallery_04", 1.8f },
            { "Light_Guard", 1.6f },
            { "Light_Yard_01", 3.0f }, { "Light_Yard_02", 3.0f },
            { "Light_GateWash", 10f },
            { "Light_LeftS_01", 1.8f }, { "Light_LeftS_02", 1.8f }, { "Light_LeftN_01", 1.8f }, { "Light_LeftN_02", 1.8f },
            { "Light_RightNear_01", 0.9f }, { "Light_RightFar_01", 0.9f }, { "Light_RightFar_02", 0.9f },
            { "Light_RightN_01", 0.9f }, { "Light_RightN_02", 0.9f },
            { "Light_Back_01", 2.5f }, { "Light_Back_02", 2.5f }
        };

        [MenuItem("Tools/午夜跑路博物馆/NPR 架构/7. 修复：恢复场景供电灯光")]
        public static void RestorePoweredLights()
        {
            int restored = 0, missing = 0;
            foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>(true))
            {
                if (l == null) continue;
                if (!PoweredIntensities.TryGetValue(l.name, out float intensity)) continue;
                l.intensity = intensity;
                l.enabled = true;
                restored++;
            }
            // 环境光回到白天供电值（NightLightingController.blackoutAmbientColor 的反状态）
            RenderSettings.ambientLight = new Color(0.337f, 0.408f, 0.549f, 1f);
            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log("[MMToonArchitect] 供电灯光恢复：" + restored + " 盏（表中缺失 " +
                      (PoweredIntensities.Count - restored) + " 盏未找到）；环境光已回白天值。");
        }

        private static bool IsExcluded(string matName)
        {
            return matName.Contains("Emissive") || matName.Contains("Lamp") ||
                   matName.Contains("Glass") || matName.Contains("Screen") ||
                   matName.Contains("Glow") || matName.Contains("M_Emerg");
        }

        private static Material GetOrCreateToonVariant(Material orig, Shader charShader)
        {
            string dir = GeneratedMatDir;
            string name = "MM_Toon_" + orig.name;
            string path = dir + "/" + name + ".mat";
            Material toon = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (toon == null)
            {
                toon = new Material(charShader) { name = name };
                AssetDatabase.CreateAsset(toon, path);
            }
            else if (toon.shader != charShader)
            {
                toon.shader = charShader;
            }
            Color baseColor = orig.HasProperty("_BaseColor") ? orig.GetColor("_BaseColor") : Color.white;
            toon.SetColor("_BaseColor", baseColor);
            toon.EnableKeyword("_BANDS3");
            toon.DisableKeyword("_SPECMODE_B");
            EditorUtility.SetDirty(toon);
            return toon;
        }

        private static string GetHierarchyPath(Transform t)
        {
            List<string> parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Material EnsureMaterial(string path, Shader shader)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        private static void SetInt(SerializedObject so, string prop, int value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.intValue = value;
        }

        private static SwapMap LoadSwapMap()
        {
            if (!File.Exists(SwapMapPath)) return new SwapMap();
            try { return JsonUtility.FromJson<SwapMap>(File.ReadAllText(SwapMapPath)) ?? new SwapMap(); }
            catch { return new SwapMap(); }
        }

        private static void SaveSwapMap(SwapMap map)
        {
            string abs = Path.GetFullPath(SwapMapPath);
            Directory.CreateDirectory(Path.GetDirectoryName(abs));
            File.WriteAllText(abs, JsonUtility.ToJson(map, true));
        }
    }
}
