using System.Collections.Generic;
using System.Text;
using MidnightMuseum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// StartScene UI 美术资产落地工具（仅菜单项与静态方法，不带 InitializeOnLoad，不自动触发场景重建）。
/// </summary>
public static class UILandingSetup
{
    private const string VenueScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MatFolder = "Assets/Materials/Menu/UI";

    private static readonly string[] OpaquePaths =
    {
        "Assets/UI/StartScene/Panels/UI_Nameplate_BG.png",
        "Assets/UI/StartScene/Papers/T_Paper_Note_Yellow.png",
        "Assets/UI/StartScene/Papers/T_Paper_Note_White.png",
        "Assets/UI/StartScene/Papers/T_Paper_Note_Blue.png",
        "Assets/UI/StartScene/Papers/T_Btn_PaperCard.png",
        "Assets/UI/StartScene/Papers/T_Btn_RedStamp.png",
        "Assets/UI/StartScene/Folder/T_Folder_Page.png",
        "Assets/UI/StartScene/Folder/T_Folder_Cover.png",
        "Assets/UI/StartScene/Folder/T_Form_Page.png",
        "Assets/UI/StartScene/Screen/T_Monitor_CCTV.png"
    };

    private static readonly string[] CursorPaths =
    {
        "Assets/UI/StartScene/Cursors/C_Cursor_Default.png",
        "Assets/UI/StartScene/Cursors/C_Cursor_Hover.png"
    };

    private static readonly string[] IconPaths =
    {
        "Assets/UI/StartScene/Icons/UI_Icon_Ex01_XianYu.png",
        "Assets/UI/StartScene/Icons/UI_Icon_Ex02_Cactus.png",
        "Assets/UI/StartScene/Icons/UI_Icon_Ex03_Router.png",
        "Assets/UI/StartScene/Icons/UI_Icon_Ex04_Chicken.png",
        "Assets/UI/StartScene/Icons/UI_Icon_Ex05_Nugget.png",
        "Assets/UI/StartScene/Icons/UI_Icon_Ex06_NaiDan.png"
    };

    private const string LogoPath = "Assets/UI/StartScene/Logo/UI_Title_Logo.png";

    private static readonly string[] FontPaths =
    {
        "Assets/Fonts/ZCOOLKuaiLe-Regular.ttf",
        "Assets/Fonts/NotoSansSC-Regular.otf",
        "Assets/Fonts/NotoSansSC-Medium.otf"
    };

