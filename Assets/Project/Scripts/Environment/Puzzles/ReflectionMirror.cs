using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Bề mặt quang học điều hướng đạn ánh sáng (i = r).
    /// Hỗ trợ cả 3 biến thể: Fixed_45Deg, Steerable_Pedestal và AutoRotating_Clockwise.
    /// Trong Unity 2D: xoay cùng chiều kim đồng hồ = góc Z âm (-currentAngle).
    /// </summary>
    public class ReflectionMirror : MonoBehaviour
    {
        private static readonly int HitTriggerHash = Animator.StringToHash("OnHit");

        [Header("Mirror Configuration")]
        [SerializeField] private MirrorType type = MirrorType.Steerable_Pedestal;
        [SerializeField] private float currentAngle = 45f; // Góc quay cùng chiều kim đồng hồ (độ)
        [SerializeField] private float autoRotationSpeed = 30f; // Độ/giây (cho AutoRotating_Clockwise)
        [SerializeField] private float rotateDuration = 0.35f; // Thời gian xoay mượt 1 bước (giây)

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
            // Dùng Time.deltaTime (Game Time) để gương tự động xoay chậm 90% trong Bullet Time
            if (type == MirrorType.AutoRotating_Clockwise)
            {
                currentAngle = (currentAngle + autoRotationSpeed * Time.deltaTime) % 360f;
                visualAngle = currentAngle;
                targetUnwrappedAngle = currentAngle;
                ApplyRotation(visualAngle);
            }
        }

        /// <summary>Xoay gương thêm 1 bước (mặc định 45 độ cùng chiều kim đồng hồ).</summary>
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
            Debug.Log($"[ReflectionMirror] {name} xoay tới góc {currentAngle}° (CW)");
        }

        /// <summary>Xoay gương liên tục theo từng frame (dùng khi giữ [F] trên RemotePedestal).</summary>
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

        /// <summary>Bật/tắt viền phát sáng trắng trên gương khi người chơi đứng gần hoặc đang xoay từ RemotePedestal.</summary>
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

        /// <summary>Trả về vector pháp tuyến 2D (hướng trục Up màu xanh lá của mặt gương).</summary>
        public Vector2 GetNormalVector()
        {
            return ((Vector2)mirrorSurface.up).normalized;
        }

        /// <summary>Gọi từ LightProjectile khi đạn nảy qua bề mặt phản xạ.</summary>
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
            // Chuẩn hóa lại về góc chính xác [0, 360) sau khi xoay xong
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

        /// <summary>Vẽ mũi tên pháp tuyến màu xanh ngọc trên Scene View để dễ căn góc câu đố.</summary>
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