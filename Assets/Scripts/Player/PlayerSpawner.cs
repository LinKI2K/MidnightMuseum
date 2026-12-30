using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 场景启动自动生成值班保安：将 P_FirstPersonPlayer 放到 PlayerSpawn 位置。
    /// 注意控制器根 pivot 在胶囊中心（cc.center=0, height=2），因此世界 y = PlayerSpawn.y + 1.0。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerSpawner : MonoBehaviour
    {
        public GameObject playerPrefab;
        public Transform spawnPoint;

        public Transform SpawnedPlayer { get; private set; }

        private void Awake()
        {
            SpawnAtPoint();
        }

        public Transform SpawnAtPoint()
        {
            if (spawnPoint == null)
            {
                GameObject sp = GameObject.Find("PlayerSpawn");
                if (sp != null) spawnPoint = sp.transform;
            }

            Quaternion rot = spawnPoint != null
                ? Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f)
                : Quaternion.identity;
            Vector3 footPos = spawnPoint != null ? spawnPoint.position : new Vector3(-11.2f, 0f, -24f);

            GameObject prefab = playerPrefab != null
                ? playerPrefab
                : Resources.Load<GameObject>("P_FirstPersonPlayer");

            // 先从预制体读取胶囊参数算好落点，Instantiate 时直接传坐标与朝向，保证 Awake 读到的旋转正确
            float halfHeight = 1f;
            if (prefab != null)
            {
                CharacterController pcc = prefab.GetComponent<CharacterController>();
                if (pcc != null) halfHeight = pcc.height * 0.5f + pcc.center.y;
            }
            Vector3 targetPos = footPos + Vector3.up * halfHeight;

            FirstPersonController existing = FindObjectOfType<FirstPersonController>();
            GameObject playerGo;
            if (existing != null)
            {
                playerGo = existing.gameObject;
            }
            else if (prefab != null)
            {
                playerGo = Instantiate(prefab, targetPos, rot);
                playerGo.name = "Player";
            }
            else
            {
                Debug.LogError("[PlayerSpawner] 未指定 P_FirstPersonPlayer 预制体，无法生成玩家。");
                return null;
            }

            FirstPersonController fpc = playerGo.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.walkSpeed = 5f;
                fpc.runSpeed = 8f;
                if (fpc.cameraTransform == null)
                {
                    Camera c = playerGo.GetComponentInChildren<Camera>(true);
                    if (c != null) fpc.cameraTransform = c.transform;
                }
                Camera cam = fpc.cameraTransform != null ? fpc.cameraTransform.GetComponent<Camera>() : null;
                if (cam != null) cam.tag = "MainCamera";
                // 复用场景里已有的 FirstPersonController 时，确保 E 键交互组件与相机引用都存在
                fpc.EnsureInteraction();
            }

            fpc.Teleport(targetPos, rot);
            SpawnedPlayer = playerGo.transform;
            return SpawnedPlayer;
        }
    }
}
