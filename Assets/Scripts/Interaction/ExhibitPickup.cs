using System;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 6 件可收集展品交互组件：准星对准按 E 找回，隐藏模型并禁用碰撞，触发彩纸与音效。
    /// 挂在场景 Exhibits 下的 Exhibit_01…06 根物体上（根保留 BoxCollider，不勾 Static）。
    /// </summary>
    public class ExhibitPickup : MonoBehaviour, IInteractable
    {
        [Header("Identity")]
        public int exhibitIndex = 1;
        public string displayName = "展品";
        public bool collected;

        [Header("FX")]
        public Material confettiMaterial;

        public static event Action<ExhibitPickup> Picked;

        private Collider[] _rootColliders;
        private Transform _modelChild;

        public string Prompt
        {
            get { return collected ? "" : string.Format("按 E 找回「{0}」", displayName); }
        }

        private void Awake()
        {
            CacheRefs();
        }

        private void CacheRefs()
        {
            if (_rootColliders == null)
                _rootColliders = GetComponents<Collider>();
            if (_modelChild == null)
            {
                Transform t = transform.Find("Model");
                if (t != null) _modelChild = t;
            }
        }

        public bool CanInteract()
        {
            return !collected;
        }

        public void Interact()
        {
            if (collected) return;
            CacheRefs();
            collected = true;

            // 隐藏模型、禁用碰撞（根物体本身保持激活，便于重开 Reset）
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(false);
            if (_rootColliders != null)
            {
                foreach (Collider c in _rootColliders)
                    if (c != null) c.enabled = false;
            }

            Vector3 fxPos = transform.position + Vector3.up * 0.45f;
            FeedbackUtil.SpawnBurst(fxPos, confettiMaterial, 45, 3.6f, true);
            FeedbackUtil.PlayChime(exhibitIndex);

            if (Picked != null) Picked(this);
        }

        public void ResetPickup()
        {
            CacheRefs();
            collected = false;
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(true);
            if (_rootColliders != null)
            {
                foreach (Collider c in _rootColliders)
                    if (c != null) c.enabled = true;
            }
        }
    }
}
