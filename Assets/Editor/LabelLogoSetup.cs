using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 一次性迁移：把主菜单三张纸片（开始游戏 / 图鉴 / 设置）上的 TextMesh 纯文字标签（Text_Label）
/// 替换为美术字 Logo（UI_Label_StartGame / UI_Label_Gallery / UI_Label_Settings，Sprite，PPU 256）。
/// 仅在当前打开的场景是 MainMenu.unity 时自动执行一次；之后也可通过菜单手动重新执行（幂等）。
/// </summary>
[InitializeOnLoad]
public static class LabelLogoSetup
{
    private const string MenuPath = "Tools/午夜跑路博物馆/纸片标签替换为美术字";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string VersionKey = "MM_LabelLogoSetupVersion";
    private const int CurrentVersion = 1;

    private class Entry
    {
        public string paper;
        public string assetPath;
        public float scale;      // Sprite 按 PPU 256 导入：世界尺寸 = 像素 / 256 × scale，三张字形的可见字高统一约 0.16m
        public Vector3 offset;   // 相对纸片的本地位置（经游戏视图像素实测微调，与场景中保存值一致）
    }

    private static readonly Entry[] Entries =
    {
        new Entry { paper = "Paper_StartGame", assetPath = "Assets/UI/StartScene/Logo/UI_Label_StartGame.png", scale = 0.055f, offset = new Vector3(0.010f, 0.008f, -0.006f) },
        new Entry { paper = "Paper_Gallery",   assetPath = "Assets/UI/StartScene/Logo/UI_Label_Gallery.png",   scale = 0.0366f, offset = new Vector3(0.012f, 0.008f, -0.028f) },
        new Entry { paper = "Paper_Settings",  assetPath = "Assets/UI/StartScene/Logo/UI_Label_Settings.png",  scale = 0.0364f, offset = new Vector3(0.010f, 0.008f, -0.031f) },
    };

    static LabelLogoSetup()
    {
        if (EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion)
            EditorApplication.update += AutoRun;
    }

    private static void AutoRun()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= AutoRun;

        // 只在当前停在主菜单场景时自动迁移，避免强行切换场景。
        Scene active = SceneManager.GetActiveScene();
        if (active.path != MenuScenePath)
            return;

        Apply();
    }

    [MenuItem(MenuPath)]
    public static void ApplyFromMenu()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.path != MenuScenePath)
        {
            Debug.LogWarning("[LabelLogoSetup] 请先打开 " + MenuScenePath + " 再执行（当前场景：" + active.path + "）。");
            return;
        }
        Apply();
    }

    private static void Apply()
    {
        // 先确保新拷贝进来的 PNG 已被 Unity 识别并导入
        AssetDatabase.Refresh();

        foreach (Entry e in Entries)
            ConfigureSprite(e.assetPath);

        Scene scene = SceneManager.GetActiveScene();
        int changed = 0;

        foreach (Entry e in Entries)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(e.assetPath);
            if (sprite == null)
            {
                Debug.LogError("[LabelLogoSetup] 未找到 Sprite（请检查导入类型）：" + e.assetPath);
                continue;
            }

            GameObject paper = FindRoot(scene, e.paper);
            if (paper == null)
            {
                Debug.LogWarning("[LabelLogoSetup] 未找到纸片对象：" + e.paper);
                continue;
            }

            Transform existing = paper.transform.Find("Label_Logo");
            GameObject logo = existing != null ? existing.gameObject : new GameObject("Label_Logo");
            logo.transform.SetParent(paper.transform, false);
            logo.transform.localPosition = e.offset;
            // 与旧 TextMesh 标签相同的朝向：贴平在纸面上、字头朝相机
            logo.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            logo.transform.localScale = new Vector3(e.scale, e.scale, 1f);

            SpriteRenderer sr = logo.GetComponent<SpriteRenderer>();
            if (sr == null) sr = logo.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sortingOrder = 0;

            Transform oldText = paper.transform.Find("Text_Label");
            if (oldText != null)
                Object.DestroyImmediate(oldText.gameObject);

            EditorUtility.SetDirty(logo);
            EditorUtility.SetDirty(sr);
            changed++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        Debug.Log("[LabelLogoSetup] 纸片标签已替换为美术字 Logo，共处理 " + changed + " 张，场景已保存：" + scene.path);
    }

    private static void ConfigureSprite(string path)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        {
            Debug.LogError("[LabelLogoSetup] 未找到 TextureImporter（PNG 可能还没导入）：" + path);
            return;
        }

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 256f;
        ti.sRGBTexture = true;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 4096;   // 原图 2804px 宽，避免被默认 2048 压小
        ti.SaveAndReimport();
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}