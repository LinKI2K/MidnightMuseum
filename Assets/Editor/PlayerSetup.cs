using MidnightMuseum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class PlayerSetup
{
    private const string MenuPath = "Tools/午夜跑路博物馆/创建第一人称玩家";
    private const string VenueScene = "Assets/Scenes/GameScene.unity";
    private const string MatPath = "Assets/Materials/Whitebox/M_Player.mat";
    private const string VersionKey = "MM_PlayerSetupVersion";
    private const int SetupVersion = 2;

    private static bool _building;

    static PlayerSetup()
    {
        if (EditorPrefs.GetInt(VersionKey, 0) < SetupVersion)
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }
    }

    private static void OnEditorUpdate()
    {
        EditorApplication.update -= OnEditorUpdate;
        if (_building) return;
        if (EditorPrefs.GetInt(VersionKey, 0) >= SetupVersion) return;
        Build();
    }

    [MenuItem(MenuPath)]
    public static void Build()
    {
        if (_building) return;
        _building = true;
        try
        {
            Scene scene = EditorSceneManager.OpenScene(VenueScene, OpenSceneMode.Single);

            GameObject existing = GameObject.Find("Player");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            Transform spawn = GameObject.Find("PlayerSpawn")?.transform;
            Vector3 spawnPos = spawn != null ? spawn.position : new Vector3(0f, 0f, -4.5f);
            Quaternion spawnRot = spawn != null ? spawn.rotation : Quaternion.identity;

            const float height = 2f;
            const float radius = 0.35f;

            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(spawnPos.x, spawnPos.y + height * 0.5f, spawnPos.z);
            player.transform.rotation = spawnRot;
            player.transform.localScale = new Vector3(radius / 0.5f, height / 2f, radius / 0.5f);

            MeshRenderer mr = player.GetComponent<MeshRenderer>();
            mr.sharedMaterial = EnsurePlayerMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Collider builtIn = player.GetComponent<Collider>();
            if (builtIn != null) Object.DestroyImmediate(builtIn);

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.radius = radius;
            cc.height = height;
            cc.center = Vector3.zero;
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;

            GameObject camGo = new GameObject("FirstPersonCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            camGo.transform.localRotation = Quaternion.identity;

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.allowHDR = false;
            if (camGo.GetComponent<AudioListener>() == null)
                camGo.AddComponent<AudioListener>();

            FirstPersonController ctrl = player.AddComponent<FirstPersonController>();
            ctrl.cameraTransform = camGo.transform;

            PlayerInteraction interaction = player.GetComponent<PlayerInteraction>();
            if (interaction == null) interaction = player.AddComponent<PlayerInteraction>();
            interaction.viewCamera = cam;
            interaction.interactDistance = 2.5f;

            EditorSceneManager.MoveGameObjectToScene(player, scene);
            EditorSceneManager.SaveScene(scene, VenueScene);
            EditorPrefs.SetInt(VersionKey, SetupVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[PlayerSetup] 已在 " + VenueScene + " 创建 Player 胶囊体（位置 "
                + player.transform.position + "，眼高 1.6m），挂载 CharacterController + FirstPersonController + PlayerInteraction");
        }
        finally
        {
            _building = false;
        }
    }

    private static Material EnsurePlayerMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat != null) return mat;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        mat = new Material(sh);
        mat.color = new Color(0.29f, 0.565f, 0.851f, 1f);
        AssetDatabase.CreateAsset(mat, MatPath);
        return mat;
    }
}
