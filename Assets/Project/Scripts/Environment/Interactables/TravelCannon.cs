using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Travel Cannon:
    /// - Locked: pressing [F] shows "Currently Locked" notification.
    /// - Unlocked_Active: pressing [F] opens CannonSelectUI -> aims barrel, pulls Wisp in, charges, launches into the sky, and lands at destination station.
    /// - Implements IActivatable so EnergyPylon or a Boss/Trigger can call Activate() to unlock this cannon.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class TravelCannon : MonoBehaviour, IInteractable, IActivatable
    {
        [Header("Station Data")]
        [SerializeField] private CannonStationSO stationData;
        [SerializeField] private CannonState currentState = CannonState.Locked;

        [Header("Cannon Parts (Separate Base & Barrel for aiming)")]
        [SerializeField] private Transform barrelPivot;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform landingPoint;

        [Header("Launch & Landing Tuning")]
        [SerializeField] private float idleBarrelAngle = 35f;
        [SerializeField] private float launchAngle = 75.0f;
        [SerializeField] private float aimRotateDuration = 0.35f;
        [SerializeField] private float pullInDuration = 0.25f;
        [SerializeField] private float chargeDuration = 1.0f;
        [SerializeField] private float chargeShakeAmount = 0.06f;
        [SerializeField] private float launchFlySpeed = 35.0f;
        [SerializeField] private float launchFlyDuration = 0.6f;
        [SerializeField] private float landingDropHeight = 14.0f;
        [SerializeField] private float landingDropSpeed = 28.0f;

        [Header("Visuals & Outline")]
        [SerializeField] private SpriteRenderer baseRenderer;
        [SerializeField] private SpriteRenderer barrelRenderer;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Color lockedTint = new Color(0.55f, 0.58f, 0.65f, 1f);
        [SerializeField] private Color unlockedTint = Color.white;
        [SerializeField] private GameObject activeGlowVisual;
        [SerializeField] private GameObject promptIndicator;

        [Header("VFX & Audio (Optional)")]
        [SerializeField] private ParticleSystem chargeVFX;
        [SerializeField] private ParticleSystem fireVFX;
        [SerializeField] private ParticleSystem landingVFX;
        [SerializeField] private SoundData lockedSFX;
        [SerializeField] private SoundData chargeSFX;
        [SerializeField] private SoundData fireSFX;
        [SerializeField] private SoundData landingSFX;

        private Vector3 barrelRestLocalPos;

        public CannonStationSO StationData => stationData;
        public string StationID => stationData != null ? stationData.cannonID : string.Empty;
        public CannonState CurrentState => currentState;

        public string InteractionPrompt
        {
            get
            {
                if (currentState == CannonState.Unlocked_Active) return "Use Cannon";
                if (currentState == CannonState.Locked) return "Inspect Cannon";
                return string.Empty;
            }
        }

        public float HoldDuration => 0f;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;

            if (baseRenderer == null) baseRenderer = GetComponentInChildren<SpriteRenderer>();
            if (defaultMaterial == null && baseRenderer != null) defaultMaterial = baseRenderer.sharedMaterial;
            if (barrelPivot != null) barrelRestLocalPos = barrelPivot.localPosition;
            if (promptIndicator != null) promptIndicator.SetActive(false);
        }

        private void OnEnable()
        {
            CannonNetworkManager.OnCannonUnlocked += HandleNetworkCannonUnlocked;
        }

        private void OnDisable()
        {
            CannonNetworkManager.OnCannonUnlocked -= HandleNetworkCannonUnlocked;
        }

        private void Start()
        {
            SyncStateFromNetwork();
            ApplyVisualState();
            SetBarrelAngle(idleBarrelAngle);
        }

        private void HandleNetworkCannonUnlocked(string unlockedID)
        {
            if (unlockedID == StationID)
            {
                SyncStateFromNetwork();
                ApplyVisualState();
            }
        }

        private void SyncStateFromNetwork()
        {
            if (CannonNetworkManager.Instance == null || stationData == null) return;

            CannonNetworkManager.Instance.RegisterStation(stationData);

            if (CannonNetworkManager.Instance.IsCannonUnlocked(StationID))
            {
                if (currentState == CannonState.Locked)
                {
                    currentState = CannonState.Unlocked_Active;
                }
            }
            else if (currentState == CannonState.Unlocked_Active)
            {
                // Sync back to the network if this cannon was pre-set to Unlocked_Active in the Inspector
                CannonNetworkManager.Instance.UnlockCannon(StationID, triggerAutosave: false);
            }
        }

        /// <summary>IActivatable: Unlocks this Travel Cannon (and automatically triggers the Hub Base Rule on CannonNetworkManager).</summary>
        [ContextMenu("Debug: Unlock This Cannon (Activate)")]
        public void Activate()
        {
            if (stationData == null)
            {
                Debug.LogWarning($"[TravelCannon] {name} has no CannonStationSO assigned!", this);
                return;
            }

            currentState = CannonState.Unlocked_Active;
            CannonNetworkManager.Instance?.RegisterStation(stationData);
            CannonNetworkManager.Instance?.UnlockCannon(stationData.cannonID);
            ApplyVisualState();
        }

        public void Deactivate()
        {
            // Unlocked Travel Cannons stay unlocked permanently and never re-lock
        }

        public void Interact()
        {
            if (currentState == CannonState.Launching || currentState == CannonState.Receiving) return;

            if (currentState == CannonState.Locked)
            {
                AudioManager.Instance?.PlaySFX(lockedSFX, transform.position);
                string msg = stationData != null && !string.IsNullOrEmpty(stationData.lockedHintMessage)
                    ? stationData.lockedHintMessage
                    : "Currently Locked";
                DialogueUI.Instance?.ShowNotification(msg);
                return;
            }

            if (CannonNetworkManager.Instance == null || (CradleOfLight.UI.WorldMap.WorldMapUI.Instance == null && CannonSelectUI.Instance == null))
            {
                Debug.LogWarning("[TravelCannon] Missing CannonNetworkManager (on GameManager) or WorldMapUI / CannonSelectUI!", this);
                return;
            }

            List<CannonStationSO> destinations = CannonNetworkManager.Instance.GetAvailableDestinations(StationID);
            if (destinations.Count == 0)
            {
                AudioManager.Instance?.PlaySFX(lockedSFX, transform.position);
                DialogueUI.Instance?.ShowNotification("No other Travel Cannon stations are unlocked yet.");
                return;
            }

            if (CradleOfLight.UI.WorldMap.WorldMapUI.Instance != null)
            {
                CradleOfLight.UI.WorldMap.WorldMapUI.Instance.OpenForCannonTravel(this, destinations);
            }
            else
            {
                CannonSelectUI.Instance.OpenMenu(this, destinations);
            }
        }

        public void Highlight(bool state)
        {
            bool show = state && (currentState == CannonState.Locked || currentState == CannonState.Unlocked_Active);
            if (promptIndicator != null) promptIndicator.SetActive(show);

            if (outlineMaterial != null && defaultMaterial != null)
            {
                Material mat = show ? outlineMaterial : defaultMaterial;
                if (baseRenderer != null) baseRenderer.sharedMaterial = mat;
                if (barrelRenderer != null) barrelRenderer.sharedMaterial = mat;
            }
            else
            {
                Color baseTint = currentState == CannonState.Locked ? lockedTint : unlockedTint;
                Color target = show ? Color.Lerp(baseTint, Color.white, 0.45f) : baseTint;
                if (baseRenderer != null) baseRenderer.color = target;
                if (barrelRenderer != null) barrelRenderer.color = target;
            }
        }

        /// <summary>Wisp launch sequence: lock input -> aim barrel -> pull into barrel -> charge & shake -> fire skyward.</summary>
        public IEnumerator PlayLaunchSequence(CannonStationSO target)
        {
            currentState = CannonState.Launching;
            Highlight(false);

            PlayerController player = FindAnyObjectByType<PlayerController>();
            Rigidbody2D playerRb = player != null ? player.Rb : null;
            SpriteRenderer[] playerSprites = player != null ? player.GetComponentsInChildren<SpriteRenderer>() : null;

            if (player != null) player.SetControlEnabled(false);
            if (playerRb != null)
            {
                playerRb.linearVelocity = Vector2.zero;
                playerRb.simulated = false;
            }

            // 1. Rotate barrel up to launchAngle
            float startAngle = barrelPivot != null ? barrelPivot.localEulerAngles.z : idleBarrelAngle;
            float elapsed = 0f;
            while (elapsed < aimRotateDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, aimRotateDuration)));
                SetBarrelAngle(Mathf.LerpAngle(startAngle, launchAngle, t));
                yield return null;
            }
            SetBarrelAngle(launchAngle);

            // 2. Pull the Wisp into the barrel muzzle
            Vector3 muzzlePos = muzzlePoint != null ? muzzlePoint.position : transform.position;
            if (player != null)
            {
                Vector3 pStart = player.transform.position;
                Vector3 pScale = player.transform.localScale;
                elapsed = 0f;
                while (elapsed < pullInDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, pullInDuration));
                    player.transform.position = Vector3.Lerp(pStart, muzzlePos, t);
                    player.transform.localScale = Vector3.Lerp(pScale, pScale * 0.4f, t);
                    yield return null;
                }
                player.transform.localScale = pScale;
                SetRenderersVisible(playerSprites, false);
            }

            // 3. Charge light energy + shake barrel
            AudioManager.Instance?.PlaySFX(chargeSFX, muzzlePos);
            if (chargeVFX != null) chargeVFX.Play();

            elapsed = 0f;
            while (elapsed < chargeDuration)
            {
                elapsed += Time.deltaTime;
                if (barrelPivot != null)
                {
                    Vector2 jitter = Random.insideUnitCircle * chargeShakeAmount;
                    barrelPivot.localPosition = barrelRestLocalPos + new Vector3(jitter.x, jitter.y, 0f);
                }
                yield return null;
            }
            if (barrelPivot != null) barrelPivot.localPosition = barrelRestLocalPos;
            if (chargeVFX != null) chargeVFX.Stop();

            // 4. Fire and launch off-screen
            AudioManager.Instance?.PlaySFX(fireSFX, muzzlePos);
            if (fireVFX != null) fireVFX.Play();

            Vector2 launchDir = GetLaunchDirection();
            if (player != null)
            {
                player.transform.position = muzzlePos;
                SetRenderersVisible(playerSprites, true);

                elapsed = 0f;
                while (elapsed < launchFlyDuration)
                {
                    elapsed += Time.deltaTime;
                    player.transform.position += (Vector3)(launchDir * (launchFlySpeed * Time.deltaTime));
                    yield return null;
                }
            }

            // Return barrel to idle angle
            SetBarrelAngle(idleBarrelAngle);
            currentState = CannonState.Unlocked_Active;
        }

        /// <summary>Landing sequence: place Wisp in the sky above landingPoint -> land safely -> restore player control.</summary>
        public IEnumerator PlayLandingSequence(PlayerController player)
        {
            currentState = CannonState.Receiving;

            Vector3 landPos = landingPoint != null ? landingPoint.position : (transform.position + Vector3.right * 1.5f);
            Vector3 skyStartPos = landPos + Vector3.up * landingDropHeight;

            Rigidbody2D playerRb = player != null ? player.Rb : null;
            if (player != null)
            {
                player.SetControlEnabled(false);
                if (playerRb != null)
                {
                    playerRb.linearVelocity = Vector2.zero;
                    playerRb.simulated = false;
                }
                player.transform.position = skyStartPos;

                float dist = Vector3.Distance(skyStartPos, landPos);
                float dropDuration = Mathf.Max(0.2f, dist / Mathf.Max(1f, landingDropSpeed));
                float elapsed = 0f;
                while (elapsed < dropDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / dropDuration);
                    // Drop fast then decelerate smoothly right before touchdown
                    float eased = 1f - (1f - t) * (1f - t);
                    player.transform.position = Vector3.Lerp(skyStartPos, landPos, eased);
                    yield return null;
                }

                player.transform.position = landPos;

                if (playerRb != null)
                {
                    playerRb.simulated = true;
                    playerRb.linearVelocity = Vector2.zero;
                }

                player.Stats?.SetSafeGroundedPos(landPos);
            }

            AudioManager.Instance?.PlaySFX(landingSFX, landPos);
            if (landingVFX != null)
            {
                landingVFX.transform.position = landPos;
                landingVFX.Play();
            }

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                SaveManager.Instance.CurrentData.lastCheckpointPosition = landPos;
                SaveManager.Instance.TriggerAutosave();
            }

            yield return new WaitForSeconds(0.15f);

            if (player != null) player.SetControlEnabled(true);
            GameManager.Instance?.ChangeState(GameState.Gameplay);
            currentState = CannonState.Unlocked_Active;
        }

        private Vector2 GetLaunchDirection()
        {
            float rad = launchAngle * Mathf.Deg2Rad;
            Vector3 localDir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            Vector3 worldDir = transform.TransformVector(localDir);
            return new Vector2(worldDir.x, worldDir.y).normalized;
        }

        private void SetBarrelAngle(float angleDeg)
        {
            if (barrelPivot != null)
            {
                barrelPivot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }
        }

        private void ApplyVisualState()
        {
            bool unlocked = currentState != CannonState.Locked;
            Color tint = unlocked ? unlockedTint : lockedTint;

            if (baseRenderer != null) baseRenderer.color = tint;
            if (barrelRenderer != null) barrelRenderer.color = tint;
            if (activeGlowVisual != null) activeGlowVisual.SetActive(unlocked);
        }

        private static void SetRenderersVisible(SpriteRenderer[] renderers, bool visible)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = visible;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (landingPoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(landingPoint.position, 0.35f);
                Gizmos.DrawLine(landingPoint.position + Vector3.up * 3f, landingPoint.position);
            }

            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(origin, (Vector3)GetLaunchDirection() * 3f);
        }
    }
}