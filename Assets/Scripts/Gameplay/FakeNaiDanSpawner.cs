using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 在前厅生成 3 个假奶蛋（真假道具玩法）：真奶蛋仍在后台 Exhibit_06_NaiDan (-3.5,0.45,11.5) 位置不动。
    /// 假身 = 与真奶蛋完全一致的模型（原材质原色，不灰化、不加底座），无灯柱 / 无展牌 / 无围栏，悬在与真身相同的 0.45m 高度。
    /// 识别点只剩：没有灯柱展牌围栏、位置在房间里不是正式展位。
    /// 生成点按候选表顺序挑前 3 个净空点，落点前做 0.62m 半径 OverlapSphere 净空检查，被占则顺延到下一个候选。
    /// 运行时自建，不改场景文件。
    /// </summary>
    public static class FakeNaiDanSpawner
    {
        public const int FakeCount = 3;

        /// <summary>真奶蛋根节点离地高度（Exhibit_06_NaiDan y=0.45），假身保持同高。</summary>
        private const float RealEggHeight = 0.45f;

        // 候选点（前厅：左北房 / 右北房 / 右外大房 / 左南房 / 中庭），取前 3 个净空点
        private static readonly Vector3[] Candidates =
        {
            new Vector3(-18.8f, 0f, 0.6f),    // 左北房 西北角
            new Vector3(13.4f, 0f, -1.6f),    // 右北房 白羽鸡展台西南侧
            new Vector3(17.5f, 0f, -5.5f),    // 右外大房 北侧
            new Vector3(-18.8f, 0f, -13.2f),  // 左南房 西南角
            new Vector3(6.2f, 0f, -5.6f)      // 中庭 东侧
        };

        public static readonly List<FakeNaiDanPickup> Spawned = new List<FakeNaiDanPickup>();

        private static Scene _builtScene;
        private static bool _built;

        public static void SpawnAll()
        {
            Scene active = SceneManager.GetActiveScene();
            if (_built && _builtScene == active) return;
            _built = true;
            _builtScene = active;
            Spawned.Clear();

            GameObject exhibit = GameObject.Find("Exhibit_06_NaiDan");
            if (exhibit == null)
            {
                Debug.LogWarning("[FakeNaiDanSpawner] 场景中找不到 Exhibit_06_NaiDan，跳过硬身生成。");
                return;
            }

            Transform srcModel = exhibit.transform.Find("Model");
            if (srcModel == null && exhibit.transform.childCount > 0)
                srcModel = exhibit.transform.GetChild(0);
            if (srcModel == null)
            {
                Debug.LogWarning("[FakeNaiDanSpawner] Exhibit_06_NaiDan 下找不到模型子物体，跳过硬身生成。");
                return;
            }

            Material confettiMat = null;
            ExhibitPickup realPickup = exhibit.GetComponent<ExhibitPickup>();
            if (realPickup != null) confettiMat = realPickup.confettiMaterial;

            int placed = 0;
            for (int i = 0; i < Candidates.Length && placed < FakeCount; i++)
            {
                Vector3 pos = Candidates[i];
                if (!IsClear(pos))
                {
                    Debug.LogWarning("[FakeNaiDanSpawner] 候选点被占用，顺延：" + pos);
                    continue;
                }
                placed++;
                FakeNaiDanPickup p = CreateFake(pos, srcModel, placed, confettiMat);
                Spawned.Add(p);
                Debug.Log("[FakeNaiDanSpawner]   FakeNaiDan_0" + placed + " 位置 (" + pos.x + ", " + pos.y + ", " + pos.z + ")");
            }

            if (placed < FakeCount)
                Debug.LogWarning("[FakeNaiDanSpawner] 仅放置了 " + placed + " / " + FakeCount + " 个假奶蛋，请检查候选点是否被新家具占用。");
            else
                Debug.Log("[FakeNaiDanSpawner] 已在前厅放置 " + placed + " 个假奶蛋。");
        }

        public static void ResetAll()
        {
            for (int i = 0; i < Spawned.Count; i++)
                if (Spawned[i] != null) Spawned[i].ResetPickup();
        }

        private static FakeNaiDanPickup CreateFake(Vector3 pos, Transform srcModel, int index, Material confettiMat)
        {
            GameObject root = new GameObject("FakeNaiDan_0" + index);
            root.transform.position = pos + Vector3.up * RealEggHeight; // 与真奶蛋同高

            // 外观与真奶蛋完全一致：整只克隆，不灰化、不加底座
            GameObject model = Object.Instantiate(srcModel.gameObject, root.transform);
            model.name = "Model";
            model.SetActive(true);
            model.transform.localPosition = srcModel.localPosition;
            model.transform.localRotation = srcModel.localRotation;
            model.transform.localScale = srcModel.localScale;

            // 根碰撞体：保证准星射线能命中并向上找到 FakeNaiDanPickup（覆盖地面到 0.9m 高度）
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = new Vector3(0.6f, 0.9f, 0.6f);

            FakeNaiDanPickup p = root.AddComponent<FakeNaiDanPickup>();
            p.confettiMaterial = confettiMat;
            return p;
        }

        private static bool IsClear(Vector3 pos)
        {
            Vector3 center = pos + Vector3.up * 1.1f;
            Collider[] hits = Physics.OverlapSphere(center, 0.62f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider h = hits[i];
                if (h == null || h.isTrigger) continue;
                if (h.GetComponentInParent<FirstPersonController>() != null) continue;
                return false;
            }
            return true;
        }
    }
}
