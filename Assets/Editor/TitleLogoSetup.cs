using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 一次性迁移：把主菜单铭牌上的 TextMesh 纯文字标题（Text_Title）替换为美术字 Logo（UI_Title_Logo.png）。
/// 仅在当前打开的场景是 MainMenu.unity 时自动执行一次；之后也可通过菜单手动重新执行（幂等）。
/// </summary>
[InitializeOnLoad]
public static class TitleLogoSetup
{
    private const string MenuPath = "Tools/午夜跑路博物馆/铭牌标题替换为 Logo";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string LogoAssetPath = "Assets/UI/StartScene/Logo/UI_Title_Logo.png";
    private const string TextTitlePath = "Nameplate_Title/FacePivot/Text_Title";
    private const string LogoName = "Title_Logo";
    private const string VersionKey = "MM_TitleLogoSetupVersion";
    private const int CurrentVersion = 1;

    static TitleLogoSetup()
    {
        if (EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion)
            EditorApplication.update += AutoRun;
    }

    private static void AutoRun()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= AutoRun;

        // 只在用户/流程当前就停在主菜单场景时自动迁移，避免强行切换场景。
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
            Debug.LogWarning("[TitleLogoSetup] 请先打开 " + MenuScenePath + " 再执行（当前场景：" + active.path + "）。");
            return;
        }
        Apply();
    }

    private static void Apply()
    {
        Sprite logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoAssetPath);
        if (logoSprite == null)
        {
            Debug.LogError("[TitleLogoSetup] Logo 未找到或不是 Sprite 导入类型：" + LogoAssetPath);
            return;
        }

        Transform facePivot = FindFacePivot();
        if (facePivot == null)
        {
            Debug.LogWarning("[TitleLogoSetup] 未找到 Nameplate_Title/FacePivot，跳过。");
            return;
        }

        // 1) 创建/复用 Logo 节点，使用 3D SpriteRenderer，与场景其余材质一致（Unlit，不需要灯光）
        Transform existing = facePivot.Find(LogoName);
        GameObject logo = existing != null ? existing.gameObject : new GameObject(LogoName);
        logo.transform.SetParent(facePivot, false);
        // 相机位于 +Z 侧看向 -Z：绕 Y 轴转 180°，文字才不镜像
        logo.transform.localPosition = new Vector3(0f, 0f, 0.028f);
        logo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // Sprite 1024x256 @ PPU256 = 4x1 世界单位；0.37 倍后可见笔画约 1.355m 宽，落在 1.45x0.34 的黄色牌面内
        logo.transform.localScale = new Vector3(0.37f, 0.37f, 1f);

        SpriteRenderer sr = logo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = logo.AddComponent<SpriteRenderer>();
        sr.sprite = logoSprite;
        sr.color = Color.white;
        sr.flipX = false;
        sr.sortingOrder = 0;

        // 2) 移除旧的纯文字标题
        Transform oldText = facePivot.Find("Text_Title");
        if (oldText != null)
            Object.DestroyImmediate(oldText.gameObject);

        Scene scene = logo.scene;
        EditorUtility.SetDirty(logo);
        EditorUtility.SetDirty(sr);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        Debug.Log("[TitleLogoSetup] 铭牌标题已替换为 " + LogoAssetPath + "，场景已保存：" + scene.path);
    }

    private static Transform FindFacePivot()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == "Nameplate_Title")
            {
                Transform pivot = root.transform.Find("FacePivot");
                if (pivot != null) return pivot;
            }
        }
        return null;
    }
}