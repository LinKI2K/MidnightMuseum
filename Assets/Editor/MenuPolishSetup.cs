using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 《午夜跑路博物馆》开始界面 P0 静帧美术打磨（一次性手动/自动执行，幂等）：
/// 1) 渲染接回馆内管线：URP Lit 材质 + 冷月光/暖台灯 Spot + 环境光 + Global Volume 后处理
/// 2) 桌面道具替换为馆内 Decor FBX（台灯/老电脑/咖啡杯/碎屏手机/充电宝/打卡机），删除积木旧道具
/// 3) 三张纸片换纸纹贴图 + 大小层级（开始游戏最大最近），红章用印章贴图并让位，删除空白 DutyRoster
/// 4) 相机降到低机位 3/4 值班台，背景墙加软木板便签
/// 注意：DeskMenuBuilder 已禁用自动重建，只能在菜单手动执行。
/// </summary>
[InitializeOnLoad]
public static class MenuPolishSetup
{
    private const string MenuPath = "Tools/午夜跑路博物馆/开始界面优化/应用 P0 美术打磨";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string VersionKey = "MM_MenuPolishVersion";
    private const int CurrentVersion = 5;
    private const float DeskY = 0.79f;
    private const string MatDir = "Assets/Materials/Menu/Polish";

    private static readonly Dictionary<string, Material> Lit = new Dictionary<string, Material>();

    static MenuPolishSetup()
    {
        if (EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion)
            EditorApplication.update += AutoRun;
    }

    private static void AutoRun()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= AutoRun;
        if (EditorPrefs.GetInt(VersionKey, 0) >= CurrentVersion) return;

