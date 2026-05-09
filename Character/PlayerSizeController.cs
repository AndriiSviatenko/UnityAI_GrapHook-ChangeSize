using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

namespace Character
{
    public enum CharacterSize
    {
        Small,
        Normal,
        Large
    }

    public class PlayerSizeController : MonoBehaviour
    {
        [Header("Size Settings")]
        [SerializeField] private CharacterSize currentSize = CharacterSize.Normal;
        [SerializeField] private float transitionDuration = 0.5f;

        [Header("Size Parameters")]
        [SerializeField] private float smallScale = 0.5f;
        [SerializeField] private float normalScale = 1.0f;
        [SerializeField] private float largeScale = 2.0f;

        [Header("Physics Adjustments")]
        [SerializeField] private float smallJumpMultiplier = 0.6f;
        [SerializeField] private float normalJumpMultiplier = 1.0f;
        [SerializeField] private float largeJumpMultiplier = 1.5f;

        [Header("Push Settings")]
        [SerializeField] private float basePushForce = 2.0f;
        [SerializeField] private float largePushForceMultiplier = 5.0f;
        [SerializeField] private float smallPushForceMultiplier = 0.5f;

        [Header("Audio Settings")]
        [SerializeField] private AudioSource footstepAudioSource;
        [SerializeField] private AudioSource effectAudioSource;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip sizeChangeClip;
        [SerializeField] private float smallPitch = 1.5f;
        [SerializeField] private float normalPitch = 1.0f;
        [SerializeField] private float largePitch = 0.6f;

        [Header("Animator Settings")]
        [SerializeField] private Animator characterAnimator;
        private static readonly int SizeParam = Animator.StringToHash("CharacterSize");

        private CharacterController _characterController;
        private Coroutine _scalingCoroutine;
        
        private InputAction _growAction;
        private InputAction _shrinkAction;

        public float CurrentJumpMultiplier { get; private set; } = 1f;
        public float CurrentPushForce => basePushForce * (currentSize == CharacterSize.Large ? largePushForceMultiplier : (currentSize == CharacterSize.Small ? smallPushForceMultiplier : 1f));
        public CharacterSize CurrentSize => currentSize;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            
            if (InputSystem.actions != null)
            {
                _growAction = InputSystem.actions.FindAction("Grow");
                _shrinkAction = InputSystem.actions.FindAction("Shrink");
            }

            ApplySizeInstant(currentSize);
        }

        private void Update()
        {
            if (_growAction != null && _growAction.WasPressedThisFrame())
            {
                if (currentSize == CharacterSize.Small) SetSize(CharacterSize.Normal);
                else if (currentSize == CharacterSize.Normal) SetSize(CharacterSize.Large);
            }

            if (_shrinkAction != null && _shrinkAction.WasPressedThisFrame())
            {
                if (currentSize == CharacterSize.Large) SetSize(CharacterSize.Normal);
                else if (currentSize == CharacterSize.Normal) SetSize(CharacterSize.Small);
            }
        }

        public void SetSize(CharacterSize newSize)
        {
            if (newSize == currentSize) return;

            if (_scalingCoroutine != null) StopCoroutine(_scalingCoroutine);
            _scalingCoroutine = StartCoroutine(TransitionToSize(newSize));
            
            PlaySizeChange();
            UpdateAnimator(newSize);
        }

        public void PlayFootstep()
        {
            if (footstepAudioSource != null && footstepClip != null)
            {
                // Add slight randomization for more natural sound
                footstepAudioSource.pitch = GetPitchValue(currentSize) + Random.Range(-0.05f, 0.05f);
                footstepAudioSource.PlayOneShot(footstepClip, Random.Range(0.8f, 1.0f));
            }
        }

        private void PlaySizeChange()
        {
            if (effectAudioSource != null && sizeChangeClip != null)
            {
                effectAudioSource.PlayOneShot(sizeChangeClip, 1.0f);
            }
        }

        private void UpdateAnimator(CharacterSize size)
        {
            if (characterAnimator != null)
            {
                characterAnimator.SetInteger(SizeParam, (int)size);
            }
        }

        private IEnumerator TransitionToSize(CharacterSize targetSize)
        {
            float targetScaleVal = GetScaleValue(targetSize);
            Vector3 startScale = transform.localScale;
            Vector3 targetScale = Vector3.one * targetScaleVal;

            float startJumpMult = CurrentJumpMultiplier;
            float targetJumpMult = GetJumpMultiplier(targetSize);

            float startPitch = footstepAudioSource ? footstepAudioSource.pitch : 1f;
            float targetPitch = GetPitchValue(targetSize);

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / transitionDuration;
                float smoothT = Mathf.SmoothStep(0, 1, t);

                transform.localScale = Vector3.Lerp(startScale, targetScale, smoothT);
                CurrentJumpMultiplier = Mathf.Lerp(startJumpMult, targetJumpMult, smoothT);
                
                if (footstepAudioSource)
                    footstepAudioSource.pitch = Mathf.Lerp(startPitch, targetPitch, smoothT);

                UpdateCharacterController(transform.localScale.y);

                yield return null;
            }

            transform.localScale = targetScale;
            CurrentJumpMultiplier = targetJumpMult;
            if (footstepAudioSource) footstepAudioSource.pitch = targetPitch;
            
            currentSize = targetSize;
            UpdateCharacterController(transform.localScale.y);
            _scalingCoroutine = null;
        }

        private void ApplySizeInstant(CharacterSize size)
        {
            float scaleVal = GetScaleValue(size);
            transform.localScale = Vector3.one * scaleVal;
            CurrentJumpMultiplier = GetJumpMultiplier(size);
            if (footstepAudioSource) footstepAudioSource.pitch = GetPitchValue(size);
            UpdateCharacterController(scaleVal);
            currentSize = size;
            UpdateAnimator(size);
        }

        private void UpdateCharacterController(float currentScale)
        {
            if (_characterController == null) return;
            
            // Assume base height is 2 and radius is 0.5
            _characterController.height = 2.0f * currentScale;
            _characterController.radius = 0.5f * currentScale;
            // Center usually needs adjustment if scale is not around pivot
            _characterController.center = new Vector3(0, _characterController.height / 2f, 0);
        }

        private float GetScaleValue(CharacterSize size)
        {
            return size switch
            {
                CharacterSize.Small => smallScale,
                CharacterSize.Normal => normalScale,
                CharacterSize.Large => largeScale,
                _ => 1f
            };
        }

        private float GetJumpMultiplier(CharacterSize size)
        {
            return size switch
            {
                CharacterSize.Small => smallJumpMultiplier,
                CharacterSize.Normal => normalJumpMultiplier,
                CharacterSize.Large => largeJumpMultiplier,
                _ => 1f
            };
        }

        private float GetPitchValue(CharacterSize size)
        {
            return size switch
            {
                CharacterSize.Small => smallPitch,
                CharacterSize.Normal => normalPitch,
                CharacterSize.Large => largePitch,
                _ => 1f
            };
        }
    }
}
