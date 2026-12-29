using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

namespace MidnightMuseum.EditorTools
{
    /// <summary>
    /// 展陈道具套件（A–H 共 9 件 FBX）导入、材质 Remap、TMP 字体资产与场景生成辅助库。
    /// 10 个材质槽直接复用 Assets/Materials/Whitebox/ 现有夜馆色板，不新建重名材质。
    /// 模型轴向：FBX 网格以 Blender Z 轴存顶点，靠 FBX 根自带的 localRotation 转到 Unity Y 向上、+Z 朝前，
    /// 因此实例化后只设置 localPosition，绝不覆盖模型根的 localRotation / localScale（外层用空壳节点控制朝向与缩放）。
    /// </summary>
    public static class PropKitSetup
    {
        public const string ModelDir = "Assets/Models/Props";
        public const string PropPrefabDir = "Assets/Prefabs/Props";
        public const string MatDir = "Assets/Materials/Whitebox";
        public const string ExternalFbxDir = @"E:\gggggtccccccc\午夜跑路博物馆\展陈道具套件\FBX";

        public const string FontZcoolPath = "Assets/Fonts/ZCOOLKuaiLe SDF.asset";
        public const string FontNotoPath = "Assets/Fonts/NotoSansSC-Medium SDF.asset";
        public const string InkMatDir = "Assets/Materials/Props";
        public const string InkMatZcoolPath = "Assets/Materials/Props/M_TMP_Zcool_Ink.mat";
        public const string InkMatNotoPath = "Assets/Materials/Props/M_TMP_Noto_Ink.mat";
        public const string CreamMatZcoolPath = "Assets/Materials/Props/M_TMP_Zcool_Cream.mat";
        public const string ExitMatNotoPath = "Assets/Materials/Props/M_TMP_Noto_ExitWhite.mat";

        public static readonly string[] PropNames =
        {
            "Prop_Pedestal_Classic",
            "Prop_Stanchion_Brass",
            "Prop_VelvetRope",
            "Prop_Pendant_Brass",
            "Prop_SignFrame_Wood",
            "Prop_Bust_Plaster",
            "Prop_Painting_Frame",
            "Prop_Wayfinder",
            "Prop_Bench_Wood"
        };

        public static readonly string[] NightMatNames =
        {
            "M_Stone_Light", "M_Stone_Mid", "M_Stone_Dark", "M_Wood_Dark", "M_Brass",
            "M_Paper_Cream", "M_Velvet_Red", "M_Iron_Green", "M_Iron_Black", "M_Lamp_Warm"
        };

        [MenuItem("Tools/午夜跑路博物馆/导入展陈道具套件并准备字体")]
        public static void PrepareImportAndFontsMenu()
        {
            PrepareImportAndFonts();
        }

        public static void EnsureReadyForBuild()
        {
            PrepareImportAndFonts();
        }

        public static void PrepareImportAndFonts()
        {
            EnsureFolder("Assets/Models");
            EnsureFolder(ModelDir);
            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PropPrefabDir);
            EnsureFolder("Assets/Fonts");

