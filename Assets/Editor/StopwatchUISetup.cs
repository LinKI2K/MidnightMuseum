using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using MidnightMuseum;

/// <summary>
/// 常驻秒表 UI 重建菜单（不进 WhiteboxBuilder、不触发场景重建）。
/// 幂等：重复执行先删旧 StopwatchTimer 再重建，不会堆积重复物体。
/// 结构：HUD_Canvas / StopwatchTimer（StopwatchTimerView）
///       ├─ Dial  （Image：UI_Clock_Dial 表盘）
///       └─ Needle （Image：UI_Clock_Hands 指针，StopwatchTimerView 按 TimeRemaining 旋转）
/// 全部为场景常驻物体，编辑器内可直接选中调整位置/尺寸/贴图。
/// </summary>
public static class StopwatchUISetup
{
    private const string DialPath = "Assets/UI/Clock/UI_Clock_Dial.png";
    private const string HandsPath = "Assets/UI/Clock/UI_Clock_Hands.png";

    [MenuItem("Tools/午夜跑路博物馆/重建常驻秒表 UI（不重建场景）")]
    public static void Rebuild()
    {
        GameObject canvasGo = GameObject.Find("HUD_Canvas");
        if (canvasGo == null)
        {
            Debug.LogError("[StopwatchUISetup] 未找到 HUD_Canvas，请确认场景已打开 GameScene.unity。");
            EditorUtility.DisplayDialog("重建常驻秒表 UI", "未找到 HUD_Canvas，请确认 GameScene.unity 已打开。", "好的");
            return;
        }

        Sprite dialSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DialPath);
        Sprite handsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HandsPath);
        if (dialSprite == null || handsSprite == null)
        {
            Debug.LogError("[StopwatchUISetup] 表盘/指针贴图缺失或未导入为 Sprite (2D and UI)：Dial=" +
                           (dialSprite == null) + " Hands=" + (handsSprite == null));
            EditorUtility.DisplayDialog("重建常驻秒表 UI",
                "表盘/指针贴图缺失或导入类型不是 Sprite (2D and UI)，请先在 Inspector 中把两张 PNG 的 Texture Type 改为 Sprite (2D and UI)。", "好的");
            return;
        }

        // ---- 幂等清理 ----
        Transform old = canvasGo.transform.Find("StopwatchTimer");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        // ---- 根节点：左上角 550×550，StopwatchTimerView 自动找 Dial / Needle ----
        GameObject root = new GameObject("StopwatchTimer", typeof(RectTransform), typeof(StopwatchTimerView));
        Undo.RegisterCreatedObjectUndo(root, "Create StopwatchTimer");
        RectTransform rt = (RectTransform)root.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(550f, 550f);
        rt.anchoredPosition = new Vector2(300f, -330f);
        rt.localScale = Vector3.one;

        // ---- Dial：拉满四边，表盘贴图，不接收点击 ----
        GameObject dial = new GameObject("Dial", typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(dial, "Create Stopwatch Dial");
        RectTransform drt = (RectTransform)dial.transform;
        drt.SetParent(rt, false);
        Stretch(drt);
        Image dimg = dial.GetComponent<Image>();
        dimg.sprite = dialSprite;
        dimg.raycastTarget = false;

        // ---- Needle：拉满四边（指针贴图从圆心向外绘制），StopwatchTimerView 绕中心旋转 ----
        GameObject needle = new GameObject("Needle", typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(needle, "Create Stopwatch Needle");
        RectTransform nrt = (RectTransform)needle.transform;
        nrt.SetParent(rt, false);
        Stretch(nrt);
        Image nimg = needle.GetComponent<Image>();
        nimg.sprite = handsSprite;
        nimg.raycastTarget = false;

        Debug.Log("[StopwatchUISetup] 常驻秒表 UI 已重建（HUD_Canvas/StopwatchTimer，左上角 550×550）。请 Ctrl+S 保存场景！");
        EditorUtility.DisplayDialog("重建常驻秒表 UI",
            "已重建 HUD_Canvas/StopwatchTimer（表盘+指针，默认左上角 550×550）。\n" +
            "StopwatchTimerView 会自动读取 MuseumGameState 剩余时间旋转指针，剩余 30s 内变红闪烁。\n" +
            "所有物体都是场景常驻的，可直接在编辑器里调整。\n\n请立即 Ctrl+S 保存场景！", "好的");
    }

    private static void Stretch(RectTransform t)
    {
        t.anchorMin = Vector2.zero;
        t.anchorMax = Vector2.one;
        t.offsetMin = Vector2.zero;
        t.offsetMax = Vector2.zero;
        t.pivot = new Vector2(0.5f, 0.5f);
    }
}
