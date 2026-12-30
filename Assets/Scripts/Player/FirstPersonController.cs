using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 《午夜跑路博物馆》第一人称角色控制：
    /// WASD 移动 / 空格跳跃 / Shift 加速 / 鼠标环视（灵敏度读取设置面板的 PlayerPrefs）
    /// 依赖 CharacterController 组件处理地面碰撞与滑动。
    /// v_effects：水平速度改为带加速/减速的惯性模型（由 PlayerEffects 每帧写入倍率），
    ///            支持「咸鱼跃」跳跃高度倍率、「逆骨」WASD 反转、「打鸡血」滑行惯性。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInteraction))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 4.0f;
        public float runSpeed = 7.5f;
        public float gravity = -18f;
        public float jumpHeight = 1.2f;
        public float groundStickVelocity = -2f;

        [Header("Effects（由 PlayerEffects 每帧写入，勿手改）")]
        public float accelTime = 0.06f;
        public float decelTime = 0.08f;
        public float moveSpeedMultiplier = 1f;
        public float jumpHeightMultiplier = 1f;
        public bool invertMoveInput = false;

        [Header("Camera")]
        public Transform cameraTransform;
        public float eyeHeight = 1.6f;
        public float minPitch = -85f;
        public float maxPitch = 85f;
        public float sensitivityScale = 2f;
        public string sensitivityPrefKey = "MM_MouseSensitivity";

        private CharacterController _cc;
        private float _verticalVelocity;
        private Vector3 _planarVelocity;
        private float _yaw;
        private float _pitch;
        private float _mouseSensitivity = 2f;
        private float _ignoreLookTimer;

        public bool IsGrounded { get { return _cc != null && _cc.isGrounded; } }
        public bool IsRunning { get; private set; }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }

            if (cameraTransform != null)
            {
                float localEyeY = eyeHeight - (_cc.height * 0.5f + _cc.center.y);
                Vector3 p = cameraTransform.localPosition;
                p.y = localEyeY;
                cameraTransform.localPosition = p;

                _yaw = transform.eulerAngles.y;
                _pitch = cameraTransform.localEulerAngles.x;
                if (_pitch > 180f) _pitch -= 360f;
            }
            else
            {
                _yaw = transform.eulerAngles.y;
            }

            EnsureInteraction();
        }

        /// <summary>
        /// 兜底保证玩家身上一定有 PlayerInteraction（E 键交互入口），避免场景/预制体漏挂导致按 E 无反应。
        /// 同时把相机引用补绑到 PlayerInteraction.viewCamera。
        /// </summary>
        public PlayerInteraction EnsureInteraction()
        {
            PlayerInteraction pi = GetComponent<PlayerInteraction>();
            if (pi == null) pi = gameObject.AddComponent<PlayerInteraction>();
            if (pi.viewCamera == null && cameraTransform != null)
                pi.viewCamera = cameraTransform.GetComponent<Camera>();
            return pi;
        }

        private void Start()
        {
            _mouseSensitivity = PlayerPrefs.GetFloat(sensitivityPrefKey, 2f);
            LockCursor();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0)) LockCursor();
            }

            UpdateLook();
            UpdateMove();
        }

        private void UpdateLook()
        {
            if (_ignoreLookTimer > 0f)
            {
                _ignoreLookTimer -= Time.deltaTime;
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                return;
            }
            float sens = Mathf.Max(0.1f, _mouseSensitivity) * sensitivityScale;
            _yaw += Input.GetAxis("Mouse X") * sens;
            _pitch -= Input.GetAxis("Mouse Y") * sens;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraTransform != null)
                cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void UpdateMove()
        {
            PlayerEffects fx = PlayerEffects.Instance;
            if (fx != null)
            {
                moveSpeedMultiplier = fx.MoveMul;
                jumpHeightMultiplier = fx.JumpHeightMul;
                accelTime = fx.AccelTime;
                decelTime = fx.DecelTime;
                invertMoveInput = fx.InvertMove;
            }

            float ix = Input.GetAxisRaw("Horizontal");
            float iz = Input.GetAxisRaw("Vertical");
            if (invertMoveInput)
            {
                ix = -ix;
                iz = -iz;
            }
            Vector3 input = new Vector3(ix, 0f, iz);
            if (input.sqrMagnitude > 1f) input.Normalize();

            IsRunning = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = (IsRunning ? runSpeed : walkSpeed) * Mathf.Max(0.05f, moveSpeedMultiplier);
            Vector3 targetVel = transform.TransformDirection(input) * speed;

            // 平时 0.06/0.08s 几乎无感；「打鸡血」后 0.45/0.90s 变成脚底抹油式的滑行惯性
            bool accelerating = targetVel.sqrMagnitude >= _planarVelocity.sqrMagnitude;
            float t = accelerating ? Mathf.Max(0.01f, accelTime) : Mathf.Max(0.01f, decelTime);
            float rate = Mathf.Max(speed, 0.01f) / t;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVel, rate * Time.deltaTime);

            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = groundStickVelocity;
                if (Input.GetButtonDown("Jump"))
                {
                    float h = Mathf.Max(0.01f, jumpHeight * Mathf.Max(0.05f, jumpHeightMultiplier));
                    _verticalVelocity = Mathf.Sqrt(2f * -gravity * h);
                }
            }

            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 move = _planarVelocity;
            move.y = _verticalVelocity;
            _cc.Move(move * Time.deltaTime);
        }

        /// <summary>传送到指定位置与朝向（用于出生点生成/复位），同步内部 yaw 缓存避免下一帧覆盖朝向。</summary>
        public void Teleport(Vector3 position, Quaternion rotation, float pitch = 0f)
        {
            float yaw = rotation.eulerAngles.y;
            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            _verticalVelocity = groundStickVelocity;
            _planarVelocity = Vector3.zero;
            _ignoreLookTimer = 0.3f;
            if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            // 锁定光标时系统会产生一段回中鼠标位移，给短时间窗过滤避免开局/重锁时视角猛甩
            _ignoreLookTimer = 0.35f;
        }
    }
}