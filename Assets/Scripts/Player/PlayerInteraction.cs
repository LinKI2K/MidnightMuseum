using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 第一人称统一交互：相机中心 Raycast（≤2.5m）命中 IInteractable → 提供 Prompt → 按 E 触发。
    /// 挂在 P_FirstPersonPlayer 根物体上。
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        public float interactDistance = 2.5f;
        public Camera viewCamera;

        public IInteractable CurrentTarget { get; private set; }
        public GameObject CurrentTargetObject { get; private set; }
        public string CurrentPrompt { get; private set; }

        private FirstPersonController _fpc;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            ResolveCamera();
        }

        private void ResolveCamera()
        {
            if (viewCamera == null)
            {
                if (_fpc != null && _fpc.cameraTransform != null)
                    viewCamera = _fpc.cameraTransform.GetComponent<Camera>();
                if (viewCamera == null)
                    viewCamera = GetComponentInChildren<Camera>(true);
                if (viewCamera == null)
                    viewCamera = Camera.main;
            }
        }

        private void Update()
        {
            ResolveCamera();
            UpdateTarget();

            if (CurrentTarget != null && CurrentTarget.CanInteract() && Input.GetKeyDown(KeyCode.E))
            {
                CurrentTarget.Interact();
            }
        }

        public void UpdateTarget()
        {
            CurrentTarget = null;
            CurrentTargetObject = null;
            CurrentPrompt = null;
            if (viewCamera == null) return;

            Ray ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                IInteractable target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null)
                {
                    CurrentTarget = target;
                    CurrentTargetObject = (target as MonoBehaviour)?.gameObject;
                    CurrentPrompt = target.Prompt;
                }
            }
        }
    }
}
