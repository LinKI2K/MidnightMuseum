using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MidnightMuseum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MidnightMuseum.EditorTools
{
    /// <summary>
    /// 展品模型导入与场景交互装配器：
    /// 1. 规范目录：Assets/Models/{Exhibits,Decor}、Assets/Materials/Exhibits；
    /// 2. 导入 6 件核心展品 + 20 件装饰展品 FBX，remap 到全局/专属纯色材质；
    /// 3. 替换场景 Exhibits 与 DecorExhibits 下的白盒几何体，保留根名、展台顶高度与碰撞；
    /// 4. 挂 IInteractable 组件（ExhibitPickup / PowerSwitch / SlidingDoor）、生成 GameSystems（出生点生成器+HUD+状态），并升级玩家 Prefab。
    /// </summary>
    public static class MuseumAssetSetup
    {
        public const string ModelRootDir = "Assets/Models";
        public const string CoreModelDir = ModelRootDir + "/Exhibits";
        public const string DecorModelDir = ModelRootDir + "/Decor";
        public const string ExhibitMatDir = "Assets/Materials/Exhibits";
        private const string WhiteboxMatDir = "Assets/Materials/Whitebox";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/P_FirstPersonPlayer.prefab";

        private const string ExternalRoot = "E:/gggggtccccccc/午夜跑路博物馆";
        private const string ExternalCoreFbxDir = ExternalRoot + "/6个核心展品资产/FBX文件";
        private const string ExternalDecorFbxDir = ExternalRoot + "/20件装饰展品/FBX";

        private static readonly string[] CoreNames =
        {
            "Exhibit_01_XianYuWang", "Exhibit_02_SighCactus", "Exhibit_03_Router",
            "Exhibit_04_WhiteChicken", "Exhibit_05_BittenNugget", "Exhibit_06_NaiDan"
        };

        private static readonly string[] CoreDisplayNames =
        {
            "咸鱼王", "叹气仙人掌", "冒烟Wi-Fi路由器", "白羽鸡", "被咬了一口的鸡块", "奶蛋"
        };

        // 面向展台展牌方向（左厅朝 +X、右厅朝 -X、后台朝 -Z 迎向进门玩家）
        private static readonly float[] CoreYaw = { 90f, 90f, -90f, -90f, 180f, 180f };

        private static readonly string[] DecorNames =
        {
            "Decor_01_DeskLamp", "Decor_02_MeetingTable", "Decor_03_ClockMachine", "Decor_04_CoffeeCup",
            "Decor_05_BadgeWall", "Decor_06_WaterDispenser", "Decor_07_SubwayPole", "Decor_08_Trophy",
            "Decor_09_EmptyFridge", "Decor_10_Washer", "Decor_11_Sofa", "Decor_12_NoodleTower",
            "Decor_13_TakeoutMountain", "Decor_14_OldPC", "Decor_15_CrackPhone", "Decor_16_PowerBank",
            "Decor_17_CubiclePanel", "Decor_18_FishTank", "Decor_19_MopBucket", "Decor_20_Cot"
        };

        // 各装饰模型正面朝向：面向房间过道/访客
        private static readonly float[] DecorYaw =
        {
            90f, 0f, 90f, -90f, 90f, -90f, 0f, 0f,
            90f, 90f, 90f, 0f, 90f, -90f, -90f, -90f,
            -90f, -90f, 180f, 180f
        };

        private static readonly string[] GlobalDecorSlots =
        {
            "M_Decor_A", "M_Decor_B", "M_Wood", "M_Steel", "M_Module_Dark",
            "M_Accent_Red", "M_Exhibit", "M_Emissive_Warm", "M_Emissive_Green", "M_Emissive_Red"
        };

        [MenuItem("Tools/午夜跑路博物馆/导入展品模型并挂载交互")]
        public static void ImportAndApplyMenu()
        {
            ImportModelsAndMaterials();
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Whitebox.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Whitebox.unity", OpenSceneMode.Single);
            ApplyToScene(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[MuseumAssetSetup] 导入并挂载完成：26 个 FBX 模型已贴回场景并挂好交互组件，玩家将在 Play 时生成于 PlayerSpawn。");
        }

        #region 1. 导入与材质

        public static void ImportModelsAndMaterials()
        {
            EnsureFolder("Assets/Models");
            EnsureFolder(CoreModelDir);
            EnsureFolder(DecorModelDir);
            EnsureFolder("Assets/Materials");
            EnsureFolder(ExhibitMatDir);

            EnsureExhibitMaterials();

            // 拷贝 FBX 到工程规范目录
            int copied = 0;
            for (int i = 0; i < CoreNames.Length; i++)
            {
                string src = ExternalCoreFbxDir + "/" + CoreNames[i] + ".fbx";
                string dst = CoreModelDir + "/" + CoreNames[i] + ".fbx";
                if (File.Exists(src)) { File.Copy(src, dst, true); copied++; }
                else Debug.LogWarning("[MuseumAssetSetup] 找不到核心展品源 FBX：" + src);
            }
            for (int i = 0; i < DecorNames.Length; i++)
            {
                string src = ExternalDecorFbxDir + "/" + DecorNames[i] + ".fbx";
                string dst = DecorModelDir + "/" + DecorNames[i] + ".fbx";
                if (File.Exists(src)) { File.Copy(src, dst, true); copied++; }
                else Debug.LogWarning("[MuseumAssetSetup] 找不到装饰展品源 FBX：" + src);
            }

            AssetDatabase.Refresh();

            // 配置 ModelImporter 并 remap 材质
            for (int i = 0; i < CoreNames.Length; i++)
            {
                string path = CoreModelDir + "/" + CoreNames[i] + ".fbx";
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                ConfigureBaseImporter(imp);
                string prefix = "M_Ex0" + (i + 1) + "_";
                foreach (string slot in GetEmbeddedMaterialNames(path))
                {
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(ExhibitMatDir + "/" + prefix + slot.Substring(2) + ".mat");
                    if (m != null)
                        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), m);
                }
                imp.SaveAndReimport();
            }

            for (int i = 0; i < DecorNames.Length; i++)
            {
                string path = DecorModelDir + "/" + DecorNames[i] + ".fbx";
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                ConfigureBaseImporter(imp);
                foreach (string slot in GlobalDecorSlots)
                {
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(WhiteboxMatDir + "/" + slot + ".mat");
                    if (m != null)
                        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), m);
                }
                imp.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[MuseumAssetSetup] FBX 拷贝完成 " + copied + "/26，材质重映射与导入设置已更新。");
        }

        private static void ConfigureBaseImporter(ModelImporter imp)
        {
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.materialSearch = ModelImporterMaterialSearch.Local;
            imp.importBlendShapes = false;
        }

        private static IEnumerable<string> GetEmbeddedMaterialNames(string modelPath)
        {
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                if (o is Material) yield return o.name;
        }

        private static void EnsureExhibitMaterials()
        {
            // 严格按《午夜跑路博物馆_模型美术资产清单》第 1 节材质槽色号顺序
            CreateLitMat("M_Ex01_Back", "#1C3F66");
            CreateLitMat("M_Ex01_Silver", "#DCE3E6");
            CreateLitMat("M_Ex01_Fin", "#142230");
            CreateLitMat("M_Ex01_Yellow", "#F2C230");

            CreateLitMat("M_Ex02_Main", "#6FA85A");
            CreateLitMat("M_Ex02_Accent", "#E67FA2");
            CreateLitMat("M_Ex02_Dark", "#3F6B35");
            CreateLitMat("M_Ex02_Eye", "#2B2B2B");

            CreateLitMat("M_Ex03_Main", "#E9E9E6");
            CreateLitMat("M_Ex03_Dark", "#4A4A4A");
            CreateLitMat("M_Ex03_Emissive", "#FF5A4E", 1.5f);
            CreateLitMat("M_Ex03_Smoke", "#C9C9C9");

            CreateLitMat("M_Ex04_Main", "#F2F2EE");
            CreateLitMat("M_Ex04_Accent", "#E04848");
            CreateLitMat("M_Ex04_Dark", "#F0A93B");
            CreateLitMat("M_Ex04_Eye", "#2B2B2B");

            CreateLitMat("M_Ex05_Main", "#E0A445");
            CreateLitMat("M_Ex05_Inner", "#F5E3B8");

            CreateLitMat("M_Ex06_Main", "#F2B71A");
            CreateLitMat("M_Ex06_Iris", "#6F7A22");
            CreateLitMat("M_Ex06_Dark", "#241B10");
            CreateLitMat("M_Ex06_White", "#FFFFFF");

            CreateFxMat("M_PickupConfetti", "#FFFFFF", false);
            CreateFxMat("M_SwitchSpark", "#FFE08A", true);
        }

        private static void CreateLitMat(string name, string hex, float emission = 0f)
        {
            string path = ExhibitMatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader && shader != null)
            {
                m.shader = shader;
            }

            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);

            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * emission);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
        }

        private static void CreateFxMat(string name, string hex, bool emissive)
        {
            string path = ExhibitMatDir + "/" + name + ".mat";
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            EditorUtility.SetDirty(m);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string name = path.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        #endregion

        #region 2. 场景替换与交互挂载

        public static void ApplyToScene(Scene scene)
        {
            GameObject venue = GameObject.Find("Whitebox_Venue");
            if (venue == null)
            {
                Debug.LogError("[MuseumAssetSetup] 当前场景未找到 Whitebox_Venue 根节点。");
                return;
            }
            Transform venueT = venue.transform;

            SetupCoreExhibits(venueT.Find("Exhibits"));
            SetupDecorExhibits(venueT.Find("Modules/DecorExhibits"));
            SetupBreakersAndDoors(venueT);
            SetupPlayerPrefab();
            SetupGameSystems(venueT);

            int coreChildren = venueT.Find("Exhibits").GetComponentsInChildren<ExhibitPickup>(true).Length;
            int decorFbx = 0;
            Transform decorParent = venueT.Find("Modules/DecorExhibits");
            foreach (Transform d in decorParent) if (d.Find("Model") != null) decorFbx++;
            Debug.Log("[MuseumAssetSetup] 场景替换完成：核心展品交互=" + coreChildren + "/6，装饰 FBX=" + decorFbx + "/20。");
        }

        private static void SetupCoreExhibits(Transform exhibitsParent)
        {
            if (exhibitsParent == null) return;
            Material confettiMat = AssetDatabase.LoadAssetAtPath<Material>(ExhibitMatDir + "/M_PickupConfetti.mat");

            for (int i = 0; i < CoreNames.Length; i++)
            {
                Transform root = exhibitsParent.Find(CoreNames[i]);
                if (root == null) continue;
                Vector3 pos = root.position;

                ClearChildren(root);
                GameObject model = InstantiateFbxChild(CoreModelDir + "/" + CoreNames[i] + ".fbx", root, "Model");

                // 尺寸与底面高度日志（验证 pivot 在底面中心、Scale 正常）
                Bounds lb = ComputeLocalBounds(root);
                Vector3 size = lb.size;
                float minLocalY = lb.min.y;
                Renderer firstRend = model != null ? model.GetComponentInChildren<Renderer>(true) : null;
                string matNames = firstRend != null ? string.Join("|", firstRend.sharedMaterials.Select(m => m != null ? m.name : "null").ToArray()) : "none";
                Debug.Log(string.Format("[MuseumAssetSetup] {0} 本地尺寸(宽x高x深)={1:0.00}x{2:0.00}x{3:0.00}m 底部localY={4:0.000} 材质槽=[{5}]",
                    CoreNames[i], size.x, size.y, size.z, minLocalY, matNames));

                root.localPosition = pos;
                root.localRotation = Quaternion.Euler(0f, CoreYaw[i], 0f);

                BoxCollider bc = root.GetComponent<BoxCollider>();
                if (bc == null) bc = root.gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.9f, 0.9f, 0.7f);
                bc.center = new Vector3(0f, 0.45f, 0f);
                bc.isTrigger = false;
                bc.enabled = true;

                ExhibitPickup pickup = root.GetComponent<ExhibitPickup>();
                if (pickup == null) pickup = root.gameObject.AddComponent<ExhibitPickup>();
                pickup.exhibitIndex = i + 1;
                pickup.displayName = CoreDisplayNames[i];
                pickup.collected = false;
                pickup.confettiMaterial = confettiMat;

                SetStaticRecursive(root.gameObject, false);
            }
        }

        private static void SetupDecorExhibits(Transform decorParent)
        {
            if (decorParent == null) return;

            for (int i = 0; i < DecorNames.Length; i++)
            {
                Transform root = decorParent.Find(DecorNames[i]);
                if (root == null)
                {
                    Debug.LogWarning("[MuseumAssetSetup] 缺少装饰根节点：" + DecorNames[i]);
                    continue;
                }
                Vector3 pos = root.position;

                ClearChildren(root);
                InstantiateFbxChild(DecorModelDir + "/" + DecorNames[i] + ".fbx", root, "Model");

                root.localPosition = pos;
                root.localRotation = Quaternion.Euler(0f, DecorYaw[i], 0f);

                // 用贴合模型的外包围盒替代原先多个积木碰撞体
                Bounds lb = ComputeLocalBounds(root);
                BoxCollider bc = root.GetComponent<BoxCollider>();
                if (bc == null) bc = root.gameObject.AddComponent<BoxCollider>();
                bc.center = lb.center;
                bc.size = lb.size;
                bc.isTrigger = false;

                SetStaticRecursive(root.gameObject, true);
            }
        }

        private static GameObject InstantiateFbxChild(string assetPath, Transform parent, string childName)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
            {
                Debug.LogError("[MuseumAssetSetup] 无法加载 FBX 模型资产：" + assetPath);
                return null;
            }
            GameObject inst = PrefabUtility.InstantiatePrefab(asset, parent.gameObject.scene) as GameObject;
            if (inst == null) inst = UnityEngine.Object.Instantiate(asset);
            inst.name = childName;
            Transform t = inst.transform;
            // 先记录 FBX 导入器自带的轴向修正旋转/缩放，再 SetParent，切勿重置为 identity
            Vector3 prefabLocalScale = t.localScale;
            Quaternion prefabLocalRot = t.localRotation;
            t.SetParent(parent, false);
            t.localPosition = Vector3.zero;
            t.localRotation = prefabLocalRot;
            t.localScale = prefabLocalScale;
            // 移除模型上可能附带的静态碰撞体（由根物体 BoxCollider 统一管理）
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            return inst;
        }

        private static Bounds ComputeLocalBounds(Transform root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool has = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++)
                        for (int z = 0; z < 2; z++)
                        {
                            Vector3 worldCorner = mf.transform.TransformPoint(new Vector3(
                                x == 0 ? mb.min.x : mb.max.x,
                                y == 0 ? mb.min.y : mb.max.y,
                                z == 0 ? mb.min.z : mb.max.z));
                            Vector3 localCorner = root.InverseTransformPoint(worldCorner);
                            if (!has) { b = new Bounds(localCorner, Vector3.zero); has = true; }
                            else b.Encapsulate(localCorner);
                        }
            }
            return b;
        }

        private static void SetupBreakersAndDoors(Transform venueT)
        {
            Material spark = AssetDatabase.LoadAssetAtPath<Material>(ExhibitMatDir + "/M_SwitchSpark.mat");
            string[] swNames = { "SubSwitch_Left", "SubSwitch_Right", "MainSwitch" };
            for (int i = 0; i < swNames.Length; i++)
            {
                Transform t = FindDeep(venueT, swNames[i]);
                if (t == null) continue;
                PowerSwitch sw = t.GetComponent<PowerSwitch>();
                if (sw == null) sw = t.gameObject.AddComponent<PowerSwitch>();
                sw.isMainBreaker = (i == 2);
                sw.pulled = false;
                sw.sparkMaterial = spark;
                sw.indicatorRenderer = t.Find("PowerIndicator") != null ? t.Find("PowerIndicator").GetComponent<Renderer>() : null;
                sw.indicatorNormal = AssetDatabase.LoadAssetAtPath<Material>(WhiteboxMatDir + "/M_Alarm_Red.mat");
                sw.indicatorEmergency = AssetDatabase.LoadAssetAtPath<Material>(WhiteboxMatDir + "/M_Emerg_Green.mat");
                sw.SetIndicator(false);
            }

            SetupDoor(FindDeep(venueT, "BackDoor_Lock"), true);
            SetupDoor(FindDeep(venueT, "EscapeDoor"), false);
        }

        private static void SetupDoor(Transform t, bool isBack)
        {
            if (t == null) return;
            SlidingDoor d = t.GetComponent<SlidingDoor>();
            if (d == null) d = t.gameObject.AddComponent<SlidingDoor>();
            d.isBackDoor = isBack;
            d.slideDistance = 2.8f;
            d.isUnlocked = false;
            d.isOpen = false;
            t.gameObject.isStatic = false;
        }

        private static void SetupPlayerPrefab()
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (prefabRoot == null) return;
            try
            {
                FirstPersonController fpc = prefabRoot.GetComponent<FirstPersonController>();
                if (fpc != null)
                {
                    fpc.walkSpeed = 5f;
                    fpc.runSpeed = 8f;
                }
                PlayerInteraction pi = prefabRoot.GetComponent<PlayerInteraction>();
                if (pi == null) pi = prefabRoot.AddComponent<PlayerInteraction>();
                Camera cam = prefabRoot.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    pi.viewCamera = cam;
                    if (fpc != null) fpc.cameraTransform = cam.transform;
                    UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
                pi.interactDistance = 2.5f;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void SetupGameSystems(Transform venueT)
        {
            Transform old = venueT.Find("GameSystems");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            GameObject gs = new GameObject("GameSystems");
            gs.transform.SetParent(venueT, false);
            gs.transform.localPosition = Vector3.zero;
            gs.isStatic = false;

            // 直接放置 Player 预制体实例到出生点（不再挂 PlayerSpawner 运行时生成器）
            Transform sp = venueT.Find("SpawnPoints/PlayerSpawn");
            Vector3 footPos = sp != null ? sp.position : new Vector3(-11.2f, 0f, -24f);
            Quaternion rot = Quaternion.Euler(0f, sp != null ? sp.eulerAngles.y : 62f, 0f);
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab != null)
            {
                float halfHeight = 1f;
                CharacterController pcc = playerPrefab.GetComponent<CharacterController>();
                if (pcc != null) halfHeight = pcc.height * 0.5f + pcc.center.y;
                GameObject playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, venueT);
                playerGo.name = "Player";
                playerGo.transform.SetPositionAndRotation(footPos + Vector3.up * halfHeight, rot);
                playerGo.transform.localScale = Vector3.one;
                SetStaticRecursive(playerGo, false);

                FirstPersonController fpc = playerGo.GetComponent<FirstPersonController>();
                if (fpc != null && fpc.cameraTransform == null)
                {
                    Camera cam = playerGo.GetComponentInChildren<Camera>(true);
                    if (cam != null) fpc.cameraTransform = cam.transform;
                }
            }

            MuseumGameState state = gs.AddComponent<MuseumGameState>();
            state.totalExhibits = 6;
            state.durationSeconds = 240f;

            GameHud hud = gs.AddComponent<GameHud>();
            hud.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NotoSansSC-Medium.otf");
            hud.panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StartScene/Papers/T_Paper_Note_White.png");

            // HUD_Canvas：独立 Prefab 实例的父节点（Edit 模式可见，参数保存在 Prefab 上，不在此覆写）
            GameObject canvasGo = new GameObject("HUD_Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(gs.transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            TimerCardView timerView = InstantiateHudView<TimerCardView>(canvasGo.transform,
                "Assets/UI/HUD/P_HUD_TimerCard.prefab");
            CollectCardView collectView = InstantiateHudView<CollectCardView>(canvasGo.transform,
                "Assets/UI/HUD/P_HUD_CollectCard.prefab");
            ControlsHintView hintView = InstantiateHudView<ControlsHintView>(canvasGo.transform,
                "Assets/UI/HUD/P_HUD_ControlsHint.prefab");
            hud.BindViews(timerView, collectView, hintView);
        }

        private static T InstantiateHudView<T>(Transform parent, string prefabPath) where T : Component
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[MuseumAssetSetup] 缺少 HUD Prefab: " + prefabPath + "（可运行 Tools/午夜跑路博物馆/生成HUD独立Prefab）");
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = prefab.name.Replace("P_HUD_", "");
            SetStaticRecursive(go, false);
            T view = go.GetComponent<T>();
            if (view == null) Debug.LogWarning("[MuseumAssetSetup] HUD Prefab 缺少组件 " + typeof(T).Name + ": " + prefabPath);
            return view;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(t.GetChild(i).gameObject);
        }

        private static void SetStaticRecursive(GameObject go, bool isStatic)
        {
            go.isStatic = isStatic;
            foreach (Transform child in go.transform)
                SetStaticRecursive(child.gameObject, isStatic);
        }

        #endregion
    }
}
