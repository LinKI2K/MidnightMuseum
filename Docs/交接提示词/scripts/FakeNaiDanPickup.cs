using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 假奶蛋（前厅 3 个）：与真奶蛋同款模型+假展台，但没有灯柱、没有展牌、没有围栏、颜色略灰。
    /// 交互提示文案与真品完全一致，拾取后提示「假的！」、时间 -5 秒、假身消失，不计入收集数。
    /// 挂在 FakeNaiDanSpawner 运行时生成的 FakeNaiDan_0x 根物体上。
    /// </summary>
    public class FakeNaiDanPickup : MonoBehaviour, IInteractable
    {
        public string displayName = "奶蛋";
        public float penaltySeconds = 5f;
        public Material confettiMaterial;
        public bool consumed;

        private Collider[] _colliders;

        public string Prompt
        {
            get { return consumed ? "" : string.Format("按 E 找回「{0}」", displayName); }
        }

        public bool CanInteract()
        {
            return !consumed;
        }

        public void Interact()
        {
            if (consumed) return;
            consumed = true;

            if (_colliders == null) _colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(false);
            foreach (Collider c in _colliders)
                if (c != null) c.enabled = false;

            Vector3 fxPos = transform.position + Vector3.up * 0.45f;
            FeedbackUtil.SpawnBurst(fxPos, confettiMaterial, 20, 2.6f, true);
            FeedbackUtil.PlayLockedClick();

            if (MuseumGameState.Instance != null)
                MuseumGameState.Instance.AddTime(-Mathf.Abs(penaltySeconds));
            MuseumGameState.RaiseToast("假的！这不是真奶蛋（时间 -5 秒）");
        }

        public void ResetPickup()
        {
            consumed = false;
            if (_colliders == null) _colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(true);
            foreach (Collider c in _colliders)
                if (c != null) c.enabled = true;
        }
    }
}