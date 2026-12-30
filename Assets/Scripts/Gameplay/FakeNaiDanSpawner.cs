using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 在前厅生成 3 个假奶蛋（真假道具玩法）：真奶蛋仍在后台 Exhibit_06_NaiDan (-3.5,0.45,11.5) 位置不动。
    /// 假身 = 假展台 + 克隆的奶蛋模型（灰度 0.62 预览色）+ 无灯柱 / 无展牌 / 无围栏。
    /// 生成点按候选表顺序挑前 3 个净空点，落点前做 0.62m 半径 OverlapSphere 净空检查，被占则顺延到下一个候选。
    /// 运行时自建，不改场景文件。
    /// v_effects：FindPedestalMaterial 改为遍历子 Renderer、跳过 TextMeshPro 字体材质，避免取到铭牌字色。
    /// </summary>
    public static class FakeNaiDanSpawner
    {
        public const int FakeCount = 3;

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

            Material pedMat = FindPedestalMaterial();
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
                FakeNaiDanPickup p = CreateFake(pos, srcModel, placed, pedMat, confettiMat);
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

        private static FakeNaiDanPickup CreateFake(Vector3 pos, Transform srcModel, int index,
            Material pedMat, Material confettiMat)
        {
            GameObject root = new GameObject("FakeNaiDan_0" + index);
            root.transform.position = pos;

            // 假展台：0.9m 立方，沿用真展台材质；不挂灯柱 / 展牌 / 围栏
            GameObject ped = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ped.name = "FakePedestal";
            Collider pedCol = ped.GetComponent<Collider>();
            if (pedCol != null) Object.Destroy(pedCol);
            ped.transform.SetParent(root.transform, false);
            ped.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            ped.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
            if (pedMat != null) ped.GetComponent<Renderer>().sharedMaterial = pedMat;

            // 克隆奶蛋模型，放到展台顶 y=0.9
            GameObject model = Object.Instantiate(srcModel.gameObject, root.transform);
            model.name = "Model";
            model.SetActive(true);
            model.transform.localPosition = new Vector3(srcModel.localPosition.x, 0.9f + srcModel.localPosition.y, srcModel.localPosition.z);
            model.transform.localRotation = srcModel.localRotation;
            model.transform.localScale = srcModel.localScale;
            GreyOut(model);

            // 根碰撞体：保证准星射线能命中并向上找到 FakeNaiDanPickup
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.8f, 0f);
            bc.size = new Vector3(0.9f, 1.6f, 0.9f);

            FakeNaiDanPickup p = root.AddComponent<FakeNaiDanPickup>();
            p.confettiMaterial = confettiMat;
            return p;
        }

        private static void GreyOut(GameObject go)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            Color gray = new Color(0.62f, 0.64f, 0.62f, 1f);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material mat = r.sharedMaterial;
                if (mat == null) continue;
                r.GetPropertyBlock(mpb);
                if (mat.HasProperty("_BaseColor")) mpb.SetColor("_BaseColor", gray);
                else if (mat.HasProperty("_Color")) mpb.SetColor("_Color", gray);
                r.SetPropertyBlock(mpb);
            }
        }

        private static Material FindPedestalMaterial()
        {
            string[] names = { "Pedestal_06", "Pedestal_01" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = GameObject.Find(names[i]);
                if (go == null) continue;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    Material mat = r.sharedMaterial;
                    if (mat == null || mat.shader == null) continue;
                    string sh = mat.shader.name;
                    if (sh.Contains("TextMeshPro") || sh.Contains("TMP")) continue;              // 跳过铭牌字体材质
                    if (mat.HasProperty("_BaseColor") || mat.HasProperty("_Color")) return mat;   // 台身素体材质
                }
            }
            return null; // 找不到时假展台保留 CreatePrimitive 默认白材质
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
