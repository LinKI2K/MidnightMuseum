using System.Collections.Generic;
using MidnightMuseum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MainMenuBuilder
{
    private const string MenuPath = "Tools/午夜跑路博物馆/生成开始界面";
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const string VenueScene = "Assets/Scenes/Whitebox.unity";
    private const string VersionKey = "MM_MenuBuilderVersion";
    private const int BuildVersion = 4;

    private static bool _building;

    static MainMenuBuilder()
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

            GameObject backdrop = CreateVenueBackdrop(active);
            Camera cam = CreateCamera(backdrop);
            Canvas canvas = CreateCanvas(cam);

            RectTransform root = canvas.GetComponent<RectTransform>();
            CreateDimOverlay(root);
            CreateTitle(root);
            CreateMainButtons(root);
            CreateGalleryPanel(root);
            CreateSettingsPanel(root);

            MainMenuController ctrl = root.gameObject.AddComponent<MainMenuController>();
            ctrl.menuCamera = cam;
            ctrl.btnStart = FindChild<Button>(root, "Btn_StartGame");
            ctrl.btnGallery = FindChild<Button>(root, "Btn_Gallery");
            ctrl.btnSettings = FindChild<Button>(root, "Btn_Settings");
            ctrl.panelGallery = FindChild(root, "Panel_Gallery").gameObject;
            ctrl.panelSettings = FindChild(root, "Panel_Settings").gameObject;
            ctrl.btnGalleryClose = FindChild<Button>(root, "Panel_Gallery/Btn_Close");
            ctrl.btnSettingsClose = FindChild<Button>(root, "Panel_Settings/Btn_Close");
            ctrl.sliderVolume = FindChild<Slider>(root, "Panel_Settings/Slider_Volume");
            ctrl.sliderSensitivity = FindChild<Slider>(root, "Panel_Settings/Slider_Sensitivity");
            ctrl.dropdownQuality = FindChild<Dropdown>(root, "Panel_Settings/Dropdown_Quality");

            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
            SceneManager.MoveGameObjectToScene(eventSystem, active);

            EditorSceneManager.SaveScene(active, MenuScene);
            ConfigureBuildSettings();
            EditorPrefs.SetInt(VersionKey, BuildVersion);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MainMenuBuilder] 开始界面已生成: " + MenuScene + " | 16:9 相机 + 实景场馆背景 + 3 个功能按钮 + 图鉴/设置面板");
        }
        finally
        {
            _building = false;
        }
    }

    private static GameObject CreateVenueBackdrop(Scene targetScene)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(VenueScene) == null)
        {
            Debug.LogWarning("[MainMenuBuilder] 未找到 " + VenueScene + "，开始界面将使用纯色背景");
            return null;
        }

        Scene venue = EditorSceneManager.OpenScene(VenueScene, OpenSceneMode.Additive);
        GameObject venueRoot = null;
        foreach (GameObject go in venue.GetRootGameObjects())
        {
            if (go.name == "Whitebox_Venue")
            {
                venueRoot = go;
                break;
            }
        }

        GameObject backdrop = null;
        if (venueRoot != null)
        {
            backdrop = Object.Instantiate(venueRoot);
            backdrop.name = "Venue_Backdrop";
            SceneManager.MoveGameObjectToScene(backdrop, targetScene);

            foreach (Collider c in backdrop.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (Transform t in backdrop.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = true;
        }

        EditorSceneManager.CloseScene(venue, true);
        return backdrop;
    }

    private static Camera CreateCamera(GameObject backdrop)
    {
        GameObject go = new GameObject("MainMenuCamera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f, 1f);
        cam.fieldOfView = 58f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        cam.aspect = 16f / 9f;

        // 从左区西南角望向两个展台、展牌、射灯柱与北墙发光背板
        Vector3 pos = new Vector3(-10.6f, 2.15f, -4.4f);
        Vector3 look = new Vector3(-15.5f, 1.25f, 1.8f);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
        return cam;
    }

    private static Canvas CreateCanvas(Camera cam)
    {
        GameObject go = new GameObject("MainMenuCanvas");
        const float planeDistance = 1f;
        go.transform.position = cam.transform.position + cam.transform.forward * planeDistance;
        go.transform.rotation = cam.transform.rotation;

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = planeDistance;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static void CreateDimOverlay(RectTransform root)
    {
        Image img = AddImage(root, "DimOverlay", Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        img.color = new Color(0.03f, 0.04f, 0.07f, 0.58f);
        img.raycastTarget = false;
    }

    private static void CreateTitle(RectTransform root)
    {
        // 标题位于水平居中、纵向约 72%（y = +240 / 1080）
        AddText(root, "Title", "午夜跑路博物馆", 88, new Color(1f, 0.878f, 0.541f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 240f), new Vector2(1400f, 140f),
            TextAnchor.MiddleCenter, true);

        Image line = AddImage(root, "TitleDivider", new Color(1f, 0.878f, 0.541f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(560f, 3f));
        line.raycastTarget = false;
    }

    private static void CreateMainButtons(RectTransform root)
    {
        AddButton(root, "Btn_StartGame", "开始游戏", new Vector2(0f, 62f), new Vector2(360f, 84f),
            new Color(0.878f, 0.282f, 0.282f, 1f), Color.white, 40, true);
        AddButton(root, "Btn_Gallery", "图鉴", new Vector2(0f, -48f), new Vector2(360f, 74f),
            new Color(0.227f, 0.239f, 0.271f, 0.95f), new Color(1f, 0.878f, 0.541f, 1f), 34, false);
        AddButton(root, "Btn_Settings", "设置", new Vector2(0f, -148f), new Vector2(360f, 74f),
            new Color(0.227f, 0.239f, 0.271f, 0.95f), new Color(1f, 0.878f, 0.541f, 1f), 34, false);
    }

    private static void CreateGalleryPanel(RectTransform root)
    {
        RectTransform panel = AddPanel(root, "Panel_Gallery", new Vector2(1180f, 760f));
        AddText(panel, "Header", "展品图鉴", 52, new Color(1f, 0.878f, 0.541f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1000f, 80f),
            TextAnchor.MiddleCenter, true);

        string[] entries = new string[]
        {
            "01  咸鱼王        —— 躺平界的绝对王者，用一身咸味对抗周一。",
            "02  叹气仙人掌    —— 工位精神图腾，靠吸收叹息进行光合作用。",
            "03  冒烟 Wi-Fi 路由器 —— 断网焦虑实体化，信号满格却连不上人生。",
            "04  一只白羽鸡    —— 被工作薅成白切鸡，依然坚持准时打卡。",
            "05  被咬了一口的鸡块 —— 工资被生活咬掉一口，剩下的还要自己消化。",
            "06  奶蛋          —— 奶蛙系衍生形象，软乎乎地拒绝一切加班。"
        };

        for (int i = 0; i < entries.Length; i++)
        {
            float y = -175f - i * 82f;
            Image row = AddImage(panel, "Row_" + (i + 1), new Color(0.16f, 0.17f, 0.2f, 0.9f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1020f, 62f));
            row.raycastTarget = false;
            AddText(panel, "Entry_" + (i + 1), entries[i], 25, new Color(0.93f, 0.93f, 0.94f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(990f, 56f),
                TextAnchor.MiddleLeft, false);
        }

        AddButton(panel, "Btn_Close", "返回", new Vector2(0f, -320f), new Vector2(220f, 60f),
            new Color(0.878f, 0.282f, 0.282f, 0.95f), Color.white, 28, true);
    }

    private static void CreateSettingsPanel(RectTransform root)
    {
        RectTransform panel = AddPanel(root, "Panel_Settings", new Vector2(820f, 620f));
        AddText(panel, "Header", "设置", 52, new Color(1f, 0.878f, 0.541f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 80f),
            TextAnchor.MiddleCenter, true);

        CreateSliderRow(panel, "Volume", "音量", -190f);
        CreateSliderRow(panel, "Sensitivity", "鼠标灵敏度", -300f);

        AddText(panel, "Label_Quality", "画质", 30, new Color(0.93f, 0.93f, 0.94f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-230f, -405f), new Vector2(220f, 60f),
            TextAnchor.MiddleLeft, false);

        GameObject ddGo = new GameObject("Dropdown_Quality");
        ddGo.transform.SetParent(panel, false);
        RectTransform ddRect = ddGo.AddComponent<RectTransform>();
        ddRect.anchorMin = new Vector2(0.5f, 1f);
        ddRect.anchorMax = new Vector2(0.5f, 1f);
        ddRect.pivot = new Vector2(0.5f, 0.5f);
        ddRect.anchoredPosition = new Vector2(90f, -405f);
        ddRect.sizeDelta = new Vector2(340f, 58f);
        Image ddBg = ddGo.AddComponent<Image>();
        ddBg.color = new Color(0.18f, 0.19f, 0.23f, 1f);
        Dropdown dd = ddGo.AddComponent<Dropdown>();
        dd.targetGraphic = ddBg;

        GameObject caption = new GameObject("Caption");
        caption.transform.SetParent(ddRect, false);
        RectTransform capRect = caption.AddComponent<RectTransform>();
        capRect.anchorMin = Vector2.zero;
        capRect.anchorMax = Vector2.one;
        capRect.offsetMin = new Vector2(16f, 2f);
        capRect.offsetMax = new Vector2(-16f, -2f);
        Text capText = caption.AddComponent<Text>();
        capText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        capText.fontSize = 26;
        capText.color = Color.white;
        capText.alignment = TextAnchor.MiddleLeft;
        dd.captionText = capText;

        dd.template = CreateDropdownTemplate(ddRect);
        dd.itemText = dd.template.GetComponentInChildren<Text>(true);

        List<Dropdown.OptionData> options = new List<Dropdown.OptionData>();
        foreach (string q in QualitySettings.names) options.Add(new Dropdown.OptionData(q));
        dd.options = options;
        dd.value = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, options.Count - 1));

        AddButton(panel, "Btn_Close", "返回", new Vector2(0f, -250f), new Vector2(220f, 60f),
            new Color(0.878f, 0.282f, 0.282f, 0.95f), Color.white, 28, true);
    }

    private static RectTransform CreateDropdownTemplate(RectTransform ddRect)
    {
        GameObject tpl = new GameObject("Template");
        tpl.transform.SetParent(ddRect, false);
        RectTransform tr = tpl.AddComponent<RectTransform>();
        tr.anchorMin = new Vector2(0f, 0f);
        tr.anchorMax = new Vector2(1f, 0f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.anchoredPosition = new Vector2(0f, -4f);
        tr.sizeDelta = new Vector2(0f, 220f);
        Image tplBg = tpl.AddComponent<Image>();
        tplBg.color = new Color(0.12f, 0.13f, 0.17f, 1f);
        ScrollRect scroll = tpl.AddComponent<ScrollRect>();
        tpl.SetActive(false);

        GameObject vp = new GameObject("Viewport");
        vp.transform.SetParent(tpl.transform, false);
        RectTransform vpr = vp.AddComponent<RectTransform>();
        vpr.anchorMin = Vector2.zero;
        vpr.anchorMax = Vector2.one;
        vpr.offsetMin = Vector2.zero;
        vpr.offsetMax = Vector2.zero;
        Image vpImg = vp.AddComponent<Image>();
        vpImg.color = new Color(0.12f, 0.13f, 0.17f, 1f);
        vp.AddComponent<Mask>().showMaskGraphic = false;

        GameObject content = new GameObject("Content");
        content.transform.SetParent(vp.transform, false);
        RectTransform cr = content.AddComponent<RectTransform>();
        cr.anchorMin = new Vector2(0f, 1f);
        cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(0.5f, 1f);
        cr.anchoredPosition = Vector2.zero;
        cr.sizeDelta = new Vector2(0f, 0f);
        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(4, 4, 4, 4);
        vlg.childForceExpandHeight = false;
        vlg.childAlignment = TextAnchor.UpperLeft;
        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject item = new GameObject("Item");
        item.transform.SetParent(content.transform, false);
        RectTransform ir = item.AddComponent<RectTransform>();
        ir.anchorMin = new Vector2(0f, 1f);
        ir.anchorMax = new Vector2(1f, 1f);
        ir.pivot = new Vector2(0.5f, 0.5f);
        ir.sizeDelta = new Vector2(0f, 44f);
        Toggle toggle = item.AddComponent<Toggle>();
        toggle.isOn = true;
        Image itemBg = item.AddComponent<Image>();
        itemBg.color = new Color(0.2f, 0.21f, 0.26f, 1f);
        toggle.targetGraphic = itemBg;

        GameObject check = new GameObject("Item Checkmark");
        check.transform.SetParent(item.transform, false);
        RectTransform chr = check.AddComponent<RectTransform>();
        chr.anchorMin = new Vector2(0f, 0.5f);
        chr.anchorMax = new Vector2(0f, 0.5f);
        chr.pivot = new Vector2(0.5f, 0.5f);
        chr.anchoredPosition = new Vector2(24f, 0f);
        chr.sizeDelta = new Vector2(18f, 18f);
        Image chImg = check.AddComponent<Image>();
        chImg.color = new Color(1f, 0.878f, 0.541f, 1f);
        toggle.graphic = chImg;

        GameObject itemLabel = new GameObject("Item Label");
        itemLabel.transform.SetParent(item.transform, false);
        RectTransform ilr = itemLabel.AddComponent<RectTransform>();
        ilr.anchorMin = new Vector2(0f, 0f);
        ilr.anchorMax = new Vector2(1f, 1f);
        ilr.offsetMin = new Vector2(44f, 2f);
        ilr.offsetMax = new Vector2(-8f, -2f);
        Text ilt = itemLabel.AddComponent<Text>();
        ilt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        ilt.fontSize = 26;
        ilt.color = Color.white;
        ilt.alignment = TextAnchor.MiddleLeft;

        scroll.content = cr;
        scroll.viewport = vpr;
        scroll.vertical = true;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        return tr;
    }

    private static void CreateSliderRow(RectTransform panel, string suffix, string label, float y)
    {
        AddText(panel, "Label_" + suffix, label, 30, new Color(0.93f, 0.93f, 0.94f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-230f, y), new Vector2(220f, 60f),
            TextAnchor.MiddleLeft, false);

        GameObject fill = new GameObject("Slider_" + suffix);
        fill.transform.SetParent(panel, false);
        RectTransform fr = fill.AddComponent<RectTransform>();
        fr.anchorMin = new Vector2(0.5f, 1f);
        fr.anchorMax = new Vector2(0.5f, 1f);
        fr.pivot = new Vector2(0.5f, 0.5f);
        fr.anchoredPosition = new Vector2(90f, y);
        fr.sizeDelta = new Vector2(340f, 20f);
        Image bg = fill.AddComponent<Image>();
        bg.color = new Color(0.18f, 0.19f, 0.23f, 1f);

        GameObject fillRect = new GameObject("Fill");
        fillRect.transform.SetParent(fill.transform, false);
        RectTransform fir = fillRect.AddComponent<RectTransform>();
        fir.anchorMin = Vector2.zero;
        fir.anchorMax = Vector2.one;
        fir.offsetMin = Vector2.zero;
        fir.offsetMax = Vector2.zero;
        Image fi = fillRect.AddComponent<Image>();
        fi.color = new Color(0.878f, 0.282f, 0.282f, 1f);

        GameObject handle = new GameObject("Handle");
        handle.transform.SetParent(fill.transform, false);
        RectTransform hr = handle.AddComponent<RectTransform>();
        hr.anchorMin = new Vector2(0.5f, 0.5f);
        hr.anchorMax = new Vector2(0.5f, 0.5f);
        hr.pivot = new Vector2(0.5f, 0.5f);
        hr.sizeDelta = new Vector2(28f, 42f);
        Image hi = handle.AddComponent<Image>();
        hi.color = new Color(1f, 0.878f, 0.541f, 1f);

        Slider slider = fill.AddComponent<Slider>();
        slider.fillRect = fir;
        slider.handleRect = hr;
        slider.targetGraphic = hi;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = suffix == "Sensitivity" ? 5f : 1f;
        slider.value = suffix == "Sensitivity" ? 2f : 1f;
        slider.interactable = true;
    }

    private static RectTransform AddPanel(RectTransform root, string name, Vector2 size)
    {
        Image bg = AddImage(root, name, new Color(0.09f, 0.1f, 0.14f, 0.96f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        GameObject border = new GameObject("Border");
        border.transform.SetParent(bg.transform, false);
        RectTransform br = border.AddComponent<RectTransform>();
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = Vector2.zero;
        br.offsetMax = Vector2.zero;
        Image bi = border.AddComponent<Image>();
        bi.color = new Color(1f, 0.878f, 0.541f, 0.65f);
        bi.raycastTarget = false;

        bg.gameObject.SetActive(false);
        return bg.GetComponent<RectTransform>();
    }

    private static Button AddButton(RectTransform parent, string name, string caption,
        Vector2 pos, Vector2 size, Color bgColor, Color textColor, int fontSize, bool bold)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.color = bgColor;
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.fadeDuration = 0.1f;
        btn.colors = cb;

        Text txt = AddText(go.GetComponent<RectTransform>(), "Label", caption, fontSize, textColor,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter, bold);
        txt.raycastTarget = false;
        return btn;
    }

    private static Text AddText(RectTransform parent, string name, string content, int size, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta, TextAnchor align, bool bold)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;

        Text txt = go.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        txt.text = content;
        txt.fontSize = size;
        txt.color = color;
        txt.alignment = align;
        txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private static Image AddImage(RectTransform parent, string name, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        Image img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private static RectTransform FindChild(RectTransform root, string path)
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<RectTransform>() : null;
    }

    private static T FindChild<T>(RectTransform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
        {
            new EditorBuildSettingsScene(MenuScene, true),
            new EditorBuildSettingsScene(VenueScene, true)
        };
    }
}
