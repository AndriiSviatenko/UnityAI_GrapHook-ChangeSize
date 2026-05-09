using UnityEngine;
using UnityEngine.InputSystem;

namespace Character
{
    [RequireComponent(typeof(Rigidbody))]
    public class GrapplingHook : MonoBehaviour
    {
        [Header("Settings")]
        public float maxDistance = 100f;
        public float minDistance = 2f;
        public float grappleSpeed = 10f;
        public float swingForce = 70f;
        public float jumpBoost = 5f;
        public LayerMask grappleLayer;
        public Transform cameraTransform;
        
        [Header("Rope Visualization")]
        public GrapplingRope ropeRenderer;

        private Rigidbody _rb;
        private CharacterController _controller;
        private ConfigurableJoint _joint;
        private Vector3 _grapplePoint;
        private bool _isGrappling;

        private InputAction _grappleAction;
        private InputAction _moveAction;
        private InputAction _jumpAction;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _controller = GetComponent<CharacterController>();
            
            // Try to find the camera if not explicitly set
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
                else if (Camera.main != null) cameraTransform = Camera.main.transform;
            }

            if (InputSystem.actions != null)
            {
                _grappleAction = InputSystem.actions.FindAction("Grapple");
                _moveAction = InputSystem.actions.FindAction("Move");
                _jumpAction = InputSystem.actions.FindAction("Jump");

                // Explicitly enable actions if they aren't globally enabled
                _grappleAction?.Enable();
            }
}

        [SerializeField] private float collisionCooldown = 0.2f;

        private float _grappleStartTime;

        private void Update()
        {
            // Debug visualization of potential grapple hit
            if (cameraTransform != null && !_isGrappling)
            {
                Ray debugRay = new Ray(cameraTransform.position, cameraTransform.forward);
                if (PerformGrappleRaycast(debugRay, out RaycastHit hit))
                {
                    Debug.DrawLine(cameraTransform.position, hit.point, Color.green);
                }
            }

            if (_grappleAction != null)
            {
                if (_grappleAction.WasPressedThisFrame())
                {
                    StartGrapple();
                }
                else if (_grappleAction.WasReleasedThisFrame())
                {
                    StopGrapple(false);
                }
            }

            if (_isGrappling)
            {
                if (_jumpAction != null && _jumpAction.WasPressedThisFrame())
                {
                    StopGrapple(true);
                }
                else
                {
                    CheckLineOfSight();
                }
            }
        }

        private bool PerformGrappleRaycast(Ray ray, out RaycastHit hit)
        {
            // We use RaycastAll to find the first hit that is NOT the player
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, grappleLayer);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in hits)
            {
                // Ignore hits on the player's own gameobject or its children
                if (h.collider.transform.root == transform.root) continue;
                
                hit = h;
                return true;
            }

            hit = new RaycastHit();
            return false;
        }

        private void CheckLineOfSight()
        {
            if (cameraTransform == null) return;

            // Raycast from camera to grapple point to check for obstructions (tangling)
            Vector3 origin = cameraTransform.position;
            Vector3 dir = (_grapplePoint - origin).normalized;
            float dist = Vector3.Distance(origin, _grapplePoint);

            Ray ray = new Ray(origin, dir);
            if (PerformGrappleRaycast(ray, out RaycastHit hit))
            {
                // If the first thing we hit is closer than the grapple point, we're obstructed
                if (hit.distance < dist - 0.1f)
                {
                    StopGrapple(false);
                }
            }
        }

        private void FixedUpdate()
        {
            if (_isGrappling)
            {
                HandleSwingInput();
            }
        }

        private bool _initialIsKinematic;
        private bool _initialUseGravity;

        private void StartGrapple()
        {
            if (cameraTransform == null) return;

            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            if (PerformGrappleRaycast(ray, out RaycastHit hit))
            {
                float distance = Vector3.Distance(transform.position, hit.point);
                if (distance < minDistance) return;

                _grapplePoint = hit.point;
                _isGrappling = true;
                _grappleStartTime = Time.time;

                // Save initial state
                _initialIsKinematic = _rb.isKinematic;
                _initialUseGravity = _rb.useGravity;

                // Disable CharacterController to let Rigidbody take over
                if (_controller != null)
                {
                    _controller.enabled = false;
                }

                // Ensure Rigidbody is ready for physics
                _rb.isKinematic = false;
                _rb.useGravity = true;

                // Setup ConfigurableJoint for Pendulum behavior
                _joint = gameObject.AddComponent<ConfigurableJoint>();
                _joint.autoConfigureConnectedAnchor = false;
                _joint.connectedAnchor = _grapplePoint;

                // Lock the distance (Linear Limit)
                _joint.xMotion = ConfigurableJointMotion.Limited;
                _joint.yMotion = ConfigurableJointMotion.Limited;
                _joint.zMotion = ConfigurableJointMotion.Limited;

                SoftJointLimit limit = new SoftJointLimit();
                limit.limit = distance;
                _joint.linearLimit = limit;

                // No initial pull force - let the player's existing momentum handle the start of the swing.
                // This ensures there is no abrupt "snapping" towards the anchor point.
                
                if (ropeRenderer != null)
                {
                    ropeRenderer.StartRope(_grapplePoint);
                }
}
        }

        private void StopGrapple(bool jumped)
        {
            if (!_isGrappling) return;

            _isGrappling = false;
            
            if (_joint != null)
            {
                Destroy(_joint);
            }

            Vector3 finalVelocity = _rb.linearVelocity;
            if (jumped)
            {
                finalVelocity += Vector3.up * jumpBoost;
            }

            // Restore Rigidbody state
            _rb.isKinematic = _initialIsKinematic;
            _rb.useGravity = _initialUseGravity;

            // Return control to CharacterController
            if (_controller != null)
            {
                _controller.enabled = true;
                SyncCharacterMovement(finalVelocity);
            }

            if (ropeRenderer != null)
            {
                ropeRenderer.StopRope();
            }
        }

        private void SyncCharacterMovement(Vector3 newVelocity)
        {
            var movement = GetComponent<CharacterMovement>();
            if (movement != null)
            {
                movement.SyncVelocity(newVelocity);
            }
        }

        private void HandleSwingInput()
        {
            if (_moveAction == null) return;

            Vector2 input = _moveAction.ReadValue<Vector2>();
            if (input.sqrMagnitude < 0.01f) return;

            // Physics calculation for active swinging:
            // 1. Get the direction from player to the anchor point
            Vector3 toPoint = (_grapplePoint - transform.position).normalized;
            
            // 2. Determine player's intended movement direction based on camera and input
            Vector3 camRight = Camera.main.transform.right;
            Vector3 camForward = Camera.main.transform.forward;
            camForward.y = 0;
            camForward.Normalize();
            Vector3 moveDir = camRight * input.x + camForward * input.y;
            
            // 3. To preserve the pendulum arc and momentum:
            // Project the intended move direction onto the plane perpendicular to the rope.
            // This ensures we only apply forces that increase lateral speed (swinging) 
            // without fighting the joint's length constraint.
            Vector3 swingDir = Vector3.ProjectOnPlane(moveDir, toPoint);
            
            // 4. Apply force to the Rigidbody. The inertia and weight are handled by Unity's physics engine.
            // Momentum is preserved because we are adding to the existing velocity vector.
            _rb.AddForce(swingDir * swingForce, ForceMode.Force);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_isGrappling && Time.time > _grappleStartTime + collisionCooldown)
            {
                StopGrapple(false);
            }
        }
}
}
