using UnityEngine;

namespace Character
{
    [RequireComponent(typeof(LineRenderer))]
    public class GrapplingRope : MonoBehaviour
    {
        [SerializeField] private Transform ropeOrigin;
        
        private LineRenderer _lineRenderer;
        private Vector3 _targetPoint;
        private bool _isDrawing;

        private void Awake()
        {
            _lineRenderer = GetComponent<LineRenderer>();
            _lineRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_isDrawing) return;

            DrawRope();
        }

        public void StartRope(Vector3 target)
        {
            _targetPoint = target;
            _isDrawing = true;
            _lineRenderer.enabled = true;
            _lineRenderer.positionCount = 2;
        }

        public void StopRope()
        {
            _isDrawing = false;
            _lineRenderer.enabled = false;
        }

        private void DrawRope()
        {
            Vector3 origin = ropeOrigin != null ? ropeOrigin.position : transform.position;
            _lineRenderer.SetPosition(0, origin);
            _lineRenderer.SetPosition(1, _targetPoint);
        }
    }
}
