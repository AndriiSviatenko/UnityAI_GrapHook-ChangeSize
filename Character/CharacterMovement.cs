using UnityEngine;
using UnityEngine.InputSystem;

namespace Character
{
    [RequireComponent(typeof(CharacterController))]
    public class CharacterMovement : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float baseMoveSpeed = 5f;
        [SerializeField] private float baseJumpHeight = 1.5f;
        [SerializeField] private float gravity = -9.81f;
        [SerializeField] private float footstepInterval = 0.5f;

        [Header("Look Settings")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 0.1f;
        [SerializeField] private float verticalLookLimit = 85f;

        private CharacterController _controller;
        private PlayerSizeController _sizeController;
        
        private Vector3 _velocity;
        private bool _isGrounded;
        private float _xRotation;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;

        private Rigidbody _rb;

        private float _footstepTimer;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _sizeController = GetComponent<PlayerSizeController>();
            _rb = GetComponent<Rigidbody>();

            if (InputSystem.actions != null)
            {
                _moveAction = InputSystem.actions.FindAction("Move");
                _lookAction = InputSystem.actions.FindAction("Look");
                _jumpAction = InputSystem.actions.FindAction("Jump");
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            HandleLook();

            if (!_controller.enabled) return;

            HandleMovement();
            HandleFootsteps();
        }

        public void SyncVelocity(Vector3 newVelocity)
        {
            _velocity = newVelocity;
            // Only update Rigidbody if it's currently active/dynamic
            if (_rb != null && !_rb.isKinematic) 
            {
                _rb.linearVelocity = newVelocity;
            }
        }

        private void HandleLook()
        {
            if (_lookAction == null || cameraTransform == null) return;

            Vector2 lookValue = _lookAction.ReadValue<Vector2>() * mouseSensitivity;

            _xRotation -= lookValue.y;
            _xRotation = Mathf.Clamp(_xRotation, -verticalLookLimit, verticalLookLimit);
            cameraTransform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

            transform.Rotate(Vector3.up * lookValue.x);
        }

        private bool _wasGrounded;

        private void HandleMovement()
        {
            _wasGrounded = _isGrounded;
            _isGrounded = _controller.isGrounded;

            if (_isGrounded && !_wasGrounded && _velocity.y < -1f)
            {
                // Landed
                if (_sizeController != null) _sizeController.PlayFootstep(); // Reusing footstep for landing for now
            }

            if (_isGrounded && _velocity.y < 0)
            {
                _velocity.y = -2f; 
            }

            Vector2 input = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector3 move = transform.right * input.x + transform.forward * input.y;

            float speed = baseMoveSpeed;
            Vector3 movement = move * speed;
            _controller.Move(movement * Time.deltaTime);

            if (_jumpAction != null && _jumpAction.WasPressedThisFrame() && _isGrounded)
            {
                float jumpHeight = baseJumpHeight * (_sizeController != null ? _sizeController.CurrentJumpMultiplier : 1f);
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _velocity.y += gravity * Time.deltaTime;
            _controller.Move(_velocity * Time.deltaTime);

            // Sync Rigidbody velocity for Portal system compatibility
            if (_rb != null && !_rb.isKinematic)
            {
                // Simple approximation of current velocity
                _rb.linearVelocity = movement + _velocity;
            }
}

        private void HandleFootsteps()
        {
            if (!_isGrounded) return;
            
            Vector2 input = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            if (input.sqrMagnitude > 0.01f)
            {
                _footstepTimer -= Time.deltaTime;
                if (_footstepTimer <= 0f)
                {
                    if (_sizeController != null) _sizeController.PlayFootstep();
                    _footstepTimer = footstepInterval;
                }
            }
            else
            {
                _footstepTimer = 0;
            }
        }

        /// <summary>
        /// Call this when the character is teleported to ensure the CharacterController doesn't fight the position change.
        /// </summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _controller.enabled = false;
            transform.position = position;
            transform.rotation = rotation;
            _controller.enabled = true;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody;

            // Don't push kinematic rigidbodies or if there's no rigidbody
            if (body == null || body.isKinematic) return;

            // Check if it's a PushableObject and if we can move it
            PushableObject pushable = hit.collider.GetComponent<PushableObject>();
            if (pushable != null && _sizeController != null)
            {
                if (!pushable.CanBeMovedBy(_sizeController.CurrentSize)) return;
            }

            // We don't want to push objects below us
            if (hit.moveDirection.y < -0.3) return;

            // Calculate push direction from move direction
            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            float force = _sizeController != null ? _sizeController.CurrentPushForce : 2f;
            
            body.AddForceAtPosition(pushDir * force, hit.point, ForceMode.Impulse);
        }
    }
}