        Scene active = SceneManager.GetActiveScene();
        if (active.path != MenuScenePath)
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);

        Apply();
    }

    [MenuItem(MenuPath)]
    public static void ApplyFromMenu()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.path != MenuScenePath)
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        Apply();
    }

    private static void Apply()
    {
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/Materials/Menu", "Polish");

        CreateLitMaterials();
        ApplyEnvironment();
        ApplyNameplateAndPanels();
        ApplyPaperButtons();
        ApplyProps();
        ApplyWallNotes();
        ApplyLighting();
        ApplyCameraAndPost();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        Debug.Log("[MenuPolishSetup] P0 静帧美术打磨完成并已保存 MainMenu.unity");
    }

    // ---------------- 材质 ----------------

    private static void CreateLitMaterials()
    {
        MakeLit("DeskTop", "#8A5A36", 0.22f);
        MakeLit("DeskBody", "#5A3D28", 0.12f);
        MakeLit("DeskTrim", "#4A3121", 0.14f);
        MakeLit("Floor", "#2B2521", 0.10f);
        MakeLit("Wall", "#7A5E45", 0.05f);
        MakeLit("Paper", "#E6D9BC", 0.10f);
        MakeLit("PaperAccent", "#E2C272", 0.16f);
        MakeLit("Form", "#E4DCC6", 0.10f);
        MakeLit("Folder", "#5C3F2C", 0.16f);
        MakeLit("RedSeal", "#C83E3E", 0.20f);
        MakeLit("Nameplate", "#D9A84E", 0.28f);
    }

    private static void MakeLit(string key, string hex, float smoothness)
    {
        string path = MatDir + "/M_Polish_" + key + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        Color c;
        ColorUtility.TryParseHtmlString(hex, out c);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        mat.color = c;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        Lit[key] = mat;
    }

    private static Material MakeUnlitTex(string name, string texPath, Color tint)
    {
        string path = MatDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        mat.color = tint;
        mat.renderQueue = 2000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject FindDeep(string path)
    {
        string[] parts = path.Split('/');
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != parts[0]) continue;
            Transform cur = root.transform;
            for (int i = 1; i < parts.Length; i++)
            {
                cur = cur.Find(parts[i]);
                if (cur == null) return null;
            }
            return cur.gameObject;
        }
        return null;
    }

    private static void Assign(string path, Material mat)
    {
        GameObject go = FindDeep(path);
        if (go == null) { Debug.LogWarning("[MenuPolishSetup] 未找到物体: " + path); return; }
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) { Debug.LogWarning("[MenuPolishSetup] 无 Renderer: " + path); return; }
        r.sharedMaterial = mat;
        EditorUtility.SetDirty(r);
    }

    // ---------------- 环境 / 铭牌 / 面板 ----------------

    private static void ApplyEnvironment()
    {
        Assign("Menu_Environment/Floor", Lit["Floor"]);
        Assign("Menu_Environment/Wall_Back", Lit["Wall"]);
        Assign("Menu_Environment/Desk_Body", Lit["DeskBody"]);
        Assign("Menu_Environment/Desk_Top", Lit["DeskTop"]);
        Assign("Menu_Environment/Desk_FrontTrim", Lit["DeskTrim"]);

        GameObject pool = FindDeep("Menu_Environment/Desk_LightPool");
        if (pool != null) Object.DestroyImmediate(pool);
    }

    private static void ApplyNameplateAndPanels()
    {
        Material woodDark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Whitebox/M_Wood_Dark.mat");
        if (woodDark != null) Assign("Nameplate_Title/Base", woodDark);
        Assign("Nameplate_Title/FacePivot/Face", Lit["Nameplate"]);

        Assign("Panel_Gallery/FolderCover", Lit["Folder"]);
        Assign("Panel_Gallery/FolderPage", Lit["Paper"]);
        Assign("Panel_Gallery/Btn_Close/ButtonMesh", Lit["RedSeal"]);
        Assign("Panel_Settings/FormBoard", Lit["Folder"]);
        Assign("Panel_Settings/FormPage", Lit["Form"]);
        foreach (string b in new[] { "Btn_Close", "Btn_VolumeUp", "Btn_VolumeDown", "Btn_SensUp", "Btn_SensDown" })
        {
            Material m = b == "Btn_Close" ? Lit["RedSeal"] : Lit["PaperAccent"];
            Assign("Panel_Settings/" + b + "/ButtonMesh", m);
        }
    }

    // ---------------- 三张纸片按钮 ----------------

    private static void ApplyPaperButtons()
    {
        Material startMat = MakeUnlitTex("M_Polish_PaperStart", "Assets/UI/StartScene/Papers/T_Paper_Note_Yellow.png", new Color(0.93f, 0.93f, 0.93f, 1f));
        Material galleryMat = MakeUnlitTex("M_Polish_PaperGallery", "Assets/UI/StartScene/Papers/T_Paper_Note_White.png", new Color(0.93f, 0.93f, 0.93f, 1f));
        Material settingsMat = MakeUnlitTex("M_Polish_PaperSettings", "Assets/UI/StartScene/Papers/T_Paper_Note_Blue.png", new Color(0.93f, 0.93f, 0.93f, 1f));

        SetupPaper("Paper_StartGame", 0.76f, 0.44f, new Vector3(-0.50f, 0.815f, 0.54f), new Vector3(20f, 6f, -2f),
            startMat, 0.055f, new Vector3(0.010f, 0.008f, -0.006f));
        SetupPaper("Paper_Gallery", 0.58f, 0.34f, new Vector3(0.68f, 0.815f, 0.04f), new Vector3(20f, -8f, 2f),
            galleryMat, 0.0366f, new Vector3(0.012f, 0.008f, -0.028f));
        SetupPaper("Paper_Settings", 0.58f, 0.34f, new Vector3(0.05f, 0.815f, 0.14f), new Vector3(20f, -3f, -3f),
            settingsMat, 0.0364f, new Vector3(0.010f, 0.008f, -0.031f));

        // 红章：贴印章纹理纸，落在左上角不压字
        GameObject startGo = FindDeep("Paper_StartGame");
        if (startGo != null)
        {
            Transform seal = startGo.transform.Find("Seal");
            if (seal != null)
            {
                Material sealMat = MakeUnlitTex("M_Polish_Seal", "Assets/UI/StartScene/Papers/T_Btn_RedStamp.png", Color.white);
                seal.localPosition = new Vector3(0.30f, 0.007f, -0.168f);
                seal.localRotation = Quaternion.Euler(0f, -8f, 0f);
                seal.localScale = new Vector3(0.115f, 0.003f, 0.050f);
                Renderer sr = seal.GetComponent<Renderer>();
                if (sr != null) { sr.sharedMaterial = sealMat; EditorUtility.SetDirty(sr); }
            }
        }

        // 空白纸 DutyRoster 直接撤掉
        GameObject roster = FindDeep("Desk_Props/DutyRoster");
        if (roster != null) Object.DestroyImmediate(roster);
    }

    private static void SetupPaper(string name, float w, float d, Vector3 pos, Vector3 euler, Material mat, float labelScale, Vector3 labelOffset)
    {
        GameObject go = FindDeep(name);
        if (go == null) { Debug.LogWarning("[MenuPolishSetup] 未找到纸片: " + name); return; }
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(euler);

        Transform mesh = go.transform.Find("PaperMesh");
        if (mesh != null)
        {
            mesh.localPosition = Vector3.zero;
            mesh.localScale = new Vector3(w, 0.008f, d);
            Renderer mr = mesh.GetComponent<Renderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                EditorUtility.SetDirty(mr);
            }
        }

        BoxCollider bc = go.GetComponent<BoxCollider>();
        if (bc != null) bc.size = new Vector3(w, 0.008f, d);

        Transform label = go.transform.Find("Label_Logo");
        if (label != null)
        {
            label.localPosition = labelOffset;
            label.localRotation = Quaternion.Euler(90f, 180f, 0f);
            label.localScale = new Vector3(labelScale, labelScale, 1f);
            SpriteRenderer sr = label.GetComponent<SpriteRenderer>();
            if (sr != null) { sr.sortingOrder = 1; EditorUtility.SetDirty(sr); }
            EditorUtility.SetDirty(label);
        }
        EditorUtility.SetDirty(go);
    }

    // ---------------- 桌面道具（馆内 Decor FBX） ----------------

    private static void ApplyProps()
    {
        Transform parent = GameObject.Find("Desk_Props").transform;
        foreach (string oldName in new[] { "DeskLamp", "Monitor", "CoffeeCup", "WalkieTalkie", "Flashlight" })
        {
            Transform t = parent.Find(oldName);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        SpawnDecor(parent, "Decor_DeskLamp", "Decor_01_DeskLamp", new Vector3(1.10f, DeskY, -0.38f), 0f, 0.62f);
        SpawnDecor(parent, "Decor_OldPC", "Decor_14_OldPC", new Vector3(-1.12f, DeskY, -0.45f), 25f, 0.37f);
        SpawnDecor(parent, "Decor_ClockMachine", "Decor_03_ClockMachine", new Vector3(-1.36f, DeskY, 0.04f), 45f, 0.38f);
        SpawnDecor(parent, "Decor_CoffeeCup", "Decor_04_CoffeeCup", new Vector3(1.08f, DeskY, 0.46f), 15f, 0.50f);
        SpawnDecor(parent, "Decor_CrackPhone", "Decor_15_CrackPhone", new Vector3(-1.12f, DeskY, 0.42f), 30f, 0.36f, true);
        SpawnDecor(parent, "Decor_PowerBank", "Decor_16_PowerBank", new Vector3(-0.93f, DeskY, 0.66f), 15f, 0.30f);
    }

    private static void SpawnDecor(Transform parent, string shellName, string assetName, Vector3 pos, float yaw, float scale, bool flat = false)
    {
        string prefabPath = "Assets/Models/Decor/" + assetName + ".fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning("[MenuPolishSetup] 未找到 FBX: " + prefabPath); return; }

        Transform existing = parent.Find(shellName);
        GameObject shell = existing != null ? existing.gameObject : new GameObject(shellName);
        shell.transform.SetParent(parent, false);
        shell.transform.position = pos;
        shell.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        shell.transform.localScale = Vector3.one * scale;

        Transform model = shell.transform.Find("Model");
        if (model == null)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Model";
            inst.transform.SetParent(shell.transform, false);
            model = inst.transform;
        }

        // FBX 为 Z-up：默认绕 X 转 -90° 立起来让高度朝 +Y，底部天然落在 y=0；
        // flat = true 时不转，模型平躺在桌面（原厚度中心在 0，抬高半厚度避免穿桌）。
        model.localPosition = flat ? new Vector3(0f, 0.145f, 0f) : Vector3.zero;
        model.localRotation = flat ? Quaternion.identity : Quaternion.Euler(-90f, 0f, 0f);
        model.localScale = Vector3.one;

        foreach (Collider c in shell.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            EditorUtility.SetDirty(r);
        }
        EditorUtility.SetDirty(shell);
    }

    // ---------------- 背景软木板便签 ----------------

    private static void ApplyWallNotes()
    {
        GameObject env = GameObject.Find("Menu_Environment");
        if (env == null) return;

        Material y = MakeUnlitTex("M_Polish_WallNote_Yellow", "Assets/UI/StartScene/Papers/T_Paper_Note_Yellow.png", new Color(0.74f, 0.68f, 0.55f, 1f));
        Material w = MakeUnlitTex("M_Polish_WallNote_White", "Assets/UI/StartScene/Papers/T_Paper_Note_White.png", new Color(0.78f, 0.74f, 0.68f, 1f));
        Material b = MakeUnlitTex("M_Polish_WallNote_Blue", "Assets/UI/StartScene/Papers/T_Paper_Note_Blue.png", new Color(0.55f, 0.62f, 0.70f, 1f));

        Transform root = env.transform.Find("Wall_Notes");
        if (root == null)
        {
            GameObject rgo = new GameObject("Wall_Notes");
            rgo.transform.SetParent(env.transform, false);
            root = rgo.transform;
        }

        // 壁面在 z = -2.2 厚 0.2 -> 正面 z ≈ -2.09；便签贴在其前方
        AddWallNote(root, "Note_01", -1.50f, 1.195f, 0.26f, 0.15f, 6f, y);
        AddWallNote(root, "Note_02", -1.16f, 1.035f, 0.22f, 0.13f, -7f, w);
        AddWallNote(root, "Note_03", -0.68f, 1.235f, 0.20f, 0.12f, 9f, b);
        AddWallNote(root, "Note_04", 0.25f, 1.245f, 0.20f, 0.12f, 5f, b);
        AddWallNote(root, "Note_05", 0.60f, 1.225f, 0.24f, 0.14f, -5f, y);
        AddWallNote(root, "Note_06", 0.96f, 1.145f, 0.26f, 0.15f, 8f, w);
        AddWallNote(root, "Note_07", 1.45f, 1.025f, 0.22f, 0.13f, -8f, y);
        AddWallNote(root, "Note_08", 1.58f, 1.225f, 0.22f, 0.13f, -4f, w);
    }

    private static void AddWallNote(Transform parent, string name, float x, float y, float w, float h, float rotZ, Material mat)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, -2.082f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = new Vector3(w, h, 0.008f);
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ---------------- 灯光 / 环境光 ----------------

    private static void ApplyLighting()
    {
        Transform lights = GameObject.Find("Menu_Lighting").transform;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.38f, 0.33f, 0.28f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.25f, 0.22f, 0.19f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.11f, 0.09f, 0.075f, 1f);

        // 冷月光：从前上方偏右打来，照亮墙面与桌面
        GameObject keyGo = GameObject.Find("Menu_Lighting/Light_Key");
        if (keyGo == null)
        {
            keyGo = new GameObject("Light_Key");
            keyGo.transform.SetParent(lights, false);
        }
        Light key = keyGo.GetComponent<Light>();
        if (key == null) key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = new Color(0.75f, 0.843f, 0.918f, 1f);
        key.intensity = 1.55f;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.65f;
        Vector3 keyDir = new Vector3(-0.38f, -0.50f, -0.62f).normalized;
        keyGo.transform.rotation = Quaternion.LookRotation(keyDir, Vector3.up);

        // 暖台灯 Spot
        Transform spotT = lights.Find("Light_DeskSpot");
        GameObject spotGo = spotT != null ? spotT.gameObject : new GameObject("Light_DeskSpot");
        spotGo.transform.SetParent(lights, false);
        spotGo.transform.position = new Vector3(0.985f, 1.29f, -0.22f);
        spotGo.transform.rotation = Quaternion.LookRotation((new Vector3(0.0f, 0.79f, 0.28f) - spotGo.transform.position).normalized, Vector3.up);
        Light spot = spotGo.GetComponent<Light>();
        if (spot == null) spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.816f, 0.541f, 1f);
        spot.intensity = 5.0f;
        spot.range = 6.5f;
        spot.spotAngle = 82f;
        spot.innerSpotAngle = 46f;
        spot.shadows = LightShadows.Soft;
        spot.shadowStrength = 0.8f;
        EditorUtility.SetDirty(spot);

        // 灯罩附近一点暖补光，避免灯体自身全暗
        Transform fillT = lights.Find("Light_LampFill");
        GameObject fillGo = fillT != null ? fillT.gameObject : new GameObject("Light_LampFill");
        fillGo.transform.SetParent(lights, false);
        fillGo.transform.position = new Vector3(1.05f, 1.12f, -0.28f);
        Light fill = fillGo.GetComponent<Light>();
        if (fill == null) fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(1f, 0.80f, 0.52f, 1f);
        fill.intensity = 1.1f;
        fill.range = 1.8f;
        fill.shadows = LightShadows.None;
        EditorUtility.SetDirty(fill);
        EditorUtility.SetDirty(key);
        EditorUtility.SetDirty(keyGo);
    }

    // ---------------- 相机与后处理 ----------------

    private static void ApplyCameraAndPost()
    {
        GameObject camGo = GameObject.Find("MainMenuCamera");
        if (camGo == null) { Debug.LogWarning("[MenuPolishSetup] 未找到 MainMenuCamera"); return; }
        Camera cam = camGo.GetComponent<Camera>();
        Vector3 pos = new Vector3(0.30f, 1.98f, 2.36f);
        Vector3 look = new Vector3(0.0f, 0.80f, 0.04f);
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
        cam.fieldOfView = 37f;
        cam.allowHDR = true;
        cam.backgroundColor = new Color(0.055f, 0.05f, 0.045f, 1f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            EditorUtility.SetDirty(data);
        }
        EditorUtility.SetDirty(cam);
        EditorUtility.SetDirty(camGo);

        // 馆内同款 Global Volume 后处理
        Transform lightingRoot = GameObject.Find("Menu_Lighting").transform;
        Transform vt = lightingRoot.Find("Global Volume");
        GameObject volGo = vt != null ? vt.gameObject : new GameObject("Global Volume");
        volGo.transform.SetParent(lightingRoot, false);
        volGo.transform.localPosition = Vector3.zero;
        Volume vol = volGo.GetComponent<Volume>();
        if (vol == null) vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.weight = 1f;
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/MuseumNightVolumeProfile.asset");
        if (profile != null) vol.sharedProfile = profile;
        else Debug.LogWarning("[MenuPolishSetup] 未找到 MuseumNightVolumeProfile.asset");
        EditorUtility.SetDirty(vol);
    }
}