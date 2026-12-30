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

        [Header("Ambient Idle（主菜单三张纸片）")]
        public float idleFloatAmplitude = 0.009f;   // 待机上下浮动幅度（米）
        public float idleFloatSpeed = 0.55f;        // 待机浮动速度（弧度/秒）
        public float idleTiltDegrees = 1.3f;        // 待机轻微翘角/摇摆幅度（度）
        public float sealPulseInterval = 4.6f;      // 开始游戏红章待机脉动间隔（秒），实际带随机浮动

        private float _idlePhase;
        private float _nextSealPulseAt;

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

            _idlePhase = _basePosition.x * 3.1f + _basePosition.z * 5.7f;
            _nextSealPulseAt = Time.unscaledTime + 2.2f + Mathf.Abs(_idlePhase % 1.4f);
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
            float t = Time.unscaledTime;
            float target = _hovered ? 1f : 0f;
            _amount = Mathf.MoveTowards(_amount, target, dt * 10f);
            ApplyVisuals(_amount, t);

            // 开始游戏红章：待机时偶尔轻轻脉动一下（悬停/点击的强脉动优先）
            if (_seal != null)
            {
                if (_sealPulse <= 0f && action == PaperAction.StartGame && !_hovered && t >= _nextSealPulseAt)
                {
                    _sealPulse = 0.62f;
                    _nextSealPulseAt = t + sealPulseInterval * Random.Range(0.8f, 1.35f);
                }
                if (_sealPulse > 0f)
                {
                    _sealPulse = Mathf.Max(0f, _sealPulse - dt * 3.5f);
                    float pop = Mathf.Sin(_sealPulse * Mathf.PI) * 0.35f + _sealPulse * 0.08f;
                    _seal.localScale = _sealBaseScale * (1f + pop);
                    _seal.localRotation = Quaternion.Euler(0f, -8f, 0f) * Quaternion.Euler(0f, 0f, Mathf.Sin(_sealPulse * Mathf.PI * 2f) * 6f * _sealPulse);
                }
            }
        }

        private void ApplyVisuals(float amount, float t)
        {
            float eased = amount * amount * (3f - 2f * amount);

            if (IsMainPaper)
            {
                // 待机：极慢上下浮动 + 轻微翘角，像被风吹着
                float idleY = Mathf.Sin(t * idleFloatSpeed + _idlePhase) * idleFloatAmplitude;
                float idleY2 = Mathf.Sin(t * idleFloatSpeed * 0.63f + _idlePhase * 1.7f) * idleFloatAmplitude * 0.35f;
                float idlePitch = Mathf.Sin(t * idleFloatSpeed * 0.82f + _idlePhase * 0.7f) * idleTiltDegrees * 0.75f;
                float idleYaw = Mathf.Sin(t * idleFloatSpeed * 0.57f + _idlePhase * 1.3f) * idleTiltDegrees * 0.55f;
                float idleRoll = Mathf.Sin(t * idleFloatSpeed * 0.71f + _idlePhase * 2.1f) * idleTiltDegrees;

                Vector3 up = Vector3.up;
                transform.position = _basePosition + up * (idleY + idleY2 + hoverLift * eased);
                transform.rotation = _baseRotation * Quaternion.Euler(hoverTiltX * eased + idlePitch, idleYaw, idleRoll);
                transform.localScale = _baseScale * Mathf.Lerp(1f, hoverScale, eased);
            }
            else
            {
                transform.position = _basePosition + Vector3.up * (hoverLift * eased);
            }

            if (_meshRenderer != null)
                _meshRenderer.material.color = Color.Lerp(_baseColor, _baseColor * hoverTint, eased);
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