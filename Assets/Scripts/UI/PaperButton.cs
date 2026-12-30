using UnityEngine;
using UnityEngine.EventSystems;

namespace MidnightMuseum
{
    /// <summary>
    /// 桌面开始界面上的 3D 纸片按钮：悬停抬起、轻微倾斜放大、提亮，主菜单三张纸片悬停时红章/纸面有反馈；点击触发对应菜单动作。
    /// 依赖相机上的 PhysicsRaycaster 与场景中的 EventSystem。
    /// </summary>
    public class PaperButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public enum PaperAction
        {
            StartGame,
            Gallery,
            Settings,
            ClosePanel,
            VolumeUp,
            VolumeDown,
            SensitivityUp,
            SensitivityDown
        }

        public PaperAction action;
        public MainMenuController controller;
        public float hoverLift = 0.022f;
        public float hoverScale = 1.035f;
        public float hoverTiltX = -2.5f;
        public float hoverTint = 1.12f;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Vector3 _baseScale;
        private Color _baseColor;
        private MeshRenderer _meshRenderer;
        private Transform _seal;
        private Vector3 _sealBaseScale;
        private bool _hovered;
        private float _amount;
        private float _sealPulse;

        private bool IsMainPaper
        {
            get
            {
                return action == PaperAction.StartGame || action == PaperAction.Gallery || action == PaperAction.Settings;
            }
        }

        private void Awake()
        {
            _basePosition = transform.position;
            _baseRotation = transform.rotation;
            _baseScale = transform.localScale;

            _meshRenderer = GetComponentInChildren<MeshRenderer>();
            if (_meshRenderer != null)
                _baseColor = _meshRenderer.material.color;

            _seal = transform.Find("Seal");
            if (_seal != null)
                _sealBaseScale = _seal.localScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (controller != null) controller.SetPaperHover(true);
            _sealPulse = 1f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            if (controller != null) controller.SetPaperHover(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (controller == null) return;
            _hovered = false;
            controller.SetPaperHover(false);
            _sealPulse = 1f;

            switch (action)
            {
                case PaperAction.StartGame: controller.OnStartGame(); break;
                case PaperAction.Gallery: controller.OnOpenGallery(); break;
                case PaperAction.Settings: controller.OnOpenSettings(); break;
                case PaperAction.ClosePanel: controller.OnClosePanel(); break;
                case PaperAction.VolumeUp: controller.AdjustVolume(0.1f); break;
                case PaperAction.VolumeDown: controller.AdjustVolume(-0.1f); break;
                case PaperAction.SensitivityUp: controller.AdjustSensitivity(0.5f); break;
                case PaperAction.SensitivityDown: controller.AdjustSensitivity(-0.5f); break;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = _hovered ? 1f : 0f;
            if (!Mathf.Approximately(_amount, target))
            {
                _amount = Mathf.MoveTowards(_amount, target, dt * 10f);
                ApplyVisuals(_amount);
            }

            if (_seal != null && _sealPulse > 0f)
            {
                _sealPulse = Mathf.Max(0f, _sealPulse - dt * 3.5f);
                float pop = Mathf.Sin(_sealPulse * Mathf.PI) * 0.35f + _sealPulse * 0.08f;
                _seal.localScale = _sealBaseScale * (1f + pop);
                _seal.localRotation = Quaternion.Euler(0f, -8f, 0f) * Quaternion.Euler(0f, 0f, Mathf.Sin(_sealPulse * Mathf.PI * 2f) * 6f * _sealPulse);
            }
        }

        private void ApplyVisuals(float amount)
        {
            float eased = amount * amount * (3f - 2f * amount);
            transform.position = _basePosition + Vector3.up * (hoverLift * eased);
            if (_meshRenderer != null)
                _meshRenderer.material.color = Color.Lerp(_baseColor, _baseColor * hoverTint, eased);

            if (IsMainPaper)
            {
                transform.rotation = _baseRotation * Quaternion.Euler(hoverTiltX * eased, 0f, 0f);
                transform.localScale = _baseScale * Mathf.Lerp(1f, hoverScale, eased);
            }
        }

        private void OnDisable()
        {
            if (_hovered && controller != null) controller.SetPaperHover(false);
            _hovered = false;
            _amount = 0f;
            _sealPulse = 0f;
            transform.position = _basePosition;
            if (IsMainPaper)
            {
                transform.rotation = _baseRotation;
                transform.localScale = _baseScale;
            }
            if (_seal != null)
            {
                _seal.localScale = _sealBaseScale;
                _seal.localRotation = Quaternion.Euler(0f, -8f, 0f);
            }
            if (_meshRenderer != null)
                _meshRenderer.material.color = _baseColor;
        }
    }
}