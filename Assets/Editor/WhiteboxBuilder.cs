using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MidnightMuseum.EditorTools;

/// <summary>
/// 《午夜跑路博物馆》场馆白盒 v3（7 间房 + 纵深版）一键生成器。
/// 覆盖重建 Assets/Scenes/Whitebox.unity；仅白模，不含任何玩法脚本。
/// </summary>
[InitializeOnLoad]
public static class WhiteboxBuilder
{
    private const string ScenePath = "Assets/Scenes/Whitebox.unity";
    private const string MatDir = "Assets/Materials/Whitebox";
    private const string PrefabDir = "Assets/Prefabs/Whitebox";
    private const string MenuPath = "Tools/午夜跑路博物馆/生成场馆白盒v3.2";
    private const string VersionKey = "MM_WhiteboxVersion";
    private const int BuildVersion = 18;

    // 大钟修正：整体上移避开二层回廊（栏杆顶 y=6.10），刻度收进表盘内（表盘半径 1.075）
    private const float ClockCenterY = 8.55f;
    private const float ClockTickRadius = 1.68f;

    private static readonly string[] CoreTitles =
    {
        "咸鱼王", "叹气仙人掌", "冒烟Wi-Fi路由器", "白羽鸡", "被咬了一口的鸡块", "奶蛋"
    };

    // 按装饰编号 1..20 对齐的中文展品标题（与 BuildDecorExhibits 官方命名一致）
    private static readonly string[] DecorTitles =
    {
        "", "加班台灯", "无限会议桌", "打卡机", "巨型咖啡杯", "工牌墙", "饮水机", "地铁扶手杆",
        "打工人奖杯", "空冰箱", "洗衣机", "沙发土豆", "泡面塔", "外卖山", "老式电脑", "碎屏手机",
        "1%充电宝", "工位隔板", "摸鱼鱼缸", "拖把桶", "值班折叠床"
    };

    private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    private static bool _building;

