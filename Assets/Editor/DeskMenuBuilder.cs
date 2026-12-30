using System.Collections.Generic;
using MidnightMuseum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class DeskMenuBuilder
{
    private const string MenuPath = "Tools/午夜跑路博物馆/生成桌面开始界面";
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const string VenueScene = "Assets/Scenes/GameScene.unity";
    private const string MatDir = "Assets/Materials/Menu";
    private const string VersionKey = "MM_DeskMenuVersion";
    private const int BuildVersion = 9;
    // 开始界面已经过手动美术打磨（MenuPolishSetup），禁止加载时自动 NewScene 重建覆盖；只能在菜单手动执行。
    private const bool AutoRebuildOnLoad = false;

    private static bool _building;

    static DeskMenuBuilder()
    {
        if (AutoRebuildOnLoad && EditorPrefs.GetInt(VersionKey, 0) < BuildVersion)
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }
    }

    private static void OnEditorUpdate()
    {
        EditorApplication.update -= OnEditorUpdate;
        if (_building) return;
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
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Scene active = SceneManager.GetActiveScene();

            Dictionary<string, Material> mats = CreateMaterials();
            BuildEnvironment(active, mats);
            Camera cam = BuildCamera(active);
            BuildLighting(active);
            GameObject nameplate = BuildNameplate(mats);
            BuildProps(mats);

            List<PaperButton> papers = BuildPaperButtons(mats);
            List<PaperButton> allButtons = new List<PaperButton>(papers);
            TextMesh textVolume, textSensitivity;
            GameObject gallery = BuildGalleryFolder(mats, allButtons);
            GameObject settings = BuildSettingsForm(mats, allButtons,
                out textVolume, out textSensitivity);

            MainMenuController ctrl = SetupController(cam, gallery, settings,
                nameplate, textVolume, textSensitivity, papers, allButtons);

            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            SceneManager.MoveGameObjectToScene(es, active);

            EditorSceneManager.SaveScene(active, MenuScene);
            ConfigureBuildSettings();
            EditorPrefs.SetInt(VersionKey, BuildVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[DeskMenuBuilder] 桌面开始界面已生成：" + MenuScene
                + " | 值班室铭牌 + 3 张 3D 纸片 + 档案夹图鉴 + 登记表设置 + 16:9 相机");
        }
        finally
        {
            _building = false;
        }
    }

    // ---------------- 材质（Unlit 纯色，规避本机 URP Lit 光照伪影） ----------------

    private static Dictionary<string, Material> CreateMaterials()
    {
        Dictionary<string, Material> mats = new Dictionary<string, Material>();
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/Materials", "Menu");

        CreateMat(mats, "DeskTop", "#6B4F3A", 0f, false);
        CreateMat(mats, "DeskBody", "#4A3728", 0f, false);
        CreateMat(mats, "Floor", "#2A2C30", 0f, false);
        CreateMat(mats, "Wall", "#23262E", 0f, false);
        CreateMat(mats, "Paper", "#F2E8D0", 0f, false);
        CreateMat(mats, "PaperAccent", "#E8C87A", 0f, false);
        CreateMat(mats, "Form", "#E8E2D2", 0f, false);
        CreateMat(mats, "Folder", "#5C4638", 0f, false);
        CreateMat(mats, "Ink", "#2B2B2B", 0f, false);
        CreateMat(mats, "RedSeal", "#C83E3E", 0f, false);
        CreateMat(mats, "PropDark", "#3A3D45", 0f, false);
        CreateMat(mats, "PropMetal", "#7A808A", 0f, false);
        CreateMat(mats, "Coffee", "#3B2418", 0f, false);
        CreateMat(mats, "ScreenGlow", "#7EC8E3", 0f, false);
        CreateMat(mats, "LampGlow", "#FFE08A", 0f, false);
        CreateMat(mats, "DeskLight", "#8A6A4C", 0f, false);
        return mats;
    }

    private static void CreateMat(Dictionary<string, Material> mats, string key, string hex, float emission, bool glow)
    {
        string path = MatDir + "/M_" + key + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Color c;
        ColorUtility.TryParseHtmlString(hex, out c);
        mat.color = c;
        mats[key] = mat;
    }

    // ---------------- 环境、相机、灯光 ----------------

    private static void BuildEnvironment(Scene active, Dictionary<string, Material> mats)
    {
        GameObject env = Root("Menu_Environment", active);

        Cube(env.transform, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(12f, 0.1f, 12f), mats["Floor"]);
        Cube(env.transform, "Wall_Back", new Vector3(0f, 1.75f, -2.2f), new Vector3(12f, 3.5f, 0.2f), mats["Wall"]);

        Cube(env.transform, "Desk_Body", new Vector3(0f, 0.355f, 0f), new Vector3(3.3f, 0.71f, 1.7f), mats["DeskBody"]);
        Cube(env.transform, "Desk_Top", new Vector3(0f, 0.75f, 0f), new Vector3(3.4f, 0.08f, 1.8f), mats["DeskTop"]);
        Cube(env.transform, "Desk_FrontTrim", new Vector3(0f, 0.73f, 0.91f), new Vector3(3.4f, 0.12f, 0.03f), mats["DeskBody"]);

        // 用一层浅色薄片模拟台灯照亮的桌面区域（不依赖光照，稳定可控）
        GameObject pool = Cylinder(env.transform, "Desk_LightPool", new Vector3(-0.85f, 0.791f, -0.18f),
            new Vector3(1.55f, 0.001f, 1.15f), mats["DeskLight"]);
        RemoveCollider(pool);
    }

    private static Camera BuildCamera(Scene active)
    {
        GameObject go = new GameObject("MainMenuCamera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        cam.allowHDR = false;
        cam.aspect = 16f / 9f;
        go.AddComponent<PhysicsRaycaster>();

        Vector3 pos = new Vector3(0f, 2.55f, 2.15f);
        Vector3 look = new Vector3(0f, 0.78f, 0f);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
        SceneManager.MoveGameObjectToScene(go, active);
        return cam;
    }

    private static void BuildLighting(Scene active)
    {
        // Unlit 材质不依赖灯光；保留一盏弱主光以便后续切换为 Lit 时仍有基础照明
        GameObject lights = Root("Menu_Lighting", active);
        GameObject keyGo = new GameObject("Light_Key");
        keyGo.transform.SetParent(lights.transform, false);
        keyGo.transform.rotation = Quaternion.Euler(50f, -25f, 0f);
        Light key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = new Color(0.85f, 0.9f, 1f, 1f);
        key.intensity = 0.4f;
        key.shadows = LightShadows.None;
    }

    // ---------------- 铭牌标题 ----------------

    private static GameObject BuildNameplate(Dictionary<string, Material> mats)
    {
        GameObject plate = new GameObject("Nameplate_Title");
        plate.transform.position = new Vector3(0f, 0.81f, -0.72f);

        RemoveCollider(Cube(plate.transform, "Base", new Vector3(0f, 0.02f, 0f),
            new Vector3(1.56f, 0.04f, 0.24f), mats["PropDark"]));

        GameObject facePivot = new GameObject("FacePivot");
        facePivot.transform.SetParent(plate.transform, false);
        facePivot.transform.localPosition = new Vector3(0f, 0.20f, 0f);
        facePivot.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        RemoveCollider(Cube(facePivot.transform, "Face", Vector3.zero,
            new Vector3(1.45f, 0.34f, 0.04f), mats["PaperAccent"]));

        // 标题使用美术字 Logo（Sprite 导入，PPU 256 → 1024x256 贴图为 4x1 世界单位）
        Sprite logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StartScene/Logo/UI_Title_Logo.png");
        if (logoSprite != null)
        {
            GameObject logo = new GameObject("Title_Logo");
            logo.transform.SetParent(facePivot.transform, false);
            // 相机在 +Z 侧看向 -Z，绕 Y 转 180° 使文字不左右镜像
            logo.transform.localPosition = new Vector3(0f, 0f, 0.028f);
            logo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            logo.transform.localScale = new Vector3(0.37f, 0.37f, 1f);
            SpriteRenderer sr = logo.AddComponent<SpriteRenderer>();
            sr.sprite = logoSprite;
            sr.sortingOrder = 0;
        }
        else
        {
            // 兜底：Logo 缺失时仍保留原来的纯文字标题
            AddTextMesh(facePivot.transform, "Text_Title", "午夜跑路博物馆", 50, 0.032f, mats["Ink"].color,
                new Vector3(0f, 0f, 0.026f), new Vector3(0f, 180f, 0f), TextAlignment.Center);
        }
        return plate;
    }

    // ---------------- 桌面道具 ----------------

    private static void BuildProps(Dictionary<string, Material> mats)
    {
        GameObject props = new GameObject("Desk_Props");

        GameObject lamp = new GameObject("DeskLamp");
        lamp.transform.SetParent(props.transform, false);
        lamp.transform.position = new Vector3(-1.35f, 0.79f, -0.42f);
        RemoveCollider(Cylinder(lamp.transform, "Base", new Vector3(0f, 0.015f, 0f),
            new Vector3(0.18f, 0.015f, 0.18f), mats["PropDark"]));
        RemoveCollider(Cylinder(lamp.transform, "Stem", new Vector3(0f, 0.18f, 0f),
            new Vector3(0.025f, 0.18f, 0.025f), mats["PropMetal"]));
        GameObject shade = Cylinder(lamp.transform, "Shade", new Vector3(0.08f, 0.36f, 0f),
            new Vector3(0.16f, 0.09f, 0.16f), mats["LampGlow"]);
        shade.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        RemoveCollider(shade);

        GameObject mon = new GameObject("Monitor");
        mon.transform.SetParent(props.transform, false);
        mon.transform.position = new Vector3(1.28f, 0.79f, -0.48f);
        mon.transform.localRotation = Quaternion.Euler(0f, -20f, 0f);
        RemoveCollider(Cube(mon.transform, "Base", new Vector3(0f, 0.01f, 0f),
            new Vector3(0.28f, 0.02f, 0.18f), mats["PropDark"]));
        RemoveCollider(Cube(mon.transform, "Stand", new Vector3(0f, 0.08f, 0f),
            new Vector3(0.05f, 0.14f, 0.05f), mats["PropMetal"]));
        RemoveCollider(Cube(mon.transform, "Body", new Vector3(0f, 0.26f, 0f),
            new Vector3(0.46f, 0.30f, 0.04f), mats["PropDark"]));
        RemoveCollider(Cube(mon.transform, "Screen", new Vector3(0f, 0.26f, 0.025f),
            new Vector3(0.40f, 0.24f, 0.01f), mats["ScreenGlow"]));

        GameObject cup = new GameObject("CoffeeCup");
        cup.transform.SetParent(props.transform, false);
        cup.transform.position = new Vector3(-1.42f, 0.79f, 0.45f);
        RemoveCollider(Cylinder(cup.transform, "Mug", new Vector3(0f, 0.07f, 0f),
            new Vector3(0.09f, 0.07f, 0.09f), mats["Paper"]));
        RemoveCollider(Cylinder(cup.transform, "Coffee", new Vector3(0f, 0.141f, 0f),
            new Vector3(0.082f, 0.001f, 0.082f), mats["Coffee"]));

        GameObject radio = new GameObject("WalkieTalkie");
        radio.transform.SetParent(props.transform, false);
        radio.transform.position = new Vector3(1.38f, 0.79f, 0.42f);
        radio.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
        RemoveCollider(Cube(radio.transform, "Body", new Vector3(0f, 0.11f, 0f),
            new Vector3(0.10f, 0.22f, 0.06f), mats["PropDark"]));
        RemoveCollider(Cylinder(radio.transform, "Antenna", new Vector3(0.03f, 0.30f, 0f),
            new Vector3(0.008f, 0.09f, 0.008f), mats["PropMetal"]));

        GameObject roster = Cube(props.transform, "DutyRoster", new Vector3(0f, 0.793f, -0.32f),
            new Vector3(0.56f, 0.004f, 0.32f), mats["Paper"]);
        roster.transform.localRotation = Quaternion.Euler(0f, 3f, 0f);
        RemoveCollider(roster);

        GameObject torch = Cylinder(props.transform, "Flashlight", new Vector3(-1.14f, 0.82f, 0.56f),
            new Vector3(0.035f, 0.13f, 0.035f), mats["PropMetal"]);
        torch.transform.localRotation = Quaternion.Euler(0f, 24f, 90f);
        RemoveCollider(torch);
    }

    // ---------------- 三张 3D 纸片按钮 ----------------

    private static List<PaperButton> BuildPaperButtons(Dictionary<string, Material> mats)
    {
        List<PaperButton> list = new List<PaperButton>();
        list.Add(CreatePaper("Paper_StartGame", "开始游戏", PaperButton.PaperAction.StartGame,
            new Vector3(-0.72f, 0.82f, 0.18f), new Vector3(20f, 8f, 0f), mats["Paper"], mats["RedSeal"], 44));
        list.Add(CreatePaper("Paper_Gallery", "图鉴", PaperButton.PaperAction.Gallery,
            new Vector3(0.68f, 0.82f, 0.12f), new Vector3(20f, -9f, 3f), mats["Paper"], mats["Ink"], 44));
        list.Add(CreatePaper("Paper_Settings", "设置", PaperButton.PaperAction.Settings,
            new Vector3(-0.02f, 0.82f, 0.50f), new Vector3(20f, -2f, -3f), mats["Paper"], mats["Ink"], 44));
        return list;
    }

    private static PaperButton CreatePaper(string name, string caption, PaperButton.PaperAction action,
        Vector3 pos, Vector3 rot, Material paperMat, Material textMat, int fontSize)
    {
        GameObject go = new GameObject(name);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(rot);

        GameObject meshGo = Cube(go.transform, "PaperMesh", Vector3.zero,
            new Vector3(0.62f, 0.008f, 0.36f), paperMat);
        Object.DestroyImmediate(meshGo.GetComponent<BoxCollider>());
        go.AddComponent<BoxCollider>().size = new Vector3(0.62f, 0.008f, 0.36f);

        if (action == PaperButton.PaperAction.StartGame)
        {
            RemoveCollider(Cube(go.transform, "Seal", new Vector3(0.22f, 0.007f, -0.12f),
                new Vector3(0.12f, 0.003f, 0.05f), textMat));
        }

        // 纸片标签优先使用美术字 Logo（与 LabelLogoSetup 的缩放/偏移保持一致），缺图时回退纯文字
        Sprite labelSprite = null;
        float logoScale = 0f;
        Vector3 logoOffset = new Vector3(0f, 0.008f, 0f);
        switch (action)
        {
            case PaperButton.PaperAction.StartGame:
                labelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StartScene/Logo/UI_Label_StartGame.png");
                logoScale = 0.049f;
                logoOffset = new Vector3(0f, 0.008f, 0f);
                break;
            case PaperButton.PaperAction.Gallery:
                labelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StartScene/Logo/UI_Label_Gallery.png");
                logoScale = 0.0388f;
                logoOffset = new Vector3(0.021f, 0.008f, -0.032f);
                break;
            case PaperButton.PaperAction.Settings:
                labelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StartScene/Logo/UI_Label_Settings.png");
                logoScale = 0.0385f;
                logoOffset = new Vector3(-0.013f, 0.008f, -0.033f);
                break;
        }
        if (labelSprite != null)
        {
            GameObject label = new GameObject("Label_Logo");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = logoOffset;
            label.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            label.transform.localScale = new Vector3(logoScale, logoScale, 1f);
            SpriteRenderer lsr = label.AddComponent<SpriteRenderer>();
            lsr.sprite = labelSprite;
            lsr.sortingOrder = 0;
        }
        else
        {
            AddTextMesh(go.transform, "Text_Label", caption, fontSize, 0.022f, textMat.color,
                new Vector3(0f, 0.008f, 0f), new Vector3(90f, 180f, 0f), TextAlignment.Center);
        }

        PaperButton btn = go.AddComponent<PaperButton>();
        btn.action = action;
        return btn;
    }

    // ---------------- 档案夹（图鉴） ----------------

    private static GameObject BuildGalleryFolder(Dictionary<string, Material> mats, List<PaperButton> allButtons)
    {
        GameObject panel = new GameObject("Panel_Gallery");
        panel.transform.position = new Vector3(0f, 1.20f, -0.18f);
        panel.transform.rotation = Quaternion.Euler(-35f, 0f, 0f);

        RemoveCollider(Cube(panel.transform, "FolderCover", new Vector3(0f, 0f, -0.015f),
            new Vector3(1.62f, 1.06f, 0.02f), mats["Folder"]));
        RemoveCollider(Cube(panel.transform, "FolderPage", Vector3.zero,
            new Vector3(1.52f, 0.96f, 0.01f), mats["Form"]));

        AddTextMesh(panel.transform, "Header", "展品图鉴", 40, 0.028f, mats["Ink"].color,
            new Vector3(0f, 0.40f, 0.015f), new Vector3(0f, 180f, 0f), TextAlignment.Center);

        string[] entries = new string[]
        {
            "01  咸鱼王 —— 躺平界的绝对王者",
            "02  叹气仙人掌 —— 工位精神图腾",
            "03  冒烟 Wi-Fi 路由器 —— 断网焦虑实体化",
            "04  一只白羽鸡 —— 被工作薅成白切鸡",
            "05  被咬了一口的鸡块 —— 工资被生活咬掉一口",
            "06  奶蛋 —— 软乎乎地拒绝一切加班"
        };
        for (int i = 0; i < entries.Length; i++)
        {
            float y = 0.25f - i * 0.11f;
            AddTextMesh(panel.transform, "Entry_" + (i + 1), entries[i], 26, 0.018f, mats["Ink"].color,
                new Vector3(0f, y, 0.015f), new Vector3(0f, 180f, 0f), TextAlignment.Center);
        }

        allButtons.Add(Add3DButton(panel.transform, "Btn_Close", "合上",
            new Vector3(0f, -0.41f, 0.018f), new Vector3(0.34f, 0.10f, 0.01f),
            mats["RedSeal"], Color.white, 30, 0.030f, PaperButton.PaperAction.ClosePanel));

        panel.SetActive(false);
        return panel;
    }

    // ---------------- 登记表（设置） ----------------

    private static GameObject BuildSettingsForm(Dictionary<string, Material> mats, List<PaperButton> allButtons,
        out TextMesh textVolume, out TextMesh textSensitivity)
    {
        GameObject panel = new GameObject("Panel_Settings");
        panel.transform.position = new Vector3(0f, 1.14f, -0.18f);
        panel.transform.rotation = Quaternion.Euler(-35f, 0f, 0f);

        RemoveCollider(Cube(panel.transform, "FormBoard", new Vector3(0f, 0f, -0.012f),
            new Vector3(1.18f, 0.88f, 0.02f), mats["Folder"]));
        RemoveCollider(Cube(panel.transform, "FormPage", Vector3.zero,
            new Vector3(1.12f, 0.82f, 0.01f), mats["Form"]));

        AddTextMesh(panel.transform, "Header", "值班登记表", 38, 0.026f, mats["Ink"].color,
            new Vector3(0f, 0.32f, 0.015f), new Vector3(0f, 180f, 0f), TextAlignment.Center);

        textVolume = AddTextMesh(panel.transform, "Value_Volume", "音量  100%", 24, 0.016f, mats["Ink"].color,
            new Vector3(-0.05f, 0.17f, 0.015f), new Vector3(0f, 180f, 0f), TextAlignment.Center);
        allButtons.Add(Add3DButton(panel.transform, "Btn_VolumeDown", "－",
            new Vector3(0.44f, 0.17f, 0.018f), new Vector3(0.11f, 0.09f, 0.01f),
            mats["PaperAccent"], mats["Ink"].color, 34, 0.032f, PaperButton.PaperAction.VolumeDown));
        allButtons.Add(Add3DButton(panel.transform, "Btn_VolumeUp", "＋",
            new Vector3(-0.44f, 0.17f, 0.018f), new Vector3(0.11f, 0.09f, 0.01f),
            mats["PaperAccent"], mats["Ink"].color, 34, 0.032f, PaperButton.PaperAction.VolumeUp));

        textSensitivity = AddTextMesh(panel.transform, "Value_Sensitivity", "鼠标灵敏度  2.0", 24, 0.016f, mats["Ink"].color,
            new Vector3(-0.05f, 0.01f, 0.015f), new Vector3(0f, 180f, 0f), TextAlignment.Center);
        allButtons.Add(Add3DButton(panel.transform, "Btn_SensDown", "－",
            new Vector3(0.44f, 0.01f, 0.018f), new Vector3(0.11f, 0.09f, 0.01f),
            mats["PaperAccent"], mats["Ink"].color, 34, 0.032f, PaperButton.PaperAction.SensitivityDown));
        allButtons.Add(Add3DButton(panel.transform, "Btn_SensUp", "＋",
            new Vector3(-0.44f, 0.01f, 0.018f), new Vector3(0.11f, 0.09f, 0.01f),
            mats["PaperAccent"], mats["Ink"].color, 34, 0.032f, PaperButton.PaperAction.SensitivityUp));

        allButtons.Add(Add3DButton(panel.transform, "Btn_Close", "合上",
            new Vector3(0f, -0.30f, 0.018f), new Vector3(0.32f, 0.08f, 0.01f),
            mats["RedSeal"], Color.white, 30, 0.028f, PaperButton.PaperAction.ClosePanel));

        panel.SetActive(false);
        return panel;
    }

    private static PaperButton Add3DButton(Transform parent, string name, string caption, Vector3 localPos,
        Vector3 size, Material bg, Color textColor, int fontSize, float charSize, PaperButton.PaperAction action)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Cube(go.transform, "ButtonMesh", Vector3.zero, size, bg);
        AddTextMesh(go.transform, "Text", caption, fontSize, charSize, textColor,
            new Vector3(0f, 0f, size.z * 0.5f + 0.008f), new Vector3(0f, 180f, 0f), TextAlignment.Center);
        PaperButton btn = go.AddComponent<PaperButton>();
        btn.action = action;
        return btn;
    }

    // ---------------- 组装与保存 ----------------

    private static MainMenuController SetupController(Camera cam, GameObject gallery, GameObject settings,
        GameObject nameplate, TextMesh textVolume, TextMesh textSensitivity,
        List<PaperButton> papers, List<PaperButton> allButtons)
    {
        GameObject go = new GameObject("Menu_Controller");
        MainMenuController ctrl = go.AddComponent<MainMenuController>();
        ctrl.menuCamera = cam;
        ctrl.panelGallery = gallery;
        ctrl.panelSettings = settings;
        ctrl.hideWhenPanelOpen = new GameObject[] { nameplate };
        ctrl.textVolume = textVolume;
        ctrl.textSensitivity = textSensitivity;

        GameObject[] mainPaperGOs = new GameObject[papers.Count];
        for (int i = 0; i < papers.Count; i++) mainPaperGOs[i] = papers[i].gameObject;
        ctrl.mainPapers = mainPaperGOs;

        foreach (PaperButton b in allButtons) b.controller = ctrl;
        return ctrl;
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
        {
            new EditorBuildSettingsScene(MenuScene, true),
            new EditorBuildSettingsScene(VenueScene, true)
        };
    }

    // ---------------- 通用工具 ----------------

    private static GameObject Root(string name, Scene scene)
    {
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    private static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Cylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }

    private static TextMesh AddTextMesh(Transform parent, string name, string content, int fontSize,
        float charSize, Color color, Vector3 localPos, Vector3 localEuler, TextAlignment align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.text = content;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.color = color;
        tm.alignment = align;
        tm.anchor = TextAnchor.MiddleCenter;
        return tm;
    }
}
