using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 《午夜跑路博物馆》场馆白盒 v2（大型通高中庭版）一键生成器。
/// 仅 Editor 工具，不含任何玩法脚本；Unity 2019.4 LTS 兼容；1 Unity 单位 = 1 米。
/// v3：层级对齐（MainEntrance / SecurityDesk 直接挂 Modules）；避免在播放模式重建。
/// </summary>
[InitializeOnLoad]
public class WhiteboxBuilder
{
    private const string ScenePath = "Assets/Scenes/Whitebox.unity";
    private const string MatDir = "Assets/Materials/Whitebox";
    private const string PrefabDir = "Assets/Prefabs/Whitebox";
    private const string MenuPath = "Tools/午夜跑路博物馆/生成场馆白盒v2";
    private const string VersionKey = "MM_WhiteboxVersion";
    private const int BuildVersion = 3;

    private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    private static bool _building;

    static WhiteboxBuilder()
    {
        if (EditorPrefs.GetInt(VersionKey, 0) < BuildVersion)
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }
    }

    private static void OnEditorUpdate()
    {
        EditorApplication.update -= OnEditorUpdate;
        if (_building) return;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.update += OnEditorUpdate;
            return;
        }
        if (EditorPrefs.GetInt(VersionKey, 0) >= BuildVersion) return;
        Build();
    }

    [MenuItem(MenuPath)]
    public static void Build()
    {
        if (_building) return;
        _building = true;
        try
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Materials");
            EnsureFolder(MatDir);
            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabDir);

            Mats.Clear();
            CreateMaterials();
            CreatePrefabs();
            BuildScene();

            EditorPrefs.SetInt(VersionKey, BuildVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            LogStats();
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

    private static GameObject Prim(Transform parent, string name, PrimitiveType type,
        Vector3 pos, Vector3 scale, Material mat, bool isStatic)
    {
        return Prim(parent, name, type, pos, scale, Vector3.zero, mat, isStatic);
    }

    private static GameObject Cube(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cube, pos, sc, m, st);
    }

    private static GameObject CubeR(Transform p, string n, Vector3 pos, Vector3 sc, Vector3 e, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cube, pos, sc, e, m, st);
    }

    private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cylinder, pos, sc, m, st);
    }

    private static GameObject CylR(Transform p, string n, Vector3 pos, Vector3 sc, Vector3 e, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Cylinder, pos, sc, e, m, st);
    }

    private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool st = false)
    {
        return Prim(p, n, PrimitiveType.Sphere, pos, sc, m, st);
    }

    private static GameObject Sph(Transform p, string n, Vector3 pos, float d, Material m, bool st = false)
    {
        return Sph(p, n, pos, new Vector3(d, d, d), m, st);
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

    #region 材质

    private static void CreateMaterials()
    {
        CreateMaterial("M_Floor", "#8A8A8A", 0f);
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
        mat.SetColor("_BaseColor", c);   // URP Lit
        mat.SetColor("_Color", c);       // Built-in Standard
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

    #region 预制体（11 个）

    private static void CreatePrefabs()
    {
        // 1. 展台（0.9 × 0.9 × 0.9，顶面 y = 0.9）
        {
            GameObject r = Empty(null, "P_Whitebox_Pedestal", Vector3.zero);
            Cube(r.transform, "PedestalBody", new Vector3(0, 0.45f, 0), new Vector3(0.9f, 0.9f, 0.9f), M("M_Pedestal"), true);
            SavePrefab(r, "P_Whitebox_Pedestal");
        }

        // 2. 电闸箱（正面朝本地 +Z；Box 静态、SwitchHandle 非静态且初始竖直朝上）
        {
            GameObject r = Empty(null, "P_Whitebox_BreakerBox", Vector3.zero);
            Cube(r.transform, "Box", Vector3.zero, new Vector3(0.5f, 0.85f, 0.25f), M("M_Module_Dark"), true);
            Cube(r.transform, "SwitchHandle", new Vector3(0, 0.12f, 0.16f), new Vector3(0.12f, 0.34f, 0.12f), M("M_Accent_Red"), false);
            SavePrefab(r, "P_Whitebox_BreakerBox");
        }

        // 3. 展牌（牌面中心 y = 1.1，牌面离地约 0.9，细杆自地面接到牌底）
        {
            GameObject r = Empty(null, "P_Whitebox_ExhibitSign", Vector3.zero);
            Cyl(r.transform, "Pole", new Vector3(0, 0.4625f, 0), new Vector3(0.03f, 0.4625f, 0.03f), M("M_Wood"), true);
            Cube(r.transform, "SignBoard", new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.35f, 0.04f), M("M_Decor_B"), true);
            SavePrefab(r, "P_Whitebox_ExhibitSign");
        }

        // 4. 射灯柱（杆自地面接至灯头 y = 3.25）
        {
            GameObject r = Empty(null, "P_Whitebox_LampPillar", Vector3.zero);
            Cyl(r.transform, "Pillar", new Vector3(0, 1.595f, 0), new Vector3(0.1f, 1.595f, 0.1f), M("M_Steel"), true);
            Cube(r.transform, "LampHead", new Vector3(0, 3.25f, 0), new Vector3(0.25f, 0.12f, 0.25f), M("M_Emissive_Warm"), true);
            SavePrefab(r, "P_Whitebox_LampPillar");
        }

        // 5. 隔离立柱
        {
            GameObject r = Empty(null, "P_Whitebox_Stanchion", Vector3.zero);
            Cyl(r.transform, "Post", new Vector3(0, 0.5f, 0), new Vector3(0.06f, 0.5f, 0.06f), M("M_Module_Dark"), true);
            Sph(r.transform, "TopBall", new Vector3(0, 1.03f, 0), 0.07f, M("M_Accent_Red"), true);
            SavePrefab(r, "P_Whitebox_Stanchion");
        }

        // 6. 保安桌（2 台小显示器面朝 -Z）
        {
            GameObject r = Empty(null, "P_Whitebox_SecurityDesk", Vector3.zero);
            Cube(r.transform, "DeskBody", new Vector3(0, 0.475f, 0), new Vector3(2.4f, 0.95f, 0.8f), M("M_Module_Dark"), true);
            Cube(r.transform, "DeskTop", new Vector3(0, 0.98f, 0), new Vector3(2.5f, 0.06f, 0.9f), M("M_Decor_A"), true);
            Cube(r.transform, "Monitor_L", new Vector3(-0.6f, 1.2f, -0.15f), new Vector3(0.45f, 0.32f, 0.05f), M("M_Module_Dark"), true);
            Cube(r.transform, "Monitor_R", new Vector3(0.6f, 1.2f, -0.15f), new Vector3(0.45f, 0.32f, 0.05f), M("M_Module_Dark"), true);
            Cube(r.transform, "Screen_L", new Vector3(-0.6f, 1.2f, -0.18f), new Vector3(0.38f, 0.25f, 0.02f), M("M_Decor_A"), true);
            Cube(r.transform, "Screen_R", new Vector3(0.6f, 1.2f, -0.18f), new Vector3(0.38f, 0.25f, 0.02f), M("M_Decor_A"), true);
            SavePrefab(r, "P_Whitebox_SecurityDesk");
        }

        // 7. 储物架
        {
            GameObject r = Empty(null, "P_Whitebox_Shelf", Vector3.zero);
            Cube(r.transform, "ShelfBody", new Vector3(0, 1.0f, 0), new Vector3(0.6f, 2.0f, 1.6f), M("M_Module_Dark"), true);
            Cube(r.transform, "Board_Low", new Vector3(0, 0.7f, 0), new Vector3(0.55f, 0.05f, 1.5f), M("M_Wood"), true);
            Cube(r.transform, "Board_High", new Vector3(0, 1.4f, 0), new Vector3(0.55f, 0.05f, 1.5f), M("M_Wood"), true);
            SavePrefab(r, "P_Whitebox_Shelf");
        }

        // 8. 侧厅天花梁
        {
            GameObject r = Empty(null, "P_Whitebox_CeilingBeam", Vector3.zero);
            Cube(r.transform, "Beam", Vector3.zero, new Vector3(13.5f, 0.25f, 0.35f), M("M_Wood"), true);
            SavePrefab(r, "P_Whitebox_CeilingBeam");
        }

        // 9. 逃生门门框（实例放在 (0,0,15)）
        {
            GameObject r = Empty(null, "P_Whitebox_EscapeDoorFrame", Vector3.zero);
            Cube(r.transform, "LeftPost", new Vector3(-1.15f, 1.5f, 0), new Vector3(0.3f, 3.0f, 0.5f), M("M_Module_Dark"), true);
            Cube(r.transform, "RightPost", new Vector3(1.15f, 1.5f, 0), new Vector3(0.3f, 3.0f, 0.5f), M("M_Module_Dark"), true);
            Cube(r.transform, "TopBeam", new Vector3(0, 3.1f, 0), new Vector3(2.6f, 0.3f, 0.5f), M("M_Module_Dark"), true);
            SavePrefab(r, "P_Whitebox_EscapeDoorFrame");
        }

        // 10. 一榀主钢桁架（局部中心，父节点在 (0,0,z)）
        {
            GameObject r = Empty(null, "P_Whitebox_Truss", Vector3.zero);
            Cube(r.transform, "BottomChord", new Vector3(0, 11.5f, 0), new Vector3(18, 0.3f, 0.3f), M("M_Steel"), true);
            Cube(r.transform, "TopChord", new Vector3(0, 12.6f, 0), new Vector3(18, 0.3f, 0.3f), M("M_Steel"), true);
            float[] xs = { -7.5f, -4.5f, -1.5f, 1.5f, 4.5f, 7.5f };
            for (int i = 0; i < xs.Length; i++)
            {
                Cube(r.transform, "Web_" + (i + 1), new Vector3(xs[i], 12.05f, 0),
                    new Vector3(0.15f, 1.1f, 0.15f), M("M_Steel"), true);
            }
            SavePrefab(r, "P_Whitebox_Truss");
        }

        // 11. 回廊栏杆立柱（实例放在 y = 5.0，柱中心 y = 5.52）
        {
            GameObject r = Empty(null, "P_Whitebox_RailingPost", Vector3.zero);
            Cube(r.transform, "Post", new Vector3(0, 0.52f, 0), new Vector3(0.06f, 1.05f, 0.06f), M("M_Steel"), true);
            SavePrefab(r, "P_Whitebox_RailingPost");
        }
    }

    #endregion

    #region 场景搭建

    private static void BuildScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Scene scene = EditorSceneManager.GetActiveScene();

        GameObject venue = Empty(null, "Whitebox_Venue", Vector3.zero);
        Transform root = venue.transform;

        // Environment
        Transform env = Empty(root, "Environment", Vector3.zero, true).transform;
        Transform floors = Empty(env, "Floors", Vector3.zero, true).transform;
        Transform ceilings = Empty(env, "Ceilings", Vector3.zero, true).transform;
        Transform walls = Empty(env, "Walls", Vector3.zero, true).transform;
        Transform skylight = Empty(env, "Skylight", Vector3.zero, true).transform;
        Transform truss = Empty(env, "Truss", Vector3.zero, true).transform;
        Transform pendants = Empty(env, "Pendants", Vector3.zero, true).transform;

        // Gallery_2F
        Transform gallery = Empty(root, "Gallery_2F", Vector3.zero, true).transform;
        Transform slabs = Empty(gallery, "Slabs", Vector3.zero, true).transform;
        Transform railings = Empty(gallery, "Railings", Vector3.zero, true).transform;

        // Modules
        Transform modules = Empty(root, "Modules", Vector3.zero).transform;
        Transform pedestalsCollectible = Empty(modules, "Pedestals_Collectible", Vector3.zero, true).transform;
        Transform pedestalsDecor = Empty(modules, "Pedestals_Decor", Vector3.zero, true).transform;
        Transform decorExhibits = Empty(modules, "DecorExhibits", Vector3.zero, true).transform;
        Transform lampPillars = Empty(modules, "LampPillars", Vector3.zero, true).transform;
        Transform stanchions = Empty(modules, "Stanchions", Vector3.zero, true).transform;
        Transform signs = Empty(modules, "Signs", Vector3.zero, true).transform;
        Transform shelves = Empty(modules, "Shelves", Vector3.zero, true).transform;
        Transform ceilingBeams = Empty(modules, "CeilingBeams", Vector3.zero, true).transform;
        Transform breakers = Empty(modules, "Breakers", Vector3.zero).transform;
        Transform doors = Empty(modules, "Doors", Vector3.zero).transform;

        Transform exhibits = Empty(root, "Exhibits", Vector3.zero).transform;
        Transform lighting = Empty(root, "Lighting", Vector3.zero).transform;
        Transform spawnPoints = Empty(root, "SpawnPoints", Vector3.zero).transform;
        Transform triggers = Empty(root, "Triggers", Vector3.zero).transform;

        BuildFloorsAndCeilings(floors, ceilings);
        BuildWalls(walls);
        BuildSkylightAndTruss(skylight, truss, pendants);
        BuildGallery2F(slabs, railings);
        BuildMainEntrance(modules);
        BuildDoors(doors);
        BuildBreakers(breakers);
        BuildCollectibles(pedestalsCollectible, exhibits, lampPillars, stanchions, signs);
        BuildDecorExhibits(pedestalsDecor, decorExhibits, signs);
        BuildOtherModules(modules, shelves, ceilingBeams, spawnPoints, triggers);
        BuildLights(lighting);

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[WhiteboxBuilder] 已保存场景: " + ScenePath);
    }

    private static void BuildFloorsAndCeilings(Transform floors, Transform ceilings)
    {
        Material floor = M("M_Floor");
        Cube(floors, "Floor_Atrium", new Vector3(0, -0.1f, -3), new Vector3(18, 0.2f, 24), floor, true);
        Cube(floors, "Floor_LeftHall", new Vector3(-15.75f, -0.1f, -6), new Vector3(13.5f, 0.2f, 18), floor, true);
        Cube(floors, "Floor_RightHall", new Vector3(15.75f, -0.1f, -6), new Vector3(13.5f, 0.2f, 18), floor, true);
        Cube(floors, "Floor_Back", new Vector3(0, -0.1f, 12), new Vector3(18, 0.2f, 6), floor, true);

        Material ceil = M("M_Ceiling");
        Cube(ceilings, "Ceiling_LeftHall", new Vector3(-15.75f, 6.1f, -6), new Vector3(13.5f, 0.2f, 18), ceil, true);
        Cube(ceilings, "Ceiling_RightHall", new Vector3(15.75f, 6.1f, -6), new Vector3(13.5f, 0.2f, 18), ceil, true);
        Cube(ceilings, "Ceiling_Back", new Vector3(0, 5.1f, 12), new Vector3(18, 0.2f, 6), ceil, true);
    }

    private static void BuildWalls(Transform walls)
    {
        Material w = M("M_Wall");
        // 中庭墙（高 13，中心 y = 6.5）
        Cube(walls, "Wall_Atrium_South", new Vector3(0, 6.5f, -15), new Vector3(18.4f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_West_S", new Vector3(-9, 6.5f, -11.25f), new Vector3(0.4f, 13, 7.5f), w, true);
        Cube(walls, "Wall_Atrium_West_N", new Vector3(-9, 6.5f, 2.25f), new Vector3(0.4f, 13, 13.5f), w, true);
        Cube(walls, "Wall_Atrium_West_Lintel", new Vector3(-9, 8.3f, -6), new Vector3(0.4f, 9.4f, 3.0f), w, true);
        Cube(walls, "Wall_Atrium_East_S", new Vector3(9, 6.5f, -11.25f), new Vector3(0.4f, 13, 7.5f), w, true);
        Cube(walls, "Wall_Atrium_East_N", new Vector3(9, 6.5f, 2.25f), new Vector3(0.4f, 13, 13.5f), w, true);
        Cube(walls, "Wall_Atrium_East_Lintel", new Vector3(9, 8.3f, -6), new Vector3(0.4f, 9.4f, 3.0f), w, true);
        Cube(walls, "Wall_Atrium_North_W", new Vector3(-5.1f, 6.5f, 9), new Vector3(7.8f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_North_E", new Vector3(5.1f, 6.5f, 9), new Vector3(7.8f, 13, 0.4f), w, true);
        Cube(walls, "Wall_Atrium_North_Lintel", new Vector3(0, 7.9f, 9), new Vector3(2.4f, 10.2f, 0.4f), w, true);

        // 左展厅墙（高 6，中心 y = 3.0）
        Cube(walls, "Wall_Left_West", new Vector3(-22.5f, 3, -6), new Vector3(0.4f, 6, 18.4f), w, true);
        Cube(walls, "Wall_Left_South", new Vector3(-15.75f, 3, -15), new Vector3(13.5f, 6, 0.4f), w, true);
        Cube(walls, "Wall_Left_North", new Vector3(-15.75f, 3, 3), new Vector3(13.5f, 6, 0.4f), w, true);

        // 右展厅墙
        Cube(walls, "Wall_Right_East", new Vector3(22.5f, 3, -6), new Vector3(0.4f, 6, 18.4f), w, true);
        Cube(walls, "Wall_Right_South", new Vector3(15.75f, 3, -15), new Vector3(13.5f, 6, 0.4f), w, true);
        Cube(walls, "Wall_Right_North", new Vector3(15.75f, 3, 3), new Vector3(13.5f, 6, 0.4f), w, true);

        // 后台墙（高 5，中心 y = 2.5）
        Cube(walls, "Wall_Back_West", new Vector3(-9, 2.5f, 12), new Vector3(0.4f, 5, 6), w, true);
        Cube(walls, "Wall_Back_East", new Vector3(9, 2.5f, 12), new Vector3(0.4f, 5, 6), w, true);
        Cube(walls, "Wall_Back_North_W", new Vector3(-5, 2.5f, 15), new Vector3(8, 5, 0.4f), w, true);
        Cube(walls, "Wall_Back_North_E", new Vector3(5, 2.5f, 15), new Vector3(8, 5, 0.4f), w, true);
        Cube(walls, "Wall_Back_North_Lintel", new Vector3(0, 3.9f, 15), new Vector3(2.0f, 2.2f, 0.4f), w, true);
    }

    private static void BuildSkylightAndTruss(Transform skylight, Transform truss, Transform pendants)
    {
        Cube(skylight, "Skylight_Glass", new Vector3(0, 13.05f, -3), new Vector3(18, 0.1f, 24), M("M_Skylight"), true);

        int[] zs = { -12, -6, 0, 6 };
        foreach (int z in zs)
        {
            string name = z < 0 ? "Truss_Z-" + (-z) : (z == 0 ? "Truss_Z0" : "Truss_Z" + z);
            Inst(truss, "P_Whitebox_Truss", name, new Vector3(0, 0, z), true);
        }
        Cube(truss, "Beam_Long_West", new Vector3(-8.7f, 12.05f, -3), new Vector3(0.3f, 0.3f, 24), M("M_Steel"), true);
        Cube(truss, "Beam_Long_East", new Vector3(8.7f, 12.05f, -3), new Vector3(0.3f, 0.3f, 24), M("M_Steel"), true);

        Vector2[] p = {
            new Vector2(-5, -10), new Vector2(5, -10),
            new Vector2(-5, -2), new Vector2(5, -2),
            new Vector2(-5, 5), new Vector2(5, 5)
        };
        for (int i = 0; i < p.Length; i++)
        {
            GameObject root = Empty(pendants, "Pendant_" + (i + 1).ToString("00"),
                new Vector3(p[i].x, 0, p[i].y), true);
            Cyl(root.transform, "Rod", new Vector3(0, 11.8f, 0), new Vector3(0.06f, 0.6f, 0.06f), M("M_Steel"), true);
            Cube(root.transform, "Shade", new Vector3(0, 11.15f, 0), new Vector3(0.42f, 0.1f, 0.42f), M("M_Module_Dark"), true);
            Sph(root.transform, "Bulb", new Vector3(0, 10.98f, 0), 0.22f, M("M_Emissive_Warm"), true);
        }
    }

    private static void BuildGallery2F(Transform slabs, Transform railings)
    {
        Material g = M("M_Gallery");
        Cube(slabs, "Slab_West", new Vector3(-7.75f, 4.85f, -3), new Vector3(2.5f, 0.3f, 24), g, true);
        Cube(slabs, "Slab_East", new Vector3(7.75f, 4.85f, -3), new Vector3(2.5f, 0.3f, 24), g, true);
        Cube(slabs, "Slab_North", new Vector3(0, 4.85f, 7.75f), new Vector3(13, 0.3f, 2.5f), g, true);
        Cube(slabs, "Slab_South", new Vector3(0, 4.85f, -13.75f), new Vector3(13, 0.3f, 2.5f), g, true);

        Material steel = M("M_Steel");
        Cube(railings, "Rail_West", new Vector3(-6.5f, 6.05f, -3), new Vector3(0.08f, 0.1f, 24), steel, true);
        Cube(railings, "Rail_East", new Vector3(6.5f, 6.05f, -3), new Vector3(0.08f, 0.1f, 24), steel, true);
        Cube(railings, "Rail_North", new Vector3(0, 6.05f, 6.5f), new Vector3(13, 0.1f, 0.08f), steel, true);
        Cube(railings, "Rail_South", new Vector3(0, 6.05f, -12.5f), new Vector3(13, 0.1f, 0.08f), steel, true);

        // 西/东侧各 12 根（z 从 -14 到 8 每隔 2m）
        for (int z = -14; z <= 8; z += 2)
        {
            Inst(railings, "P_Whitebox_RailingPost", "Post_West_Z" + z, new Vector3(-6.5f, 5.0f, z), true);
            Inst(railings, "P_Whitebox_RailingPost", "Post_East_Z" + z, new Vector3(6.5f, 5.0f, z), true);
        }
        // 北/南侧各 7 根（x 从 -6 到 6 每隔 2m）
        for (int x = -6; x <= 6; x += 2)
        {
            Inst(railings, "P_Whitebox_RailingPost", "Post_North_X" + x, new Vector3(x, 5.0f, 6.5f), true);
            Inst(railings, "P_Whitebox_RailingPost", "Post_South_X" + x, new Vector3(x, 5.0f, -12.5f), true);
        }
    }

    private static void BuildMainEntrance(Transform modules)
    {
        GameObject root = Empty(modules, "MainEntrance", new Vector3(0, 0, -15), true);
        Material wood = M("M_Wood");
        Material steel = M("M_Steel");
        Cube(root.transform, "Door_L", new Vector3(-0.9f, 2.0f, 0.28f), new Vector3(1.75f, 4.0f, 0.12f), wood, true);
        Cube(root.transform, "Door_R", new Vector3(0.9f, 2.0f, 0.28f), new Vector3(1.75f, 4.0f, 0.12f), wood, true);
        Cube(root.transform, "Frame_Top", new Vector3(0, 4.15f, 0.28f), new Vector3(4.2f, 0.3f, 0.3f), steel, true);
        Cube(root.transform, "Frame_L", new Vector3(-2.0f, 2.2f, 0.28f), new Vector3(0.3f, 4.4f, 0.3f), steel, true);
        Cube(root.transform, "Frame_R", new Vector3(2.0f, 2.2f, 0.28f), new Vector3(0.3f, 4.4f, 0.3f), steel, true);
    }

    private static void BuildDoors(Transform doors)
    {
        GameObject backDoor = Empty(doors, "BackDoor_Lock", new Vector3(0, 0, 9));
        Cube(backDoor.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.4f, 2.8f, 0.15f), M("M_Module_Dark"), false);

        GameObject escapeDoor = Empty(doors, "EscapeDoor", new Vector3(0, 0, 15));
        Cube(escapeDoor.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.0f, 2.8f, 0.15f), M("M_Module_Dark"), false);

        Inst(doors, "P_Whitebox_EscapeDoorFrame", "EscapeDoorFrame", new Vector3(0, 0, 15), true);
    }

    private static void BuildBreakers(Transform breakers)
    {
        // 正面本地 +Z：yaw=90 朝 +X，yaw=-90 朝 -X
        Inst(breakers, "P_Whitebox_BreakerBox", "SubSwitch_Left",
            new Vector3(-22.17f, 1.4f, -6.0f), new Vector3(0, 90, 0), false);
        Inst(breakers, "P_Whitebox_BreakerBox", "SubSwitch_Right",
            new Vector3(22.17f, 1.4f, -6.0f), new Vector3(0, -90, 0), false);
        Inst(breakers, "P_Whitebox_BreakerBox", "MainSwitch",
            new Vector3(-8.67f, 1.4f, 12.0f), new Vector3(0, 90, 0), false);

        // 只让 Box 静态，SwitchHandle 保持非静态
        string[] names = { "SubSwitch_Left", "SubSwitch_Right", "MainSwitch" };
        foreach (string n in names)
        {
            Transform box = breakers.Find(n + "/Box");
            if (box != null) box.gameObject.isStatic = true;
        }
    }

    private static GameObject ExhibitRoot(Transform parent, string name, Vector3 pedPos)
    {
        GameObject root = Empty(parent, name, new Vector3(pedPos.x, 0.9f, pedPos.z));
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.size = new Vector3(0.9f, 0.9f, 0.7f);
        bc.center = new Vector3(0, 0.45f, 0);
        return root;
    }

    private static void AddSign(Transform signs, string name, Vector3 pedPos, Vector3 fwd)
    {
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        Vector3 pos = new Vector3(pedPos.x, 0, pedPos.z) + fwd.normalized * 0.55f;
        Inst(signs, "P_Whitebox_ExhibitSign", name, pos, new Vector3(0, yaw, 0), true);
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
        Cube(stanchions, "Rail_" + idx + "_XN", new Vector3(pedPos.x, 1.0f, pedPos.z - 0.75f),
            new Vector3(1.5f, 0.03f, 0.03f), M("M_Module_Dark"), true);
        Cube(stanchions, "Rail_" + idx + "_XP", new Vector3(pedPos.x, 1.0f, pedPos.z + 0.75f),
            new Vector3(1.5f, 0.03f, 0.03f), M("M_Module_Dark"), true);
        Cube(stanchions, "Rail_" + idx + "_ZW", new Vector3(pedPos.x - 0.75f, 1.0f, pedPos.z),
            new Vector3(0.03f, 0.03f, 1.5f), M("M_Module_Dark"), true);
        Cube(stanchions, "Rail_" + idx + "_ZE", new Vector3(pedPos.x + 0.75f, 1.0f, pedPos.z),
            new Vector3(0.03f, 0.03f, 1.5f), M("M_Module_Dark"), true);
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
        string[] pedNames = {
            "Pedestal_01_XianYuWang", "Pedestal_02_SighCactus", "Pedestal_03_Router",
            "Pedestal_04_WhiteChicken", "Pedestal_05_BittenNugget", "Pedestal_06_NaiDan"
        };
        Vector3[] signFwd = {
            new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            new Vector3(-1, 0, 0), new Vector3(-1, 0, 0),
            new Vector3(0, 0, -1), new Vector3(0, 0, -1)
        };
        Vector2[] lampPos = {
            new Vector2(-14.65f, -11), new Vector2(-14.65f, -1),
            new Vector2(14.65f, -11), new Vector2(14.65f, -1),
            new Vector2(-2.4f, 11.5f), new Vector2(2.4f, 11.5f)
        };

        for (int i = 0; i < 6; i++)
        {
            string idx = (i + 1).ToString("00");
            Inst(pedestals, "P_Whitebox_Pedestal", pedNames[i], pedPos[i], true);
            AddSign(signs, "Sign_" + idx, pedPos[i], signFwd[i]);
            AddStanchionSet(stanchions, idx, pedPos[i]);
            Inst(lampPillars, "P_Whitebox_LampPillar", "LampPillar_" + idx,
                new Vector3(lampPos[i].x, 0, lampPos[i].y), true);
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

        // ① 咸鱼王
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_01_XianYuWang", pedPos[0]);
            Transform t = r.transform;
            Cube(t, "FishBody", new Vector3(0, 0.22f, 0), new Vector3(0.85f, 0.2f, 0.32f), ex);
            CubeR(t, "FishTail", new Vector3(-0.52f, 0.27f, 0), new Vector3(0.24f, 0.24f, 0.1f), new Vector3(0, 0, 45), ex);
            Sph(t, "Eye_L", new Vector3(0.3f, 0.3f, 0.1f), 0.09f, white);
            Sph(t, "Eye_R", new Vector3(0.3f, 0.3f, -0.1f), 0.09f, white);
        }

        // ② 叹气仙人掌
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

        // ③ 冒烟 Wi-Fi 路由器
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_03_Router", pedPos[2]);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.06f, 0), new Vector3(0.6f, 0.12f, 0.4f), ex);
            CylR(t, "Antenna_L", new Vector3(-0.2f, 0.42f, -0.16f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(15, 0, 0), dark);
            CylR(t, "Antenna_R", new Vector3(0.2f, 0.42f, -0.16f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(-15, 0, 0), dark);
            Sph(t, "Indicator", new Vector3(0.18f, 0.14f, 0.17f), 0.08f, glow);
        }

        // ④ 一只白羽鸡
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

        // ⑤ 被咬了一口的鸡块
        {
            GameObject r = ExhibitRoot(exhibits, "Exhibit_05_BittenNugget", pedPos[4]);
            Transform t = r.transform;
            Sph(t, "NuggetBody", new Vector3(0, 0.2f, 0), new Vector3(0.62f, 0.34f, 0.46f), ex);
            Sph(t, "Bump_A", new Vector3(-0.15f, 0.28f, 0.1f), 0.28f, ex);
            Sph(t, "Bump_B", new Vector3(0.14f, 0.24f, -0.12f), 0.26f, ex);
            Sph(t, "BiteMark", new Vector3(0.26f, 0.3f, 0.14f), 0.3f, bite);
        }

        // ⑥ 奶蛋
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
    }

    #region 20 件装饰展品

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

        // 9 件"展台"类装饰展品的展台 + 展牌（Sign_07 … Sign_15）
        Vector3[] decPed = {
            new Vector3(-7.0f, 0.45f, -9.5f),   // 01
            new Vector3(-7.0f, 0.45f, -1.5f),   // 03
            new Vector3(7.0f, 0.45f, -1.5f),    // 04
            new Vector3(5.0f, 0.45f, -12.6f),   // 08
            new Vector3(-11.8f, 0.45f, -12.8f), // 12
            new Vector3(-11.8f, 0.45f, 0.8f),   // 13
            new Vector3(20.0f, 0.45f, -7.0f),   // 15
            new Vector3(20.0f, 0.45f, -2.5f),   // 16
            new Vector3(-5.5f, 0.45f, 13.0f)    // 19
        };
        Vector3[] decSignFwd = {
            new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(-1, 0, 0),
            new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, -1),
            new Vector3(-1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, -1)
        };
        for (int i = 0; i < decPed.Length; i++)
        {
            Inst(pedestals, "P_Whitebox_Pedestal", "Pedestal_Decor_" + (i + 1).ToString("00"), decPed[i], true);
            AddSign(signs, "Sign_" + (i + 7).ToString("00"), decPed[i], decSignFwd[i]);
        }

        // 01 加班台灯（展台）
        {
            GameObject r = Empty(decor, "Decor_01_DeskLamp", new Vector3(-7.0f, 0.9f, -9.5f), true);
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
                Cube(t, "Chair_" + (i + 1), new Vector3(chairs[i].x, 0.225f, chairs[i].y),
                    new Vector3(0.42f, 0.45f, 0.42f), da, true);
        }

        // 03 打卡机（展台）
        {
            GameObject r = Empty(decor, "Decor_03_ClockMachine", new Vector3(-7.0f, 0.9f, -1.5f), true);
            Transform t = r.transform;
            Cyl(t, "Post", new Vector3(0, 0.25f, 0), new Vector3(0.18f, 0.25f, 0.18f), steel, true);
            Cube(t, "Body", new Vector3(0, 0.55f, 0), new Vector3(0.55f, 0.3f, 0.28f), da, true);
            Cube(t, "Screen", new Vector3(0, 0.58f, 0.145f), new Vector3(0.32f, 0.16f, 0.02f), green, true);
            Sph(t, "TopLight", new Vector3(0, 0.75f, 0), 0.06f, red, true);
        }

        // 04 巨型咖啡杯（展台）
        {
            GameObject r = Empty(decor, "Decor_04_CoffeeCup", new Vector3(7.0f, 0.9f, -1.5f), true);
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
                    Cube(t, "Badge_" + i + "_" + j, new Vector3(bx[i], by[j], 0.07f),
                        new Vector3(0.22f, 0.3f, 0.03f), db, true);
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

        // 08 打工人奖杯（展台）
        {
            GameObject r = Empty(decor, "Decor_08_Trophy", new Vector3(5.0f, 0.9f, -12.6f), true);
            Transform t = r.transform;
            Cube(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(0.42f, 0.14f, 0.42f), dark, true);
            Cyl(t, "Cup", new Vector3(0, 0.35f, 0), new Vector3(0.3f, 0.15f, 0.3f), ex, true);
            Cube(t, "Handle_L", new Vector3(-0.2f, 0.38f, 0), new Vector3(0.06f, 0.18f, 0.05f), ex, true);
            Cube(t, "Handle_R", new Vector3(0.2f, 0.38f, 0), new Vector3(0.06f, 0.18f, 0.05f), ex, true);
            Cyl(t, "Rim", new Vector3(0, 0.52f, 0), new Vector3(0.34f, 0.02f, 0.34f), ex, true);
        }

        // 09 空冰箱（落地）
        {
            GameObject r = Empty(decor, "Decor_09_EmptyFridge", new Vector3(-20.0f, 0, -11.5f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.8f, 0), new Vector3(0.75f, 1.6f, 0.65f), db, true);
            Cube(t, "Door_Upper", new Vector3(0, 1.25f, 0.35f), new Vector3(0.72f, 0.7f, 0.05f), da, true);
            CubeR(t, "Door_Lower", new Vector3(0.25f, 0.45f, 0.38f), new Vector3(0.72f, 0.8f, 0.05f), new Vector3(0, 30, 0), da, true);
            Cube(t, "Handle_Upper", new Vector3(0.28f, 1.25f, 0.39f), new Vector3(0.04f, 0.25f, 0.05f), steel, true);
            CubeR(t, "Handle_Lower", new Vector3(0.53f, 0.45f, 0.42f), new Vector3(0.04f, 0.25f, 0.05f), new Vector3(0, 30, 0), steel, true);
        }

        // 10 洗衣机（落地）
        {
            GameObject r = Empty(decor, "Decor_10_Washer", new Vector3(-20.0f, 0, -7.0f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.425f, 0), new Vector3(0.7f, 0.85f, 0.65f), db, true);
            CylR(t, "RoundDoor", new Vector3(0, 0.45f, 0.34f), new Vector3(0.42f, 0.02f, 0.42f), new Vector3(90, 0, 0), da, true);
            Cube(t, "Panel", new Vector3(0, 0.78f, 0.33f), new Vector3(0.6f, 0.12f, 0.02f), dark, true);
            Sph(t, "Indicator", new Vector3(0.22f, 0.78f, 0.35f), 0.05f, red, true);
        }

        // 11 沙发土豆（落地）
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

        // 12 泡面塔（展台）
        {
            GameObject r = Empty(decor, "Decor_12_NoodleTower", new Vector3(-11.8f, 0.9f, -12.8f), true);
            Transform t = r.transform;
            float[] ys = { 0.065f, 0.195f, 0.325f, 0.455f, 0.585f };
            for (int i = 0; i < 5; i++)
            {
                float dx = (i % 2 == 0) ? 0.03f : -0.03f;
                CylR(t, "Cup_" + (i + 1), new Vector3(dx, ys[i], -dx), new Vector3(0.36f, 0.065f, 0.36f),
                    new Vector3(0, 15 * i, 0), db, true);
            }
            Sph(t, "Lid", new Vector3(0, 0.68f, 0), new Vector3(0.28f, 0.1f, 0.28f), red, true);
        }

        // 13 外卖山（展台）
        {
            GameObject r = Empty(decor, "Decor_13_TakeoutMountain", new Vector3(-11.8f, 0.9f, 0.8f), true);
            Transform t = r.transform;
            float[] xs = { -0.3f, 0, 0.3f, -0.15f, 0.15f, 0 };
            float[] ys = { 0.1f, 0.1f, 0.1f, 0.3f, 0.3f, 0.5f };
            float[] rots = { 12, -15, 18, -10, 20, 14 };
            for (int i = 0; i < 6; i++)
                CubeR(t, "Box_" + (i + 1), new Vector3(xs[i], ys[i], 0), new Vector3(0.3f, 0.2f, 0.3f),
                    new Vector3(0, rots[i], 0), db, true);
        }

        // 14 老式电脑（落地）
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

        // 15 碎屏手机（展台）
        {
            GameObject r = Empty(decor, "Decor_15_CrackPhone", new Vector3(20.0f, 0.9f, -7.0f), true);
            Transform t = r.transform;
            CubeR(t, "Body", new Vector3(0, 0.14f, 0), new Vector3(0.42f, 0.03f, 0.85f), new Vector3(18, 0, 0), dark, true);
            CubeR(t, "Screen", new Vector3(0, 0.162f, 0), new Vector3(0.38f, 0.02f, 0.78f), new Vector3(18, 0, 0), da, true);
            CubeR(t, "Crack_1", new Vector3(-0.06f, 0.18f, -0.05f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, 15, 0), dark, true);
            CubeR(t, "Crack_2", new Vector3(0.05f, 0.18f, 0.06f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, -25, 0), dark, true);
            CubeR(t, "Crack_3", new Vector3(0, 0.18f, 0.12f), new Vector3(0.02f, 0.012f, 0.32f), new Vector3(18, 40, 0), dark, true);
        }

        // 16 1% 充电宝（展台）
        {
            GameObject r = Empty(decor, "Decor_16_PowerBank", new Vector3(20.0f, 0.9f, -2.5f), true);
            Transform t = r.transform;
            Cube(t, "Body", new Vector3(0, 0.1f, 0), new Vector3(0.5f, 0.2f, 0.3f), da, true);
            Cube(t, "Battery_1", new Vector3(0.12f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), glowRed, true);
            Cube(t, "Battery_2", new Vector3(0.04f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Battery_3", new Vector3(-0.04f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Battery_4", new Vector3(-0.12f, 0.1f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), dark, true);
            Cube(t, "Port", new Vector3(0.255f, 0.1f, 0), new Vector3(0.02f, 0.03f, 0.08f), dark, true);
        }

        // 17 工位隔板（落地）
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

        // 18 摸鱼鱼缸（落地）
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

        // 19 拖把桶（展台）
        {
            GameObject r = Empty(decor, "Decor_19_MopBucket", new Vector3(-5.5f, 0.9f, 13.0f), true);
            Transform t = r.transform;
            Cyl(t, "Bucket", new Vector3(0, 0.175f, 0), new Vector3(0.4f, 0.175f, 0.4f), da, true);
            CylR(t, "MopHandle", new Vector3(0.1f, 0.55f, 0), new Vector3(0.04f, 0.55f, 0.04f), new Vector3(0, 0, 20), wood, true);
            Cube(t, "MopHead", new Vector3(0.28f, 0.97f, 0), new Vector3(0.2f, 0.12f, 0.14f), db, true);
        }

        // 20 值班折叠床（落地）
        {
            GameObject r = Empty(decor, "Decor_20_Cot", new Vector3(5.5f, 0, 13.0f), true);
            Transform t = r.transform;
            Cube(t, "BedBoard", new Vector3(0, 0.38f, 0), new Vector3(1.8f, 0.1f, 0.7f), da, true);
            foreach (float x in new[] { -0.82f, 0.82f })
                foreach (float z in new[] { -0.28f, 0.28f })
                    Cube(t, "Leg", new Vector3(x, 0.165f, z), new Vector3(0.05f, 0.33f, 0.05f), steel, true);
            Cube(t, "Pillow", new Vector3(-0.6f, 0.48f, 0), new Vector3(0.4f, 0.1f, 0.35f), db, true);
            CylR(t, "BlanketRoll", new Vector3(0.45f, 0.5f, 0), new Vector3(0.25f, 0.25f, 0.25f),
                new Vector3(0, 0, 90), db, true);
        }
    }

    #endregion

    private static void BuildOtherModules(Transform modules, Transform shelves, Transform ceilingBeams,
        Transform spawnPoints, Transform triggers)
    {
        Inst(modules, "P_Whitebox_SecurityDesk", "SecurityDesk", new Vector3(5.0f, 0, 7.3f), true);

        Inst(shelves, "P_Whitebox_Shelf", "Shelf_01", new Vector3(8.1f, 0, 10.5f), true);
        Inst(shelves, "P_Whitebox_Shelf", "Shelf_02", new Vector3(8.1f, 0, 13.0f), true);

        float[] beamZ = { -13.5f, -9f, -4.5f, 0f };
        for (int i = 0; i < beamZ.Length; i++)
        {
            Inst(ceilingBeams, "P_Whitebox_CeilingBeam", "Beam_Left_" + (i + 1),
                new Vector3(-15.75f, 5.7f, beamZ[i]), true);
            Inst(ceilingBeams, "P_Whitebox_CeilingBeam", "Beam_Right_" + (i + 1),
                new Vector3(15.75f, 5.7f, beamZ[i]), true);
        }

        Empty(spawnPoints, "PlayerSpawn", new Vector3(0, 0, -13));

        GameObject escapeZone = Empty(triggers, "EscapeZone", new Vector3(0, 1.5f, 14.2f));
        BoxCollider bc = escapeZone.AddComponent<BoxCollider>();
        bc.size = new Vector3(2.2f, 3.0f, 1.0f);
        bc.isTrigger = true;
    }

    private static void BuildLights(Transform lighting)
    {
        GameObject key = Empty(lighting, "Light_Key", new Vector3(0, 8, -3), new Vector3(50, -30, 0));
        Light kl = key.AddComponent<Light>();
        kl.type = LightType.Directional;
        kl.intensity = 0.5f;
        kl.shadows = LightShadows.Soft;

        Color warm = Hex("#FFF4E0");
        AddPoint(lighting, "Light_Atrium_01", new Vector3(0, 9.5f, -11), 26, 1.3f, warm);
        AddPoint(lighting, "Light_Atrium_02", new Vector3(0, 9.5f, -4), 26, 1.3f, warm);
        AddPoint(lighting, "Light_Atrium_03", new Vector3(0, 9.5f, 3), 26, 1.3f, warm);

        AddPoint(lighting, "Light_Left_01", new Vector3(-19, 5.2f, -11), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Left_02", new Vector3(-12.5f, 5.2f, -11), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Left_03", new Vector3(-19, 5.2f, -1), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Left_04", new Vector3(-12.5f, 5.2f, -1), 12, 0.9f, Color.white);

        AddPoint(lighting, "Light_Right_01", new Vector3(19, 5.2f, -11), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Right_02", new Vector3(12.5f, 5.2f, -11), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Right_03", new Vector3(19, 5.2f, -1), 12, 0.9f, Color.white);
        AddPoint(lighting, "Light_Right_04", new Vector3(12.5f, 5.2f, -1), 12, 0.9f, Color.white);

        AddPoint(lighting, "Light_Back_01", new Vector3(-4, 4.2f, 12), 9, 0.9f, Color.white);
        AddPoint(lighting, "Light_Back_02", new Vector3(4, 4.2f, 12), 9, 0.9f, Color.white);

        Color emergency = Hex("#6EF2C0");
        AddPoint(lighting, "Light_Emergency_Left", new Vector3(-11, 3.2f, -8.2f), 6, 0.7f, emergency);
        AddPoint(lighting, "Light_Emergency_Right", new Vector3(11, 3.2f, -8.2f), 6, 0.7f, emergency);
        AddPoint(lighting, "Light_Emergency_Escape", new Vector3(0, 3.2f, 13.8f), 6, 0.7f, emergency);
    }

    private static void AddPoint(Transform parent, string name, Vector3 pos, float range, float intensity, Color color)
    {
        GameObject go = Empty(parent, name, pos);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
    }

    #endregion

    private static void LogStats()
    {
        Transform venue = GameObject.Find("Whitebox_Venue") == null ? null : GameObject.Find("Whitebox_Venue").transform;
        int renderers = 0, lights = 0, colliders = 0, staticCount = 0, total = 0;
        GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>();
        foreach (GameObject go in all)
        {
            total++;
            if (go.GetComponent<Renderer>() != null) renderers++;
            if (go.GetComponent<Light>() != null) lights++;
            if (go.GetComponent<Collider>() != null) colliders++;
            if (go.isStatic) staticCount++;
        }
        int Count(Transform group)
        {
            if (group == null) return 0;
            int n = 0;
            for (int i = 0; i < group.childCount; i++) n++;
            return n;
        }
        Transform Modules(string name) { return venue == null ? null : venue.Find("Modules/" + name); }
        Transform Env(string name) { return venue == null ? null : venue.Find("Environment/" + name); }

        Debug.Log("[WhiteboxBuilder] v2 完成 | 场景=" + ScenePath +
                  " | 总物体=" + total + " | Renderer=" + renderers +
                  " | 灯光=" + lights + " | Collider=" + colliders +
                  " | Static=" + staticCount + " | 材质=" + Mats.Count + " | 预制体=11");
        Debug.Log("[WhiteboxBuilder] 分组统计 | Walls=" + Count(Env("Walls")) +
                  " | Floors=" + Count(Env("Floors")) + " | Ceilings=" + Count(Env("Ceilings")) +
                  " | Truss=" + Count(Env("Truss")) + " | Pendants=" + Count(Env("Pendants")) +
                  " | GallerySlabs=" + Count(venue == null ? null : venue.Find("Gallery_2F/Slabs")) +
                  " | RailingPosts=" + Count(venue == null ? null : venue.Find("Gallery_2F/Railings")));
        Debug.Log("[WhiteboxBuilder] 模块统计 | CollectibleExhibits=" + Count(venue == null ? null : venue.Find("Exhibits")) +
                  " | Pedestals_Collectible=" + Count(Modules("Pedestals_Collectible")) +
                  " | Pedestals_Decor=" + Count(Modules("Pedestals_Decor")) +
                  " | DecorExhibits=" + Count(Modules("DecorExhibits")) +
                  " | Signs=" + Count(Modules("Signs")) +
                  " | LampPillars=" + Count(Modules("LampPillars")) +
                  " | StanchionPosts=" + Count(Modules("Stanchions")) +
                  " | Shelves=" + Count(Modules("Shelves")) +
                  " | CeilingBeams=" + Count(Modules("CeilingBeams")) +
                  " | Breakers=" + Count(Modules("Breakers")) +
                  " | Doors=" + Count(Modules("Doors")));
    }
}