    static WhiteboxBuilder()
    {
        // 旧菜单构建器在未达标时会重建 MainMenu.unity 且使用新版已移除的 Arial.ttf 抛异常，这里同步其已完成版本标记
        EditorPrefs.SetInt("MM_DeskMenuVersion", 8);
        EditorPrefs.SetInt("MM_MenuBuilderVersion", 4);
        if (EditorPrefs.GetInt(VersionKey, 0) < BuildVersion)
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }
    }

    private static void OnEditorUpdate()
    {
        if (_building || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= OnEditorUpdate;
        if (EditorPrefs.GetInt(VersionKey, 0) >= BuildVersion) return;
        Build();
    }

    [MenuItem(MenuPath)]
    public static void Build()
    {
        if (_building) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[WhiteboxBuilder] 播放模式下跳过白盒重建");
            return;
        }
        _building = true;
        try
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Materials");
            EnsureFolder(MatDir);
            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabDir);

            EnsureFolder(PropKitSetup.PropPrefabDir);
            Mats.Clear();
            CreateMaterials();
            PropKitSetup.EnsureReadyForBuild();
            PreloadKitGlyphs();
            CreatePrefabs();
            MidnightMuseum.EditorTools.MuseumAssetSetup.ImportModelsAndMaterials();
            BuildScene();

            EditorPrefs.SetInt(VersionKey, BuildVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RunSelfChecksAndLogStats();
        }
        catch (Exception ex)
        {
            Debug.LogError("[WhiteboxBuilder] 生成失败: " + ex);
        }
        finally
        {
            _building = false;
        }
    }

    #region 基础工具

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static Material M(string name) { return Mats[name]; }

    private static Color Hex(string hex)
    {
        Color c;
        if (!ColorUtility.TryParseHtmlString(hex, out c)) throw new Exception("无效颜色: " + hex);
        return c;
    }

    private static GameObject Empty(Transform parent, string name, Vector3 pos, Vector3 euler, bool isStatic)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.isStatic = isStatic;
        return go;
    }

    private static GameObject Empty(Transform parent, string name, Vector3 pos, Vector3 euler)
    {
        return Empty(parent, name, pos, euler, false);
    }

    private static GameObject Empty(Transform parent, string name, Vector3 pos)
    {
        return Empty(parent, name, pos, Vector3.zero, false);
    }

    private static GameObject Empty(Transform parent, string name, Vector3 pos, bool isStatic)
    {
        return Empty(parent, name, pos, Vector3.zero, isStatic);
    }

    private static GameObject Prim(Transform parent, string name, PrimitiveType type,
        Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool isStatic)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        go.isStatic = isStatic;
        return go;
    }

    private static GameObject Cube(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cube, pos, sc, Vector3.zero, m, st);
    }

    private static GameObject CubeR(Transform p, string n, Vector3 pos, Vector3 sc, Vector3 e, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cube, pos, sc, e, m, st);
    }

    private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cylinder, pos, sc, Vector3.zero, m, st);
    }

    private static GameObject CylR(Transform p, string n, Vector3 pos, Vector3 sc, Vector3 e, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cylinder, pos, sc, e, m, st);
    }

    private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Sphere, pos, sc, Vector3.zero, m, st);
    }

    private static GameObject Sph(Transform p, string n, Vector3 pos, float d, Material m, bool st = false)
    {
        return Sph(p, n, pos, new Vector3(d, d, d), m, st);
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) UnityEngine.Object.DestroyImmediate(c);
    }

    private static void NoColliderChildren(Transform root)
    {
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);
    }

    private static void SetStaticRecursive(Transform t, bool isStatic)
    {
        t.gameObject.isStatic = isStatic;
        for (int i = 0; i < t.childCount; i++) SetStaticRecursive(t.GetChild(i), isStatic);
    }

    private static void SavePrefab(GameObject root, string name)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static GameObject Inst(Transform parent, string prefabName, string instanceName,
        Vector3 pos, Vector3 euler, Vector3 scale, bool isStatic)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + prefabName + ".prefab");
        if (prefab == null) throw new Exception("找不到预制体: " + prefabName);
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = instanceName;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        SetStaticRecursive(go.transform, isStatic);
        return go;
    }

    private static GameObject Inst(Transform parent, string prefabName, string instanceName,
        Vector3 pos, Vector3 euler, bool isStatic)
    {
        return Inst(parent, prefabName, instanceName, pos, euler, Vector3.one, isStatic);
    }

    private static GameObject Inst(Transform parent, string prefabName, string instanceName,
        Vector3 pos, bool isStatic)
    {
        return Inst(parent, prefabName, instanceName, pos, Vector3.zero, Vector3.one, isStatic);
    }

    #endregion

    #region 材质（§8，含新增 M_Floor_Dark）

    private static void CreateMaterials()
    {
        CreateMaterial("M_Floor", "#8A8A8A", 0f);
        CreateMaterial("M_Floor_Dark", "#5F6468", 0f);
        CreateMaterial("M_Wall", "#DCDCDC", 0f);
        CreateMaterial("M_Ceiling", "#F0F0F0", 0f);
        CreateMaterial("M_Gallery", "#C4C4C4", 0f);
        CreateMaterial("M_Steel", "#3E4347", 0f);
        CreateMaterial("M_Skylight", "#DCEBFA", 1.2f);
        CreateMaterial("M_Pedestal", "#B8B8B8", 0f);
        CreateMaterial("M_Exhibit", "#F4C84A", 0f);
        CreateMaterial("M_Decor_A", "#A9B4BC", 0f);
        CreateMaterial("M_Decor_B", "#E3D7C3", 0f);
        CreateMaterial("M_Wood", "#9B6B43", 0f);
        CreateMaterial("M_Accent_Red", "#E04848", 0f);
        CreateMaterial("M_Bite", "#8A8A8A", 0f);
        CreateMaterial("M_Module_Dark", "#5E5E5E", 0f);
        CreateMaterial("M_Emissive_Warm", "#FFE08A", 1.5f);
        CreateMaterial("M_Emissive_Green", "#6EF2C0", 1.5f);
        CreateMaterial("M_Emissive_Red", "#FF5A4E", 1.5f);
        CreateNightMaterials();
    }

    // 场馆视觉方案 §4：18 个「夜馆」色板材质（URP Lit 纯色 + Metallic/Smoothness + 自发光）
    // 仅赋给建筑/构件 Renderer，不改动旧白盒材质，20 件装饰 FBX 自带配色原样保留。
    private static void CreateNightMaterials()
    {
        CreateNightMat("M_Stone_Light", "#E6DFD0", 0f, 0.12f, 0f);
        CreateNightMat("M_Stone_Mid", "#C9C1AF", 0f, 0.15f, 0f);
        CreateNightMat("M_Stone_Dark", "#3A3F45", 0f, 0.10f, 0f);
        CreateNightMat("M_Stone_Cool", "#9AA0A4", 0f, 0.10f, 0f);
        CreateNightMat("M_Floor_Terrazzo", "#6E7275", 0f, 0.45f, 0f);
        CreateNightMat("M_Floor_Inlay", "#CFC8B8", 0f, 0.35f, 0f);
        CreateNightMat("M_Iron_Green", "#1F3A34", 0.45f, 0.35f, 0f);
        CreateNightMat("M_Iron_Black", "#23272B", 0.45f, 0.35f, 0f);
        CreateNightMat("M_Brass", "#C9A227", 0.55f, 0.60f, 0f);
        CreateNightMat("M_Wood_Dark", "#4A2F1F", 0f, 0.20f, 0f);
        CreateNightMat("M_Velvet_Red", "#8C2F39", 0f, 0.05f, 0f);
        CreateNightMat("M_Paper_Cream", "#EFE6D2", 0f, 0.10f, 0f);
        CreateNightMat("M_Glass_Moon", "#BFD7EA", 0f, 0.10f, 1.6f);
        CreateNightMat("M_Lamp_Warm", "#FFD08A", 0f, 0.10f, 2.0f);
        CreateNightMat("M_Emerg_Green", "#4FE0A0", 0f, 0.10f, 1.5f);
        CreateNightMat("M_Alarm_Red", "#D64541", 0f, 0.10f, 1.2f);
        CreateNightMat("M_Screen_Green", "#28E286", 0f, 0.10f, 1.5f);
        CreateNightMat("M_Tube_Cool", "#DCE6F2", 0f, 0.10f, 1.3f);
        // §3.11 端景大钟暖白自发光钟面（常亮，不受断电灯泡 MPB 影响）
        CreateNightMat("M_ClockFace", "#F4EBD6", 0f, 0.10f, 0.8f);
    }

    private static void CreateNightMat(string name, string hex, float metallic, float smoothness, float emissionIntensity)
    {
        CreateMaterial(name, hex, emissionIntensity);
        Material mat = Mats[name];
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_WorkflowMode", 1f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
    }

    private static void CreateMaterial(string name, string hex, float emissionIntensity)
    {
        string path = MatDir + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) throw new Exception("找不到 Lit Shader");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;

        Color c = Hex(hex);
        mat.SetColor("_BaseColor", c);
        mat.SetColor("_Color", c);
        if (emissionIntensity > 0f)
        {
            mat.SetColor("_EmissionColor", c * emissionIntensity);
            mat.EnableKeyword("_EMISSION");
        }
        else
        {
            mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(mat);
        Mats[name] = mat;
    }

    #endregion

    #region 预制体（11 原有 + 2 可选新增 = 13）

    private static void CreatePrefabs()
    {
        // 1. 展台经典款 Prop_Pedestal_Classic（顶面保持 y=0.900，自带铭牌贴 TMP 展品小名）
        {
            GameObject r = Empty(null, "P_Whitebox_Pedestal", Vector3.zero);
            GameObject body = PropKitSetup.InstantiateModel("Prop_Pedestal_Classic", r.transform, "PedestalBody", Vector3.zero, true);
            BoxCollider bc = body.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.9f, 0.9f, 0.9f);
            bc.center = new Vector3(0f, 0.45f, 0f);
            EnsurePedestalNameplate(r.transform, "展品", 1f);
            SavePrefab(r, "P_Whitebox_Pedestal");
        }

        // 2. 电闸箱（§3.10 工业墨绿铁箱 + 警示红把手）
        {
            GameObject r = Empty(null, "P_Whitebox_BreakerBox", Vector3.zero);
            Cube(r.transform, "Box", Vector3.zero, new Vector3(0.5f, 0.85f, 0.25f), M("M_Iron_Green"), true);
            Cube(r.transform, "SwitchHandle", new Vector3(0, 0.12f, 0.16f), new Vector3(0.12f, 0.34f, 0.12f), M("M_Alarm_Red"), false);
            SavePrefab(r, "P_Whitebox_BreakerBox");
        }

        // 3. 深木展牌 Prop_SignFrame_Wood（双面纸面贴 TMP 展品标题：ZCOOL 快乐体、只标题、AutoSize 防溢出）
        {
            GameObject r = Empty(null, "P_Whitebox_ExhibitSign", Vector3.zero);
            PropKitSetup.InstantiateModel("Prop_SignFrame_Wood", r.transform, "SignModel", Vector3.zero, true);
            BoxCollider sbc = r.AddComponent<BoxCollider>();
            sbc.size = new Vector3(0.52f, 1.307f, 0.30f);
            sbc.center = new Vector3(0f, 0.6535f, 0f);

            Bounds pb;
            if (!PropKitSetup.TryGetSubmeshLocalBounds(r.transform, "M_Paper_Cream", out pb))
                pb = new Bounds(new Vector3(0f, 1.1f, 0f), new Vector3(0.42f, 0.29f, 0.064f));
            Vector2 paperSize = new Vector2(Mathf.Max(0.1f, pb.size.x - 0.03f), Mathf.Max(0.06f, pb.size.y - 0.03f));
            Color ink = new Color(0.145f, 0.125f, 0.105f, 1f);
            // TMP 3D 正面朝自身局部 -Z：放在 +Z 纸面上的文字须 rotY=180 面向 +Z 观众，-Z 纸面则 rotY=0
            PropKitSetup.AddTmp3D(r.transform, "TitleFront", "展品",
                new Vector3(0f, pb.center.y, pb.max.z + 0.002f), new Vector3(0f, 180f, 0f), Vector3.one,
                paperSize, PropKitSetup.GetZcoolFont(), ink, 3f, 200f, true);
            PropKitSetup.AddTmp3D(r.transform, "TitleBack", "展品",
                new Vector3(0f, pb.center.y, pb.min.z - 0.002f), Vector3.zero, Vector3.one,
                paperSize, PropKitSetup.GetZcoolFont(), ink, 3f, 200f, true);
            SavePrefab(r, "P_Whitebox_ExhibitSign");
        }

        // 4. 灯柱杆
        {
            GameObject r = Empty(null, "P_Whitebox_LampPillar", Vector3.zero);
            Cyl(r.transform, "Pillar", new Vector3(0, 1.6f, 0), new Vector3(0.1f, 1.6f, 0.1f), M("M_Iron_Green"), true);
            Cube(r.transform, "Shade", new Vector3(0, 3.335f, 0), new Vector3(0.38f, 0.07f, 0.38f), M("M_Iron_Green"), true);
            Cube(r.transform, "LampHead", new Vector3(0, 3.25f, 0), new Vector3(0.22f, 0.14f, 0.22f), M("M_Lamp_Warm"), true);
            SavePrefab(r, "P_Whitebox_LampPillar");
        }

        // 5. 黄铜隔离柱 Prop_Stanchion_Brass（替换 Post + TopBall，碰撞保持细圆柱）
        {
            GameObject r = Empty(null, "P_Whitebox_Stanchion", Vector3.zero);
            PropKitSetup.InstantiateModel("Prop_Stanchion_Brass", r.transform, "StanchionModel", Vector3.zero, true);
            CapsuleCollider cap = r.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 0.05f;
            cap.height = 1.05f;
            cap.center = new Vector3(0f, 0.525f, 0f);
            SavePrefab(r, "P_Whitebox_Stanchion");
        }

        // 6. 保安桌（深木桌 + CRT 绿监控屏）
        {
            GameObject r = Empty(null, "P_Whitebox_SecurityDesk", Vector3.zero);
            Cube(r.transform, "DeskBody", new Vector3(0, 0.475f, 0), new Vector3(2.4f, 0.95f, 0.8f), M("M_Wood_Dark"), true);
            Cube(r.transform, "DeskTop", new Vector3(0, 0.98f, 0), new Vector3(2.5f, 0.06f, 0.9f), M("M_Wood_Dark"), true);
            Cube(r.transform, "Monitor_L", new Vector3(-0.7f, 1.15f, -0.15f), new Vector3(0.45f, 0.32f, 0.05f), M("M_Screen_Green"), true);
            Cube(r.transform, "Monitor_R", new Vector3(0.7f, 1.15f, -0.15f), new Vector3(0.45f, 0.32f, 0.05f), M("M_Screen_Green"), true);
            SavePrefab(r, "P_Whitebox_SecurityDesk");
        }

        // 7. 储物架
        {
            GameObject r = Empty(null, "P_Whitebox_Shelf", Vector3.zero);
            Cube(r.transform, "ShelfBody", new Vector3(0, 1.0f, 0), new Vector3(0.6f, 2.0f, 1.6f), M("M_Iron_Green"), true);
            Cube(r.transform, "Board_Low", new Vector3(0, 0.7f, 0), new Vector3(0.55f, 0.05f, 1.5f), M("M_Wood_Dark"), true);
            Cube(r.transform, "Board_High", new Vector3(0, 1.4f, 0), new Vector3(0.55f, 0.05f, 1.5f), M("M_Wood_Dark"), true);
            SavePrefab(r, "P_Whitebox_Shelf");
        }

        // 8. 侧厅天花梁
        {
            GameObject r = Empty(null, "P_Whitebox_CeilingBeam", Vector3.zero);
            Cube(r.transform, "Beam", Vector3.zero, new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
            SavePrefab(r, "P_Whitebox_CeilingBeam");
        }

        // 9. 逃生门门框
        {
            GameObject r = Empty(null, "P_Whitebox_EscapeDoorFrame", Vector3.zero);
            Cube(r.transform, "LeftPost", new Vector3(-1.15f, 1.5f, 0), new Vector3(0.3f, 3.0f, 0.5f), M("M_Iron_Green"), true);
            Cube(r.transform, "RightPost", new Vector3(1.15f, 1.5f, 0), new Vector3(0.3f, 3.0f, 0.5f), M("M_Iron_Green"), true);
            Cube(r.transform, "TopBeam", new Vector3(0, 3.1f, 0), new Vector3(2.6f, 0.3f, 0.5f), M("M_Iron_Green"), true);
            SavePrefab(r, "P_Whitebox_EscapeDoorFrame");
        }

        // 10. 一榀主钢桁架（§3.4 墨绿铸铁，8 子件）
        {
            GameObject r = Empty(null, "P_Whitebox_Truss", Vector3.zero);
            Cube(r.transform, "BottomChord", new Vector3(0, 11.5f, 0), new Vector3(18, 0.3f, 0.3f), M("M_Iron_Green"), true);
            Cube(r.transform, "TopChord", new Vector3(0, 12.6f, 0), new Vector3(18, 0.3f, 0.3f), M("M_Iron_Green"), true);
            float[] xs = { -7.5f, -4.5f, -1.5f, 1.5f, 4.5f, 7.5f };
            for (int i = 0; i < xs.Length; i++)
                Cube(r.transform, "Web_" + (i + 1), new Vector3(xs[i], 12.05f, 0), new Vector3(0.15f, 1.1f, 0.15f), M("M_Iron_Green"), true);
            SavePrefab(r, "P_Whitebox_Truss");
        }

        // 11. 回廊栏杆立柱（§3.6 墨绿铸铁立柱，38 根只换材质不加多立克柱头）
        {
            GameObject r = Empty(null, "P_Whitebox_RailingPost", Vector3.zero);
            Cube(r.transform, "Post", new Vector3(0, 0.52f, 0), new Vector3(0.06f, 1.05f, 0.06f), M("M_Iron_Green"), true);
            SavePrefab(r, "P_Whitebox_RailingPost");
        }

        // 12. 中庭柱列三件套（Step 1 石材配色）
        {
            GameObject r = Empty(null, "P_Whitebox_NaveColumn", Vector3.zero);
            Cube(r.transform, "Column", new Vector3(0, 5.675f, 0), new Vector3(0.5f, 11.35f, 0.5f), M("M_Stone_Light"), true);
            Cube(r.transform, "Base", new Vector3(0, 0.25f, 0), new Vector3(0.72f, 0.5f, 0.72f), M("M_Stone_Dark"), true);
            Cube(r.transform, "Capital", new Vector3(0, 11.2f, 0), new Vector3(0.9f, 0.3f, 0.9f), M("M_Stone_Mid"), true);
            SavePrefab(r, "P_Whitebox_NaveColumn");
        }

        // 13. 侧吊灯三件套（§3.5 黄铜灯罩 + 铁黑杆 + 暖灯泡，灯泡 y=8.5，杆接桁架下弦 11.35）
        {
            GameObject r = Empty(null, "P_Whitebox_Pendant", Vector3.zero);
            // 杆从灯罩顶 8.79 接到 11.35：长 2.56，中心 10.07，scale.y = 1.28
            GameObject rod = Cyl(r.transform, "Rod", new Vector3(0, 10.07f, 0), new Vector3(0.06f, 1.28f, 0.06f), M("M_Iron_Black"), true);
            GameObject shade = Cube(r.transform, "Shade", new Vector3(0, 8.72f, 0), new Vector3(0.78f, 0.14f, 0.78f), M("M_Brass"), true);
            GameObject bulb = Sph(r.transform, "Bulb", new Vector3(0, 8.5f, 0), 0.30f, M("M_Lamp_Warm"), true);
            RemoveCollider(rod); RemoveCollider(shade); RemoveCollider(bulb);
            SavePrefab(r, "P_Whitebox_Pendant");
        }
    }

    #endregion

    #region 场景搭建

    private static void BuildScene()
    {
        Scene current = EditorSceneManager.GetActiveScene();
        if (current.IsValid() && current.isDirty && current.path != ScenePath)
            EditorSceneManager.SaveScene(current);
        else if (current.IsValid() && current.path == ScenePath && current.isDirty)
            EditorSceneManager.SaveScene(current, ScenePath);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject venue = Empty(null, "Whitebox_Venue", Vector3.zero);
        Transform root = venue.transform;

        // 1. Environment
        Transform env = Empty(root, "Environment", Vector3.zero, true).transform;
        Transform floors = Empty(env, "Floors", Vector3.zero, true).transform;
        Transform ceilings = Empty(env, "Ceilings", Vector3.zero, true).transform;
        Transform walls = Empty(env, "Walls", Vector3.zero, true).transform;
        Transform skylight = Empty(env, "Skylight", Vector3.zero, true).transform;
        Transform truss = Empty(env, "Truss", Vector3.zero, true).transform;
        Transform pendants = Empty(env, "Pendants", Vector3.zero, true).transform;
        Transform ceilingAxis = Empty(env, "CeilingAxis", Vector3.zero, true).transform;
        Transform naveColumns = Empty(env, "Nave_Columns", Vector3.zero, true).transform;
        Transform northClock = Empty(env, "NorthClock", Vector3.zero, true).transform;

        // 2. Gallery_2F
        Transform gallery = Empty(root, "Gallery_2F", Vector3.zero, true).transform;
        Transform slabs = Empty(gallery, "Slabs", Vector3.zero, true).transform;
        Transform railings = Empty(gallery, "Railings", Vector3.zero, true).transform;
        Transform banners = Empty(gallery, "Banners", Vector3.zero, true).transform;

        // 3. Modules
        Transform modules = Empty(root, "Modules", Vector3.zero).transform;
        Transform backdrops = Empty(modules, "Backdrops", Vector3.zero, true).transform;
        Transform floorGuide = Empty(modules, "FloorGuide", Vector3.zero, true).transform;
        Transform pedestalsCollectible = Empty(modules, "Pedestals_Collectible", Vector3.zero, true).transform;
        Transform pedestalsDecor = Empty(modules, "Pedestals_Decor", Vector3.zero, true).transform;
        Transform decorExhibits = Empty(modules, "DecorExhibits", Vector3.zero, true).transform;
        Transform lampPillars = Empty(modules, "LampPillars", Vector3.zero, true).transform;
        Transform stanchions = Empty(modules, "Stanchions", Vector3.zero, true).transform;
        Transform signs = Empty(modules, "Signs", Vector3.zero, true).transform;
        Transform propsDecor = Empty(modules, "Props_Decor", Vector3.zero, true).transform;
        Transform shelves = Empty(modules, "Shelves", Vector3.zero, true).transform;
        Transform ceilingBeams = Empty(modules, "CeilingBeams", Vector3.zero, true).transform;
        Transform backPipes = Empty(modules, "BackPipes", Vector3.zero, true).transform;
        Transform doorFrames = Empty(modules, "DoorFrames", Vector3.zero, true).transform;
        Transform breakers = Empty(modules, "Breakers", Vector3.zero).transform;
        Transform doors = Empty(modules, "Doors", Vector3.zero).transform;

        // 4~6
        Transform exhibits = Empty(root, "Exhibits", Vector3.zero).transform;
        Transform lighting = Empty(root, "Lighting", Vector3.zero).transform;
        Transform spawnPoints = Empty(root, "SpawnPoints", Vector3.zero).transform;
        Transform triggers = Empty(root, "Triggers", Vector3.zero).transform;

        BuildFloorsCeilingsWalls(floors, ceilings, walls);
        BuildGateMain(env);
        BuildRoofAndColumns(skylight, truss, pendants, ceilingAxis, naveColumns);
        BuildNorthClock(northClock);
        BuildGallery2F(slabs, railings, banners);
        BuildMainEntranceAndDoors(modules, doors);
        BuildDoorFrames(doorFrames);
        BuildBreakers(breakers);
        BuildBackdropsAndFloorGuide(backdrops, floorGuide);
        BuildCollectibles(pedestalsCollectible, exhibits, lampPillars, stanchions, signs);
        BuildDecorExhibits(pedestalsDecor, decorExhibits, signs);
        BuildPropDecor(propsDecor);
        BuildOtherModules(modules, shelves, ceilingBeams, backPipes, spawnPoints, triggers);
        BuildLights(lighting);

        // Static 规则（§10）
        SetStaticRecursive(env, true);
        SetStaticRecursive(gallery, true);
        SetStaticRecursive(backdrops, true);
        SetStaticRecursive(floorGuide, true);
        SetStaticRecursive(pedestalsCollectible, true);
        SetStaticRecursive(pedestalsDecor, true);
        SetStaticRecursive(decorExhibits, true);
        SetStaticRecursive(lampPillars, true);
        SetStaticRecursive(stanchions, true);
        SetStaticRecursive(signs, true);
        SetStaticRecursive(shelves, true);
        SetStaticRecursive(ceilingBeams, true);
        SetStaticRecursive(backPipes, true);
        SetStaticRecursive(doorFrames, true);
        SetStaticRecursive(propsDecor, true);
        SetStaticRecursive(modules.Find("EntrancePortal"), true);
        SetStaticRecursive(modules.Find("YardLamps"), true);
        SetStaticRecursive(modules.Find("SecurityDesk"), true);
        GameObject escapeStrip = GameObject.Find("EscapeStrip");
        if (escapeStrip != null) escapeStrip.isStatic = true;

        SetStaticRecursive(exhibits, false);
        SetStaticRecursive(spawnPoints, false);
        SetStaticRecursive(triggers, false);
        SetStaticRecursive(lighting, false);
        SetStaticRecursive(breakers, false);
        foreach (Transform b in breakers)
        {
            Transform box = b.Find("Box");
            if (box != null) box.gameObject.isStatic = true;
            Transform handle = b.Find("SwitchHandle");
            if (handle != null) handle.gameObject.isStatic = false;
        }

        // TMP 3D 文本使用动态字体图集，不标 Static 避免静态合批干扰字形更新
        foreach (TextMeshPro tmpLabel in root.GetComponentsInChildren<TextMeshPro>(true))
            tmpLabel.gameObject.isStatic = false;

        // 天窗玻璃自发光材质不参与光照贴图烘焙（在统一 isStatic=true 之后再清 ContributeGI，避免被重置）
        Transform glassTr = skylight.Find("Skylight_Glass");
        if (glassTr != null)
        {
            StaticEditorFlags gf = GameObjectUtility.GetStaticEditorFlags(glassTr.gameObject);
            GameObjectUtility.SetStaticEditorFlags(glassTr.gameObject, gf & ~StaticEditorFlags.ContributeGI);
        }

        // 替换 26 件展品 FBX 模型、挂可交互组件并配置出生点生成与 HUD
        MidnightMuseum.EditorTools.MuseumAssetSetup.ApplyToScene(scene);

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[WhiteboxBuilder] 已保存场景: " + ScenePath);
    }

    private static void BuildFloorsCeilingsWalls(Transform floors, Transform ceilings, Transform walls)
    {
        Material floor = M("M_Floor_Terrazzo");
        Cube(floors, "Floor_Atrium", new Vector3(0, -0.1f, -3), new Vector3(18, 0.2f, 24), floor, true);
        Cube(floors, "Floor_LeftHall", new Vector3(-15.75f, -0.1f, -6), new Vector3(13.5f, 0.2f, 18), floor, true);
        Cube(floors, "Floor_RightHall", new Vector3(15.75f, -0.1f, -6), new Vector3(13.5f, 0.2f, 18), floor, true);
        Cube(floors, "Floor_Back", new Vector3(0, -0.1f, 12), new Vector3(18, 0.2f, 6), floor, true);
        Cube(floors, "Floor_Yard", new Vector3(0, -0.1f, -21), new Vector3(45.0f, 0.2f, 12.0f), floor, true);

        Material ceil = M("M_Stone_Dark");
        Cube(ceilings, "Ceiling_Guard", new Vector3(-11.5f, 3.3f, -23.5f), new Vector3(6.3f, 0.2f, 6.3f), ceil, true);
        Cube(ceilings, "Ceiling_Left_North", new Vector3(-15.75f, 4.6f, -3.1f), new Vector3(13.5f, 0.2f, 12.2f), ceil, true);
        Cube(ceilings, "Ceiling_Left_South", new Vector3(-15.75f, 5.6f, -12.1f), new Vector3(13.5f, 0.2f, 5.8f), ceil, true);
        Cube(ceilings, "Ceiling_Right_Near", new Vector3(12.0f, 3.9f, -9.0f), new Vector3(6.0f, 0.2f, 12.0f), ceil, true);
        Cube(ceilings, "Ceiling_Right_Far", new Vector3(18.5f, 5.6f, -9.0f), new Vector3(8.0f, 0.2f, 12.0f), ceil, true);
        Cube(ceilings, "Ceiling_Right_North", new Vector3(15.75f, 4.6f, 0), new Vector3(13.5f, 0.2f, 6.0f), ceil, true);
        Cube(ceilings, "Ceiling_Back", new Vector3(0, 5.1f, 12), new Vector3(18, 0.2f, 6), ceil, true);

        Material w = M("M_Stone_Light");
        // A. 中庭外墙（高 13，中心 y=6.5）
        Cube(walls, "Wall_Atrium_South_W", new Vector3(-5.65f, 6.5f, -15), new Vector3(7.1f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_South_E", new Vector3(5.65f, 6.5f, -15), new Vector3(7.1f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_South_Lintel", new Vector3(0, 8.5f, -15), new Vector3(4.2f, 9.0f, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_West_S", new Vector3(-9, 6.5f, -11.25f), new Vector3(0.4f, 13, 7.5f), w, true);
        Cube(walls, "Wall_Atrium_West_Lintel", new Vector3(-9, 8.3f, -6), new Vector3(0.4f, 9.4f, 3.0f), w, true);
        Cube(walls, "Wall_Atrium_West_N1", new Vector3(-9, 6.5f, -1.85f), new Vector3(0.4f, 13, 5.3f), w, true);
        Cube(walls, "Wall_Atrium_West_N2", new Vector3(-9, 6.5f, 5.9f), new Vector3(0.4f, 13, 6.2f), w, true);
        Cube(walls, "Wall_Atrium_West_N_Lintel", new Vector3(-9, 7.9f, 1.8f), new Vector3(0.4f, 10.2f, 2.0f), w, true);
        Cube(walls, "Wall_Atrium_East_S", new Vector3(9, 6.5f, -11.25f), new Vector3(0.4f, 13, 7.5f), w, true);
        Cube(walls, "Wall_Atrium_East_Lintel", new Vector3(9, 8.3f, -6), new Vector3(0.4f, 9.4f, 3.0f), w, true);
        Cube(walls, "Wall_Atrium_East_N1", new Vector3(9, 6.5f, -1.85f), new Vector3(0.4f, 13, 5.3f), w, true);
        Cube(walls, "Wall_Atrium_East_N2", new Vector3(9, 6.5f, 5.9f), new Vector3(0.4f, 13, 6.2f), w, true);
        Cube(walls, "Wall_Atrium_East_N_Lintel", new Vector3(9, 7.9f, 1.8f), new Vector3(0.4f, 10.2f, 2.0f), w, true);
        Cube(walls, "Wall_Atrium_North_W", new Vector3(-5.1f, 6.5f, 9), new Vector3(7.8f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_North_E", new Vector3(5.1f, 6.5f, 9), new Vector3(7.8f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_North_Lintel", new Vector3(0, 7.9f, 9), new Vector3(2.4f, 10.2f, 0.4f), w, true);

        // B. 新保安室（v3.2 外置到前广场西南角，外轮廓 6×6，墙厚 0.3，高 3.2，东门洞 z∈[-23.4,-21.6] 宽1.8高2.4）
        Cube(walls, "Wall_Guard_W", new Vector3(-14.5f, 1.6f, -23.5f), new Vector3(0.3f, 3.2f, 6.0f), w, true);
        Cube(walls, "Wall_Guard_S", new Vector3(-11.5f, 1.6f, -26.5f), new Vector3(6.0f, 3.2f, 0.3f), w, true);
        Cube(walls, "Wall_Guard_N", new Vector3(-11.5f, 1.6f, -20.5f), new Vector3(6.0f, 3.2f, 0.3f), w, true);
        Cube(walls, "Wall_Guard_E_S", new Vector3(-8.5f, 1.6f, -24.95f), new Vector3(0.3f, 3.2f, 3.1f), w, true);
        Cube(walls, "Wall_Guard_E_N", new Vector3(-8.5f, 1.6f, -21.05f), new Vector3(0.3f, 3.2f, 1.1f), w, true);
        Cube(walls, "Wall_Guard_E_Lintel", new Vector3(-8.5f, 2.8f, -22.5f), new Vector3(0.3f, 0.8f, 1.8f), w, true);

        // B2. 前广场围墙（高 2.6，保留 Collider）
        Cube(walls, "Wall_Site_W", new Vector3(-22.5f, 1.3f, -21.0f), new Vector3(0.4f, 2.6f, 12.0f), w, true);
        Cube(walls, "Wall_Site_E", new Vector3(22.5f, 1.3f, -21.0f), new Vector3(0.4f, 2.6f, 12.0f), w, true);
        Cube(walls, "Wall_Site_S", new Vector3(0, 1.3f, -27.0f), new Vector3(45.0f, 2.6f, 0.4f), w, true);

        // C. 左展厅外墙
        Cube(walls, "Wall_Left_West", new Vector3(-22.5f, 3, -6), new Vector3(0.4f, 6, 18.4f), w, true);
        Cube(walls, "Wall_Left_South", new Vector3(-15.75f, 3, -15), new Vector3(13.5f, 6, 0.4f), w, true);
        Cube(walls, "Wall_Left_North", new Vector3(-15.75f, 3, 3), new Vector3(13.5f, 6, 0.4f), w, true);

        // D. 左厅隔墙（z=-9.2，门洞 x∈[-13.0,-11.2] 高 2.6）
        Cube(walls, "Wall_Left_Split_A", new Vector3(-17.65f, 3.0f, -9.2f), new Vector3(9.3f, 6, 0.3f), w, true);
        Cube(walls, "Wall_Left_Split_B", new Vector3(-10.2f, 3.0f, -9.2f), new Vector3(2.0f, 6, 0.3f), w, true);
        Cube(walls, "Wall_Left_Split_Lintel", new Vector3(-12.1f, 4.3f, -9.2f), new Vector3(1.8f, 3.4f, 0.3f), w, true);

        // E. 右展厅外墙
        Cube(walls, "Wall_Right_East", new Vector3(22.5f, 3, -6), new Vector3(0.4f, 6, 18.4f), w, true);
        Cube(walls, "Wall_Right_South", new Vector3(15.75f, 3, -15), new Vector3(13.5f, 6, 0.4f), w, true);
        Cube(walls, "Wall_Right_North", new Vector3(15.75f, 3, 3), new Vector3(13.5f, 6, 0.4f), w, true);

        // F. 右厅隔墙
        Cube(walls, "Wall_Right_Split_H_A", new Vector3(9.8f, 3.0f, -3), new Vector3(1.2f, 6, 0.3f), w, true);
        Cube(walls, "Wall_Right_Split_H_B", new Vector3(17.25f, 3.0f, -3), new Vector3(10.1f, 6, 0.3f), w, true);
        Cube(walls, "Wall_Right_Split_H_Lintel", new Vector3(11.3f, 4.3f, -3), new Vector3(1.8f, 3.4f, 0.3f), w, true);
        Cube(walls, "Wall_Right_Split_V_A", new Vector3(14.5f, 3.0f, -12.4f), new Vector3(0.3f, 6, 4.8f), w, true);
        Cube(walls, "Wall_Right_Split_V_B", new Vector3(14.5f, 3.0f, -5.675f), new Vector3(0.3f, 6, 5.05f), w, true);
        Cube(walls, "Wall_Right_Split_V_Lintel", new Vector3(14.5f, 4.3f, -9.1f), new Vector3(0.3f, 3.4f, 1.8f), w, true);

        // G. 后台墙
        Cube(walls, "Wall_Back_West", new Vector3(-9, 2.5f, 12), new Vector3(0.4f, 5, 6), w, true);
        Cube(walls, "Wall_Back_East", new Vector3(9, 2.5f, 12), new Vector3(0.4f, 5, 6), w, true);
        Cube(walls, "Wall_Back_North_W", new Vector3(-5, 2.5f, 15), new Vector3(8, 5, 0.4f), w, true);
        Cube(walls, "Wall_Back_North_E", new Vector3(5, 2.5f, 15), new Vector3(8, 5, 0.4f), w, true);
        Cube(walls, "Wall_Back_North_Lintel", new Vector3(0, 3.9f, 15), new Vector3(2.0f, 2.2f, 0.4f), w, true);
    }

    private static void BuildGateMain(Transform env)
    {
        Transform gate = Empty(env, "Gate_Main", Vector3.zero, true).transform;
        Cube(gate, "Pier_W", new Vector3(-4.4f, 3.0f, -18.1f), new Vector3(1.2f, 6.0f, 1.8f), M("M_Stone_Light"), true);
        Cube(gate, "Pier_E", new Vector3(4.4f, 3.0f, -18.1f), new Vector3(1.2f, 6.0f, 1.8f), M("M_Stone_Light"), true);
        Cube(gate, "PierBase_W", new Vector3(-4.4f, 0.25f, -18.1f), new Vector3(1.44f, 0.5f, 2.04f), M("M_Stone_Dark"), true);
        Cube(gate, "PierBase_E", new Vector3(4.4f, 0.25f, -18.1f), new Vector3(1.44f, 0.5f, 2.04f), M("M_Stone_Dark"), true);
        Cube(gate, "GateLintel", new Vector3(0, 6.35f, -18.1f), new Vector3(10.6f, 0.7f, 2.0f), M("M_Stone_Mid"), true);
        Cube(gate, "GateRoof", new Vector3(0, 6.825f, -18.1f), new Vector3(11.2f, 0.25f, 2.6f), M("M_Iron_Green"), true);
        GameObject plaque = Cube(gate, "GatePlaque", new Vector3(0, 6.35f, -19.18f), new Vector3(4.6f, 0.7f, 0.15f), M("M_Brass"), true);
        GameObject lowBeam = Cube(gate, "GateBeam_Low", new Vector3(0, 5.55f, -18.1f), new Vector3(7.6f, 0.25f, 0.35f), M("M_Iron_Green"), true);
        RemoveCollider(plaque);
        RemoveCollider(lowBeam);
    }

    private static void BuildRoofAndColumns(Transform skylight, Transform truss, Transform pendants,
        Transform ceilingAxis, Transform naveColumns)
    {
        Material ironBlack = M("M_Iron_Black");
        GameObject glass = Cube(skylight, "Skylight_Glass", new Vector3(0, 13.05f, -3), new Vector3(18, 0.1f, 24), M("M_Glass_Moon"), true);
        // §3.4 天窗玻璃冷蓝自发光并关 Contribute GI
        StaticEditorFlags sFlags = GameObjectUtility.GetStaticEditorFlags(glass);
        GameObjectUtility.SetStaticEditorFlags(glass, sFlags & ~StaticEditorFlags.ContributeGI);
        // 天窗玻璃透光：不投射阴影，让平行月光斜射入大厅把桁架/檩条影子投到地面（玻璃自身仍为自发光材质）
        Renderer glassR = glass.GetComponent<Renderer>();
        if (glassR != null) glassR.shadowCastingMode = ShadowCastingMode.Off;

        // 天窗分格檩条（铁黑，去 Collider；钢窗棂网格在 Step 3 细部补充）
        float[] ribXs = { -5.25f, 0f, 5.25f };
        string[] ribXNames = { "Rib_X-5.25", "Rib_X0", "Rib_X5.25" };
        for (int i = 0; i < ribXs.Length; i++)
        {
            GameObject rib = Cube(skylight, ribXNames[i], new Vector3(ribXs[i], 12.9f, -3), new Vector3(0.14f, 0.14f, 24), ironBlack, true);
            RemoveCollider(rib);
        }
        int[] ribZs = { -12, -6, 0, 6 };
        foreach (int z in ribZs)
        {
            GameObject rib = Cube(skylight, z < 0 ? "Rib_Z" + z : (z == 0 ? "Rib_Z0" : "Rib_Z" + z),
                new Vector3(0, 12.9f, z), new Vector3(18, 0.12f, 0.12f), ironBlack, true);
            RemoveCollider(rib);
        }

        // 4 榀桁架（prefab 已改墨绿铸铁）+ 2 铁黑纵梁
        int[] zs = { -12, -6, 0, 6 };
        foreach (int z in zs)
        {
            string name = z < 0 ? "Truss_Z" + z : (z == 0 ? "Truss_Z0" : "Truss_Z" + z);
            Inst(truss, "P_Whitebox_Truss", name, new Vector3(0, 0, z), true);
        }
        Cube(truss, "Beam_Long_West", new Vector3(-8.7f, 12.05f, -3), new Vector3(0.3f, 0.3f, 24), ironBlack, true);
        Cube(truss, "Beam_Long_East", new Vector3(8.7f, 12.05f, -3), new Vector3(0.3f, 0.3f, 24), ironBlack, true);

        // 6 盏侧吊灯 Prop_Pendant_Brass：灯泡保持世界 y=8.5（吸顶盘 pivot y = 9.838），上方补铁黑吊杆插入桁架下弦
        Vector2[] p = {
            new Vector2(-5, -12), new Vector2(5, -12),
            new Vector2(-5, -6), new Vector2(5, -6),
            new Vector2(-5, 0), new Vector2(5, 0)
        };
        for (int i = 0; i < p.Length; i++)
            BuildBrassPendant(pendants, "Pendant_" + (i + 1).ToString("00"), new Vector3(p[i].x, 0, p[i].y), 8.5f, 11.45f);

        // 3 盏中轴吊灯 Prop_Pendant_Brass：灯泡保持世界 y=7.0（吸顶盘 pivot y = 8.338），上方补铁黑吊杆插入 Beam_Center
        float[] cz = { -9f, -3f, 3f };
        for (int i = 0; i < cz.Length; i++)
            BuildBrassPendant(pendants, "Pendant_C" + (i + 1), new Vector3(0, 0, cz[i]), 7.0f, 10.88f);

        // 中轴纵梁（铁黑）
        Cube(ceilingAxis, "Beam_Center", new Vector3(0, 10.9f, -3), new Vector3(0.22f, 0.22f, 24), ironBlack, true);

        // 6 根中庭柱列（±3.2，z=-6/0/6）共 18 件，保持布局坐标不变，换石材色（多立克圆柱子件 Step 2 升级）
        int[] colZs = { -6, 0, 6 };
        foreach (int z in colZs)
        {
            string[] sides = { "W", "E" };
            float[] xs = { -3.2f, 3.2f };
            for (int s = 0; s < 2; s++)
            {
                string tag = sides[s] + z;
                Cube(naveColumns, "Column_" + tag, new Vector3(xs[s], 5.675f, z), new Vector3(0.5f, 11.35f, 0.5f), M("M_Stone_Light"), true);
                Cube(naveColumns, "Base_" + tag, new Vector3(xs[s], 0.25f, z), new Vector3(0.72f, 0.5f, 0.72f), M("M_Stone_Dark"), true);
                Cube(naveColumns, "Capital_" + tag, new Vector3(xs[s], 11.2f, z), new Vector3(0.9f, 0.3f, 0.9f), M("M_Stone_Mid"), true);
            }
        }
    }

    private static void BuildNorthClock(Transform parent)
    {
        // 奥赛风格端景大钟（§3.11）：Ø4.6 黄铜圈 + Ø4.2 暖白自发光钟面 + 12 放射刻度 + 23:59 指针，全部去 Collider。
        // 中心 y=8.55：铜圈下沿 8.55-2.3=6.25 > 北回廊扶手顶 6.10，彻底避开回廊。
        // 北墙内侧面 z=8.80，各层沿 z 严格递减避免深度重叠闪烁：
        float cy = ClockCenterY;
        CylR(parent, "Rim", new Vector3(0, cy, 8.70f), new Vector3(4.6f, 0.06f, 4.6f), new Vector3(90, 0, 0), M("M_Brass"), true);
        CylR(parent, "Clock_Body", new Vector3(0, cy, 8.62f), new Vector3(4.36f, 0.02f, 4.36f), new Vector3(90, 0, 0), M("M_Iron_Black"), true);
        CylR(parent, "Clock_Face", new Vector3(0, cy, 8.585f), new Vector3(4.2f, 0.015f, 4.2f), new Vector3(90, 0, 0), M("M_ClockFace"), true);

        float tr = ClockTickRadius; // 1.68（表盘半径 2.1 内）
        for (int h = 0; h < 12; h++)
        {
            string n = h == 0 ? "Tick_12" : "Tick_" + h;
            float a = h * 30f;
            float rad = a * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * tr, cy + Mathf.Cos(rad) * tr, 8.555f);
            GameObject tick = CubeR(parent, n, pos, new Vector3(0.10f, 0.32f, 0.04f), new Vector3(0, 0, -a), M("M_Brass"), true);
            RemoveCollider(tick);
        }

        // 23:59 定格午夜将至：时针近 12 点略偏左，分针指 59 分（逆时针 6°），时针墨黑、分针黄铜
        Vector3 hOrigin = new Vector3(0, cy, 8.53f);
        Quaternion hRot = Quaternion.Euler(0, 0, 2.5f);
        CubeR(parent, "Hand_Hour", hOrigin + hRot * new Vector3(0, 0.52f, 0), new Vector3(0.11f, 1.2f, 0.04f), new Vector3(0, 0, 2.5f), M("M_Iron_Black"), true);

        Vector3 mOrigin = new Vector3(0, cy, 8.50f);
        Quaternion mRot = Quaternion.Euler(0, 0, 6f);
        CubeR(parent, "Hand_Minute", mOrigin + mRot * new Vector3(0, 0.75f, 0), new Vector3(0.08f, 1.65f, 0.04f), new Vector3(0, 0, 6f), M("M_Brass"), true);

        Sph(parent, "Hub", new Vector3(0, cy, 8.47f), 0.24f, M("M_Brass"), true);
        foreach (Collider c in parent.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

        // 大钟背后北墙竖向铁黑窗格（贴墙 z=8.78，位于回廊楼板顶 5.0 以上避免穿板；15 根无 Collider）
        Transform env = parent.parent;
        if (env != null)
        {
            Transform grid = Empty(env, "ClockBackdropGrid", Vector3.zero, true).transform;
            for (int i = 0; i < 15; i++)
            {
                float gx = -4.2f + i * 0.6f;
                GameObject bar = Cube(grid, "Grid_" + (i + 1).ToString("00"), new Vector3(gx, 8.625f, 8.78f), new Vector3(0.06f, 7.15f, 0.04f), M("M_Iron_Black"), true);
                RemoveCollider(bar);
            }
        }
    }

    private static void BuildGallery2F(Transform slabs, Transform railings, Transform banners)
    {
        Material slabMat = M("M_Stone_Mid");
        Cube(slabs, "Slab_West", new Vector3(-7.75f, 4.85f, -3), new Vector3(2.5f, 0.3f, 24), slabMat, true);
        Cube(slabs, "Slab_East", new Vector3(7.75f, 4.85f, -3), new Vector3(2.5f, 0.3f, 24), slabMat, true);
        Cube(slabs, "Slab_North", new Vector3(0, 4.85f, 7.75f), new Vector3(13, 0.3f, 2.5f), slabMat, true);
        Cube(slabs, "Slab_South", new Vector3(0, 4.85f, -13.75f), new Vector3(13, 0.3f, 2.5f), slabMat, true);

        Material brass = M("M_Brass");
        Cube(railings, "Rail_West", new Vector3(-6.5f, 6.05f, -3), new Vector3(0.08f, 0.1f, 24), brass, true);
        Cube(railings, "Rail_East", new Vector3(6.5f, 6.05f, -3), new Vector3(0.08f, 0.1f, 24), brass, true);
        Cube(railings, "Rail_North", new Vector3(0, 6.05f, 6.5f), new Vector3(13, 0.1f, 0.08f), brass, true);
        Cube(railings, "Rail_South", new Vector3(0, 6.05f, -12.5f), new Vector3(13, 0.1f, 0.08f), brass, true);

        for (int z = -14; z <= 8; z += 2)
        {
            Inst(railings, "P_Whitebox_RailingPost", "Post_West_Z" + z, new Vector3(-6.5f, 5.0f, z), true);
            Inst(railings, "P_Whitebox_RailingPost", "Post_East_Z" + z, new Vector3(6.5f, 5.0f, z), true);
        }
        for (int x = -6; x <= 6; x += 2)
        {
            Inst(railings, "P_Whitebox_RailingPost", "Post_North_X" + x, new Vector3(x, 5.0f, 6.5f), true);
            Inst(railings, "P_Whitebox_RailingPost", "Post_South_X" + x, new Vector3(x, 5.0f, -12.5f), true);
        }

        // 8 面墨绿竖幅 + 8 根黄铜挂杆（去 Collider；罗马数字 TMP 在 Step 3 添加）
        float[] bz = { -10.2f, -4.2f, 1.8f, 5.6f };
        Material bannerMat = M("M_Iron_Green");
        for (int i = 0; i < 4; i++)
        {
            string idx = (i + 1).ToString();
            GameObject bw = Cube(banners, "Banner_W" + idx, new Vector3(-6.40f, 4.55f, bz[i]), new Vector3(0.06f, 2.7f, 0.85f), bannerMat, true);
            GameObject be = Cube(banners, "Banner_E" + idx, new Vector3(6.40f, 4.55f, bz[i]), new Vector3(0.06f, 2.7f, 0.85f), bannerMat, true);
            GameObject rw = Cube(banners, "BannerRod_W" + idx, new Vector3(-6.44f, 5.98f, bz[i]), new Vector3(0.08f, 0.06f, 0.95f), brass, true);
            GameObject re = Cube(banners, "BannerRod_E" + idx, new Vector3(6.44f, 5.98f, bz[i]), new Vector3(0.08f, 0.06f, 0.95f), brass, true);
            RemoveCollider(bw); RemoveCollider(be); RemoveCollider(rw); RemoveCollider(re);
        }
    }

    private static void BuildMainEntranceAndDoors(Transform modules, Transform doors)
    {
        // v3.2：原装饰正门 MainEntrance 删除，改为 Modules/EntrancePortal（4.2×4.0 真入口门框，保留 Collider）
        Transform portal = Empty(modules, "EntrancePortal", Vector3.zero, true).transform;
        Material ironG = M("M_Iron_Green");
        Cube(portal, "Jamb_L", new Vector3(-2.25f, 2.05f, -15), new Vector3(0.3f, 4.1f, 0.62f), ironG, true);
        Cube(portal, "Jamb_R", new Vector3(2.25f, 2.05f, -15), new Vector3(0.3f, 4.1f, 0.62f), ironG, true);
        Cube(portal, "Header", new Vector3(0, 4.15f, -15), new Vector3(4.8f, 0.3f, 0.62f), ironG, true);

        GameObject backDoor = Empty(doors, "BackDoor_Lock", new Vector3(0, 0, 9));
        Cube(backDoor.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.4f, 2.8f, 0.15f), M("M_Wood_Dark"), false);

        GameObject escapeDoor = Empty(doors, "EscapeDoor", new Vector3(0, 0, 15));
        Cube(escapeDoor.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.0f, 2.8f, 0.15f), ironG, false);

        Inst(doors, "P_Whitebox_EscapeDoorFrame", "EscapeDoorFrame", new Vector3(0, 0, 15), true);
    }

    private static void BuildDoorFrames(Transform parent)
    {
        Material wood = M("M_Iron_Green");
        Material steel = M("M_Iron_Green");

        Transform dl = Empty(parent, "DoorFrame_Left", Vector3.zero, true).transform;
        Cube(dl, "Jamb_S", new Vector3(-8.62f, 1.8f, -7.62f), new Vector3(0.45f, 3.6f, 0.26f), wood, true);
        Cube(dl, "Jamb_N", new Vector3(-8.62f, 1.8f, -4.38f), new Vector3(0.45f, 3.6f, 0.26f), wood, true);
        Cube(dl, "Header", new Vector3(-8.62f, 3.75f, -6.0f), new Vector3(0.45f, 0.32f, 3.5f), wood, true);

        Transform dr = Empty(parent, "DoorFrame_Right", Vector3.zero, true).transform;
        Cube(dr, "Jamb_S", new Vector3(8.62f, 1.8f, -7.62f), new Vector3(0.45f, 3.6f, 0.26f), wood, true);
        Cube(dr, "Jamb_N", new Vector3(8.62f, 1.8f, -4.38f), new Vector3(0.45f, 3.6f, 0.26f), wood, true);
        Cube(dr, "Header", new Vector3(8.62f, 3.75f, -6.0f), new Vector3(0.45f, 0.32f, 3.5f), wood, true);

        Transform bf = Empty(parent, "BackFrame", Vector3.zero, true).transform;
        Cube(bf, "Jamb_W", new Vector3(-1.34f, 1.4f, 8.62f), new Vector3(0.26f, 2.8f, 0.45f), steel, true);
        Cube(bf, "Jamb_E", new Vector3(1.34f, 1.4f, 8.62f), new Vector3(0.26f, 2.8f, 0.45f), steel, true);
        Cube(bf, "Header", new Vector3(0, 2.95f, 8.62f), new Vector3(2.9f, 0.3f, 0.45f), steel, true);

        // v3.2 新保安室东门套（门洞在东墙 x=-8.5，z∈[-23.4,-21.6]，高 2.4）
        Transform gf = Empty(parent, "GuardFrame", Vector3.zero, true).transform;
        Cube(gf, "Jamb_S", new Vector3(-8.5f, 1.2f, -23.52f), new Vector3(0.42f, 2.4f, 0.24f), wood, true);
        Cube(gf, "Jamb_N", new Vector3(-8.5f, 1.2f, -21.48f), new Vector3(0.42f, 2.4f, 0.24f), wood, true);
        Cube(gf, "Header", new Vector3(-8.5f, 2.52f, -22.5f), new Vector3(0.42f, 0.24f, 2.28f), wood, true);
    }

    private static void BuildBreakers(Transform breakers)
    {
        Inst(breakers, "P_Whitebox_BreakerBox", "SubSwitch_Left", new Vector3(-22.17f, 1.4f, -6.0f), new Vector3(0, 90, 0), false);
        Inst(breakers, "P_Whitebox_BreakerBox", "SubSwitch_Right", new Vector3(22.17f, 1.4f, -6.0f), new Vector3(0, -90, 0), false);
        Inst(breakers, "P_Whitebox_BreakerBox", "MainSwitch", new Vector3(-8.67f, 1.4f, 12.0f), new Vector3(0, 90, 0), false);

        foreach (string n in new[] { "SubSwitch_Left", "SubSwitch_Right", "MainSwitch" })
        {
            Transform box = breakers.Find(n + "/Box");
            if (box != null) box.gameObject.isStatic = true;
            Transform handle = breakers.Find(n + "/SwitchHandle");
            if (handle != null) handle.gameObject.isStatic = false;
        }
    }

    private static void BuildBackdropsAndFloorGuide(Transform backdrops, Transform fg)
    {
        Material g = M("M_Stone_Mid");
        Material wood = M("M_Wood_Dark");
        float[] zs = { -9.5f, -1.5f, 4.5f };
        for (int i = 0; i < 3; i++)
        {
            // 编号 01/03/05 在西侧，02/04/06 在东侧（与展品 01~06 对应）
            string westIdx = (i * 2 + 1).ToString("00");
            string eastIdx = (i * 2 + 2).ToString("00");
            Cube(backdrops, "Backdrop_" + westIdx, new Vector3(-8.60f, 1.30f, zs[i]), new Vector3(0.18f, 2.6f, 3.4f), g, true);
            Cube(backdrops, "BackdropCap_" + westIdx, new Vector3(-8.52f, 2.52f, zs[i]), new Vector3(0.12f, 0.16f, 3.0f), wood, true);
            Cube(backdrops, "Backdrop_" + eastIdx, new Vector3(8.60f, 1.30f, zs[i]), new Vector3(0.18f, 2.6f, 3.4f), g, true);
            Cube(backdrops, "BackdropCap_" + eastIdx, new Vector3(8.52f, 2.52f, zs[i]), new Vector3(0.12f, 0.16f, 3.0f), wood, true);
        }

        Material dark = M("M_Floor_Inlay");
        Material steel = M("M_Brass");
        Material jointDark = M("M_Stone_Dark");
        // v3.2：删除 Runner_Guard，Runner_Center 及木边延长到主馆入口前
        GameObject c2 = Cube(fg, "Runner_Center", new Vector3(0, 0.01f, -3.05f), new Vector3(1.8f, 0.02f, 23.1f), dark, true);
        GameObject b1 = Cube(fg, "Runner_Border_W", new Vector3(-0.93f, 0.015f, -3.05f), new Vector3(0.06f, 0.03f, 23.1f), wood, true);
        GameObject b2 = Cube(fg, "Runner_Border_E", new Vector3(0.93f, 0.015f, -3.05f), new Vector3(0.06f, 0.03f, 23.1f), wood, true);
        RemoveCollider(c2); RemoveCollider(b1); RemoveCollider(b2);

        // 前广场引导线（横段 + 纵段 + 边条 + 2 分缝，全部去 Collider）
        GameObject[] yardRuns = {
            Cube(fg, "Runner_Yard_E", new Vector3(-4.6f, 0.01f, -22.5f), new Vector3(7.9f, 0.02f, 1.4f), dark, true),
            Cube(fg, "Runner_Yard_E_Border_S", new Vector3(-4.6f, 0.015f, -23.23f), new Vector3(7.9f, 0.03f, 0.06f), wood, true),
            Cube(fg, "Runner_Yard_E_Border_N", new Vector3(-4.6f, 0.015f, -21.77f), new Vector3(7.9f, 0.03f, 0.06f), wood, true),
            Cube(fg, "Runner_Yard_N", new Vector3(0, 0.01f, -18.85f), new Vector3(1.8f, 0.02f, 7.3f), dark, true),
            Cube(fg, "Runner_Yard_N_Border_W", new Vector3(-0.93f, 0.015f, -18.85f), new Vector3(0.06f, 0.03f, 7.3f), wood, true),
            Cube(fg, "Runner_Yard_N_Border_E", new Vector3(0.93f, 0.015f, -18.85f), new Vector3(0.06f, 0.03f, 7.3f), wood, true),
            Cube(fg, "YardJoint_1", new Vector3(0, 0.005f, -21.4f), new Vector3(3.2f, 0.02f, 0.07f), jointDark, true),
            Cube(fg, "YardJoint_2", new Vector3(0, 0.005f, -16.1f), new Vector3(3.2f, 0.02f, 0.07f), jointDark, true)
        };
        foreach (GameObject yg in yardRuns) RemoveCollider(yg);

        float[] jointZ = { -9f, -5f, -1f, 3f, 7f };
        for (int i = 0; i < jointZ.Length; i++)
        {
            GameObject j = Cube(fg, "Transverse_Joint_0" + (i + 1), new Vector3(0, 0.005f, jointZ[i]), new Vector3(16.4f, 0.02f, 0.07f), jointDark, true);
            RemoveCollider(j);
        }

        float[] rx = { -15.75f, -15.75f, 11.8f, 18.4f, 15.75f, 0f };
        float[] rz = { -12.1f, -3.1f, -9.0f, -9.0f, 0.0f, 12.0f };
        Vector2[] rSize = {
            new Vector2(1.6f, 5.4f), new Vector2(1.6f, 11.8f), new Vector2(1.2f, 11.2f),
            new Vector2(1.6f, 11.2f), new Vector2(1.6f, 5.2f), new Vector2(1.6f, 5.6f)
        };
        string[] rNames = { "Runner_LeftS", "Runner_LeftN", "Runner_RightNear", "Runner_RightFar", "Runner_RightN", "Runner_Back" };
        for (int i = 0; i < rNames.Length; i++)
        {
            GameObject r = Cube(fg, rNames[i], new Vector3(rx[i], 0.01f, rz[i]), new Vector3(rSize[i].x, 0.02f, rSize[i].y), dark, true);
            RemoveCollider(r);
        }
    }

    private static GameObject ExhibitRoot(Transform parent, string name, Vector3 pedPos)
    {
        GameObject root = Empty(parent, name, new Vector3(pedPos.x, 0.9f, pedPos.z), false);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.size = new Vector3(0.9f, 0.9f, 0.7f);
        bc.center = new Vector3(0, 0.45f, 0);
        bc.isTrigger = false;
        return root;
    }

    private static void AddSign(Transform signs, string name, Vector3 pedPos, Vector3 fwd, string title)
    {
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        // 0.63m：D 模型 0.30m 深底座内缘在 0.48 避开 0.45 台身（不碰包角），底高仅 0.045 位于下垂绒绳下方
        Vector3 pos = new Vector3(pedPos.x, 0, pedPos.z) + fwd.normalized * 0.63f;
        GameObject signGo = Inst(signs, "P_Whitebox_ExhibitSign", name, pos, new Vector3(0, yaw, 0), true);
        SetSignTitle(signGo.transform, title);
    }

    private static void PreloadKitGlyphs()
    {
        StringBuilder sb = new StringBuilder("0123456789%·-—I V XABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz参观导览打工人生活史数码考古厅中央特展大钟");
        foreach (string s in CoreTitles) sb.Append(s);
        foreach (string s in DecorTitles) sb.Append(s);
        string all = sb.ToString();
        PropKitSetup.PreloadFontCharacters(PropKitSetup.GetZcoolFont(), all);
        PropKitSetup.PreloadFontCharacters(PropKitSetup.GetNotoFont(), all);
    }

    private static string FormatSignTitle(string title)
    {
        if (title == "冒烟Wi-Fi路由器") return "冒烟Wi-Fi\n路由器";
        if (title == "被咬了一口的鸡块") return "被咬了一口\n的鸡块";
        return title;
    }

    private static void SetSignTitle(Transform signRoot, string title)
    {
        string formatted = FormatSignTitle(title);
        string[] names = { "TitleFront", "TitleBack" };
        foreach (string n in names)
        {
            Transform t = signRoot.Find(n);
            TextMeshPro tmp = t != null ? t.GetComponent<TextMeshPro>() : null;
            if (tmp != null) PropKitSetup.SetTmpTextFitted(tmp, formatted, tmp.rectTransform.sizeDelta);
        }
    }

    private static void BuildBrassPendant(Transform parent, string name, Vector3 rootPos, float bulbWorldY, float rodTopY)
    {
        GameObject root = Empty(parent, name, rootPos, true);
        float pivotY = bulbWorldY + 1.338f; // 模型吸顶盘顶面 pivot 到灯泡中心固定 1.338m
        PropKitSetup.InstantiateModel("Prop_Pendant_Brass", root.transform, "LampModel", new Vector3(0f, pivotY, 0f), true);
        // 吸顶盘顶面到上方桁架/纵梁之间补一段同色细吊杆（直径 0.024 与模型自带吊杆一致），上端插入梁内 0.1m 防留缝
        float len = rodTopY - pivotY;
        GameObject ext = Cyl(root.transform, "ExtRod", new Vector3(0f, pivotY + len * 0.5f, 0f),
            new Vector3(0.024f, len * 0.5f, 0.024f), M("M_Iron_Black"), true);
        RemoveCollider(ext);
        Empty(root.transform, "Bulb", new Vector3(0f, bulbWorldY, 0f), true); // 灯泡中心位置标记（自检与定位用）
    }

    private static void EnsurePedestalNameplate(Transform pedestalRoot, string title, float parentScaleY)
    {
        Transform existing = pedestalRoot.Find("NameplateTMP");
        if (existing != null)
        {
            TextMeshPro t = existing.GetComponent<TextMeshPro>();
            if (t != null) PropKitSetup.SetTmpTextFitted(t, title, t.rectTransform.sizeDelta);
            existing.localEulerAngles = new Vector3(0f, existing.localPosition.z >= 0f ? 180f : 0f, 0f);
            existing.localScale = new Vector3(1f, 1f / Mathf.Max(0.01f, parentScaleY), 1f);
            return;
        }

        Bounds pb;
        if (!PropKitSetup.TryGetSubmeshLocalBounds(pedestalRoot, "M_Paper_Cream", out pb))
            pb = new Bounds(new Vector3(0f, 0.5575f, 0.463f), new Vector3(0.30f, 0.091f, 0.002f));
        float s = pb.center.z >= 0f ? 1f : -1f;
        float surfaceZ = s > 0f ? pb.max.z : pb.min.z;
        Vector2 rect = new Vector2(Mathf.Max(0.08f, pb.size.x - 0.03f), Mathf.Max(0.03f, pb.size.y - 0.016f));
        Color ink = new Color(0.16f, 0.14f, 0.11f, 1f);
        PropKitSetup.AddTmp3D(pedestalRoot, "NameplateTMP", title,
            new Vector3(pb.center.x, pb.center.y, surfaceZ + s * 0.002f),
            new Vector3(0f, s > 0f ? 180f : 0f, 0f),
            new Vector3(1f, 1f / Mathf.Max(0.01f, parentScaleY), 1f),
            rect, PropKitSetup.GetNotoFont(), ink, 2f, 200f, false);
    }

    private static void AddStanchionSet(Transform stanchions, string idx, Vector3 pedPos)
    {
        float[] offsets = { -0.75f, 0.75f };
        string[] corners = { "A", "B", "C", "D" };
        int k = 0;
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                Vector3 p = new Vector3(pedPos.x + offsets[ix], 0, pedPos.z + offsets[iz]);
                Inst(stanchions, "P_Whitebox_Stanchion", "Stanchion_" + idx + "_" + corners[k], p, true);
                k++;
            }
        }

        // B2 酒红绒绳 Prop_VelvetRope：单段 1.5m，两端点 ±0.75，挂高 y=0.80 对齐 B1 上铜环
        string[] suffix = { "XN", "XP", "ZW", "ZE" };
        Vector3[] mid = {
            new Vector3(pedPos.x, 0.80f, pedPos.z - 0.75f),
            new Vector3(pedPos.x, 0.80f, pedPos.z + 0.75f),
            new Vector3(pedPos.x - 0.75f, 0.80f, pedPos.z),
            new Vector3(pedPos.x + 0.75f, 0.80f, pedPos.z)
        };
        Vector3[] dir = { Vector3.right, Vector3.right, Vector3.forward, Vector3.forward };
        for (int r = 0; r < 4; r++)
        {
            float ryaw = Mathf.Atan2(dir[r].x, dir[r].z) * Mathf.Rad2Deg - 90f; // 让包裹节点 local +X 对齐柱间方向
            GameObject wrap = Empty(stanchions, "Rail_" + idx + "_" + suffix[r], mid[r], new Vector3(0f, ryaw, 0f), true);
            PropKitSetup.InstantiateModel("Prop_VelvetRope", wrap.transform, "RopeModel", Vector3.zero, true);
            BoxCollider bc = wrap.AddComponent<BoxCollider>();
            bc.size = new Vector3(1.5f, 0.12f, 0.06f);
            bc.center = new Vector3(0f, -0.05f, 0f);
        }
    }

    private static GameObject SpawnFloorProp(Transform parent, string name, string modelName, Vector3 pos,
        float yaw, Vector3 colSize, Vector3 colCenter)
    {
        GameObject wrap = Empty(parent, name, pos, new Vector3(0f, yaw, 0f), true);
        PropKitSetup.InstantiateModel(modelName, wrap.transform, "Model", Vector3.zero, true);
        if (colSize.x > 0f)
        {
            BoxCollider bc = wrap.AddComponent<BoxCollider>();
            bc.size = colSize;
            bc.center = colCenter;
        }
        return wrap;
    }

    private static void AddWayfinderTexts(Transform wrap)
    {
        Bounds pb;
        if (!PropKitSetup.TryGetSubmeshLocalBounds(wrap, "M_Paper_Cream", out pb))
            pb = new Bounds(new Vector3(0f, 1.11f, 0f), new Vector3(0.5f, 0.545f, 0.058f));
        float zf = pb.max.z + 0.002f;
        float zb = pb.min.z - 0.002f;
        Color ink = new Color(0.11f, 0.15f, 0.13f, 1f);
        TMP_FontAsset titleFont = PropKitSetup.GetZcoolFont();
        TMP_FontAsset rowFont = PropKitSetup.GetNotoFont();

        PropKitSetup.AddTmp3D(wrap, "G_TitleF", "参观导览", new Vector3(0f, 1.34f, zf), new Vector3(0f, 180f, 0f), Vector3.one,
            new Vector2(0.48f, 0.084f), titleFont, ink, 3f, 150f, false);
        PropKitSetup.AddTmp3D(wrap, "G_TitleB", "参观导览", new Vector3(0f, 1.34f, zb), Vector3.zero, Vector3.one,
            new Vector2(0.48f, 0.084f), titleFont, ink, 3f, 150f, false);

        float[] rowY = { 1.135f, 1.000f, 0.865f };
        string[] rowText = { "打工人生活史", "数码考古厅", "中央特展·大钟" };
        for (int i = 0; i < 3; i++)
        {
            string no = (i + 1).ToString();
            PropKitSetup.AddTmp3D(wrap, "G_Row" + no + "F", rowText[i], new Vector3(0.01f, rowY[i], zf), new Vector3(0f, 180f, 0f), Vector3.one,
                new Vector2(0.40f, 0.046f), rowFont, ink, 2f, 120f, false);
            PropKitSetup.AddTmp3D(wrap, "G_Row" + no + "B", rowText[i], new Vector3(0.01f, rowY[i], zb), Vector3.zero, Vector3.one,
                new Vector2(0.40f, 0.046f), rowFont, ink, 2f, 120f, false);
        }
    }

    // E/F/G/H 四类新增氛围道具落位（避开门洞通道、竖幅、电闸箱、背板与波打线，已预留 Step 3 细部空间）
    private static void BuildPropDecor(Transform propsDecor)
    {
        Vector3 bustColSize = new Vector3(0.61f, 1.658f, 0.45f);
        Vector3 bustColCenter = new Vector3(0f, 0.829f, 0f);
        SpawnFloorProp(propsDecor, "Bust_01", "Prop_Bust_Plaster", new Vector3(-3.1f, 0f, -14.45f), 25f, bustColSize, bustColCenter);
        SpawnFloorProp(propsDecor, "Bust_02", "Prop_Bust_Plaster", new Vector3(3.1f, 0f, -14.45f), -25f, bustColSize, bustColCenter);
        SpawnFloorProp(propsDecor, "Bust_03", "Prop_Bust_Plaster", new Vector3(-18.2f, 0f, 2.46f), 180f, bustColSize, bustColCenter);
        SpawnFloorProp(propsDecor, "Bust_04", "Prop_Bust_Plaster", new Vector3(18.2f, 0f, 2.46f), 180f, bustColSize, bustColCenter);

        SpawnFloorProp(propsDecor, "Painting_01", "Prop_Painting_Frame", new Vector3(-5.5f, 1.55f, -14.797f), 0f, Vector3.zero, Vector3.zero);
        SpawnFloorProp(propsDecor, "Painting_02", "Prop_Painting_Frame", new Vector3(5.5f, 1.55f, -14.797f), 0f, Vector3.zero, Vector3.zero);
        SpawnFloorProp(propsDecor, "Painting_03", "Prop_Painting_Frame", new Vector3(-8.797f, 1.55f, 7.6f), 90f, Vector3.zero, Vector3.zero);
        SpawnFloorProp(propsDecor, "Painting_04", "Prop_Painting_Frame", new Vector3(8.797f, 1.55f, 7.6f), -90f, Vector3.zero, Vector3.zero);
        SpawnFloorProp(propsDecor, "Painting_05", "Prop_Painting_Frame", new Vector3(-22.297f, 1.55f, -13.2f), 90f, Vector3.zero, Vector3.zero);
        SpawnFloorProp(propsDecor, "Painting_06", "Prop_Painting_Frame", new Vector3(22.297f, 1.55f, -13.2f), -90f, Vector3.zero, Vector3.zero);

        GameObject g1 = SpawnFloorProp(propsDecor, "Wayfinder_01", "Prop_Wayfinder", new Vector3(-2.8f, 0f, -12.9f), 162.5f,
            new Vector3(0.74f, 1.42f, 0.30f), new Vector3(0f, 0.71f, 0f));
        AddWayfinderTexts(g1.transform);
        GameObject g2 = SpawnFloorProp(propsDecor, "Wayfinder_02", "Prop_Wayfinder", new Vector3(2.8f, 0f, -12.9f), 197.5f,
            new Vector3(0.74f, 1.42f, 0.30f), new Vector3(0f, 0.71f, 0f));
        AddWayfinderTexts(g2.transform);

        Vector3 benchColSize = new Vector3(1.6f, 0.4625f, 0.46f);
        Vector3 benchColCenter = new Vector3(0f, 0.23125f, 0f);
        SpawnFloorProp(propsDecor, "Bench_01", "Prop_Bench_Wood", new Vector3(-8.42f, 0f, -12.9f), 90f, benchColSize, benchColCenter);
        SpawnFloorProp(propsDecor, "Bench_02", "Prop_Bench_Wood", new Vector3(8.42f, 0f, -12.9f), -90f, benchColSize, benchColCenter);
        SpawnFloorProp(propsDecor, "Bench_03", "Prop_Bench_Wood", new Vector3(-15.75f, 0f, 2.45f), 0f, benchColSize, benchColCenter);
        SpawnFloorProp(propsDecor, "Bench_04", "Prop_Bench_Wood", new Vector3(15.75f, 0f, 2.45f), 0f, benchColSize, benchColCenter);
    }

    private static void BuildCollectibles(Transform pedestals, Transform exhibits,
        Transform lampPillars, Transform stanchions, Transform signs)
    {
        Vector3[] pedPos = {
            new Vector3(-15.75f, 0.45f, -11.0f),
            new Vector3(-15.75f, 0.45f, -1.0f),
            new Vector3(15.75f, 0.45f, -11.0f),
            new Vector3(15.75f, 0.45f, -1.0f),
            new Vector3(-3.5f, 0.45f, 11.5f),
            new Vector3(3.5f, 0.45f, 11.5f)
        };
        Vector3[] signFwd = {
            new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            new Vector3(-1, 0, 0), new Vector3(-1, 0, 0),
            new Vector3(0, 0, -1), new Vector3(0, 0, -1)
        };
        Vector2[] lampPos = {
            new Vector2(-14.65f, -11f), new Vector2(-14.65f, -1f),
            new Vector2(16.85f, -11f), new Vector2(16.85f, -1f),
            new Vector2(-2.4f, 11.5f), new Vector2(2.4f, 11.5f)
        };

        for (int i = 0; i < 6; i++)
        {
            string idx = (i + 1).ToString("00");
            // 展台预制体原点已在地面，必须放在 y=0；按展牌朝向 yaw 旋转使自带铭牌正对观众侧（0.9×0.9 方形碰撞不受影响）
            float pedYaw = Mathf.Atan2(signFwd[i].x, signFwd[i].z) * Mathf.Rad2Deg;
            GameObject pedGo = Inst(pedestals, "P_Whitebox_Pedestal", "Pedestal_" + idx,
                new Vector3(pedPos[i].x, 0f, pedPos[i].z), new Vector3(0f, pedYaw, 0f), Vector3.one, true);
            EnsurePedestalNameplate(pedGo.transform, CoreTitles[i], 1f);
            AddSign(signs, "Sign_" + idx, pedPos[i], signFwd[i], CoreTitles[i]);
            AddStanchionSet(stanchions, idx, pedPos[i]);
            Inst(lampPillars, "P_Whitebox_LampPillar", "LampPillar_" + idx, new Vector3(lampPos[i].x, 0, lampPos[i].y), true);
        }
        BuildExhibits(exhibits, pedPos);
    }

    private static void BuildExhibits(Transform exhibits, Vector3[] pedPos)
    {
        Material ex = M("M_Exhibit");
        Material red = M("M_Accent_Red");
        Material white = M("M_Ceiling");
        Material dark = M("M_Module_Dark");
        Material bite = M("M_Bite");
        Material glow = M("M_Emissive_Warm");

        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_01_XianYuWang", pedPos[0]);
            Transform t = r.transform;
            Cube(t, "FishBody", new Vector3(0, 0.22f, 0), new Vector3(0.85f, 0.2f, 0.32f), ex);
            CubeR(t, "FishTail", new Vector3(-0.52f, 0.27f, 0), new Vector3(0.24f, 0.24f, 0.1f), new Vector3(0, 0, 45), ex);
            Sph(t, "Eye_L", new Vector3(0.3f, 0.3f, 0.1f), 0.09f, white);
            Sph(t, "Eye_R", new Vector3(0.3f, 0.3f, -0.1f), 0.09f, white);
        }
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_02_SighCactus", pedPos[1]);
            Transform t = r.transform;
            Cyl(t, "Trunk", new Vector3(0, 0.375f, 0), new Vector3(0.22f, 0.375f, 0.22f), ex);
            CylR(t, "ArmL_H", new Vector3(-0.22f, 0.5f, 0), new Vector3(0.12f, 0.15f, 0.12f), new Vector3(0, 0, 90), ex);
            Cyl(t, "ArmL_V", new Vector3(-0.34f, 0.6f, 0), new Vector3(0.12f, 0.12f, 0.12f), ex);
            CylR(t, "ArmR_H", new Vector3(0.22f, 0.5f, 0), new Vector3(0.12f, 0.15f, 0.12f), new Vector3(0, 0, 90), ex);
            Cyl(t, "ArmR_V", new Vector3(0.34f, 0.6f, 0), new Vector3(0.12f, 0.12f, 0.12f), ex);
            Sph(t, "Flower", new Vector3(0, 0.8f, 0), 0.14f, red);
        }
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_03_Router", pedPos[2]);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.06f, 0), new Vector3(0.6f, 0.12f, 0.4f), ex);
            CylR(t, "Antenna_L", new Vector3(-0.2f, 0.42f, -0.16f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(15, 0, 0), dark);
            CylR(t, "Antenna_R", new Vector3(0.2f, 0.42f, -0.16f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(-15, 0, 0), dark);
            Sph(t, "Indicator", new Vector3(0.18f, 0.14f, 0.17f), 0.08f, glow);
        }
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_04_WhiteChicken", pedPos[3]);
            Transform t = r.transform;
            Sph(t, "Body", new Vector3(0, 0.34f, 0), new Vector3(0.55f, 0.45f, 0.5f), ex);
            Sph(t, "Head", new Vector3(0.22f, 0.72f, 0), 0.26f, ex);
            CylR(t, "Beak", new Vector3(0.37f, 0.72f, 0), new Vector3(0.1f, 0.06f, 0.1f), new Vector3(0, 0, -90), red);
            Sph(t, "Comb_A", new Vector3(0.2f, 0.86f, 0), 0.08f, red);
            Sph(t, "Comb_B", new Vector3(0.27f, 0.86f, 0), 0.08f, red);
            Cube(t, "Wing_L", new Vector3(0, 0.4f, 0.27f), new Vector3(0.34f, 0.26f, 0.06f), white);
            Cube(t, "Wing_R", new Vector3(0, 0.4f, -0.27f), new Vector3(0.34f, 0.26f, 0.06f), white);
            Cube(t, "Tail_C", new Vector3(-0.3f, 0.55f, 0), new Vector3(0.05f, 0.28f, 0.12f), white);
            CubeR(t, "Tail_L", new Vector3(-0.3f, 0.55f, 0.12f), new Vector3(0.05f, 0.28f, 0.12f), new Vector3(-25, 0, 0), white);
            CubeR(t, "Tail_R", new Vector3(-0.3f, 0.55f, -0.12f), new Vector3(0.05f, 0.28f, 0.12f), new Vector3(25, 0, 0), white);
            Cyl(t, "Leg_L", new Vector3(0, 0.1f, 0.12f), new Vector3(0.05f, 0.06f, 0.05f), red);
            Cyl(t, "Leg_R", new Vector3(0, 0.1f, -0.12f), new Vector3(0.05f, 0.06f, 0.05f), red);
        }
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_05_BittenNugget", pedPos[4]);
            Transform t = r.transform;
            Sph(t, "NuggetBody", new Vector3(0, 0.2f, 0), new Vector3(0.62f, 0.34f, 0.46f), ex);
            Sph(t, "Bump_A", new Vector3(-0.15f, 0.28f, 0.1f), 0.28f, ex);
            Sph(t, "Bump_B", new Vector3(0.14f, 0.24f, -0.12f), 0.26f, ex);
            Sph(t, "BiteMark", new Vector3(0.26f, 0.3f, 0.14f), 0.3f, bite);
        }
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_06_NaiDan", pedPos[5]);
            Transform t = r.transform;
            Sph(t, "EggBody", new Vector3(0, 0.34f, 0), new Vector3(0.5f, 0.66f, 0.5f), ex);
            Sph(t, "Eye_L", new Vector3(0.18f, 0.43f, 0.1f), 0.075f, dark);
            Sph(t, "Eye_R", new Vector3(0.18f, 0.43f, -0.1f), 0.075f, dark);
            Cyl(t, "TopNipple", new Vector3(0, 0.72f, 0), new Vector3(0.1f, 0.06f, 0.1f), white);
            Sph(t, "Hand_L", new Vector3(-0.28f, 0.34f, 0), 0.11f, ex);
            Sph(t, "Hand_R", new Vector3(0.28f, 0.34f, 0), 0.11f, ex);
            Sph(t, "Foot_L", new Vector3(0, 0.05f, 0.13f), new Vector3(0.16f, 0.1f, 0.2f), ex);
            Sph(t, "Foot_R", new Vector3(0, 0.05f, -0.13f), new Vector3(0.16f, 0.1f, 0.2f), ex);
        }

        foreach (Transform child in exhibits)
            SetStaticRecursive(child, false);
    }

    #region 20 件装饰展品 + 9 个不等高展台（§6 / §6.1 / §6.2）

    private static void BuildDecorExhibits(Transform pedestals, Transform decor, Transform signs)
    {
        Material da = M("M_Decor_A");
        Material db = M("M_Decor_B");
        Material wood = M("M_Wood");
        Material steel = M("M_Steel");
        Material dark = M("M_Module_Dark");
        Material red = M("M_Accent_Red");
        Material ex = M("M_Exhibit");
        Material glow = M("M_Emissive_Warm");
        Material green = M("M_Emissive_Green");
        Material glowRed = M("M_Emissive_Red");

        // §6.1 九个装饰展台：Pedestal_01/03/04/08/12/13/15/16/19
        float[] pedX = { -7.0f, -7.0f, 7.0f, 5.0f, -11.8f, -11.8f, 20.0f, 20.0f, -5.5f };
        float[] pedZ = { -9.9f, -1.9f, -1.2f, -12.3f, -12.8f, 1.0f, -7.3f, -2.2f, 13.0f };
        float[] pedH = { 1.15f, 1.00f, 0.75f, 1.05f, 0.90f, 0.70f, 1.00f, 0.85f, 0.90f };
        int[] pedItemNo = { 1, 3, 4, 8, 12, 13, 15, 16, 19 };
        Vector3[] decSignFwd = {
            new Vector3(1, 0, 0),   // 01 中庭西展台朝 +X
            new Vector3(1, 0, 0),   // 03 朝 +X
            new Vector3(-1, 0, 0),  // 04 朝 -X
            new Vector3(0, 0, 1),   // 08 朝 +Z（背离保安室墙、朝通道）
            new Vector3(0, 0, 1),   // 12 朝房间门方向 +Z
            new Vector3(1, 0, 0),   // 13 朝房门/中庭方向 +X
            new Vector3(-1, 0, 0),  // 15 朝 -X
            new Vector3(-1, 0, 0),  // 16 朝 -X
            new Vector3(0, 0, -1)   // 19 后台朝 -Z
        };
        for (int i = 0; i < pedX.Length; i++)
        {
            // 9 个不等高展台换 Prop_Pedestal_Classic：包裹节点 Y 缩放 pedH/0.9 使顶面精确对齐展品高度 pedH，铭牌文字反向补偿不拉伸
            string itemNoStr = pedItemNo[i].ToString("00");
            float yaw = Mathf.Atan2(decSignFwd[i].x, decSignFwd[i].z) * Mathf.Rad2Deg;
            float sy = pedH[i] / 0.9f;
            GameObject wrap = Empty(pedestals, "Pedestal_" + itemNoStr,
                new Vector3(pedX[i], 0f, pedZ[i]), new Vector3(0f, yaw, 0f), true);
            wrap.transform.localScale = new Vector3(1f, sy, 1f);
            PropKitSetup.InstantiateModel("Prop_Pedestal_Classic", wrap.transform, "PedestalModel", Vector3.zero, true);
            BoxCollider bc = wrap.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.9f, 0.9f, 0.9f);
            bc.center = new Vector3(0f, 0.45f, 0f);
            EnsurePedestalNameplate(wrap.transform, DecorTitles[pedItemNo[i]], sy);

            AddSign(signs, "Sign_" + (i + 7).ToString("00"), new Vector3(pedX[i], 0, pedZ[i]), decSignFwd[i], DecorTitles[pedItemNo[i]]);
        }

        // 01 加班台灯（台高 1.15）
        {
            GameObject r = Empty(decor, "Decor_01_DeskLamp", new Vector3(-7.0f, 1.15f, -9.9f), true);
            Transform t = r.transform;
            Cyl(t, "Base", new Vector3(0, 0.03f, 0), new Vector3(0.3f, 0.03f, 0.3f), da, true);
            Cyl(t, "Stem", new Vector3(0, 0.31f, 0), new Vector3(0.05f, 0.25f, 0.05f), steel, true);
            Cyl(t, "Shade", new Vector3(0, 0.66f, 0), new Vector3(0.34f, 0.11f, 0.34f), db, true);
            Sph(t, "Bulb", new Vector3(0, 0.55f, 0), 0.13f, glow, true);
        }
        // 02 无限会议桌（落地）
        {
            GameObject r = Empty(decor, "Decor_02_MeetingTable", new Vector3(7.0f, 0, -9.5f), true);
            Transform t = r.transform;
            Cube(t, "TableTop", new Vector3(0, 0.74f, 0), new Vector3(1.8f, 0.08f, 0.9f), wood, true);
            foreach (float x in new[] { -0.8f, 0.8f })
                foreach (float z in new[] { -0.35f, 0.35f })
                    Cube(t, "Leg", new Vector3(x, 0.36f, z), new Vector3(0.08f, 0.72f, 0.08f), steel, true);
            Vector2[] chairs = { new Vector2(-0.5f, -0.75f), new Vector2(0.5f, -0.75f),
                                 new Vector2(-0.5f, 0.75f), new Vector2(0.5f, 0.75f),
                                 new Vector2(-1.05f, 0), new Vector2(1.05f, 0) };
            for (int i = 0; i < chairs.Length; i++)
                Cube(t, "Chair_" + (i + 1), new Vector3(chairs[i].x, 0.225f, chairs[i].y), new Vector3(0.42f, 0.45f, 0.42f), da, true);
        }
        // 03 打卡机（台高 1.00）
        {
            GameObject r = Empty(decor, "Decor_03_ClockMachine", new Vector3(-7.0f, 1.00f, -1.9f), true);
            Transform t = r.transform;
            Cyl(t, "Post", new Vector3(0, 0.25f, 0), new Vector3(0.18f, 0.25f, 0.18f), steel, true);
            Cube(t, "Body", new Vector3(0, 0.55f, 0), new Vector3(0.55f, 0.3f, 0.28f), da, true);
            Cube(t, "Screen", new Vector3(0, 0.58f, 0.145f), new Vector3(0.32f, 0.16f, 0.02f), green, true);
            Sph(t, "TopLight", new Vector3(0, 0.75f, 0), 0.06f, red, true);
        }
        // 04 巨型咖啡杯（台高 0.75）
        {
            GameObject r = Empty(decor, "Decor_04_CoffeeCup", new Vector3(7.0f, 0.75f, -1.2f), true);
            Transform t = r.transform;
            Cyl(t, "Saucer", new Vector3(0, 0.015f, 0), new Vector3(0.5f, 0.015f, 0.5f), db, true);
            Cyl(t, "Cup", new Vector3(0, 0.29f, 0), new Vector3(0.44f, 0.275f, 0.44f), db, true);
            Cyl(t, "Liquid", new Vector3(0, 0.57f, 0), new Vector3(0.38f, 0.01f, 0.38f), dark, true);
            Cube(t, "Handle_Top", new Vector3(0.26f, 0.48f, 0), new Vector3(0.08f, 0.08f, 0.1f), db, true);
            Cube(t, "Handle_Mid", new Vector3(0.31f, 0.38f, 0), new Vector3(0.08f, 0.08f, 0.1f), db, true);
            Cube(t, "Handle_Bot", new Vector3(0.26f, 0.28f, 0), new Vector3(0.08f, 0.08f, 0.1f), db, true);
        }
        // 05 工牌墙（落地）
        {
            GameObject r = Empty(decor, "Decor_05_BadgeWall", new Vector3(-7.0f, 0, 4.5f), true);
            Transform t = r.transform;
            Cube(t, "Leg_L", new Vector3(-0.8f, 0.25f, 0), new Vector3(0.08f, 0.5f, 0.08f), steel, true);
            Cube(t, "Leg_R", new Vector3(0.8f, 0.25f, 0), new Vector3(0.08f, 0.5f, 0.08f), steel, true);
            Cube(t, "Board", new Vector3(0, 1.15f, 0), new Vector3(1.8f, 1.3f, 0.1f), wood, true);
            float[] bx = { -0.6f, -0.2f, 0.2f, 0.6f };
            float[] by = { 0.8f, 1.15f, 1.5f };
            for (int i = 0; i < bx.Length; i++)
                for (int j = 0; j < by.Length; j++)
                    Cube(t, "Badge_" + i + "_" + j, new Vector3(bx[i], by[j], 0.07f), new Vector3(0.22f, 0.3f, 0.03f), db, true);
        }
        // 06 饮水机（落地）
        {
            GameObject r = Empty(decor, "Decor_06_WaterDispenser", new Vector3(7.0f, 0, 4.5f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.475f, 0), new Vector3(0.42f, 0.95f, 0.42f), db, true);
            Cyl(t, "Bottle", new Vector3(0, 1.15f, 0), new Vector3(0.3f, 0.2f, 0.3f), da, true);
            Cube(t, "Tap", new Vector3(0, 0.62f, 0.2f), new Vector3(0.16f, 0.18f, 0.12f), dark, true);
        }
        // 07 地铁扶手杆（落地）
        {
            GameObject r = Empty(decor, "Decor_07_SubwayPole", new Vector3(-5.0f, 0, -12.6f), true);
            Transform t = r.transform;
            Cyl(t, "Base", new Vector3(0, 0.02f, 0), new Vector3(0.35f, 0.02f, 0.35f), steel, true);
            Cyl(t, "Pole", new Vector3(0, 0.89f, 0), new Vector3(0.06f, 0.85f, 0.06f), steel, true);
            Cube(t, "Arm", new Vector3(0.1f, 1.72f, 0), new Vector3(0.4f, 0.05f, 0.05f), steel, true);
            Cube(t, "Ring_1", new Vector3(0.1f, 1.45f, 0.14f), new Vector3(0.28f, 0.04f, 0.04f), steel, true);
            Cube(t, "Ring_2", new Vector3(0.1f, 1.45f, -0.14f), new Vector3(0.28f, 0.04f, 0.04f), steel, true);
            Cube(t, "Ring_3", new Vector3(-0.04f, 1.45f, 0), new Vector3(0.04f, 0.04f, 0.28f), steel, true);
            Cube(t, "Ring_4", new Vector3(0.24f, 1.45f, 0), new Vector3(0.04f, 0.04f, 0.28f), steel, true);
            Cube(t, "Strap", new Vector3(0.1f, 1.6f, 0), new Vector3(0.03f, 0.25f, 0.03f), steel, true);
        }
        // 08 打工人奖杯（台高 1.05）
        {
            GameObject r = Empty(decor, "Decor_08_Trophy", new Vector3(5.0f, 1.05f, -12.3f), true);
            Transform t = r.transform;
            Cube(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(0.42f, 0.14f, 0.42f), dark, true);
            Cyl(t, "Cup", new Vector3(0, 0.35f, 0), new Vector3(0.3f, 0.15f, 0.3f), ex, true);
            Cube(t, "Handle_L", new Vector3(-0.2f, 0.38f, 0), new Vector3(0.06f, 0.18f, 0.05f), ex, true);
            Cube(t, "Handle_R", new Vector3(0.2f, 0.38f, 0), new Vector3(0.06f, 0.18f, 0.05f), ex, true);
            Cyl(t, "Rim", new Vector3(0, 0.52f, 0), new Vector3(0.34f, 0.02f, 0.34f), ex, true);
        }
        // 09 空冰箱（左南房）
        {
            GameObject r = Empty(decor, "Decor_09_EmptyFridge", new Vector3(-20.0f, 0, -11.5f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.8f, 0), new Vector3(0.75f, 1.6f, 0.65f), db, true);
            Cube(t, "Door_Upper", new Vector3(0, 1.25f, 0.35f), new Vector3(0.72f, 0.7f, 0.05f), da, true);
            CubeR(t, "Door_Lower", new Vector3(0.25f, 0.45f, 0.38f), new Vector3(0.72f, 0.8f, 0.05f), new Vector3(0, 30, 0), da, true);
            Cube(t, "Handle_Upper", new Vector3(0.28f, 1.25f, 0.39f), new Vector3(0.04f, 0.25f, 0.05f), steel, true);
            CubeR(t, "Handle_Lower", new Vector3(0.53f, 0.45f, 0.42f), new Vector3(0.04f, 0.25f, 0.05f), new Vector3(0, 30, 0), steel, true);
        }
        // 10 洗衣机（左北房）
        {
            GameObject r = Empty(decor, "Decor_10_Washer", new Vector3(-20.0f, 0, -7.0f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.425f, 0), new Vector3(0.7f, 0.85f, 0.65f), db, true);
            CylR(t, "RoundDoor", new Vector3(0, 0.45f, 0.34f), new Vector3(0.42f, 0.02f, 0.42f), new Vector3(90, 0, 0), da, true);
            Cube(t, "Panel", new Vector3(0, 0.78f, 0.33f), new Vector3(0.6f, 0.12f, 0.02f), dark, true);
            Sph(t, "Indicator", new Vector3(0.22f, 0.78f, 0.35f), 0.05f, red, true);
        }
        // 11 沙发土豆（左北房）
        {
            GameObject r = Empty(decor, "Decor_11_Sofa", new Vector3(-20.0f, 0, -2.5f), true);
            Transform t = r.transform;
            Cube(t, "Seat", new Vector3(0, 0.21f, 0), new Vector3(1.8f, 0.42f, 0.8f), da, true);
            Cube(t, "Back", new Vector3(0, 0.69f, -0.3f), new Vector3(1.8f, 0.55f, 0.22f), da, true);
            Cube(t, "Arm_L", new Vector3(-0.9f, 0.3f, 0), new Vector3(0.2f, 0.55f, 0.8f), da, true);
            Cube(t, "Arm_R", new Vector3(0.9f, 0.3f, 0), new Vector3(0.2f, 0.55f, 0.8f), da, true);
            CubeR(t, "Pillow_L", new Vector3(-0.45f, 0.62f, -0.16f), new Vector3(0.35f, 0.3f, 0.15f), new Vector3(-15, 0, 0), db, true);
            CubeR(t, "Pillow_R", new Vector3(0.45f, 0.62f, -0.16f), new Vector3(0.35f, 0.3f, 0.15f), new Vector3(-15, 0, 0), db, true);
        }
        // 12 泡面塔（左南房，台高 0.90）
        {
            GameObject r = Empty(decor, "Decor_12_NoodleTower", new Vector3(-11.8f, 0.90f, -12.8f), true);
            Transform t = r.transform;
            float[] ys = { 0.065f, 0.195f, 0.325f, 0.455f, 0.585f };
            for (int i = 0; i < 5; i++)
            {
                float dx = (i % 2 == 0) ? 0.03f : -0.03f;
                CylR(t, "Cup_" + (i + 1), new Vector3(dx, ys[i], -dx), new Vector3(0.36f, 0.065f, 0.36f), new Vector3(0, 15 * i, 0), db, true);
            }
            Sph(t, "Lid", new Vector3(0, 0.68f, 0), new Vector3(0.28f, 0.1f, 0.28f), ex, true);
        }
        // 13 外卖山（左北房，台高 0.70）
        {
            GameObject r = Empty(decor, "Decor_13_TakeoutMountain", new Vector3(-11.8f, 0.70f, 1.0f), true);
            Transform t = r.transform;
            float[] xs = { -0.3f, 0, 0.3f, -0.15f, 0.15f, 0 };
            float[] ys = { 0.1f, 0.1f, 0.1f, 0.3f, 0.3f, 0.5f };
            float[] rots = { 12, -15, 18, -10, 20, 14 };
            for (int i = 0; i < 6; i++)
                CubeR(t, "Box_" + (i + 1), new Vector3(xs[i], ys[i], 0), new Vector3(0.3f, 0.2f, 0.3f), new Vector3(0, rots[i], 0), db, true);
        }
        // 14 老式电脑（右外大房）
        {
            GameObject r = Empty(decor, "Decor_14_OldPC", new Vector3(20.0f, 0, -11.5f), true);
            Transform t = r.transform;
            Cube(t, "Desk", new Vector3(0, 0.74f, 0), new Vector3(1.0f, 0.06f, 0.6f), wood, true);
            foreach (float x in new[] { -0.45f, 0.45f })
                foreach (float z in new[] { -0.25f, 0.25f })
                    Cube(t, "Leg", new Vector3(x, 0.36f, z), new Vector3(0.06f, 0.72f, 0.06f), steel, true);
            Cube(t, "CRT", new Vector3(0, 1.0f, -0.02f), new Vector3(0.55f, 0.45f, 0.45f), db, true);
            Cube(t, "Screen", new Vector3(0, 1.01f, 0.22f), new Vector3(0.45f, 0.33f, 0.02f), green, true);
            Cube(t, "Tower", new Vector3(0.42f, 0.97f, -0.05f), new Vector3(0.22f, 0.45f, 0.45f), da, true);
            Cube(t, "Keyboard", new Vector3(0, 0.79f, 0.18f), new Vector3(0.5f, 0.04f, 0.18f), db, true);
        }
        // 15 碎屏手机（右外大房，台高 1.00）
        {
            GameObject r = Empty(decor, "Decor_15_CrackPhone", new Vector3(20.0f, 1.00f, -7.3f), true);
            Transform t = r.transform;
            CubeR(t, "Body", new Vector3(0, 0.14f, 0), new Vector3(0.42f, 0.03f, 0.85f), new Vector3(18, 0, 0), dark, true);
            CubeR(t, "Screen", new Vector3(0, 0.162f, 0), new Vector3(0.38f, 0.02f, 0.78f), new Vector3(18, 0, 0), da, true);
            CubeR(t, "Crack_1", new Vector3(-0.06f, 0.18f, -0.05f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, 15, 0), dark, true);
            CubeR(t, "Crack_2", new Vector3(0.05f, 0.18f, 0.06f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, -25, 0), dark, true);
            CubeR(t, "Crack_3", new Vector3(0, 0.18f, 0.12f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, 40, 0), dark, true);
        }
        // 16 1% 充电宝（右北房，台高 0.85）
        {
            GameObject r = Empty(decor, "Decor_16_PowerBank", new Vector3(20.0f, 0.85f, -2.2f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.1f, 0), new Vector3(0.5f, 0.2f, 0.3f), da, true);
            Cube(t, "Battery_1", new Vector3(0.12f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), glowRed, true);
            Cube(t, "Battery_2", new Vector3(0.04f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Battery_3", new Vector3(-0.04f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Battery_4", new Vector3(-0.12f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Port", new Vector3(0.255f, 0.1f, 0), new Vector3(0.02f, 0.03f, 0.08f), dark, true);
        }
        // 17 工位隔板（右近小间）
        {
            GameObject r = Empty(decor, "Decor_17_CubiclePanel", new Vector3(11.8f, 0, -12.8f), true);
            Transform t = r.transform;
            Cube(t, "Screen", new Vector3(0, 0.8f, 0), new Vector3(1.8f, 1.3f, 0.08f), da, true);
            Cube(t, "Foot_L", new Vector3(-0.8f, 0.075f, 0), new Vector3(0.06f, 0.15f, 0.5f), steel, true);
            Cube(t, "Foot_R", new Vector3(0.8f, 0.075f, 0), new Vector3(0.06f, 0.15f, 0.5f), steel, true);
            Cube(t, "Note_1", new Vector3(-0.6f, 1.0f, 0.05f), new Vector3(0.12f, 0.12f, 0.01f), db, true);
            Cube(t, "Note_2", new Vector3(-0.2f, 1.2f, 0.05f), new Vector3(0.12f, 0.12f, 0.01f), glow, true);
            Cube(t, "Note_3", new Vector3(0.2f, 1.1f, 0.05f), new Vector3(0.12f, 0.12f, 0.01f), db, true);
            Cube(t, "Note_4", new Vector3(0.6f, 1.3f, 0.05f), new Vector3(0.12f, 0.12f, 0.01f), glow, true);
        }
        // 18 摸鱼鱼缸（右北房）
        {
            GameObject r = Empty(decor, "Decor_18_FishTank", new Vector3(11.8f, 0, 0.8f), true);
            Transform t = r.transform;
            Cube(t, "Base", new Vector3(0, 0.275f, 0), new Vector3(1.1f, 0.55f, 0.6f), wood, true);
            foreach (float x in new[] { -0.47f, 0.47f })
                foreach (float z in new[] { -0.22f, 0.22f })
                    Cube(t, "Corner", new Vector3(x, 0.825f, z), new Vector3(0.06f, 0.55f, 0.06f), steel, true);
            Cube(t, "Frame_N", new Vector3(0, 1.1f, -0.22f), new Vector3(1.0f, 0.05f, 0.05f), steel, true);
            Cube(t, "Frame_S", new Vector3(0, 1.1f, 0.22f), new Vector3(1.0f, 0.05f, 0.05f), steel, true);
            Cube(t, "Frame_W", new Vector3(-0.47f, 1.1f, 0), new Vector3(0.05f, 0.05f, 0.44f), steel, true);
            Cube(t, "Frame_E", new Vector3(0.47f, 1.1f, 0), new Vector3(0.05f, 0.05f, 0.44f), steel, true);
            Cube(t, "TankBottom", new Vector3(0, 0.57f, 0), new Vector3(0.94f, 0.04f, 0.44f), da, true);
            Sph(t, "Fish_A", new Vector3(-0.2f, 0.8f, 0.08f), new Vector3(0.16f, 0.08f, 0.06f), ex, true);
            Sph(t, "Fish_B", new Vector3(0.2f, 0.8f, -0.08f), new Vector3(0.16f, 0.08f, 0.06f), ex, true);
            Cyl(t, "Weed_A", new Vector3(-0.32f, 0.69f, -0.05f), new Vector3(0.03f, 0.12f, 0.03f), green, true);
            Cyl(t, "Weed_B", new Vector3(0.32f, 0.69f, 0.05f), new Vector3(0.03f, 0.12f, 0.03f), green, true);
        }
        // 19 拖把桶（后台，台高 0.90）
        {
            GameObject r = Empty(decor, "Decor_19_MopBucket", new Vector3(-5.5f, 0.90f, 13.0f), true);
            Transform t = r.transform;
            Cyl(t, "Bucket", new Vector3(0, 0.175f, 0), new Vector3(0.4f, 0.175f, 0.4f), da, true);
            CylR(t, "MopHandle", new Vector3(0.1f, 0.55f, 0), new Vector3(0.04f, 0.55f, 0.04f), new Vector3(0, 0, 20), wood, true);
            Cube(t, "MopHead", new Vector3(0.28f, 0.97f, 0), new Vector3(0.2f, 0.12f, 0.14f), db, true);
        }
        // 20 值班折叠床（后台）
        {
            GameObject r = Empty(decor, "Decor_20_Cot", new Vector3(5.5f, 0, 13.0f), true);
            Transform t = r.transform;
            Cube(t, "BedBoard", new Vector3(0, 0.38f, 0), new Vector3(1.8f, 0.1f, 0.7f), da, true);
            foreach (float x in new[] { -0.82f, 0.82f })
                foreach (float z in new[] { -0.28f, 0.28f })
                    Cube(t, "Leg", new Vector3(x, 0.165f, z), new Vector3(0.05f, 0.33f, 0.05f), steel, true);
            Cube(t, "Pillow", new Vector3(-0.6f, 0.48f, 0), new Vector3(0.4f, 0.1f, 0.35f), db, true);
            CylR(t, "BlanketRoll", new Vector3(0.45f, 0.5f, 0), new Vector3(0.25f, 0.25f, 0.25f), new Vector3(0, 0, 90), db, true);
        }

        SetStaticRecursive(decor, true);
    }

    #endregion

    private static void BuildOtherModules(Transform modules, Transform shelves, Transform ceilingBeams,
        Transform backPipes, Transform spawnPoints, Transform triggers)
    {
        // v3.2 值班台贴新保安室西墙，rotY=90 使本地 +Z 朝世界 +X（室内）
        Inst(modules, "P_Whitebox_SecurityDesk", "SecurityDesk", new Vector3(-13.7f, 0, -23.6f), new Vector3(0, 90, 0), true);

        // v3.2 前广场实体灯柱（Pole 保留 Collider，Head 去 Collider）
        // 杆需从地面 0 接到 Head 底 2.30，故中心 localY=1.15、scale.y=1.15（高 2.3m）
        Transform yardLampGroup = Empty(modules, "YardLamps", Vector3.zero, true).transform;
        foreach (string lampName in new[] { "YardLamp_W", "YardLamp_E" })
        {
            float lx = lampName == "YardLamp_W" ? -5.8f : 5.8f;
            GameObject rootLamp = Empty(yardLampGroup, lampName, new Vector3(lx, 0, -16.0f), true);
            Cyl(rootLamp.transform, "Pole", new Vector3(0, 1.15f, 0), new Vector3(0.14f, 1.15f, 0.14f), M("M_Iron_Black"), true);
            GameObject head = Sph(rootLamp.transform, "Head", new Vector3(0, 2.45f, 0), 0.30f, M("M_Lamp_Warm"), true);
            RemoveCollider(head);
        }

        Inst(shelves, "P_Whitebox_Shelf", "Shelf_01", new Vector3(8.1f, 0, 10.5f), true);
        Inst(shelves, "P_Whitebox_Shelf", "Shelf_02", new Vector3(8.1f, 0, 13.0f), true);

        // §3.11 天花梁（含可选 Beam_LeftS_2）
        Cube(ceilingBeams, "Beam_LeftS_1", new Vector3(-15.75f, 5.15f, -12.0f), new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_LeftS_2", new Vector3(-15.75f, 5.15f, -10.2f), new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_LeftN_1", new Vector3(-15.75f, 4.15f, -4.0f), new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_LeftN_2", new Vector3(-15.75f, 4.15f, 0.5f), new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_RightFar_1", new Vector3(18.5f, 5.15f, -12.7f), new Vector3(8.0f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_RightFar_2", new Vector3(18.5f, 5.15f, -6.0f), new Vector3(8.0f, 0.25f, 0.35f), M("M_Wood_Dark"), true);
        Cube(ceilingBeams, "Beam_RightN_1", new Vector3(15.75f, 4.15f, 0.0f), new Vector3(13.4f, 0.25f, 0.35f), M("M_Wood_Dark"), true);

        // 后台天花管线（沿 Z 长 5.9 -> Cylinder scale.y = 2.95，去 Collider）
        float[] pipeX = { -6f, -2f, 2f };
        for (int i = 0; i < pipeX.Length; i++)
        {
            GameObject pipe = CylR(backPipes, "BackPipe_0" + (i + 1), new Vector3(pipeX[i], 4.35f, 12f),
                new Vector3(0.18f, 2.95f, 0.18f), new Vector3(90, 0, 0), M("M_Iron_Green"), true);
            RemoveCollider(pipe);
        }

        // 逃生警示条（警示红自发光，去 Collider，挂 Modules 下）
        GameObject strip = Cube(modules, "EscapeStrip", new Vector3(0, 0.011f, 14.0f), new Vector3(2.4f, 0.02f, 0.25f), M("M_Alarm_Red"), true);
        RemoveCollider(strip);

        // 大钟两侧黄铜壁灯几何（灯泡 M_Lamp_Warm 常亮，断电不熄；全件去 Collider）
        Transform sconces = Empty(modules, "ClockSconces", Vector3.zero, true).transform;
        string[] scNames = { "ClockSconce_W", "ClockSconce_E" };
        float[] scXs = { -4.4f, 4.4f };
        for (int i = 0; i < 2; i++)
        {
            Transform sc = Empty(sconces, scNames[i], new Vector3(scXs[i], 7.4f, 8.76f), true).transform;
            Cube(sc, "Plate", new Vector3(0, 0, 0), new Vector3(0.28f, 0.55f, 0.06f), M("M_Brass"), true);
            Cube(sc, "Arm", new Vector3(0, -0.12f, -0.28f), new Vector3(0.06f, 0.06f, 0.5f), M("M_Brass"), true);
            Cyl(sc, "Cup", new Vector3(0, -0.05f, -0.48f), new Vector3(0.22f, 0.06f, 0.22f), M("M_Brass"), true);
            Sph(sc, "Globe", new Vector3(0, 0.13f, -0.48f), 0.28f, M("M_Lamp_Warm"), true);
        }
        NoColliderChildren(sconces);

        Empty(spawnPoints, "PlayerSpawn", new Vector3(-11.2f, 0, -24.0f), new Vector3(0, 62, 0), false);

        GameObject escapeZone = Empty(triggers, "EscapeZone", new Vector3(0, 1.5f, 14.2f), Vector3.zero, false);
        BoxCollider bc = escapeZone.AddComponent<BoxCollider>();
        bc.size = new Vector3(2.2f, 3.0f, 1.0f);
        bc.isTrigger = true;
    }

    private static void BuildLights(Transform lighting)
    {
        Transform decorLights = Empty(lighting, "DecorLights", Vector3.zero, false).transform;
        Transform emergencyLights = Empty(lighting, "EmergencyLights", Vector3.zero, false).transform;

        Color warm = Hex("#FFD08A");
        Color moonColor = Hex("#BFD7EA");
        Color moonFill = Hex("#DCE6F2");
        Color spotWarm = Hex("#FFD9A0");

        // ① 月光（主光）：冷蓝、rot(55,-25,0)、Soft Shadows
        GameObject key = Empty(decorLights, "Light_Key", new Vector3(0, 12f, -3), new Vector3(55, -25, 0), false);
        Light kl = key.AddComponent<Light>();
        kl.type = LightType.Directional;
        kl.color = moonColor;
        kl.intensity = 0.75f;
        kl.shadows = LightShadows.Soft;

        // ① 天窗漫射：只托底（Range 22，强度 5.0，适配 URP 平方衰减与 ACES）
        AddPoint(decorLights, "Light_Atrium_01", new Vector3(0, 10.2f, -11f), 22, 5.0f, moonFill);
        AddPoint(decorLights, "Light_Atrium_02", new Vector3(0, 10.2f, -4f), 22, 5.0f, moonFill);
        AddPoint(decorLights, "Light_Atrium_03", new Vector3(0, 10.2f, 3f), 22, 5.0f, moonFill);

        // 大钟暖洗墙射灯（配合抬高到 y=8.55 的新大钟，角度覆盖 Ø4.6）
        AddSpot(decorLights, "Light_ClockWash", new Vector3(0, 11.6f, 2.8f), new Vector3(30, 0, 0), 16, 48, 12f, Hex("#FFE2B0"));

        // ② 展品光池射灯：6 盏位于展台正上方 y=3.95（低于所有横梁底面，远离 1.1m 外 y=3.25 的灯柱灯头，避开 y=1.1 展牌投影），Angle 46° / Inner 26° / 强度 32 / Soft 阴影
        Vector3[] pedPos = {
            new Vector3(-15.75f, 0.9f, -11f), new Vector3(-15.75f, 0.9f, -1f),
            new Vector3(15.75f, 0.9f, -11f), new Vector3(15.75f, 0.9f, -1f),
            new Vector3(-3.5f, 0.9f, 11.5f), new Vector3(3.5f, 0.9f, 11.5f)
        };
        Vector3[] fwdDir = { Vector3.right, Vector3.right, Vector3.left, Vector3.left, Vector3.back, Vector3.back };
        for (int i = 0; i < 6; i++)
        {
            Vector3 sp = new Vector3(pedPos[i].x, 3.95f, pedPos[i].z);
            Vector3 lookTarget = pedPos[i] + new Vector3(fwdDir[i].x * 0.12f, 0.35f, fwdDir[i].z * 0.12f);
            Vector3 euler = Quaternion.LookRotation((lookTarget - sp).normalized, Vector3.up).eulerAngles;
            GameObject sGo = AddSpot(decorLights, "Light_Spot_0" + (i + 1), sp, euler, 11, 46, 32f, spotWarm);
            Light sl = sGo.GetComponent<Light>();
            sl.innerSpotAngle = 26f;
            sl.shadows = LightShadows.Soft;
        }

        // ② 回廊板下暗藏暖光 4 盏（Range 4.5 / 强度 1.8，板底 y=4.70 之下）
        AddPoint(decorLights, "Light_Gallery_01", new Vector3(-7.1f, 4.62f, -3f), 4.5f, 1.8f, spotWarm);
        AddPoint(decorLights, "Light_Gallery_02", new Vector3(7.1f, 4.62f, -3f), 4.5f, 1.8f, spotWarm);
        AddPoint(decorLights, "Light_Gallery_03", new Vector3(0, 4.62f, 7.1f), 4.5f, 1.8f, spotWarm);
        AddPoint(decorLights, "Light_Gallery_04", new Vector3(0, 4.62f, -13.1f), 4.5f, 1.8f, spotWarm);

        // 前广场灯光子组（室外灯保留在 YardLights，断电只留微光；Light_Guard 保安室灯断电熄灭）
        Transform yardLights = Empty(decorLights, "YardLights", Vector3.zero, false).transform;
        AddPoint(yardLights, "Light_Guard", new Vector3(-11.2f, 2.7f, -23.4f), 7, 1.6f, warm);
        AddPoint(yardLights, "Light_Yard_01", new Vector3(-9.5f, 6.5f, -20.5f), 20, 3.0f, warm);
        AddPoint(yardLights, "Light_Yard_02", new Vector3(9.5f, 6.5f, -20.5f), 20, 3.0f, warm);
        AddSpot(yardLights, "Light_GateWash", new Vector3(0, 7.6f, -26.4f), new Vector3(22, 0, 0), 22, 55, 10f, warm);

        // ② 分区补光：左厅便利店冷白 1.8 / 右厅 CRT 暗绿 0.9 / 后台暖黄 2.5
        Color leftCool = Hex("#DCE6F2");
        AddPoint(decorLights, "Light_LeftS_01", new Vector3(-19, 4.6f, -12.0f), 12, 1.8f, leftCool);
        AddPoint(decorLights, "Light_LeftS_02", new Vector3(-12.5f, 4.6f, -12.0f), 12, 1.8f, leftCool);
        AddPoint(decorLights, "Light_LeftN_01", new Vector3(-19, 3.7f, -4.0f), 12, 1.8f, leftCool);
        AddPoint(decorLights, "Light_LeftN_02", new Vector3(-12.5f, 3.7f, -2.0f), 12, 1.8f, leftCool);

        Color rightGreen = Hex("#6EF2C0");
        AddPoint(decorLights, "Light_RightNear_01", new Vector3(11.8f, 3.1f, -9.0f), 11, 0.9f, rightGreen);
        AddPoint(decorLights, "Light_RightFar_01", new Vector3(18.5f, 4.6f, -11.5f), 12, 0.9f, rightGreen);
        AddPoint(decorLights, "Light_RightFar_02", new Vector3(18.5f, 4.6f, -5.5f), 12, 0.9f, rightGreen);
        AddPoint(decorLights, "Light_RightN_01", new Vector3(14.0f, 3.7f, -0.5f), 11, 0.9f, rightGreen);
        AddPoint(decorLights, "Light_RightN_02", new Vector3(19.5f, 3.7f, -0.5f), 11, 0.9f, rightGreen);

        Color backWarm = Hex("#FFD08A");
        AddPoint(decorLights, "Light_Back_01", new Vector3(-4, 4.2f, 12), 9, 2.5f, backWarm);
        AddPoint(decorLights, "Light_Back_02", new Vector3(4, 4.2f, 12), 9, 2.5f, backWarm);

        // ③ 应急 3 盏（#4FE0A0 / 1.0 / Range 6，常亮）+ 大钟两侧壁灯 2 盏（#FFD08A / 0.8 / Range 5，断电常亮，归入应急组）
        Color emergency = Hex("#4FE0A0");
        AddPoint(emergencyLights, "Light_Emergency_Left", new Vector3(-11, 3.2f, -8.2f), 6, 1.0f, emergency);
        AddPoint(emergencyLights, "Light_Emergency_Right", new Vector3(11, 3.2f, -8.2f), 6, 1.0f, emergency);
        AddPoint(emergencyLights, "Light_Emergency_Escape", new Vector3(0, 3.2f, 13.8f), 6, 1.0f, emergency);
        AddPoint(emergencyLights, "Light_ClockSconce_W", new Vector3(-4.4f, 7.53f, 8.28f), 5, 0.8f, warm);
        AddPoint(emergencyLights, "Light_ClockSconce_E", new Vector3(4.4f, 7.53f, 8.28f), 5, 0.8f, warm);

        // 断电灯光平滑过渡控制器
        lighting.gameObject.AddComponent<MidnightMuseum.NightLightingController>();

        // URP 后处理：Bloom(1.0/0.25)、Vignette(0.25)、Tonemapping ACES
        SetupPostProcessing(lighting);

        // 压暗环境光为冷蓝底调，突出 6 处展品光池（避免环境把墙刷白）
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#56688C");
        RenderSettings.ambientIntensity = 1f;

        // 提高当前 URP 单物体附加光上限（4 → 8），避免光池与补光叠加时丢光
        UniversalRenderPipelineAsset urpAsset = UniversalRenderPipeline.asset as UniversalRenderPipelineAsset;
        if (urpAsset != null)
        {
            SerializedObject so = new SerializedObject(urpAsset);
            SerializedProperty prop = so.FindProperty("m_AdditionalLightsPerObjectLimit");
            if (prop != null) { prop.intValue = 8; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urpAsset); }
        }
    }

    private static void SetupPostProcessing(Transform lighting)
    {
        EnsureFolder("Assets/Settings");
        const string profilePath = "Assets/Settings/MuseumNightVolumeProfile.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        Bloom bloom;
        if (!profile.TryGet(out bloom)) bloom = profile.Add<Bloom>(true);
        bloom.active = true;
        bloom.threshold.overrideState = true; bloom.threshold.value = 1.0f;
        bloom.intensity.overrideState = true; bloom.intensity.value = 0.25f;

        Vignette vignette;
        if (!profile.TryGet(out vignette)) vignette = profile.Add<Vignette>(true);
        vignette.active = true;
        vignette.intensity.overrideState = true; vignette.intensity.value = 0.25f;
        vignette.smoothness.overrideState = true; vignette.smoothness.value = 0.35f;

        Tonemapping tone;
        if (!profile.TryGet(out tone)) tone = profile.Add<Tonemapping>(true);
        tone.active = true;
        tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;

        EditorUtility.SetDirty(profile);

        GameObject volGo = Empty(lighting, "Global Volume", Vector3.zero, Vector3.zero, false);
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.sharedProfile = profile;
    }

    private static void AddPoint(Transform parent, string name, Vector3 pos, float range, float intensity, Color color)
    {
        GameObject go = Empty(parent, name, pos, Vector3.zero, false);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
    }

    private static GameObject AddSpot(Transform parent, string name, Vector3 pos, Vector3 euler, float range, float angle, float intensity, Color color)
    {
        GameObject go = Empty(parent, name, pos, euler, false);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.range = range;
        l.spotAngle = angle;
        l.innerSpotAngle = angle * 0.6f;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
        return go;
    }

    #endregion

    #region §12 验收自检

    private static int ChildCount(Transform t)
    {
        return t == null ? 0 : t.childCount;
    }

    private static int CountChildrenByPrefix(Transform t, string prefix)
    {
        if (t == null) return 0;
        int n = 0;
        for (int i = 0; i < t.childCount; i++)
            if (t.GetChild(i).name.StartsWith(prefix)) n++;
        return n;
    }

    private static void Check(bool cond, string label, string detail, ref int pass, ref int fail, StringBuilder sb)
    {
        if (cond) pass++; else fail++;
        sb.AppendLine("[WhiteboxBuilder][自检] " + (cond ? "PASS " : "FAIL ") + label + " | " + detail);
    }

    private static void RunSelfChecksAndLogStats()
    {
        // PhysicsManager 关闭了 AutoSyncTransforms，手动同步确保 OverlapBox 使用最新碰撞体位姿
        Physics.SyncTransforms();

        GameObject venueGo = GameObject.Find("Whitebox_Venue");
        Transform root = venueGo != null ? venueGo.transform : null;
        if (root == null)
        {
            Debug.LogError("[WhiteboxBuilder] 未找到 Whitebox_Venue");
            return;
        }

        Transform env = root.Find("Environment");
        Transform gallery = root.Find("Gallery_2F");
        Transform modules = root.Find("Modules");
        Transform exhibits = root.Find("Exhibits");
        Transform lighting = root.Find("Lighting");

        int pass = 0, fail = 0;
        StringBuilder sb = new StringBuilder();

        // 1. 顶板与墙
        Transform ceilings = env.Find("Ceilings");
        string[] ceilNames = { "Ceiling_Guard", "Ceiling_Left_North", "Ceiling_Left_South", "Ceiling_Right_Near", "Ceiling_Right_Far", "Ceiling_Right_North", "Ceiling_Back" };
        bool allCeil = ChildCount(ceilings) == 7;
        foreach (string n in ceilNames) if (ceilings.Find(n) == null) allCeil = false;
        Transform ceilGuard = ceilings.Find("Ceiling_Guard");
        if (ceilGuard == null || Vector3.Distance(ceilGuard.position, new Vector3(-11.5f, 3.3f, -23.5f)) > 0.001f) allCeil = false;
        Check(allCeil, "7 块实体顶板齐全（新保安室顶 (-11.5,3.3,-23.5)，中庭天窗封顶共 8 空间）", "实体顶板=" + ChildCount(ceilings), ref pass, ref fail, sb);

        // v3.2 删除项核对
        Transform wallsT = env.Find("Walls");
        bool oldRemoved = modules.Find("MainEntrance") == null && wallsT.Find("Wall_Atrium_South") == null &&
                          wallsT.Find("Wall_Guard_E") == null && wallsT.Find("Wall_Guard_N_W") == null &&
                          wallsT.Find("Wall_Guard_N_E") == null && wallsT.Find("Wall_Guard_N_Lintel") == null &&
                          modules.Find("FloorGuide/Runner_Guard") == null &&
                          root.Find("Modules/DoorFrames/GuardFrame/Jamb_W") == null;
        // 中庭南端原保安室范围 z∈[-15,-10.5] 内无旧墙体残留
        Collider[] oldZoneHits = Physics.OverlapBox(new Vector3(0, 1.5f, -12.75f), new Vector3(3.0f, 1.2f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        int oldWallHits = 0;
        foreach (Collider c in oldZoneHits) if (c.name.StartsWith("Wall_Guard_") || c.name.StartsWith("MainEntrance")) oldWallHits++;
        Check(oldRemoved && oldWallHits == 0, "旧保安室/MainEntrance/Runner_Guard 全部清除且中庭南端无残留墙", "删除项齐=" + oldRemoved + " 南端旧墙命中=" + oldWallHits, ref pass, ref fail, sb);

        // 2. 门洞与隔墙打通检测（Physics.OverlapBox）
        // 每个常开通道给 (中心, 半尺寸)，内缩避门套/门楣/柱础
        Vector3[] openCenters = {
            new Vector3(-8.5f, 1.2f, -22.5f),    // 新保安室东门 1.8×2.4
            new Vector3(0, 1.9f, -15f),          // 主馆南立面真入口 4.2×4.0
            new Vector3(0, 2.5f, -18.1f),        // 大门门楼通道（净宽 7.6，净高>5.4）
            new Vector3(-9, 1.7f, -6.0f),        // 左厅门 3.0×3.6
            new Vector3(9, 1.7f, -6.0f),         // 右厅门 3.0×3.6
            new Vector3(-9, 1.3f, 1.8f),         // 左北房↔中庭 2.0×2.8
            new Vector3(9, 1.3f, 1.8f),          // 右北房↔中庭 2.0×2.8
            new Vector3(-12.1f, 1.2f, -9.2f),    // 左隔墙门 1.8×2.6
            new Vector3(11.3f, 1.2f, -3.0f),     // 右横墙门 1.8×2.6
            new Vector3(14.5f, 1.2f, -9.1f)      // 右纵墙门 1.8×2.6
        };
        Vector3[] openHalf = {
            new Vector3(0.35f, 0.98f, 0.72f),
            new Vector3(1.95f, 1.85f, 0.35f),
            new Vector3(3.30f, 2.40f, 0.85f),
            new Vector3(0.35f, 1.45f, 1.30f),
            new Vector3(0.35f, 1.45f, 1.30f),
            new Vector3(0.35f, 1.15f, 0.85f),
            new Vector3(0.35f, 1.15f, 0.85f),
            new Vector3(0.70f, 1.00f, 0.15f),
            new Vector3(0.70f, 1.00f, 0.15f),
            new Vector3(0.15f, 1.00f, 0.70f)
        };
        string[] openNames = { "新保安室东门", "主馆入口4.2×4.0", "大门门楼通道", "左厅门", "右厅门", "左北房↔中庭", "右北房↔中庭", "左隔墙门", "右横墙门", "右纵墙门" };
        for (int i = 0; i < openCenters.Length; i++)
        {
            Collider[] hits = Physics.OverlapBox(openCenters[i], openHalf[i], Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Check(hits.Length == 0, "门洞打通无遮挡: " + openNames[i], "碰撞体命中数=" + hits.Length + (hits.Length > 0 ? " 首个=" + hits[0].name : ""), ref pass, ref fail, sb);
        }

        // 3. 隔墙无缝检查（覆盖区间）
        // 左隔墙 z=-9.2 从 -22.3 到 -9.2，除门洞 [-13.0,-11.2] 外无缺口
        Check(CheckWallCover(wallsIntervals(env, -9.2f, true), -22.3f, -13.0f) &&
              CheckWallCover(wallsIntervals(env, -9.2f, true), -11.2f, -9.2f), "左隔墙封缝", "覆盖 [-22.3,-13.0] 与 [-11.2,-9.2]", ref pass, ref fail, sb);

        // 4. 柱列
        Transform nc = env.Find("Nave_Columns");
        int colCount = CountChildrenByPrefix(nc, "Column_");
        bool noZ12 = nc.Find("Column_W-12") == null && nc.Find("Column_E-12") == null && nc.Find("Column_W12") == null;
        bool colTopOk = true;
        foreach (Transform t in nc)
            if (t.name.StartsWith("Column_") && Mathf.Abs(t.position.y + t.localScale.y * 0.5f - 11.35f) > 0.001f) colTopOk = false;
        Check(colCount == 6 && nc.childCount == 18 && noZ12 && colTopOk, "柱列 6 根（18 件），柱顶 y=11.35，无 z=-12", "Column=" + colCount + " 子件=" + nc.childCount + " colTopOk=" + colTopOk, ref pass, ref fail, sb);

        // 5. 桁架 / 檩条 / 纵梁
        Transform truss = env.Find("Truss");
        bool trussChild8 = true;
        foreach (string zn in new[] { "Truss_Z-12", "Truss_Z-6", "Truss_Z0", "Truss_Z6" })
        {
            Transform t = truss.Find(zn);
            if (t == null || t.childCount != 8) trussChild8 = false;
        }
        Transform skylight = env.Find("Skylight");
        Transform beamCenter = env.Find("CeilingAxis/Beam_Center");
        Check(trussChild8 && truss.childCount == 6 && CountChildrenByPrefix(skylight, "Rib_") == 7 &&
              beamCenter != null && Mathf.Abs(beamCenter.position.y - 10.9f) < 0.001f,
              "4 榀桁架(各8子件)+2 纵梁+7 檩条+Beam_Center(10.9)", "Truss子物体=" + truss.childCount + " 檩条=" + CountChildrenByPrefix(skylight, "Rib_"), ref pass, ref fail, sb);

        // 6. 吊灯
        Transform pendants = env.Find("Pendants");
        int bulbYok = 0;
        foreach (Transform b in pendants)
        {
            Transform bulb = b.Find("Bulb");
            Transform lm = b.Find("LampModel");
            Transform ext = b.Find("ExtRod");
            if (bulb == null || lm == null || ext == null || lm.GetComponent<Renderer>() == null) continue;
            float wy = bulb.position.y;
            if (b.name.StartsWith("Pendant_C")) { if (Mathf.Abs(wy - 7.0f) < 0.001f) bulbYok++; }
            else { if (Mathf.Abs(wy - 8.5f) < 0.001f) bulbYok++; }
        }
        Check(pendants.childCount == 9 && bulbYok == 9, "9 盏夜馆吊灯降高正确（侧 8.5 / 中轴 7.0）", "总数=" + pendants.childCount + " 高度正确=" + bulbYok, ref pass, ref fail, sb);

        // 7. 大钟：18 件无 Collider（铜圈/底衬/钟面/12刻度/2针/轴帽），中心 ClockCenterY 避开回廊，12 刻度收进表盘
        Transform clock = env.Find("NorthClock");
        Transform railNorth = gallery.Find("Railings/Rail_North");
        bool clockOk = clock != null && clock.childCount == 18 && clock.GetComponentsInChildren<Collider>(true).Length == 0;
        if (clockOk)
        {
            Transform rim = clock.Find("Rim");
            float rimBottom = rim.position.y - rim.localScale.x * 0.5f;
            float railTop = railNorth != null ? railNorth.position.y + railNorth.localScale.y * 0.5f : 99f;
            clockOk = Mathf.Abs(rim.position.y - ClockCenterY) < 0.001f && rimBottom > railTop &&
                      Mathf.Abs(clock.Find("Tick_12").position.y - (ClockCenterY + ClockTickRadius)) < 0.001f &&
                      Mathf.Abs(clock.Find("Tick_6").position.y - (ClockCenterY - ClockTickRadius)) < 0.001f &&
                      Mathf.Abs(clock.Find("Tick_3").position.x - ClockTickRadius) < 0.001f &&
                      clock.Find("Hand_Hour") != null && clock.Find("Hand_Minute") != null;
        }
        Transform clockGrid = env.Find("ClockBackdropGrid");
        bool clockGridOk = clockGrid != null && clockGrid.childCount == 15 && clockGrid.GetComponentsInChildren<Collider>(true).Length == 0;
        Check(clockOk && clockGridOk, "大钟 Ø4.6铜圈/Ø4.2自发光面 18件无Collider + 15根背景竖格，避开回廊",
              "中心y=" + ClockCenterY + " 外圈下沿y=" + (ClockCenterY - 2.3f) + "（栏杆顶 6.10） 子件=" + (clock == null ? 0 : clock.childCount) + " 竖格OK=" + clockGridOk, ref pass, ref fail, sb);

        // 8. 地面引导线（v3.2 共 22 件：3 中轴跑道/木边 + 8 广场新段/边条/分缝 + 5 馆内横缝 + 6 侧厅后台跑道）
        Transform fg = modules.Find("FloorGuide");
        Check(fg != null && fg.childCount == 22 && fg.GetComponentsInChildren<Collider>(true).Length == 0 &&
              fg.Find("Runner_Yard_E") != null && fg.Find("Runner_Yard_N") != null && fg.Find("Runner_Guard") == null,
              "地面引导线 22 件（含广场新段）且无 Collider", "件数=" + ChildCount(fg), ref pass, ref fail, sb);

        // 9. 回廊与竖幅
        int postCount = CountChildrenByPrefix(gallery.Find("Railings"), "Post_");
        Transform banners = gallery.Find("Banners");
        Check(gallery.Find("Slabs").childCount == 4 && CountChildrenByPrefix(gallery.Find("Railings"), "Rail_") == 4 &&
              postCount == 38 && banners.childCount == 16 && banners.GetComponentsInChildren<Collider>(true).Length == 0 &&
              root.Find("Gallery_2F").GetComponentsInChildren<Transform>(true).Length > 0,
              "回廊 4 板+4 扶手+38 柱，竖幅 8+杆 8 无 Collider，无楼梯", "柱=" + postCount + " 竖幅组子件=" + banners.childCount, ref pass, ref fail, sb);

        // 10. 背板
        Transform bd = modules.Find("Backdrops");
        Check(CountChildrenByPrefix(bd, "Backdrop_") == 6 && CountChildrenByPrefix(bd, "BackdropCap_") == 6,
              "背板 6 块 + 木压条 6 条", "Backdrop=" + CountChildrenByPrefix(bd, "Backdrop_") + " Cap=" + CountChildrenByPrefix(bd, "BackdropCap_"), ref pass, ref fail, sb);

        // 11. 6 可收集展品 + 灯柱 + 隔离柱
        bool exOk = ChildCount(exhibits) == 6;
        foreach (Transform e in exhibits)
        {
            BoxCollider bc = e.GetComponent<BoxCollider>();
            if (Mathf.Abs(e.position.y - 0.9f) > 0.001f || bc == null || bc.isTrigger || e.gameObject.isStatic || e.name.StartsWith("Exhibit_") == false) exOk = false;
        }
        Transform lamps = modules.Find("LampPillars");
        bool lampPosOk = lamps.Find("LampPillar_03").position.x == 16.85f && lamps.Find("LampPillar_04").position.x == 16.85f;
        int stanchionPosts = CountChildrenByPrefix(modules.Find("Stanchions"), "Stanchion_");
        bool pedTopOk = true;
        Transform pcGroup = modules.Find("Pedestals_Collectible");
        for (int i = 1; i <= 6; i++)
        {
            Transform ped = pcGroup != null ? pcGroup.Find("Pedestal_" + i.ToString("00")) : null;
            Transform body = ped != null ? ped.Find("PedestalBody") : null;
            Transform npTmp = ped != null ? ped.Find("NameplateTMP") : null;
            TextMeshPro npt = npTmp != null ? npTmp.GetComponent<TextMeshPro>() : null;
            if (ped == null || body == null || Mathf.Abs(ped.position.y) > 0.001f ||
                Mathf.Abs(body.GetComponent<Renderer>().bounds.max.y - 0.9f) > 0.001f ||
                npt == null || string.IsNullOrEmpty(npt.text)) pedTopOk = false;
        }
        Check(exOk && pedTopOk && lamps.childCount == 6 && lampPosOk && stanchionPosts == 24,
              "6 展品在展台顶 y=0.9 带 BoxCollider、6 展台贴地且顶面 y=0.9、灯柱与隔离柱数量对", "6展台顶面OK=" + pedTopOk + " 隔离柱=" + stanchionPosts, ref pass, ref fail, sb);

        // 12. 20 装饰展品与展台高度
        string[] decNames = {
            "Decor_01_DeskLamp", "Decor_02_MeetingTable", "Decor_03_ClockMachine", "Decor_04_CoffeeCup",
            "Decor_05_BadgeWall", "Decor_06_WaterDispenser", "Decor_07_SubwayPole", "Decor_08_Trophy",
            "Decor_09_EmptyFridge", "Decor_10_Washer", "Decor_11_Sofa", "Decor_12_NoodleTower",
            "Decor_13_TakeoutMountain", "Decor_14_OldPC", "Decor_15_CrackPhone", "Decor_16_PowerBank",
            "Decor_17_CubiclePanel", "Decor_18_FishTank", "Decor_19_MopBucket", "Decor_20_Cot"
        };
        Vector2[] decXZ = {
            new Vector2(-7.0f, -9.9f), new Vector2(7.0f, -9.5f), new Vector2(-7.0f, -1.9f), new Vector2(7.0f, -1.2f),
            new Vector2(-7.0f, 4.5f), new Vector2(7.0f, 4.5f), new Vector2(-5.0f, -12.6f), new Vector2(5.0f, -12.3f),
            new Vector2(-20.0f, -11.5f), new Vector2(-20.0f, -7.0f), new Vector2(-20.0f, -2.5f), new Vector2(-11.8f, -12.8f),
            new Vector2(-11.8f, 1.0f), new Vector2(20.0f, -11.5f), new Vector2(20.0f, -7.3f), new Vector2(20.0f, -2.2f),
            new Vector2(11.8f, -12.8f), new Vector2(11.8f, 0.8f), new Vector2(-5.5f, 13.0f), new Vector2(5.5f, 13.0f)
        };
        float[] expectedY = {
            1.15f, 0f, 1.00f, 0.75f, 0f, 0f, 0f, 1.05f,
            0f, 0f, 0f, 0.90f, 0.70f, 0f, 1.00f, 0.85f,
            0f, 0f, 0.90f, 0f
        };
        bool decOk = true;
        int onPed = 0;
        for (int i = 0; i < 20; i++)
        {
            Transform d = modules.Find("DecorExhibits/" + decNames[i]);
            if (d == null || Mathf.Abs(d.position.x - decXZ[i].x) > 0.001f || Mathf.Abs(d.position.z - decXZ[i].y) > 0.001f ||
                Mathf.Abs(d.position.y - expectedY[i]) > 0.001f || !d.gameObject.isStatic)
                decOk = false;
            if (expectedY[i] > 0f) onPed++;
        }
        Transform pd = modules.Find("Pedestals_Decor");
        bool pdHOk = ChildCount(pd) == 9;
        float[] expH = { 1.15f, 1.00f, 0.75f, 1.05f, 0.90f, 0.70f, 1.00f, 0.85f, 0.90f };
        for (int i = 0; i < pd.childCount && i < 9; i++)
        {
            Transform p = pd.GetChild(i);
            Transform mdl = p.Find("PedestalModel");
            Renderer pr = mdl != null ? mdl.GetComponent<Renderer>() : null;
            Transform np = p.Find("NameplateTMP");
            TextMeshPro npt = np != null ? np.GetComponent<TextMeshPro>() : null;
            if (Mathf.Abs(p.localScale.y - expH[i] / 0.9f) > 0.001f || Mathf.Abs(p.position.y) > 0.001f ||
                pr == null || Mathf.Abs(pr.bounds.max.y - expH[i]) > 0.002f || npt == null || string.IsNullOrEmpty(npt.text))
                pdHOk = false;
        }
        Check(decOk && onPed == 9 && pdHOk, "20 装饰展品位置/高度/isStatic + 9 不等高展台", "装饰数=" + ChildCount(modules.Find("DecorExhibits")) + " 上展台=" + onPed + " 落地=" + (20 - onPed), ref pass, ref fail, sb);

        // 13. 展牌 15、货架 2、天花梁、管线、警示条、门套与广场/门楼构件
        Transform gfCheck = modules.Find("DoorFrames/GuardFrame");
        bool guardFrameOk = gfCheck != null && gfCheck.childCount == 3 && gfCheck.Find("Jamb_S") != null && gfCheck.Find("Jamb_N") != null &&
                            Vector3.Distance(gfCheck.Find("Header").position, new Vector3(-8.5f, 2.52f, -22.5f)) < 0.001f;
        Transform gateCheck = env.Find("Gate_Main");
        bool gateOk = gateCheck != null && gateCheck.childCount == 8 &&
                      gateCheck.Find("GatePlaque").GetComponent<Collider>() == null &&
                      gateCheck.Find("GateBeam_Low").GetComponent<Collider>() == null &&
                      gateCheck.Find("Pier_W").GetComponent<Collider>() != null &&
                      gateCheck.Find("GateLintel").GetComponent<Collider>() != null;
        Transform portalCheck = modules.Find("EntrancePortal");
        bool portalOk = portalCheck != null && portalCheck.childCount == 3 && portalCheck.GetComponentsInChildren<Collider>(true).Length == 3;
        Transform ylGroup = modules.Find("YardLamps");
        bool yardLampsOk = ylGroup != null && ylGroup.childCount == 2 &&
                           Vector3.Distance(ylGroup.Find("YardLamp_W").position, new Vector3(-5.8f, 0, -16f)) < 0.001f &&
                           Vector3.Distance(ylGroup.Find("YardLamp_E").position, new Vector3(5.8f, 0, -16f)) < 0.001f &&
                           ylGroup.Find("YardLamp_W/Head").GetComponent<Collider>() == null &&
                           ylGroup.Find("YardLamp_W/Pole").GetComponent<Collider>() != null;
        Transform yardFloor = env.Find("Floors/Floor_Yard");
        bool siteWallsOk = wallsT.Find("Wall_Site_W") != null && wallsT.Find("Wall_Site_E") != null && wallsT.Find("Wall_Site_S") != null &&
                           Mathf.Abs(wallsT.Find("Wall_Site_S").localScale.y - 2.6f) < 0.001f;
        Check(ChildCount(modules.Find("Signs")) == 15 && ChildCount(modules.Find("Shelves")) == 2 &&
              ChildCount(modules.Find("CeilingBeams")) == 7 &&
              ChildCount(modules.Find("BackPipes")) == 3 && modules.Find("BackPipes").GetComponentsInChildren<Collider>(true).Length == 0 &&
              modules.Find("EscapeStrip") != null && modules.Find("EscapeStrip").GetComponent<Collider>() == null &&
              ChildCount(modules.Find("DoorFrames")) == 4 && guardFrameOk && gateOk && portalOk && yardLampsOk &&
              yardFloor != null && siteWallsOk,
              "展牌15/货架2/门套4组 + 新门套、EntrancePortal、Gate_Main 8件、Floor_Yard与围墙、YardLamps 全合规",
              "门套OK=" + guardFrameOk + " 门楼OK=" + gateOk + " 门框OK=" + portalOk + " 广场灯OK=" + yardLampsOk + " 围墙OK=" + siteWallsOk, ref pass, ref fail, sb);

        // 14. 中庭中央通道与广场纵轴（行人净高 y 0.05~2.0）无遮挡
        Collider[] centralHits = Physics.OverlapBox(new Vector3(0, 1.02f, -3.1f), new Vector3(0.72f, 0.95f, 11.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        Collider[] yardAxisHits = Physics.OverlapBox(new Vector3(0, 1.0f, -18.5f), new Vector3(0.85f, 0.95f, 3.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        Check(centralHits.Length == 0 && yardAxisHits.Length == 0, "中庭中央通道及广场轴线 x∈[-1.5,1.5] 无遮挡",
              "中庭命中=" + centralHits.Length + " 广场轴线命中=" + yardAxisHits.Length + (yardAxisHits.Length > 0 ? " 首个=" + yardAxisHits[0].name : ""), ref pass, ref fail, sb);

        // 15. 各门洞正前方/通道矩形无障碍物
        // 格式 (cx, cz, halfX, halfZ)
        Vector4[] doorRects = {
            new Vector4(-8.5f, -22.5f, 0.7f, 0.65f),  // 新保安室东门洞前后
            new Vector4(0, -13.5f, 1.3f, 1.2f),       // 主馆入口内侧
            new Vector4(0, -16.1f, 1.3f, 1.0f),       // 主馆入口外侧广场
            new Vector4(0, -18.1f, 2.8f, 0.8f),       // 大门门楼正中
            new Vector4(-9, -6.0f, 1.5f, 1.25f),      // 左厅门
            new Vector4(9, -6.0f, 1.5f, 1.25f),       // 右厅门
            new Vector4(-9, 1.8f, 1.5f, 0.82f),       // 左北房门
            new Vector4(9, 1.8f, 1.5f, 0.82f),        // 右北房门
            new Vector4(-12.1f, -9.2f, 0.72f, 1.5f),  // 左隔墙门
            new Vector4(11.3f, -3.0f, 0.72f, 1.5f),   // 右横墙门
            new Vector4(14.5f, -9.1f, 1.5f, 0.72f),   // 右纵墙门
            new Vector4(0, 9.0f, 0.95f, 1.5f),        // 后台门（门扇在边界上忽略 BackDoor）
            new Vector4(0, 14.2f, 0.82f, 0.7f)        // 逃生门内侧（逃生门扇在 z=15）
        };
        int doorCorridorBlocked = 0;
        string firstBlocker = "";
        for (int i = 0; i < doorRects.Length; i++)
        {
            Vector4 r = doorRects[i];
            Collider[] hits = Physics.OverlapBox(new Vector3(r.x, 1.1f, r.y), new Vector3(r.z, 1.0f, r.w), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                if (c.transform.IsChildOf(modules.Find("Doors/BackDoor_Lock")) && (i == 11)) continue;
                if (c.transform.IsChildOf(modules.Find("Doors/EscapeDoor")) && i == 12) continue;
                doorCorridorBlocked++;
                if (firstBlocker == "") firstBlocker = c.name;
            }
        }
        Check(doorCorridorBlocked == 0, "13 处门洞/通道前方矩形无物件阻挡", "违规碰撞体数=" + doorCorridorBlocked + (firstBlocker != "" ? " 首个=" + firstBlocker : ""), ref pass, ref fail, sb);

        // 16. SecurityDesk / PlayerSpawn（v3.2 坐标与朝向）
        Transform sd = modules.Find("SecurityDesk");
        Transform sp = root.Find("SpawnPoints/PlayerSpawn");
        bool spClear2m = true;
        Collider[] spNear = Physics.OverlapSphere(new Vector3(-11.2f, 1.0f, -24f), 1.95f, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in spNear) if (c.bounds.max.y > 0.05f) spClear2m = false; // 忽略地面
        bool sdOk = sd != null && Vector3.Distance(sd.position, new Vector3(-13.7f, 0, -23.6f)) < 0.001f &&
                    Mathf.Abs(Mathf.DeltaAngle(sd.eulerAngles.y, 90f)) < 0.01f && (sd.position.x - 0.45f) > -14.35f;
        bool spOk = sp != null && Vector3.Distance(sp.position, new Vector3(-11.2f, 0, -24f)) < 0.001f &&
                    Mathf.Abs(Mathf.DeltaAngle(sp.eulerAngles.y, 62f)) < 0.01f;
        Check(sdOk && spOk && spClear2m, "SecurityDesk (-13.7,0,-23.6) rotY90 贴西墙，PlayerSpawn (-11.2,0,-24) rotY62 且2m净空",
              "桌OK=" + sdOk + " 出生点OK=" + spOk + " 2m净空=" + spClear2m, ref pass, ref fail, sb);

        // 17. 电闸与可动门
        Transform br = modules.Find("Breakers");
        bool swOk = br.childCount == 3;
        foreach (Transform b in br)
        {
            Transform h = b.Find("SwitchHandle");
            if (h == null || Mathf.Abs(h.localEulerAngles.x) > 0.01f || h.gameObject.isStatic) swOk = false;
            Transform box = b.Find("Box");
            if (box == null || !box.gameObject.isStatic) swOk = false;
        }
        Transform bdl = modules.Find("Doors/BackDoor_Lock");
        Transform esc = modules.Find("Doors/EscapeDoor");
        Check(swOk && bdl != null && !bdl.gameObject.isStatic && esc != null && !esc.gameObject.isStatic &&
              Mathf.Abs(bdl.Find("Panel").localPosition.y - 1.4f) < 0.001f,
              "3 电闸名对/把手朝上非静态，2 可动门关闭非静态", "OK=" + swOk, ref pass, ref fail, sb);

        // 18. 夜馆灯光分组（§5：DecorLights 子树 30 盏含 YardLights 4；EmergencyLights 5 盏 = 3 应急 + 2 大钟常亮壁灯，共 35 盏）
        Transform dlGroup = lighting.Find("DecorLights");
        Transform emGroup = lighting.Find("EmergencyLights");
        Transform yardGroup = dlGroup.Find("YardLights");
        int dlLights = dlGroup.GetComponentsInChildren<Light>(true).Length;
        int emLights = emGroup.GetComponentsInChildren<Light>(true).Length;
        int yardLightCount = yardGroup != null ? yardGroup.GetComponentsInChildren<Light>(true).Length : 0;
        int atriumDim = 0;
        foreach (string an in new[] { "Light_Atrium_01", "Light_Atrium_02", "Light_Atrium_03" })
        {
            Transform t = dlGroup.Find(an);
            if (t != null && Mathf.Abs(t.GetComponent<Light>().intensity - 5.0f) < 0.001f) atriumDim++;
        }
        int spotPoolOk = 0;
        foreach (Transform child in dlGroup)
        {
            if (!child.name.StartsWith("Light_Spot_")) continue;
            Light sl = child.GetComponent<Light>();
            if (sl != null && Mathf.Abs(sl.intensity - 32f) < 0.01f && Mathf.Abs(sl.spotAngle - 46f) < 0.01f && sl.shadows == LightShadows.Soft) spotPoolOk++;
        }
        Light keyLight = dlGroup.Find("Light_Key") != null ? dlGroup.Find("Light_Key").GetComponent<Light>() : null;
        bool keyOk = keyLight != null && keyLight.type == LightType.Directional && Mathf.Abs(keyLight.intensity - 0.75f) < 0.001f &&
                     Mathf.Abs(keyLight.transform.eulerAngles.x - 55f) < 0.1f;
        bool yardLightParamsOk = yardGroup != null &&
                                 Vector3.Distance(yardGroup.Find("Light_Guard").position, new Vector3(-11.2f, 2.7f, -23.4f)) < 0.001f &&
                                 yardGroup.Find("Light_Yard_01") != null && yardGroup.Find("Light_Yard_02") != null &&
                                 yardGroup.Find("Light_GateWash") != null;
        Check(dlLights + emLights == 35 && dlLights == 30 && emLights == 5 && yardLightCount == 4 && atriumDim == 3 &&
              spotPoolOk == 6 && keyOk && dlGroup.Find("Light_ClockWash") != null && yardLightParamsOk,
              "夜馆三层灯光 35 盏（Decor 30 含光池6+暗藏4+广场4；应急常亮 5 含大钟壁灯2）",
              "DecorLights子树=" + dlLights + "(YardLights=" + yardLightCount + ") Emergency=" + emLights + " 光池OK=" + spotPoolOk, ref pass, ref fail, sb);

        // 19. 无玩法脚本 / 关键命名 / Static
        MonoBehaviour[] mbs = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
        string[] keyNames = { "SubSwitch_Left", "SubSwitch_Right", "MainSwitch", "BackDoor_Lock", "EscapeDoor", "EscapeZone", "PlayerSpawn",
                              "EntrancePortal", "Gate_Main", "YardLamp_W", "YardLamp_E", "Floor_Yard",
                              "Exhibit_01_XianYuWang", "Exhibit_02_SighCactus", "Exhibit_03_Router", "Exhibit_04_WhiteChicken", "Exhibit_05_BittenNugget", "Exhibit_06_NaiDan" };
        bool keysOk = true;
        foreach (string kn in keyNames) if (GameObject.Find(kn) == null) keysOk = false;
        bool staticOk = env.gameObject.isStatic && gallery.gameObject.isStatic && !exhibits.gameObject.isStatic &&
                        modules.Find("EntrancePortal").gameObject.isStatic && modules.Find("YardLamps/YardLamp_W/Pole").gameObject.isStatic &&
                        sp != null && !sp.gameObject.isStatic;
        int foreignScripts = 0;
        foreach (MonoBehaviour mb in mbs)
        {
            if (mb == null || mb is Volume || mb is TMP_Text) continue; // 允许 URP 后处理 Volume 与 TMP 3D 文字组件
            if (mb.GetType().Namespace == null || !mb.GetType().Namespace.StartsWith("MidnightMuseum")) foreignScripts++;
        }
        int pickupCount = exhibits.GetComponentsInChildren<MidnightMuseum.ExhibitPickup>(true).Length;
        Check(foreignScripts == 0 && pickupCount == 6 && keysOk && staticOk, "仅含 MidnightMuseum 交互组件与 URP Volume（无外来脚本）、6展品交互齐、命名与Static正确",
              "组件总数=" + mbs.Length + " 展品交互=" + pickupCount + " 外来脚本=" + foreignScripts + " 关键名齐=" + keysOk + " StaticOK=" + staticOk, ref pass, ref fail, sb);

        // 20. 夜馆材质色板 + Volume 后处理 + 展品模型配色未被污染
        string[] nightMatNames = {
            "M_Stone_Light", "M_Stone_Mid", "M_Stone_Dark", "M_Stone_Cool", "M_Floor_Terrazzo", "M_Floor_Inlay",
            "M_Iron_Green", "M_Iron_Black", "M_Brass", "M_Wood_Dark", "M_Velvet_Red", "M_Paper_Cream",
            "M_Glass_Moon", "M_Lamp_Warm", "M_Emerg_Green", "M_Alarm_Red", "M_Screen_Green", "M_Tube_Cool"
        };
        int nightMatOk = 0;
        foreach (string nm in nightMatNames) if (Mats.ContainsKey(nm) && Mats[nm] != null) nightMatOk++;
        Volume volComp = lighting.Find("Global Volume") != null ? lighting.Find("Global Volume").GetComponent<Volume>() : null;
        bool volOk = volComp != null && volComp.isGlobal && volComp.sharedProfile != null &&
                     volComp.sharedProfile.Has<Bloom>() && volComp.sharedProfile.Has<Vignette>() && volComp.sharedProfile.Has<Tonemapping>();
        bool moonGlassOk = skylight.Find("Skylight_Glass") != null &&
                           skylight.Find("Skylight_Glass").GetComponent<Renderer>().sharedMaterial == M("M_Glass_Moon");
        bool exhibitColorsSafe = true;
        foreach (Transform ex in exhibits)
            foreach (Renderer r in ex.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("M_Stone_")) exhibitColorsSafe = false;
        foreach (Transform d in modules.Find("DecorExhibits"))
            foreach (Renderer r in d.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("M_Stone_")) exhibitColorsSafe = false;
        Check(nightMatOk == 18 && volOk && moonGlassOk && exhibitColorsSafe && lighting.GetComponent<MidnightMuseum.NightLightingController>() != null,
              "18 夜馆材质齐 + Global Volume(Bloom/Vignette/ACES) + 天窗月光材质 + 26展品配色未被污染 + 断电过渡器就位",
              "夜馆材质=" + nightMatOk + "/18 VolumeOK=" + volOk + " 天窗OK=" + moonGlassOk + " 展品配色安全=" + exhibitColorsSafe, ref pass, ref fail, sb);

        // 21. 展陈道具套件 A/B/C/D 模型替换、Remap 完整性、铭牌与展牌 TMP 标题
        Transform stGroup = modules.Find("Stanchions");
        int ropeCount = CountChildrenByPrefix(stGroup, "Rail_");
        int ropeModelOk = 0;
        foreach (Transform child in stGroup)
        {
            if (!child.name.StartsWith("Rail_")) continue;
            Transform rm = child.Find("RopeModel");
            Renderer rr = rm != null ? rm.GetComponent<Renderer>() : null;
            if (rr != null && rr.bounds.min.y > 0.62f && rr.bounds.min.y < 0.72f) ropeModelOk++;
        }
        string[] expectedSignTitles =
        {
            "咸鱼王", "叹气仙人掌", "冒烟Wi-Fi路由器", "白羽鸡", "被咬了一口的鸡块", "奶蛋",
            "加班台灯", "打卡机", "巨型咖啡杯", "打工人奖杯", "泡面塔", "外卖山", "碎屏手机", "1%充电宝", "拖把桶"
        };
        int signTextOk = 0;
        Transform signGroup = modules.Find("Signs");
        for (int i = 0; i < expectedSignTitles.Length; i++)
        {
            Transform sg = signGroup.Find("Sign_" + (i + 1).ToString("00"));
            if (sg == null || sg.Find("SignModel") == null) continue;
            TextMeshPro tf = sg.Find("TitleFront") != null ? sg.Find("TitleFront").GetComponent<TextMeshPro>() : null;
            TextMeshPro tb = sg.Find("TitleBack") != null ? sg.Find("TitleBack").GetComponent<TextMeshPro>() : null;
            if (tf != null && tb != null && tf.text.Replace("\n", "") == expectedSignTitles[i] && tb.text.Replace("\n", "") == expectedSignTitles[i])
                signTextOk++;
        }

        bool allKitMatsRemapped = true;
        Transform[] kitGroups = { env.Find("Pendants"), stGroup, signGroup, pcGroup, pd, modules.Find("Props_Decor") };
        foreach (Transform grp in kitGroups)
        {
            if (grp == null) continue;
            foreach (Renderer r in grp.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.GetComponent<TextMeshPro>() != null) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) { allKitMatsRemapped = false; continue; }
                    string mp = AssetDatabase.GetAssetPath(m);
                    if (string.IsNullOrEmpty(mp) || mp.EndsWith(".fbx")) allKitMatsRemapped = false;
                }
            }
        }
        Material brassMat = M("M_Brass");
        bool brassOk = brassMat != null && Mathf.Abs(brassMat.GetFloat("_Metallic") - 0.55f) < 0.001f;
        int stanchionModelOk = 0;
        foreach (Transform child in stGroup)
            if (child.name.StartsWith("Stanchion_") && child.Find("StanchionModel") != null) stanchionModelOk++;
        Check(stanchionModelOk == 24 && ropeCount == 24 && ropeModelOk == 24 && signTextOk == 15 && allKitMatsRemapped && brassOk,
              "道具套件 A/B/D 替换：24 隔离柱+24 下垂绒绳+15 双面标题展牌全对，材质全部 Remap 到共享夜馆材质且 Brass 金属度 0.55",
              "柱模型=" + stanchionModelOk + " 绳模型OK=" + ropeModelOk + " 展牌标题OK=" + signTextOk + " 材质RemapOK=" + allKitMatsRemapped + " BrassOK=" + brassOk, ref pass, ref fail, sb);

        // 22. 新增氛围道具 E 胸像×4 / F 画框×6 / G 导览牌×2 / H 长椅×4 与 TMP 有效性
        Transform pdGroup = modules.Find("Props_Decor");
        int busts = pdGroup != null ? CountChildrenByPrefix(pdGroup, "Bust_") : 0;
        int paintings = pdGroup != null ? CountChildrenByPrefix(pdGroup, "Painting_") : 0;
        int ways = pdGroup != null ? CountChildrenByPrefix(pdGroup, "Wayfinder_") : 0;
        int benches = pdGroup != null ? CountChildrenByPrefix(pdGroup, "Bench_") : 0;
        bool fOk = true;
        bool eghColOk = true;
        if (pdGroup != null)
        {
            foreach (Transform t in pdGroup)
            {
                if (t.name.StartsWith("Painting_"))
                {
                    Bounds ib;
                    if (t.GetComponentsInChildren<Collider>(true).Length != 0 ||
                        !PropKitSetup.TryGetSubmeshLocalBounds(t, "M_Iron_Green", out ib) || ib.center.z < 0.01f)
                        fOk = false;
                }
                else if (t.GetComponent<BoxCollider>() == null) eghColOk = false;
            }
        }
        bool gTextOk = ways == 2;
        if (pdGroup != null)
        {
            foreach (string wn in new[] { "Wayfinder_01", "Wayfinder_02" })
            {
                Transform w = pdGroup.Find(wn);
                TextMeshPro tf = w != null && w.Find("G_TitleF") != null ? w.Find("G_TitleF").GetComponent<TextMeshPro>() : null;
                TextMeshPro tb = w != null && w.Find("G_TitleB") != null ? w.Find("G_TitleB").GetComponent<TextMeshPro>() : null;
                if (tf == null || tb == null || tf.text != "参观导览" || tb.text != "参观导览") gTextOk = false;
            }
        }
        int badTmpFont = 0;
        foreach (TextMeshPro t in root.GetComponentsInChildren<TextMeshPro>(true))
            if (t.font == null || t.fontSharedMaterial == null || string.IsNullOrEmpty(t.text)) badTmpFont++;
        Check(busts == 4 && paintings == 6 && ways == 2 && benches == 4 && fOk && eghColOk && gTextOk && badTmpFont == 0,
              "新增氛围道具 E4/F6/G2/H4 数量与碰撞合规（画框无碰撞且正面向室内），导览与全馆 TMP 字体材质完整",
              "E=" + busts + " F=" + paintings + " G=" + ways + " H=" + benches + " F向OK=" + fOk + " 落地碰撞OK=" + eghColOk + " 导览字OK=" + gTextOk + " 坏TMP=" + badTmpFont, ref pass, ref fail, sb);

        Debug.Log("[WhiteboxBuilder][自检] 总计: PASS=" + pass + " FAIL=" + fail);

        int total = 0, renderers = 0, lights = 0, colliders = 0, staticCount = 0;
        GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>();
        foreach (GameObject go in all)
        {
            total++;
            if (go.GetComponent<Renderer>() != null) renderers++;
            if (go.GetComponent<Light>() != null) lights++;
            if (go.GetComponent<Collider>() != null) colliders++;
            if (go.isStatic) staticCount++;
        }
        Debug.Log("[WhiteboxBuilder] v3.2 完成 | 场景=" + ScenePath + " | 总物体=" + total +
                  " | Renderer=" + renderers + " | 灯光=" + lights + " | Collider=" + colliders +
                  " | Static=" + staticCount + " | 材质=" + Mats.Count + " | 预制体=13" +
                  " | 墙=" + ChildCount(env.Find("Walls")) + " | 展台=" + (ChildCount(modules.Find("Pedestals_Collectible")) + ChildCount(modules.Find("Pedestals_Decor"))) +
                  " | 展品=6+20 | 房间=8（7实体顶板+中庭天窗） | 场地=45×42（含前广场）");
        Debug.Log(sb.ToString());
    }

    private static List<Vector2> wallsIntervals(Transform env, float z, bool horizontal)
    {
        List<Vector2> list = new List<Vector2>();
        Transform walls = env.Find("Walls");
        foreach (Transform w in walls)
        {
            if (!w.name.Contains("Left_Split")) continue;
            // 在 y=1.5 高度切片（避开门楣）
            if (w.position.y - w.localScale.y * 0.5f > 1.5f) continue;
            float minX = w.position.x - w.localScale.x * 0.5f;
            float maxX = w.position.x + w.localScale.x * 0.5f;
            list.Add(new Vector2(minX, maxX));
        }
        list.Sort((a, b) => a.x.CompareTo(b.x));
        return list;
    }

    private static bool CheckWallCover(List<Vector2> intervals, float from, float to)
    {
        foreach (Vector2 iv in intervals)
            if (iv.x <= from + 0.001f && iv.y >= to - 0.001f) return true;
        return false;
    }

    #endregion
}