    [MenuItem("Tools/午夜跑路博物馆/UI落地/1 配置贴图与字体导入")]
    public static void ConfigureImports()
    {
        foreach (string p in OpaquePaths)
        {
            TextureImporter ti = RequireTextureImporter(p);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        foreach (string p in CursorPaths)
        {
            TextureImporter ti = RequireTextureImporter(p);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.isReadable = true; // Cursor.SetCursor 运行时要求 CPU 可读
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.format = TextureImporterFormat.RGBA32;
            ps.textureCompression = TextureImporterCompression.Uncompressed;
            ps.overridden = true;
            ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
        }

        foreach (string p in IconPaths)
            ConfigureSprite(p, 512f);

        ConfigureSprite(LogoPath, 256f);

        foreach (string p in FontPaths)
        {
            TrueTypeFontImporter fi = AssetImporter.GetAtPath(p) as TrueTypeFontImporter;
            if (fi == null)
            {
                Debug.LogError("[UILanding] 字体导入器未找到: " + p);
                continue;
            }
            fi.fontTextureCase = FontTextureCase.Dynamic;
            fi.includeFontData = true;
            fi.SaveAndReimport();
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[UILanding] 导入设置完成：10 不透明 Default / 2 光标 Default+Alpha / 6 图标 Sprite PPU512 / Logo Sprite PPU256 / 3 字体 Dynamic+IncludeFontData");
    }

    private static void ConfigureSprite(string path, float ppu)
    {
        TextureImporter ti = RequireTextureImporter(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.sRGBTexture = true;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }

    private static TextureImporter RequireTextureImporter(string path)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) throw new System.Exception("[UILanding] TextureImporter 未找到: " + path);
        return ti;
    }

    [MenuItem("Tools/午夜跑路博物馆/UI落地/2 创建专用材质并应用到场景")]
    public static void ApplyToScene()
    {
        ConfigureImports();
        EnsureFolder("Assets/Materials", "Menu");
        EnsureFolder("Assets/Materials/Menu", "UI");

        Material mNameplate = EnsureMaterial("M_UI_Nameplate", OpaquePaths[0], Color.white);
        Material mYellow = EnsureMaterial("M_UI_Note_Yellow", OpaquePaths[1], new Color(0.93f, 0.93f, 0.93f, 1f));
        Material mWhite = EnsureMaterial("M_UI_Note_White", OpaquePaths[2], new Color(0.93f, 0.93f, 0.93f, 1f));
        Material mBlue = EnsureMaterial("M_UI_Note_Blue", OpaquePaths[3], new Color(0.93f, 0.93f, 0.93f, 1f));
        Material mBtnCard = EnsureMaterial("M_UI_BtnCard", OpaquePaths[4], new Color(0.93f, 0.93f, 0.93f, 1f));
        Material mRedStamp = EnsureMaterial("M_UI_BtnRedStamp", OpaquePaths[5], new Color(0.93f, 0.93f, 0.93f, 1f));
        Material mFolderPage = EnsureMaterial("M_UI_FolderPage", OpaquePaths[6], Color.white);
        Material mFolderCover = EnsureMaterial("M_UI_FolderCover", OpaquePaths[7], Color.white);
        Material mFormPage = EnsureMaterial("M_UI_FormPage", OpaquePaths[8], Color.white);
        Material mCctv = EnsureMaterial("M_UI_CCTV", OpaquePaths[9], Color.white);

        Font fTitle = AssetDatabase.LoadAssetAtPath<Font>(FontPaths[0]);
        Font fBody = AssetDatabase.LoadAssetAtPath<Font>(FontPaths[2]);
        if (fTitle == null || fBody == null)
            throw new System.Exception("[UILanding] 字体资产加载失败");

        Sprite logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
        Sprite[] iconSprites = new Sprite[IconPaths.Length];
        for (int i = 0; i < IconPaths.Length; i++)
            iconSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(IconPaths[i]);

        Texture2D cursorDefault = AssetDatabase.LoadAssetAtPath<Texture2D>(CursorPaths[0]);
        Texture2D cursorHover = AssetDatabase.LoadAssetAtPath<Texture2D>(CursorPaths[1]);
        if (logoSprite == null || cursorDefault == null || cursorHover == null)
            throw new System.Exception("[UILanding] Sprite 或光标贴图加载失败（请确认已导入完成）");

        Scene scene = EditorSceneManager.OpenScene(VenueScenePath, OpenSceneMode.Single);

        // Step 4 贴图挂接
        AssignMat(scene, "Nameplate_Title/FacePivot/Face", mNameplate);
        AssignMat(scene, "Paper_StartGame/PaperMesh", mYellow);
        AssignMat(scene, "Paper_Gallery/PaperMesh", mWhite);
        AssignMat(scene, "Paper_Settings/PaperMesh", mBlue);

        string[] smallBtns =
        {
            "Btn_VolumeDown", "Btn_VolumeUp", "Btn_SensDown", "Btn_SensUp",
            "Btn_QualityLow", "Btn_QualityMedium", "Btn_QualityHigh"
        };
        foreach (string b in smallBtns)
            AssignMat(scene, "Panel_Settings/" + b + "/ButtonMesh", mBtnCard);

        AssignMat(scene, "Panel_Gallery/Btn_Close/ButtonMesh", mRedStamp);
        AssignMat(scene, "Panel_Settings/Btn_Close/ButtonMesh", mRedStamp);
        AssignMat(scene, "Panel_Gallery/FolderPage", mFolderPage);
        AssignMat(scene, "Panel_Gallery/FolderCover", mFolderCover);
        AssignMat(scene, "Panel_Settings/FormPage", mFormPage);
        AssignMat(scene, "Desk_Props/Monitor/Screen", mCctv);

        // Step 5 标题 Logo
        Transform facePivot = FindInScene(scene, "Nameplate_Title/FacePivot").transform;
        GameObject logo = facePivot.Find("Title_Logo") != null
            ? facePivot.Find("Title_Logo").gameObject
            : new GameObject("Title_Logo");
        logo.transform.SetParent(facePivot, false);
        logo.transform.localPosition = new Vector3(0f, 0f, 0.028f);
        // 相机在 +Z 侧看向 -Z，绕 Y 转 180° 使 Sprite 文字不左右镜像
        logo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        logo.transform.localScale = new Vector3(0.37f, 0.37f, 1f);
        SpriteRenderer logoSr = logo.GetComponent<SpriteRenderer>();
        if (logoSr == null) logoSr = logo.AddComponent<SpriteRenderer>();
        logoSr.sprite = logoSprite;
        logoSr.sortingOrder = 0;
        EditorUtility.SetDirty(logo);

        // 标题可能已替换为 Title_Logo（Text_Title 不存在），仅在仍存在时隐藏
        GameObject textTitle = FindOptional(scene, "Nameplate_Title/FacePivot/Text_Title");
        if (textTitle != null) textTitle.SetActive(false);

        // Step 6 图鉴 6 图标
        Transform gallery = FindInScene(scene, "Panel_Gallery").transform;
        float[] ys = { 0.25f, 0.14f, 0.03f, -0.08f, -0.19f, -0.30f };
        for (int i = 0; i < 6; i++)
        {
            string name = "Icon_0" + (i + 1);
            Transform existing = gallery.Find(name);
            GameObject iconGo = existing != null ? existing.gameObject : new GameObject(name);
            iconGo.transform.SetParent(gallery, false);
            // 相机在 +Z 看向 -Z，屏幕左对应 local +X，故 x 取 +0.62 使图标落在文字行左侧
            iconGo.transform.localPosition = new Vector3(0.62f, ys[i], 0.012f);
            iconGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            iconGo.transform.localScale = new Vector3(0.085f, 0.085f, 1f);
            SpriteRenderer sr = iconGo.GetComponent<SpriteRenderer>();
            if (sr == null) sr = iconGo.AddComponent<SpriteRenderer>();
            sr.sprite = iconSprites[i];
            sr.sortingOrder = 0;
            EditorUtility.SetDirty(iconGo);
        }

        // Step 7 字体（同时赋 font.material，保持原颜色/字号/字距/旋转）
        if (textTitle != null) SetFont(textTitle.GetComponent<TextMesh>(), fTitle);
        SetFont(FindInScene(scene, "Panel_Gallery/Header").GetComponent<TextMesh>(), fTitle);
        SetFont(FindInScene(scene, "Panel_Settings/Header").GetComponent<TextMesh>(), fTitle);

        // 纸片标签可能已替换为 Label_Logo（Text_Label 不存在），仅对仍存在的旧文字设字体
        foreach (string labelPath in new[] { "Paper_StartGame/Text_Label", "Paper_Gallery/Text_Label", "Paper_Settings/Text_Label" })
        {
            GameObject labelGo = FindOptional(scene, labelPath);
            if (labelGo != null) SetFont(labelGo.GetComponent<TextMesh>(), fBody);
        }

        for (int i = 1; i <= 6; i++)
            SetFont(FindInScene(scene, "Panel_Gallery/Entry_" + i).GetComponent<TextMesh>(), fBody);

        string[] valueNames = { "Value_Volume", "Value_Sensitivity", "Value_Quality" };
        foreach (string v in valueNames)
            SetFont(FindInScene(scene, "Panel_Settings/" + v).GetComponent<TextMesh>(), fBody);

        foreach (Transform panelRoot in new[] { gallery, FindInScene(scene, "Panel_Settings").transform })
        {
            foreach (Transform child in panelRoot)
            {
                if (!child.name.StartsWith("Btn_")) continue;
                Transform t = child.Find("Text");
                if (t != null) SetFont(t.GetComponent<TextMesh>(), fBody);
            }
        }

        // Step 8 光标引用
        GameObject menuCtrl = FindInScene(scene, "Menu_Controller").gameObject;
        MainMenuController ctrl = menuCtrl.GetComponent<MainMenuController>();
        if (ctrl == null) throw new System.Exception("[UILanding] Menu_Controller 上未找到 MainMenuController");
        ctrl.cursorDefault = cursorDefault;
        ctrl.cursorHover = cursorHover;
        EditorUtility.SetDirty(ctrl);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[UILanding] 场景落地完成并已保存: " + VenueScenePath);
        sb.Append("EditorPrefs 检查 MM_DeskMenuVersion=").Append(EditorPrefs.GetInt("MM_DeskMenuVersion", 0))
          .Append(" MM_MenuBuilderVersion=").Append(EditorPrefs.GetInt("MM_MenuBuilderVersion", 0))
          .Append(" MM_WhiteboxVersion=").Append(EditorPrefs.GetInt("MM_WhiteboxVersion", 0));
        Debug.Log(sb.ToString());
    }

    private static void AssignMat(Scene scene, string path, Material mat)
    {
        GameObject go = FindInScene(scene, path);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr == null) throw new System.Exception("[UILanding] 未找到 MeshRenderer: " + path);
        mr.sharedMaterial = mat;
        EditorUtility.SetDirty(mr);
    }

