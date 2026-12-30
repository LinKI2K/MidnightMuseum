using UnityEngine;
using UnityEditor;
using MidnightMuseum;

/// <summary>
/// 主馆大门与流程触发器搭建菜单（不进 WhiteboxBuilder、不触发场景重建，不升 BuildVersion）。
/// 幂等：重复执行会先清掉旧结构再重建，不会堆积重复物体。
/// 生成内容：
/// · MainEntranceDoor：主馆入口双扇对开滑门（开场敞开，全程无 E 交互）
/// · GameplayTriggers/EntranceEntryTrigger：门洞内侧 1.8m 一次性进门检测触发器
/// · GameplayTriggers/EscapeExitTrigger：保安室结束触发器（断电开门后才激活）
/// · EscapeDoor 焊死钢板 + 黄色封条 + 警示牌（移除原 SlidingDoor，换 SealedDoor）
/// </summary>
public static class MainEntranceSetup
{
    private const string MatDir = "Assets/Materials/Whitebox";

    // 与 WhiteboxBuilder.EntrancePortal 对齐：门洞净宽 4.2-2*0.02=4.16，净高 4.0-0.02=3.98
    private const float OpeningWidth = 4.16f;
    private const float OpeningHeight = 3.98f;

    [MenuItem("Tools/午夜跑路博物馆/搭建主馆大门与触发器（不重建场景）")]
    public static void BuildAll()
    {
        Material iron = LoadMat("M_Iron_Green");
        Material steel = LoadMat("M_Steel");
        Material hazard = LoadMat("M_Hazard_Yellow");
        Material alarm = LoadMat("M_Alarm_Red");

        // ---- 0. 清旧（幂等） ----
        GameObject oldDoor = GameObject.Find("MainEntranceDoor");
        if (oldDoor != null) Undo.DestroyObjectImmediate(oldDoor);
        GameObject oldTriggers = GameObject.Find("GameplayTriggers");
        if (oldTriggers != null) Undo.DestroyObjectImmediate(oldTriggers);

        Transform doorsGroup = FindDoorsGroup();

        // ---- 1. 主馆大门（双扇左右对开，开场敞开态由运行时 Awake 控制） ----
        GameObject doorRoot = new GameObject("MainEntranceDoor");
        Undo.RegisterCreatedObjectUndo(doorRoot, "Create MainEntranceDoor");
        if (doorsGroup != null) doorRoot.transform.SetParent(doorsGroup, true);
        doorRoot.transform.position = new Vector3(0f, 0f, -15f);

        float half = OpeningWidth * 0.5f;
        GameObject pl = CreateCube(doorRoot.transform, "Panel_L", new Vector3(-half * 0.5f, OpeningHeight * 0.5f, 0f),
            new Vector3(half, OpeningHeight, 0.15f), iron, true);
        GameObject pr = CreateCube(doorRoot.transform, "Panel_R", new Vector3(half * 0.5f, OpeningHeight * 0.5f, 0f),
            new Vector3(half, OpeningHeight, 0.15f), iron, true);

        // ---- 2. 流程触发器（场景根级独立组，不污染白盒层级） ----
        GameObject trigRoot = new GameObject("GameplayTriggers");
        Undo.RegisterCreatedObjectUndo(trigRoot, "Create GameplayTriggers");

        // 进门检测：门洞内侧 1.8m，一次性触发，挂 kinematic Rigidbody 确保触发回调（玩家无 Rigidbody）
        GameObject entry = new GameObject("EntranceEntryTrigger");
        Undo.RegisterCreatedObjectUndo(entry, "Create EntranceEntryTrigger");
        entry.transform.SetParent(trigRoot.transform, true);
        entry.transform.position = new Vector3(0f, 1.6f, -13.2f);
        BoxCollider entryCol = entry.AddComponent<BoxCollider>();
        entryCol.isTrigger = true;
        entryCol.size = new Vector3(3.6f, 3.2f, 2.2f);
        Rigidbody entryRb = entry.AddComponent<Rigidbody>();
        entryRb.isKinematic = true;
        entry.AddComponent<EntranceEntryTrigger>();

        // 保安室结束触发器：保安室内部 (-11.5, -23.5)，断电大门重开后才武装
        GameObject exit = new GameObject("EscapeExitTrigger");
        Undo.RegisterCreatedObjectUndo(exit, "Create EscapeExitTrigger");
        exit.transform.SetParent(trigRoot.transform, true);
        exit.transform.position = new Vector3(-11.5f, 1.2f, -23.5f);
        BoxCollider exitCol = exit.AddComponent<BoxCollider>();
        exitCol.isTrigger = true;
        exitCol.size = new Vector3(4.4f, 2.4f, 4.4f);
        Rigidbody exitRb = exit.AddComponent<Rigidbody>();
        exitRb.isKinematic = true;
        exit.AddComponent<EscapeExitTrigger>();

        // ---- 3. 连线 ----
        MainEntranceDoor door = doorRoot.AddComponent<MainEntranceDoor>();
        door.panelL = pl.transform;
        door.panelR = pr.transform;
        door.entryTrigger = entry.GetComponent<EntranceEntryTrigger>();
        door.exitTrigger = exit.GetComponent<EscapeExitTrigger>();

        // ---- 4. 封闭员工逃生门：焊死钢板（带碰撞体）+ 交叉封条 + 警示牌 ----
        GameObject escape = GameObject.Find("EscapeDoor");
        bool isSealed = false;
        if (escape != null)
        {
            // 原开启逻辑必须移除而非禁用：GetComponentInParent<IInteractable> 会命中禁用组件
            SlidingDoor sd = escape.GetComponent<SlidingDoor>();
            if (sd != null) Undo.DestroyObjectImmediate(sd);
            if (escape.GetComponent<SealedDoor>() == null) Undo.AddComponent<SealedDoor>(escape);

            // 封板朝向走廊来向（玩家从 z<15 一侧接近）
            CreateCube(escape.transform, "SealPlate", new Vector3(0f, 1.4f, -0.18f),
                new Vector3(2.0f, 2.8f, 0.1f), steel, true);
            GameObject barA = CreateCube(escape.transform, "SealBar_A", new Vector3(0f, 1.4f, -0.26f),
                new Vector3(2.6f, 0.16f, 0.05f), hazard, false);
            barA.transform.localRotation = Quaternion.Euler(0f, 0f, 32f);
            GameObject barB = CreateCube(escape.transform, "SealBar_B", new Vector3(0f, 1.4f, -0.26f),
                new Vector3(2.6f, 0.16f, 0.05f), hazard, false);
            barB.transform.localRotation = Quaternion.Euler(0f, 0f, -32f);
            CreateCube(escape.transform, "SealSign", new Vector3(0f, 2.35f, -0.26f),
                new Vector3(0.9f, 0.34f, 0.05f), alarm, false);
            isSealed = true;
        }

        Debug.Log("[MainEntranceSetup] 搭建完成：主馆大门双扇 + 进门/结束触发器 + " +
                  (isSealed ? "逃生门已焊死（钢板+封条）" : "⚠️ 未找到 EscapeDoor，封闭步骤跳过") +
                  "。请 Ctrl+S 保存场景。");

        EditorUtility.DisplayDialog("主馆大门与触发器",
            "已生成：\n" +
            "· 主馆大门双扇门板（开场敞开，运行时自动藏进墙体暗槽）\n" +
            "· 进门检测触发器（门内 1.8m，一次性，0.6s 延迟关门防夹人）\n" +
            "· 保安室结束触发器（断电开门后才激活，防出生秒通关）\n" +
            (isSealed ? "· 员工逃生门焊死钢板 + 封条 + 警示牌\n" : "· ⚠️ 未找到 EscapeDoor，封闭步骤跳过\n") +
            "\n请 Ctrl+S 保存场景后进 Play 验证全流程。", "好的");
    }

    private static Transform FindDoorsGroup()
    {
        GameObject back = GameObject.Find("BackDoor_Lock");
        if (back != null && back.transform.parent != null) return back.transform.parent;
        GameObject escape = GameObject.Find("EscapeDoor");
        if (escape != null && escape.transform.parent != null) return escape.transform.parent;
        return null;
    }

    private static GameObject CreateCube(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    private static Material LoadMat(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");
    }
}
