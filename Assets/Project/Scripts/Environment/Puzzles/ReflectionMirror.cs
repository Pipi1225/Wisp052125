using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Optical surface that reflects light projectiles (angle of incidence = angle of reflection).
    /// Supports all 3 variants: Fixed_45Deg, Steerable_Pedestal, and AutoRotating_Clockwise.
    /// In Unity 2D: clockwise rotation = negative Z angle (-currentAngle).
    /// </summary>
    public class ReflectionMirror : MonoBehaviour
    {
        private static readonly int HitTriggerHash = Animator.StringToHash("OnHit");

        [Header("Mirror Configuration")]
        [SerializeField] private MirrorType type = MirrorType.Steerable_Pedestal;
        [SerializeField] private float currentAngle = 45f; // Clockwise rotation angle (deg)
        [SerializeField] private float autoRotationSpeed = 30f; // deg/sec (for AutoRotating_Clockwise)
        [SerializeField] private float rotateDuration = 0.35f; // Smooth rotation time per step (seconds)

        [Header("References")]
        [SerializeField] private Transform mirrorSurface;
        [SerializeField] private SpriteRenderer mirrorRenderer;
        [SerializeField] private Animator mirrorAnimator;
        [SerializeField] private GameObject brassPivotMount;
        [SerializeField] private ParticleSystem starHitVFX;

        [Header("Audio")]
        [SerializeField] private SoundData crystalPingSFX;

        [Header("Hit Flash & Link Highlight")]
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color hitFlashColor = new Color(0.5f, 1f, 0.9f);
        [SerializeField] private float flashDuration = 0.12f;
        [SerializeField] private Material outlineMaterial;

        private Material defaultMaterial;
        private Coroutine flashRoutine;
        private Coroutine rotateRoutine;
        private float visualAngle;
        private float targetUnwrappedAngle;

        public MirrorType Type => type;
        public float CurrentAngle => currentAngle;
        public Quaternion SurfaceLocalRotation => mirrorSurface != null
            ? mirrorSurface.localRotation
            : Quaternion.Euler(0f, 0f, -currentAngle);

        private void Awake()
        {
            if (mirrorSurface == null) mirrorSurface = transform;
            if (mirrorRenderer == null)
            {
                mirrorRenderer = mirrorSurface.GetComponent<SpriteRenderer>();
                if (mirrorRenderer == null) mirrorRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (mirrorAnimator == null)
            {
                mirrorAnimator = mirrorSurface.GetComponent<Animator>();
            }
            if (mirrorRenderer != null)
            {
                defaultMaterial = mirrorRenderer.sharedMaterial;
            }

            visualAngle = currentAngle;
            targetUnwrappedAngle = currentAngle;
            ApplyRotation(visualAngle);
            UpdatePivotVisibility();
        }

        private void Update()
        {
            // Use Time.deltaTime (Game Time) so auto-rotating mirrors slow down by 90% in Bullet Time
            if (type == MirrorType.AutoRotating_Clockwise)
            {
                currentAngle = (currentAngle + autoRotationSpeed * Time.deltaTime) % 360f;
                visualAngle = currentAngle;
                targetUnwrappedAngle = currentAngle;
                ApplyRotation(visualAngle);
            }
        }

        /// <summary>Rotates the mirror by one step (default 45 deg clockwise).</summary>
        [ContextMenu("Test: Rotate Step 45-deg Clockwise")]
        public void RotateStep(float angle = 45f)
        {
            if (type != MirrorType.Steerable_Pedestal) return;

            currentAngle = (currentAngle + angle) % 360f;
            targetUnwrappedAngle += angle;

            if (rotateDuration <= 0.01f)
            {
                visualAngle = currentAngle;
                targetUnwrappedAngle = currentAngle;
                ApplyRotation(visualAngle);
            }
            else
            {
                if (rotateRoutine != null) StopCoroutine(rotateRoutine);
                rotateRoutine = StartCoroutine(SmoothRotateRoutine());
            }

            TriggerHitFlash();
            Debug.Log($"[ReflectionMirror] {name} rotated to {currentAngle} deg (CW)");
        }

        /// <summary>Rotates the mirror continuously per frame (used when holding [F] on RemotePedestal).</summary>
        public void RotateContinuous(float deltaAngleDeg)
        {
            if (type != MirrorType.Steerable_Pedestal) return;
            if (Mathf.Approximately(deltaAngleDeg, 0f)) return;

            if (rotateRoutine != null)
            {
                StopCoroutine(rotateRoutine);
                rotateRoutine = null;
            }

            currentAngle = (currentAngle + deltaAngleDeg) % 360f;
            if (currentAngle < 0f) currentAngle += 360f;

            visualAngle = currentAngle;
            targetUnwrappedAngle = currentAngle;
            ApplyRotation(visualAngle);
        }

        /// <summary>Toggles white outline glow on the mirror when the player is nearby or rotating from RemotePedestal.</summary>
        public void SetLinkedHighlight(bool highlighted, Material fallbackOutlineMaterial = null)
        {
            if (mirrorRenderer == null) return;

            if (defaultMaterial == null) defaultMaterial = mirrorRenderer.sharedMaterial;
            Material activeOutline = outlineMaterial != null ? outlineMaterial : fallbackOutlineMaterial;

            if (activeOutline != null && defaultMaterial != null)
            {
                mirrorRenderer.sharedMaterial = highlighted ? activeOutline : defaultMaterial;
            }
            else if (flashRoutine == null)
            {
                mirrorRenderer.color = highlighted ? new Color(1f, 1f, 0.85f) : normalColor;
            }
        }

        /// <summary>Returns the 2D normal vector (green local Up axis of the mirror surface).</summary>
        public Vector2 GetNormalVector()
        {
            return ((Vector2)mirrorSurface.up).normalized;
        }

        /// <summary>Called by LightProjectile when a projectile bounces off the reflective surface.</summary>
        public void OnProjectileHit(Vector2 hitPoint)
        {
            TriggerHitFlash();
            if (mirrorAnimator != null) mirrorAnimator.SetTrigger(HitTriggerHash);
            AudioManager.Instance?.PlaySFX(crystalPingSFX, hitPoint);

            if (starHitVFX != null)
            {
                starHitVFX.transform.position = hitPoint;
                starHitVFX.Play();
            }
        }

        private IEnumerator SmoothRotateRoutine()
        {
            float startAngle = visualAngle;
            float endAngle = targetUnwrappedAngle;
            float elapsed = 0f;
            while (elapsed < rotateDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / rotateDuration));
                visualAngle = Mathf.Lerp(startAngle, endAngle, t);
                ApplyRotation(visualAngle);
                yield return null;
            }
            // Normalize back to exact [0, 360) angle after rotation completes
            visualAngle = currentAngle;
            targetUnwrappedAngle = currentAngle;
            ApplyRotation(visualAngle);
            rotateRoutine = null;
        }
        private void ApplyRotation(float angleDeg)
        {
            if (mirrorSurface != null)
            {
                mirrorSurface.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
            }
        }

        private void TriggerHitFlash()
        {
            if (mirrorRenderer == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            mirrorRenderer.color = hitFlashColor;
            yield return new WaitForSeconds(flashDuration);
            mirrorRenderer.color = normalColor;
        }

        /// <summary>Draws a cyan normal arrow in Scene View to help align puzzle angles.</summary>
        private void OnDrawGizmos()
        {
            Transform surface = mirrorSurface != null ? mirrorSurface : transform;
            Gizmos.color = Color.cyan;
            Vector3 origin = surface.position;
            Vector3 normal = surface.up.normalized;
            Gizmos.DrawLine(origin, origin + normal * 1.5f);
            Gizmos.DrawSphere(origin + normal * 1.5f, 0.08f);
        }

        private void UpdatePivotVisibility()
        {
            if (brassPivotMount != null)
            {
                brassPivotMount.SetActive(type != MirrorType.Fixed_45Deg);
            }
        }

        private void OnValidate()
        {
            if (mirrorSurface != null) ApplyRotation(currentAngle);
            UpdatePivotVisibility();
        }
    }
}