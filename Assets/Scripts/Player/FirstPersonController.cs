using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 《午夜跑路博物馆》第一人称角色控制：
    /// WASD 移动 / 空格跳跃 / Shift 加速 / 鼠标环视（灵敏度读取设置面板的 PlayerPrefs）
    /// 依赖 CharacterController 组件处理地面碰撞与滑动。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 4.0f;
        public float runSpeed = 7.5f;
        public float gravity = -18f;
        public float jumpHeight = 1.2f;
        public float groundStickVelocity = -2f;

        [Header("Camera")]
        public Transform cameraTransform;
        public float eyeHeight = 1.6f;
        public float minPitch = -85f;
        public float maxPitch = 85f;
        public float sensitivityScale = 2f;
        public string sensitivityPrefKey = "MM_MouseSensitivity";

        private CharacterController _cc;
        private float _verticalVelocity;
        private float _yaw;
        private float _pitch;
        private float _mouseSensitivity = 2f;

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
            Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();

            IsRunning = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = IsRunning ? runSpeed : walkSpeed;
            Vector3 move = transform.TransformDirection(input) * speed;

            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = groundStickVelocity;
                if (Input.GetButtonDown("Jump"))
                    _verticalVelocity = Mathf.Sqrt(2f * -gravity * jumpHeight);
            }

            _verticalVelocity += gravity * Time.deltaTime;
            move.y = _verticalVelocity;
            _cc.Move(move * Time.deltaTime);
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
