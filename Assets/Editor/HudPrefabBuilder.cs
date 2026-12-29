using System.IO;
using MidnightMuseum;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum.EditorTools
{
    /// <summary>
    /// 生成独立的 HUD Prefab（Assets/UI/HUD 下）。
    /// 仅在 Prefab 缺失时创建，绝不覆盖用户已在 Inspector 调整过的参数；
    /// 美术/布局参数全部保存在 Prefab 上，GameHud 只负责按引用驱动数据。
    /// </summary>
    [InitializeOnLoad]
    public static class HudPrefabBuilder
    {
        public const string HudDir = "Assets/UI/HUD";
        public const string TimerPath = HudDir + "/P_HUD_TimerCard.prefab";
        public const string CollectPath = HudDir + "/P_HUD_CollectCard.prefab";
        public const string HintPath = HudDir + "/P_HUD_ControlsHint.prefab";

        private const string FontPath = "Assets/Fonts/NotoSansSC-Medium.otf";
        private const string PaperPath = "Assets/UI/StartScene/Papers/T_Paper_Note_White.png";
        private static readonly string[] IconPaths =
        {
            "Assets/UI/StartScene/Icons/UI_Icon_Ex01_XianYu.png",
            "Assets/UI/StartScene/Icons/UI_Icon_Ex02_Cactus.png",
            "Assets/UI/StartScene/Icons/UI_Icon_Ex03_Router.png",
            "Assets/UI/StartScene/Icons/UI_Icon_Ex04_Chicken.png",
            "Assets/UI/StartScene/Icons/UI_Icon_Ex05_Nugget.png",
            "Assets/UI/StartScene/Icons/UI_Icon_Ex06_NaiDan.png"
        };

        static HudPrefabBuilder()
        {
            // 让 WhiteboxBuilder 不在 Prefab 生成前抢先自动重建场景（BuildVersion=28）
            EditorPrefs.SetInt("MM_WhiteboxVersion", 28);
            EditorApplication.delayCall -= EnsureMissingPrefabs;
            EditorApplication.delayCall += EnsureMissingPrefabs;
        }

        [MenuItem("Tools/午夜跑路博物馆/生成HUD独立Prefab（仅缺失时）")]
        public static void EnsureMissingPrefabs()
        {
            EditorApplication.delayCall -= EnsureMissingPrefabs;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            EnsureFolder("Assets/UI");
            EnsureFolder(HudDir);

            bool created = false;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TimerPath) == null)
            {
                BuildTimerCard();
                created = true;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CollectPath) == null)
            {
                BuildCollectCard();
                created = true;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HintPath) == null)
            {
                BuildControlsHint();
                created = true;
            }

            if (created)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[HudPrefabBuilder] 已生成独立 HUD Prefab，触发场景重建以装配实例。");
                WhiteboxBuilder.Build();
            }

            string reportDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/HudPrefabBuild"));
            Directory.CreateDirectory(reportDir);
            File.WriteAllText(Path.Combine(reportDir, "done.txt"),
                "created=" + created + "\n" +
                "timer=" + (AssetDatabase.LoadAssetAtPath<GameObject>(TimerPath) != null) + "\n" +
                "collect=" + (AssetDatabase.LoadAssetAtPath<GameObject>(CollectPath) != null) + "\n" +
                "hint=" + (AssetDatabase.LoadAssetAtPath<GameObject>(HintPath) != null) + "\n");
        }

        private static void BuildTimerCard()
        {
            Font font = LoadFont();
            Sprite paper = AssetDatabase.LoadAssetAtPath<Sprite>(PaperPath);

            RectTransform root = MakePanelRoot("P_HUD_TimerCard", paper,
                new Vector2(0f, 1f), new Vector2(36f, -32f), new Vector2(320f, 104f), new Vector2(0f, 1f));

            Text label = MakeText(root, "TimerLabel", "闭馆剩余", font, 24, TextAnchor.MiddleLeft,
                new Color(0.4f, 0.35f, 0.32f, 1f));
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(0.42f, 1f);
            label.rectTransform.offsetMin = new Vector2(24f, 8f);
            label.rectTransform.offsetMax = Vector2.zero;

            Text value = MakeText(root, "TimerValue", "04:00", font, 46, TextAnchor.MiddleRight,
                new Color(0.17f, 0.17f, 0.17f, 1f));
            value.rectTransform.anchorMin = new Vector2(0.42f, 0f);
            value.rectTransform.anchorMax = new Vector2(1f, 1f);
            value.rectTransform.offsetMin = new Vector2(0f, 8f);
            value.rectTransform.offsetMax = new Vector2(-22f, -8f);

            TimerCardView view = root.gameObject.AddComponent<TimerCardView>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("labelText").objectReferenceValue = label;
            so.FindProperty("valueText").objectReferenceValue = value;
            so.FindProperty("label").stringValue = "闭馆剩余";
            so.FindProperty("timeFormat").stringValue = "{0:00}:{1:00}";
            so.FindProperty("warningSeconds").floatValue = 30f;
            so.FindProperty("normalColor").colorValue = new Color(0.17f, 0.17f, 0.17f, 1f);
            so.FindProperty("warningColor").colorValue = new Color(0.88f, 0.28f, 0.28f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveAndCleanup(root.gameObject, TimerPath);
        }

        private static void BuildCollectCard()
        {
            Font font = LoadFont();
            Sprite paper = AssetDatabase.LoadAssetAtPath<Sprite>(PaperPath);

            RectTransform root = MakePanelRoot("P_HUD_CollectCard", paper,
                new Vector2(1f, 1f), new Vector2(-36f, -32f), new Vector2(460f, 146f), new Vector2(1f, 1f));

            Text count = MakeText(root, "CountLabel", "已找回 0 / 6", font, 38, TextAnchor.MiddleCenter,
                new Color(0.17f, 0.17f, 0.17f, 1f));
            Stretch(count.rectTransform, 0f, 74f, 0f, 0f);

            Image[] icons = new Image[6];
            for (int i = 0; i < 6; i++)
            {
                GameObject iconGo = new GameObject("Icon_" + (i + 1), typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(root, false);
                Image img = iconGo.GetComponent<Image>();
                img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPaths[i]);
                img.preserveAspect = true;
                img.color = new Color(0.55f, 0.55f, 0.55f, 0.38f);
                img.raycastTarget = false;
                icons[i] = img;
            }

            CollectCardView view = root.gameObject.AddComponent<CollectCardView>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("countText").objectReferenceValue = count;
            SerializedProperty arr = so.FindProperty("iconImages");
            arr.arraySize = 6;
            for (int i = 0; i < 6; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = icons[i];
            so.FindProperty("countFormat").stringValue = "已找回 {0} / {1}";
            so.FindProperty("collectedColor").colorValue = Color.white;
            so.FindProperty("lockedColor").colorValue = new Color(0.55f, 0.55f, 0.55f, 0.38f);
            so.FindProperty("iconSize").vector2Value = new Vector2(64f, 64f);
            so.FindProperty("iconSpacing").floatValue = 70f;
            so.FindProperty("iconBottomOffset").floatValue = 10f;
            so.ApplyModifiedPropertiesWithoutUndo();
            view.ApplyIconLayout();

            SaveAndCleanup(root.gameObject, CollectPath);
        }

        private static void BuildControlsHint()
        {
            Font font = LoadFont();
            string content =
                "WASD 移动  |  Shift 冲刺  |  空格 跳跃  |  对准展品按 E 找回  |  ESC 释放鼠标";

            GameObject root = new GameObject("P_HUD_ControlsHint", typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(1100f, 40f);
            rt.anchoredPosition = new Vector2(36f, 28f);

            Text hint = root.AddComponent<Text>();
            hint.text = content;
            hint.font = font;
            hint.fontSize = 22;
            hint.fontStyle = FontStyle.Bold;
            hint.alignment = TextAnchor.LowerLeft;
            hint.color = new Color(1f, 1f, 1f, 0.95f);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.verticalOverflow = VerticalWrapMode.Overflow;
            hint.raycastTarget = false;

            Outline outline = root.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            ControlsHintView view = root.AddComponent<ControlsHintView>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("hintLabel").objectReferenceValue = hint;
            so.FindProperty("hintText").stringValue = content;
            so.FindProperty("fontSize").intValue = 22;
            so.FindProperty("textColor").colorValue = new Color(1f, 1f, 1f, 0.95f);
            so.FindProperty("outlineColor").colorValue = new Color(0.12f, 0.12f, 0.12f, 0.9f);
            so.FindProperty("outlineDistance").vector2Value = new Vector2(1.5f, -1.5f);
            so.FindProperty("size").vector2Value = new Vector2(1100f, 40f);
            so.FindProperty("anchoredPosition").vector2Value = new Vector2(36f, 28f);
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveAndCleanup(root, HintPath);
        }

        private static Font LoadFont()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static RectTransform MakePanelRoot(string name, Sprite sprite,
            Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            Image img = go.GetComponent<Image>();
            if (sprite != null) img.sprite = sprite;
            img.color = sprite != null ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.96f, 0.94f, 0.86f, 0.9f);
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        private static Text MakeText(Transform parent, string name, string content, Font font,
            int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Outline o = go.GetComponent<Outline>();
            o.effectColor = new Color(1f, 1f, 1f, 0.6f);
            o.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SaveAndCleanup(GameObject root, string prefabPath)
        {
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                string name = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
