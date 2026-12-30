using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 假奶蛋（前厅 3 个）：与真奶蛋同款模型+假展台，但没有灯柱、没有展牌、没有围栏、颜色略灰。
    /// 拾取后**不弹任何文字提示**：只播一个「这是假的」占位音效 + 彩纸炸开消失 + 时间 -5 秒，不计入收集数。
    /// 提示音占位：PlaceholderSfx.PlayFakeFail()，把素材放到 Resources/Audio/SFX/FakeFail 即可自动替换。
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

            // 只给音效反馈，不显示任何文字（Toast 保持沉默）
            PlaceholderSfx.PlayFakeFail();

            Vector3 fxPos = transform.position + Vector3.up * 0.45f;
            FeedbackUtil.SpawnBurst(fxPos, confettiMaterial, 20, 2.6f, true);

            if (MuseumGameState.Instance != null)
                MuseumGameState.Instance.AddTime(-Mathf.Abs(penaltySeconds));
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