            int copied = 0;
            foreach (string n in PropNames)
            {
                string src = ExternalFbxDir + "\\" + n + ".fbx";
                string dst = ModelDir + "/" + n + ".fbx";
                if (File.Exists(src))
                {
                    bool needCopy = !File.Exists(dst) || new FileInfo(src).Length != new FileInfo(dst).Length;
                    if (needCopy)
                    {
                        File.Copy(src, dst, true);
                        copied++;
                    }
                }
                else Debug.LogWarning("[PropKitSetup] 缺少外部 FBX: " + src);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (string n in PropNames)
            {
                string path = ModelDir + "/" + n + ".fbx";
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null)
                {
                    Debug.LogError("[PropKitSetup] ModelImporter 为空: " + path);
                    continue;
                }
                imp.globalScale = 1f;
                imp.useFileScale = true;
                imp.useFileUnits = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importBlendShapes = false;
                imp.addCollider = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                imp.materialSearch = ModelImporterMaterialSearch.Local;

                foreach (string slot in GetEmbeddedMaterialNames(path))
                {
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + slot + ".mat");
                    if (m != null)
                        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), m);
                }
                imp.SaveAndReimport();
            }

            // TMP Essential Resources（仅首次未导入时需要；本包无 C# 脚本，不会触发编译）
            string tmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>(tmpSettingsPath) == null)
            {
                string pkg = FindTmpEssentialsPackage();
                if (!string.IsNullOrEmpty(pkg) && File.Exists(pkg))
                {
                    AssetDatabase.ImportPackage(pkg, false);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("[PropKitSetup] TMP Essential Resources 已触发导入");
                }
            }

            EnsureFontAsset("Assets/Fonts/ZCOOLKuaiLe-Regular.ttf", FontZcoolPath);
            EnsureFontAsset("Assets/Fonts/NotoSansSC-Medium.otf", FontNotoPath);
            EnsureFolder(InkMatDir);
            GetInkMaterial(true);
            GetInkMaterial(false);
            AssetDatabase.SaveAssets();
        }

        private static string FindTmpEssentialsPackage()
        {
            string cacheDir = "Library/PackageCache";
            if (!Directory.Exists(cacheDir)) return null;
            foreach (string dir in Directory.GetDirectories(cacheDir, "com.unity.textmeshpro@*"))
            {
                string p = Path.Combine(dir, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(p)) return p.Replace('\\', '/');
            }
            return null;
        }

        public static HashSet<string> GetEmbeddedMaterialNames(string modelPath)
        {
            HashSet<string> set = new HashSet<string>();
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                if (o is Material) set.Add(o.name);
            return set;
        }

        public static TMP_FontAsset GetZcoolFont()
        {
            TMP_FontAsset fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontZcoolPath);
            return fa != null ? fa : EnsureFontAsset("Assets/Fonts/ZCOOLKuaiLe-Regular.ttf", FontZcoolPath);
        }

        public static TMP_FontAsset GetNotoFont()
        {
            TMP_FontAsset fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontNotoPath);
            return fa != null ? fa : EnsureFontAsset("Assets/Fonts/NotoSansSC-Medium.otf", FontNotoPath);
        }

        public static TMP_FontAsset EnsureFontAsset(string ttfOrOtfPath, string assetPath)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfOrOtfPath);
            if (font == null)
            {
                Debug.LogError("[PropKitSetup] 找不到字体文件: " + ttfOrOtfPath);
                return null;
            }

            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(fa, assetPath);

            if (fa.material != null)
            {
                fa.material.name = fa.name + " Material";
                if (!AssetDatabase.Contains(fa.material))
                    AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            if (fa.atlasTextures != null)
            {
                for (int i = 0; i < fa.atlasTextures.Length; i++)
                {
                    Texture2D tex = fa.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = fa.name + " Atlas " + i;
                    if (!AssetDatabase.Contains(tex))
                        AssetDatabase.AddObjectToAsset(tex, fa);
                }
            }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string name = path.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>
        /// 实例化模型为子物体：只设名字和 localPosition，保留 FBX 根自带的轴向旋转与缩放。
        /// </summary>
        public static GameObject InstantiateModel(string propName, Transform parent, string childName, Vector3 localPos, bool isStatic)
        {
            string path = ModelDir + "/" + propName + ".fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new Exception("找不到道具 FBX: " + path);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.name = childName;
            model.transform.SetParent(parent, false);
            model.transform.localPosition = localPos;

            foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            SetStaticRecursive(model.transform, isStatic);
            return model;
        }

        public static void SetStaticRecursive(Transform t, bool isStatic)
        {
            t.gameObject.isStatic = isStatic;
            for (int i = 0; i < t.childCount; i++) SetStaticRecursive(t.GetChild(i), isStatic);
        }

        /// <summary>
        /// 在 refSpace 局部空间下计算指定材质子网格的顶点包围盒（自动包含 FBX 根的轴向补偿变换）。
        /// </summary>
        public static bool TryGetSubmeshLocalBounds(Transform refSpace, string targetMatName, out Bounds b)
        {
            b = new Bounds();
            bool found = false;
            foreach (Renderer r in refSpace.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                Vector3[] verts = mesh.vertices;
                Material[] mats = r.sharedMaterials;
                Matrix4x4 m = refSpace.worldToLocalMatrix * r.transform.localToWorldMatrix;

                for (int sub = 0; sub < mats.Length && sub < mesh.subMeshCount; sub++)
                {
                    Material sm = mats[sub];
                    string n = sm != null ? sm.name : "";
                    bool match = n == targetMatName || n.StartsWith(targetMatName + " (");
                    if (!match) continue;
                    int[] tris = mesh.GetTriangles(sub);
                    for (int i = 0; i < tris.Length; i++)
                    {
                        Vector3 p = m.MultiplyPoint3x4(verts[tris[i]]);
                        if (!found) { b = new Bounds(p, Vector3.zero); found = true; }
                        else b.Encapsulate(p);
                    }
                }
            }
            return found;
        }

        public static void PreloadFontCharacters(TMP_FontAsset fa, string chars)
        {
            if (fa == null || string.IsNullOrEmpty(chars)) return;
            string missing;
            bool ok = fa.TryAddCharacters(chars, out missing);
            if (!string.IsNullOrEmpty(missing))
                Debug.LogWarning("[PropKitSetup] 字体缺少字符 (" + fa.name + "): " + missing);
            EditorUtility.SetDirty(fa);
            if (fa.material != null) EditorUtility.SetDirty(fa.material);
            if (fa.atlasTextures != null)
            {
                foreach (Texture2D tex in fa.atlasTextures)
                    if (tex != null) EditorUtility.SetDirty(tex);
            }
            AssetDatabase.SaveAssets();
        }

        public static Material GetInkMaterial(bool zcool)
        {
            string path = zcool ? InkMatZcoolPath : InkMatNotoPath;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            TMP_FontAsset fa = zcool ? GetZcoolFont() : GetNotoFont();
            if (fa == null) return null;
            if (mat == null)
            {
                mat = new Material(fa.material);
                mat.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(mat, path);
            }
            // 深墨色 _FaceColor 写在独立材质资产上（不触发 faceColor setter 的逐实例材质拷贝）
            Color ink = new Color(0.13f, 0.11f, 0.09f, 1f);
            mat.shader = fa.material.shader;
            mat.SetColor("_FaceColor", ink);
            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
                mat.SetTexture("_MainTex", fa.atlasTextures[0]);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 浅色字独立材质资产（米白罗马数字 / EXIT 白色发光字），不复用深墨 _FaceColor，也不依赖逐实例 tmp.color。
        /// </summary>
        public static Material GetLightInkMaterial(bool zcool, Color faceColor, string path)
        {
            TMP_FontAsset fa = zcool ? GetZcoolFont() : GetNotoFont();
            if (fa == null) return null;
            // 预烘罗马数字与 EXIT 字母，避免动态图集缺字
            try { fa.TryAddCharacters("IVXEXIT"); } catch { }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(fa.material);
                mat.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = fa.material.shader;
            mat.SetColor("_FaceColor", faceColor);
            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
                mat.SetTexture("_MainTex", fa.atlasTextures[0]);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 对已有 TMP 组件按固定 sizeDelta 实测首选尺寸反算精确 fontSize（关闭 AutoSize，避免运行时从 fontSizeMax 起跳）。
        /// overrideMat 非空时使用独立浅色/发光字材质，否则沿用默认深墨材质。
        /// </summary>
        public static void SetTmpTextFitted(TextMeshPro tmp, string text, Vector2 rectSize, Material overrideMat = null)
        {
            if (tmp == null) return;
            tmp.enableAutoSizing = false;
            tmp.fontSize = 36f;
            tmp.text = text;
            Vector2 pref = tmp.GetPreferredValues(text);
            if (pref.x > 0.0001f && pref.y > 0.0001f)
            {
                float k = Mathf.Min(rectSize.x / pref.x, rectSize.y / pref.y) * 0.93f;
                tmp.fontSize = Mathf.Max(0.05f, 36f * k);
            }
            else
            {
                tmp.fontSize = Mathf.Min(rectSize.y * 0.5f, 1.2f);
            }
            tmp.color = overrideMat != null ? Color.white : new Color(0.13f, 0.11f, 0.09f, 1f);
            tmp.fontSharedMaterial = overrideMat != null ? overrideMat : GetInkMaterial(tmp.font != null && tmp.font == GetZcoolFont());
            tmp.rectTransform.sizeDelta = rectSize;
            try { tmp.ForceMeshUpdate(true, true); } catch { }
        }

        /// <summary>
        /// 创建 3D TMP 文本（始终不标 Static，关投影/受影；fontSize 直接按纸面尺寸精确算好）。
        /// </summary>
        public static TextMeshPro AddTmp3D(Transform parent, string name, string text, Vector3 localPos,
            Vector3 localEuler, Vector3 localScale, Vector2 rectSize, TMP_FontAsset fontAsset, Color color,
            float fontSizeMin, float fontSizeMax, bool enableWrapping, Material overrideMat = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
            go.isStatic = false;

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (fontAsset != null) tmp.font = fontAsset;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false; // 统一显式 \n 换行，保证宽高测量精确
            tmp.enableAutoSizing = false;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = rectSize;

            Renderer tr = go.GetComponent<Renderer>();
            if (tr != null)
            {
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
            }

            SetTmpTextFitted(tmp, text, rectSize, overrideMat);
            return tmp;
        }
    }
}
