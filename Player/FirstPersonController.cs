using GuitarShop.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GuitarShop.Player
{
    /// <summary>
    /// Birinci şahıs hareket (WASD + yerçekimi) ve fare ile bakış.
    /// Sadece yerel oyuncuda açıktır (PlayerLocalSetup açar). Pozisyon ve gövde yaw'ı
    /// Owner yetkili NetworkTransform ile diğerlerine gider; kamera pitch'i yereldir.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float lookSensitivity = 0.1f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Input (boş bırakılırsa varsayılan bağlamalar eklenir)")]
        [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value);
        [SerializeField] private InputAction lookAction = new InputAction("Look", InputActionType.Value);

        private CharacterController _controller;
        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (moveAction.bindings.Count == 0)
            {
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");
            }
            if (lookAction.bindings.Count == 0)
            {
                lookAction.AddBinding("<Mouse>/delta");
            }
        }

        private void OnEnable()
        {
            Physics.SyncTransforms();
            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
            moveAction.Enable();
            lookAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
            lookAction.Disable();
        }

        private void Update()
        {
            HandleCursorToggle();
            HandleLook();
            HandleMove();
        }

        private void HandleCursorToggle()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;

            // Menü açıksa (veya Esc bu karede bir menüyü kapattıysa) Esc menünündür; imlece dokunma.
            if (LocalUIState.IsEscapeConsumed) return;

            bool lockNow = Cursor.lockState != CursorLockMode.Locked;
            Cursor.lockState = lockNow ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockNow;
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 delta = lookAction.ReadValue<Vector2>() * lookSensitivity;
            _yaw += delta.x;
            _pitch = Mathf.Clamp(_pitch - delta.y, -maxPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleMove()
        {
            Vector2 input = Cursor.lockState == CursorLockMode.Locked
                ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f)
                : Vector2.zero;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * moveSpeed;

            if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _controller.Move(move * Time.deltaTime);
        }
    }
}
