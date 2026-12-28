using UnityEngine;
using UnityEngine.EventSystems;

namespace MidnightMuseum
{
    /// <summary>
    /// 桌面开始界面上的 3D 纸片按钮：悬停抬起并提亮，点击触发对应菜单动作。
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
            SensitivityDown,
            QualityLow,
            QualityMedium,
            QualityHigh
        }

        public PaperAction action;
        public MainMenuController controller;
        public float hoverLift = 0.022f;

        private Vector3 _basePosition;
        private Color _baseColor;
        private MeshRenderer _meshRenderer;
        private bool _hovered;

        private void Awake()
        {
            _basePosition = transform.position;
            _meshRenderer = GetComponentInChildren<MeshRenderer>();
            if (_meshRenderer != null)
                _baseColor = _meshRenderer.material.color;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (controller != null) controller.SetPaperHover(true);
            SetVisual(hoverLift, _baseColor * 1.14f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            if (controller != null) controller.SetPaperHover(false);
            SetVisual(0f, _baseColor);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (controller == null) return;
            controller.SetPaperHover(false);
            SetVisual(0f, _baseColor);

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
                case PaperAction.QualityLow: controller.SetQuality(0); break;
                case PaperAction.QualityMedium: controller.SetQuality(Mathf.Min(1, QualitySettings.names.Length - 1)); break;
                case PaperAction.QualityHigh: controller.SetQuality(Mathf.Max(0, QualitySettings.names.Length - 1)); break;
            }
        }

        private void SetVisual(float lift, Color color)
        {
            transform.position = _basePosition + Vector3.up * lift;
            if (_meshRenderer != null)
                _meshRenderer.material.color = color;
        }

        private void OnDisable()
        {
            if (_hovered && controller != null) controller.SetPaperHover(false);
            _hovered = false;
        }
    }
}
