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
        [Header("Mirror Configuration")]
        [SerializeField] private MirrorType type = MirrorType.Steerable_Pedestal;
        [SerializeField] private float currentAngle = 45f; // Góc quay cùng chiều kim đồng hồ (độ)
        [SerializeField] private float autoRotationSpeed = 30f; // Độ/giây (cho AutoRotating_Clockwise)

        [Header("References")]
        [SerializeField] private Transform mirrorSurface;
        [SerializeField] private SpriteRenderer mirrorRenderer;
        [SerializeField] private ParticleSystem starHitVFX;

        [Header("Audio")]
        [SerializeField] private SoundData crystalPingSFX;

        [Header("Hit Flash Feedback")]
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color hitFlashColor = new Color(0.5f, 1f, 0.9f);
        [SerializeField] private float flashDuration = 0.12f;

        private Coroutine flashRoutine;

        public MirrorType Type => type;
        public float CurrentAngle => currentAngle;

        private void Awake()
        {
            if (mirrorSurface == null) mirrorSurface = transform;
            if (mirrorRenderer == null)
            {
                mirrorRenderer = mirrorSurface.GetComponent<SpriteRenderer>();
                if (mirrorRenderer == null) mirrorRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            ApplyRotation();
        }

        private void Update()
        {
            // Dùng Time.deltaTime (Game Time) để gương tự động xoay chậm 90% trong Bullet Time
            if (type == MirrorType.AutoRotating_Clockwise)
            {
                currentAngle = (currentAngle + autoRotationSpeed * Time.deltaTime) % 360f;
                ApplyRotation();
            }
        }

        /// <summary>Xoay gương thêm 1 bước (mặc định 45 độ cùng chiều kim đồng hồ).</summary>
        [ContextMenu("Test: Rotate Step 45-deg Clockwise")]
        public void RotateStep(float angle = 45f)
        {
            if (type != MirrorType.Steerable_Pedestal) return;

            currentAngle = (currentAngle + angle) % 360f;
            ApplyRotation();
            TriggerHitFlash();
            AudioManager.Instance?.PlaySFX(crystalPingSFX, transform.position);
            Debug.Log($"[ReflectionMirror] {name} xoay tới góc {currentAngle}° (CW)");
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
            AudioManager.Instance?.PlaySFX(crystalPingSFX, hitPoint);

            if (starHitVFX != null)
            {
                starHitVFX.transform.position = hitPoint;
                starHitVFX.Play();
            }
        }

        private void ApplyRotation()
        {
            if (mirrorSurface != null)
            {
                mirrorSurface.localRotation = Quaternion.Euler(0f, 0f, -currentAngle);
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
    }
}