using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.Core.CameraSystem
{
    /// <summary>
    /// Camera 2D Orthographic bám mượt theo Tinh linh bằng SmoothDamp, hỗ trợ Look-ahead theo hướng di chuyển/chuột,
    /// giới hạn biên phòng tùy chọn và Screen Shake có công tắc chống say chuyển động (Settings).
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        public static CameraFollow2D Instance { get; private set; }

        [Header("Target & Smooth Follow")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField, Min(0.01f)] private float smoothSpeed = 0.125f;
        [SerializeField] private Vector3 baseOffset = new Vector3(0f, 0f, -10f);

        [Header("Look-Ahead")]
        [SerializeField] private Vector2 lookAheadOffset = new Vector2(1.5f, 0.5f);
        [SerializeField] private float lookAheadSmoothSpeed = 5.0f;
        [SerializeField] private float mouseLookAheadWeight = 0.35f;
        [SerializeField] private float maxMouseLookAhead = 2.0f;

        [Header("Screen Shake (Accessibility GDD 9.4)")]
        [SerializeField] private bool enableScreenShake = true;

        [Header("Room Bounds")]
        [SerializeField] private bool useBounds = false;
        [SerializeField] private Vector2 minBounds = new Vector2(-50f, -20f);
        [SerializeField] private Vector2 maxBounds = new Vector2(50f, 20f);

        private UnityEngine.Camera cachedCam;
        private PlayerMovement targetMovement;
        private PlayerCombat targetCombat;

        private Vector3 smoothVelocity;
        private Vector3 logicalPosition;
        private Vector2 currentLookAhead;

        private float shakeTimer;
        private float shakeDuration;
        private float shakeIntensity;

        private bool hasFocusOverride;
        private Vector2 focusOverridePosition;
        private float focusOverrideSmoothTime = -1f;

        public Transform TargetPlayer => targetPlayer;
        public bool EnableScreenShake => enableScreenShake;
        public bool HasFocusOverride => hasFocusOverride;

        private void Awake()
        {
            Instance = this;
            cachedCam = GetComponent<UnityEngine.Camera>();
            if (cachedCam == null) cachedCam = UnityEngine.Camera.main;

            enableScreenShake = PlayerPrefs.GetInt("Setting_ScreenShake", 1) == 1;
            logicalPosition = transform.position;
        }

        private void OnEnable()
        {
            PauseMenuUI.OnScreenShakeSettingChanged += SetScreenShakeEnabled;
        }

        private void OnDisable()
        {
            PauseMenuUI.OnScreenShakeSettingChanged -= SetScreenShakeEnabled;
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ResolveTargetPlayer();
            if (targetPlayer != null)
            {
                logicalPosition = ClampToBounds(targetPlayer.position + baseOffset);
                transform.position = logicalPosition;
            }
        }

        private void LateUpdate()
        {
            FollowUpdate();
        }

        /// <summary>Cập nhật vị trí bám mượt, Look-ahead và Screen Shake mỗi khung hình LateUpdate.</summary>
        public void FollowUpdate()
        {
            if (targetPlayer == null)
            {
                ResolveTargetPlayer();
                if (targetPlayer == null && !hasFocusOverride) return;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            Vector3 desiredPosition;
            float activeSmoothSpeed = smoothSpeed;

            if (hasFocusOverride)
            {
                currentLookAhead = Vector2.Lerp(currentLookAhead, Vector2.zero, 1f - Mathf.Exp(-lookAheadSmoothSpeed * dt));
                desiredPosition = new Vector3(focusOverridePosition.x, focusOverridePosition.y, baseOffset.z);
                if (focusOverrideSmoothTime > 0f)
                {
                    activeSmoothSpeed = focusOverrideSmoothTime;
                }
            }
            else
            {
                Vector2 desiredLookAhead = ComputeDesiredLookAhead();
                currentLookAhead = Vector2.Lerp(currentLookAhead, desiredLookAhead, 1f - Mathf.Exp(-lookAheadSmoothSpeed * dt));

                desiredPosition = targetPlayer.position + baseOffset + new Vector3(currentLookAhead.x, currentLookAhead.y, 0f);
                desiredPosition = ClampToBounds(desiredPosition);
            }

            logicalPosition = Vector3.SmoothDamp(logicalPosition, desiredPosition, ref smoothVelocity, activeSmoothSpeed, Mathf.Infinity, dt);

            Vector3 shakeOffset = ComputeShakeOffset(dt);
            transform.position = logicalPosition + shakeOffset;
        }

        /// <summary>Tạm thời lia mượt Camera về một điểm cố định (VD: tâm phòng khi Hoa Soi Sáng đang nở).</summary>
        public void SetFocusOverride(Vector2 worldCenter, float customSmoothTime = -1f)
        {
            hasFocusOverride = true;
            focusOverridePosition = worldCenter;
            focusOverrideSmoothTime = customSmoothTime;
        }

        /// <summary>Trả Camera về chế độ bám mượt theo Tinh linh.</summary>
        public void ClearFocusOverride()
        {
            hasFocusOverride = false;
            focusOverrideSmoothTime = -1f;
        }

        /// <summary>Gán mục tiêu mới cho Camera (dùng khi Respawn hoặc đổi chủ thể Cutscene).</summary>
        public void SetTarget(Transform newTarget, bool snapImmediately = false)
        {
            targetPlayer = newTarget;
            CacheTargetModules();

            if (snapImmediately && targetPlayer != null)
            {
                smoothVelocity = Vector3.zero;
                logicalPosition = ClampToBounds(targetPlayer.position + baseOffset);
                transform.position = logicalPosition;
            }
        }

        /// <summary>Bật/tắt tùy chọn rung màn hình từ Settings.</summary>
        public void SetScreenShakeEnabled(bool enabled)
        {
            enableScreenShake = enabled;
            if (!enabled)
            {
                shakeTimer = 0f;
                shakeIntensity = 0f;
            }
        }

        /// <summary>Kích hoạt rung màn hình nhẹ (khi bị đánh, nổ đạn, Boss gầm) nếu enableScreenShake == true.</summary>
        public void TriggerShake(float intensity = 0.2f, float duration = 0.18f)
        {
            if (!enableScreenShake || intensity <= 0f || duration <= 0f) return;

            shakeIntensity = Mathf.Max(shakeIntensity, intensity);
            shakeDuration = Mathf.Max(shakeDuration, duration);
            shakeTimer = Mathf.Max(shakeTimer, duration);
        }

        public void SetBounds(Vector2 min, Vector2 max, bool enabled = true)
        {
            minBounds = min;
            maxBounds = max;
            useBounds = enabled;
        }

        private Vector2 ComputeDesiredLookAhead()
        {
            // Khi đang ngắm bắn Bullet Time: ưu tiên lệch nhẹ về phía con trỏ chuột để dễ quan sát gương
            if (targetCombat != null && targetCombat.IsAiming && cachedCam != null && Mouse.current != null)
            {
                Vector2 screenPos = Mouse.current.position.ReadValue();
                Vector3 mouseWorld = cachedCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(transform.position.z - targetPlayer.position.z)));
                Vector2 delta = (Vector2)(mouseWorld - targetPlayer.position) * mouseLookAheadWeight;
                return Vector2.ClampMagnitude(delta, maxMouseLookAhead);
            }

            float dirX = targetMovement != null ? targetMovement.FacingDirection : Mathf.Sign(targetPlayer.localScale.x);
            return new Vector2(dirX * lookAheadOffset.x, lookAheadOffset.y);
        }

        private Vector3 ComputeShakeOffset(float dt)
        {
            if (!enableScreenShake || shakeTimer <= 0f) return Vector3.zero;

            shakeTimer = Mathf.Max(0f, shakeTimer - dt);
            float damper = shakeDuration > 0f ? (shakeTimer / shakeDuration) : 0f;
            Vector2 randomCircle = Random.insideUnitCircle * (shakeIntensity * damper);

            if (shakeTimer <= 0f)
            {
                shakeIntensity = 0f;
                shakeDuration = 0f;
            }

            return new Vector3(randomCircle.x, randomCircle.y, 0f);
        }

        private Vector3 ClampToBounds(Vector3 pos)
        {
            if (!useBounds) return pos;

            pos.x = Mathf.Clamp(pos.x, minBounds.x, maxBounds.x);
            pos.y = Mathf.Clamp(pos.y, minBounds.y, maxBounds.y);
            return pos;
        }

        private void ResolveTargetPlayer()
        {
            if (targetPlayer == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) targetPlayer = playerObj.transform;
            }

            CacheTargetModules();
        }

        private void CacheTargetModules()
        {
            if (targetPlayer == null)
            {
                targetMovement = null;
                targetCombat = null;
                return;
            }

            targetMovement = targetPlayer.GetComponent<PlayerMovement>();
            targetCombat = targetPlayer.GetComponent<PlayerCombat>();
        }
    }
}