    private static void SetFont(TextMesh tm, Font font)
    {
        if (tm == null) throw new System.Exception("[UILanding] TextMesh 为空");
        tm.font = font;
        MeshRenderer mr = tm.GetComponent<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = font.material;
        EditorUtility.SetDirty(tm);
        if (mr != null) EditorUtility.SetDirty(mr);
    }

    private static GameObject FindOptional(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject cur = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0]) { cur = root; break; }
        }
        if (cur == null) return null;
        for (int i = 1; i < parts.Length; i++)
        {
            Transform next = cur.transform.Find(parts[i]);
            if (next == null) return null;
            cur = next.gameObject;
        }
        return cur;
    }

    private static GameObject FindInScene(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject cur = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0]) { cur = root; break; }
        }
        if (cur == null) throw new System.Exception("[UILanding] 场景根节点未找到: " + parts[0]);

        for (int i = 1; i < parts.Length; i++)
        {
            Transform next = cur.transform.Find(parts[i]);
            if (next == null) throw new System.Exception("[UILanding] 路径未找到: " + path + " (卡在 " + parts[i] + ")");
            cur = next.gameObject;
        }
        return cur;
    }

    private static void EnsureFolder(string parent, string name)
    {
        string full = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static Material EnsureMaterial(string name, string texPath, Color baseColor)
    {
        string path = MatFolder + "/" + name + ".mat";
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null) throw new System.Exception("[UILanding] 材质贴图未找到: " + texPath);

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        mat.color = baseColor;
        mat.renderQueue = 2000;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
