using System;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Player;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Standby orb for Method A (Quick LMB Tap < 0.25s - QA-MEC-01):
    /// hovers above the Wisp for up to 8.0s (dissipates on timeout without refunding 20 Mana).
    /// 1st click on the orb: enables Bullet Time and AimNode trajectory from the orb center.
    /// 2nd click: fires LightProjectile and destroys the orb. Press [X]: cancels aim, orb keeps hovering.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class FloatingLightOrb : MonoBehaviour
    {
        public static readonly List<FloatingLightOrb> ActiveOrbs = new List<FloatingLightOrb>(4);

        [Header("Orb Lifetime & Click Detection")]
        [SerializeField, Min(0.5f)] private float maxLifeTime = 8.0f;
        [SerializeField, Min(0.1f)] private float clickRadius = 0.75f;
        [SerializeField] private float warningBlinkThreshold = 1.5f;

        [Header("Hover Motion")]
        [SerializeField] private Vector3 hoverOffset = new Vector3(0f, 0.85f, 0f);
        [SerializeField] private float followSmoothSpeed = 10f;
        [SerializeField] private float bobAmplitude = 0.08f;
        [SerializeField] private float bobFrequency = 3.5f;

        [Header("Visuals (Optional)")]
        [SerializeField] private SpriteRenderer orbRenderer;
        [SerializeField] private Color idleColor = new Color(1f, 0.96f, 0.75f, 1f);
        [SerializeField] private Color aimingColor = new Color(0.5f, 1f, 0.95f, 1f);
        [SerializeField] private ParticleSystem dissipateVFX;

        [Header("Audio")]
        [SerializeField] private SoundData spawnSFX;
        [SerializeField] private SoundData dissipateSFX;

        private PlayerCombat ownerCombat;
        private Transform followTarget;
        private float remainingLifeTime;
        private bool isBeingAimed;
        private bool isConsumed;
        private float bobPhase;

        public float RemainingLifeTime => remainingLifeTime;
        public float ClickRadius => clickRadius;
        public bool IsBeingAimed => isBeingAimed;

        public event Action<FloatingLightOrb> OnOrbAimStarted;
        public event Action<FloatingLightOrb> OnOrbAimCancelled;
        public event Action<FloatingLightOrb> OnOrbFired;

        private void Awake()
        {
            CircleCollider2D col = GetComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = clickRadius;

            if (orbRenderer == null) orbRenderer = GetComponentInChildren<SpriteRenderer>();
            remainingLifeTime = maxLifeTime;
            bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        private void OnEnable()
        {
            if (!ActiveOrbs.Contains(this))
            {
                ActiveOrbs.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveOrbs.Remove(this);
        }

        private void OnDestroy()
        {
            ActiveOrbs.Remove(this);
            if (isBeingAimed && ownerCombat != null)
            {
                ownerCombat.NotifyOrbAimEnded(this);
            }
        }

        /// <summary>Initializes the orb linked to PlayerCombat and the Wisp's Transform.</summary>
        public void Initialize(PlayerCombat combat, Transform target, Vector3? customHoverOffset = null)
        {
            ownerCombat = combat;
            followTarget = target;
            if (customHoverOffset.HasValue)
            {
                hoverOffset = customHoverOffset.Value;
            }

            remainingLifeTime = maxLifeTime;
            isBeingAimed = false;
            isConsumed = false;
            UpdateVisualColor();
            AudioManager.Instance?.PlaySFX(spawnSFX, transform.position);
        }

        private void Update()
        {
            if (isConsumed) return;

            // Counts down 8.0s in Game Time (automatically slowed by 90% during Bullet Time)
            remainingLifeTime -= Time.deltaTime;
            if (remainingLifeTime <= 0f)
            {
                Dissipate();
                return;
            }

            UpdateHoverPosition();
            UpdateVisualColor();
        }

        /// <summary>Checks whether a world point (mouse cursor) lies within the orb's click radius.</summary>
        public bool ContainsWorldPoint(Vector2 worldPoint)
        {
            return ((Vector2)transform.position - worldPoint).sqrMagnitude <= (clickRadius * clickRadius);
        }

        /// <summary>
        /// 1st click: enables Bullet Time and AimNode trajectory from the orb center.
        /// 2nd click: fires LightProjectile toward the cursor and destroys the orb.
        /// </summary>
        public void OnOrbClicked()
        {
            if (isConsumed || ownerCombat == null) return;

            if (!isBeingAimed)
            {
                isBeingAimed = true;
                UpdateVisualColor();
                ownerCombat.EnterOrbAimMode(this);
                OnOrbAimStarted?.Invoke(this);
            }
            else
            {
                isConsumed = true;
                isBeingAimed = false;
                Vector2 fireDir = ownerCombat.GetAimDirectionFromOrigin(transform.position);
                ownerCombat.FireFromOrb(this, transform.position, fireDir);
                OnOrbFired?.Invoke(this);
                Destroy(gameObject);
            }
        }

        /// <summary>Cancels aim via [X] or taking damage: disables Bullet Time while the orb keeps hovering until 8.0s elapses.</summary>
        public void CancelOrbAim()
        {
            if (!isBeingAimed) return;

            isBeingAimed = false;
            UpdateVisualColor();
            ownerCombat?.NotifyOrbAimEnded(this);
            OnOrbAimCancelled?.Invoke(this);
        }

        private void Dissipate()
        {
            if (isConsumed) return;
            isConsumed = true;

            if (isBeingAimed)
            {
                CancelOrbAim();
            }

            AudioManager.Instance?.PlaySFX(dissipateSFX, transform.position);

            if (dissipateVFX != null)
            {
                dissipateVFX.transform.SetParent(null);
                dissipateVFX.Play();
                Destroy(dissipateVFX.gameObject, dissipateVFX.main.duration + dissipateVFX.main.startLifetime.constantMax + 0.25f);
            }

            Destroy(gameObject);
        }

        private void UpdateHoverPosition()
        {
            if (followTarget == null || isBeingAimed) return;

            float bobY = Mathf.Sin(Time.time * bobFrequency + bobPhase) * bobAmplitude;
            Vector3 desiredPos = followTarget.position + hoverOffset + new Vector3(0f, bobY, 0f);
            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-followSmoothSpeed * Time.deltaTime));
        }

        private void UpdateVisualColor()
        {
            if (orbRenderer == null) return;

            Color c = isBeingAimed ? aimingColor : idleColor;
            if (!isBeingAimed && remainingLifeTime <= warningBlinkThreshold)
            {
                float blink = 0.35f + 0.65f * ((Mathf.Sin(Time.unscaledTime * 16f) + 1f) * 0.5f);
                c.a *= blink;
            }

            orbRenderer.color = c;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = isBeingAimed ? Color.cyan : new Color(1f, 0.9f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, clickRadius);
        }
#endif
    }
}
