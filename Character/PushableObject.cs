using UnityEngine;

namespace Character
{
    [RequireComponent(typeof(Rigidbody))]
    public class PushableObject : MonoBehaviour
    {
        [SerializeField] private float mass = 1.0f;
        [SerializeField] private CharacterSize minimumSizeToMove = CharacterSize.Small;

        private Rigidbody _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.mass = mass;
        }

        public bool CanBeMovedBy(CharacterSize size)
        {
            // Simple logic: Small can move Small required, Normal can move Normal/Small, Large can move all.
            if (size == CharacterSize.Large) return true;
            if (size == CharacterSize.Normal && minimumSizeToMove != CharacterSize.Large) return true;
            if (size == CharacterSize.Small && minimumSizeToMove == CharacterSize.Small) return true;
            
            return false;
        }
    }
}
