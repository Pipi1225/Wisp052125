using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Environment.Puzzles;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Overhead sliding skylight shutter positioned directly above WindCoreBoss.
    /// Implements IActivatable so it plugs directly into existing LeverSwitch prefabs
    /// (drag this WindBossSkylight into each LeverSwitch's Target Behaviours list).
    /// Also supports optional WindBossSwitch instances.
    /// When enough switches are activated, smoothly slides the shutter visual to the right
    /// so its ShadowCaster2D gradually reveals the Skylight Light2D beam onto WindCoreBoss,
    /// shatters the Boss's shield, and slides shut &amp; resets all levers when the shield reforms.
    /// </summary>
    public class WindBossSkylight : MonoBehaviour, IActivatable
    {
        [Header("Links")]
        [SerializeField] private WindCoreBoss targetBoss;
        [Tooltip("Existing LeverSwitch instances in the Boss arena (assign this WindBossSkylight to each lever's Target Behaviours as well).")]
        [SerializeField] private LeverSwitch[] leverSwitches;
        [Tooltip("Optional custom WindBossSwitch instances (leave empty if reusing LeverSwitch.prefab).")]
        [SerializeField] private WindBossSwitch[] switches;
        [Tooltip("How many distinct switches must be active at once to open the skylight (1 = any single switch opens it).")]
        [SerializeField, Min(1)] private int requiredSwitchesToOpen = 1;

        [Header("Shutter Slide Motion")]
        [Tooltip("Transform of ShutterVisual to slide open (auto-uses shutterAnimator.transform if left empty).")]
        [SerializeField] private Transform shutterVisualTransform;
        [Tooltip("Local-space offset applied when opening (default +X slides the shutter smoothly to the right).")]
        [SerializeField] private Vector3 shutterOpenLocalOffset = new Vector3(4.0f, 0f, 0f);
        [Tooltip("Duration (seconds) for the shutter to slide open or shut.")]
        [SerializeField, Min(0.05f)] private float shutterSlideDuration = 0.65f;
        [Tooltip("Brief delay (seconds) after starting to open before shattering Boss's shield so the light beam visibly reaches it.")]
        [SerializeField, Min(0f)] private float shieldBreakDelay = 0.2f;

        [Header("Shutter & Light Beam Visuals")]
        [SerializeField] private Animator shutterAnimator;
        [SerializeField] private string isOpenBoolName = "IsOpen";
        [SerializeField] private GameObject lightBeamVisual;
        [SerializeField] private Light2D skylightLight;
        [Tooltip("Keep Skylight Light2D always enabled because ShutterVisual's ShadowCaster2D already blocks it while closed.")]
        [SerializeField] private bool keepSkylightLightAlwaysOn = true;
        [SerializeField] private ParticleSystem lightShaftVFX;
        [SerializeField] private SoundData openShutterSFX;
        [SerializeField] private SoundData closeShutterSFX;

        [Header("Events")]
        [SerializeField] private UnityEvent onSkylightOpened;
        [SerializeField] private UnityEvent onSkylightClosed;

        private readonly HashSet<WindBossSwitch> activatedSwitches = new HashSet<WindBossSwitch>();
        private Vector3 shutterClosedLocalPos;
        private bool hasCachedClosedPos;
        private Coroutine slideRoutine;
        private Coroutine breakShieldRoutine;
        private int fallbackActivationCount;
        private bool isOpen;
        private bool isResettingSwitches;

        public bool IsOpen => isOpen;
        public bool CanAcceptSwitchInput =>
            !isOpen && (targetBoss == null || targetBoss.CanReceiveSkylightBreak());

        private void Awake()
        {
            if (shutterAnimator == null) shutterAnimator = GetComponentInChildren<Animator>();
            ResolveShutterTransform();
            ApplySkylightVisuals(false, immediate: true);
        }

        /// <summary>
        /// IActivatable entry point invoked automatically by LeverSwitch when pulled by the Player.
        /// </summary>
        public void Activate()
        {
            if (isResettingSwitches) return;

            if (!CanAcceptSwitchInput)
            {
                // If pulled before Boss shield is ready (e.g. standby/intro), keep levers clean
                if (targetBoss != null && !targetBoss.IsEncounterActive)
                {
                    ResetAllLeversOnly();
                }
                return;
            }

            if (!HasAnyTrackedSwitchArray())
            {
                fallbackActivationCount++;
            }

            EvaluateAndTryOpen();
        }

        /// <summary>
        /// IActivatable entry point invoked if a timed or toggleable LeverSwitch turns OFF.
        /// </summary>
        public void Deactivate()
        {
            if (isResettingSwitches) return;
            if (!HasAnyTrackedSwitchArray() && fallbackActivationCount > 0)
            {
                fallbackActivationCount--;
            }
        }

        public void NotifySwitchActivated(WindBossSwitch sourceSwitch)
        {
            if (!CanAcceptSwitchInput || sourceSwitch == null) return;

            activatedSwitches.Add(sourceSwitch);
            EvaluateAndTryOpen();
        }

        public void OpenSkylight()
        {
            if (isOpen) return;

            isOpen = true;
            ApplySkylightVisuals(true, immediate: false);

            AudioManager.Instance?.PlaySFX(openShutterSFX, transform.position);
            onSkylightOpened?.Invoke();

            if (breakShieldRoutine != null) StopCoroutine(breakShieldRoutine);
            if (shieldBreakDelay > 0f)
            {
                breakShieldRoutine = StartCoroutine(DelayedBreakShieldRoutine());
            }
            else
            {
                targetBoss?.BreakShieldBySkylight();
            }
        }

        /// <summary>Opens the skylight permanently after Boss defeat (without breaking shield) so sunlight fills the purified arena.</summary>
        public void OpenPermanentlyAfterDefeat(bool instant = false)
        {
            if (breakShieldRoutine != null)
            {
                StopCoroutine(breakShieldRoutine);
                breakShieldRoutine = null;
            }

            bool wasOpen = isOpen;
            isOpen = true;
            ApplySkylightVisuals(true, immediate: instant);

            if (!wasOpen && !instant)
            {
                AudioManager.Instance?.PlaySFX(openShutterSFX, transform.position);
                onSkylightOpened?.Invoke();
            }
        }

        /// <summary>Closes the overhead shutter and resets all linked levers/switches for the next shield cycle.</summary>
        public void CloseAndReset(bool playCloseAudio = true)
        {
            bool wasOpen = isOpen;
            isOpen = false;
            activatedSwitches.Clear();
            fallbackActivationCount = 0;

            if (breakShieldRoutine != null)
            {
                StopCoroutine(breakShieldRoutine);
                breakShieldRoutine = null;
            }

            ApplySkylightVisuals(false, immediate: !wasOpen);
            ResetAllLeversOnly();

            if (switches != null)
            {
                for (int i = 0; i < switches.Length; i++)
                {
                    switches[i]?.ResetSwitch(false);
                }
            }

            if (wasOpen)
            {
                if (playCloseAudio)
                {
                    AudioManager.Instance?.PlaySFX(closeShutterSFX, transform.position);
                }
                onSkylightClosed?.Invoke();
            }
        }

        private IEnumerator DelayedBreakShieldRoutine()
        {
            yield return new WaitForSeconds(shieldBreakDelay);
            breakShieldRoutine = null;
            if (isOpen)
            {
                targetBoss?.BreakShieldBySkylight();
            }
        }

        private void ResolveShutterTransform()
        {
            if (shutterVisualTransform == null && shutterAnimator != null)
            {
                shutterVisualTransform = shutterAnimator.transform;
            }

            if (shutterVisualTransform != null && !hasCachedClosedPos)
            {
                shutterClosedLocalPos = shutterVisualTransform.localPosition;
                hasCachedClosedPos = true;
            }
        }

        private void EvaluateAndTryOpen()
        {
            int activeCount = CountActiveSwitches();
            if (activeCount >= Mathf.Max(1, requiredSwitchesToOpen))
            {
                OpenSkylight();
            }
        }

        private int CountActiveSwitches()
        {
            if (!HasAnyTrackedSwitchArray())
            {
                return fallbackActivationCount;
            }

            int count = activatedSwitches.Count;
            if (leverSwitches != null)
            {
                for (int i = 0; i < leverSwitches.Length; i++)
                {
                    if (leverSwitches[i] != null && leverSwitches[i].IsActive)
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private bool HasAnyTrackedSwitchArray()
        {
            return (leverSwitches != null && leverSwitches.Length > 0) ||
                   (switches != null && switches.Length > 0);
        }

        private void ResetAllLeversOnly()
        {
            if (leverSwitches == null || leverSwitches.Length == 0) return;

            isResettingSwitches = true;
            for (int i = 0; i < leverSwitches.Length; i++)
            {
                if (leverSwitches[i] != null && leverSwitches[i].IsActive)
                {
                    leverSwitches[i].DeactivateLever();
                }
            }
            isResettingSwitches = false;
        }

        private void ApplySkylightVisuals(bool open, bool immediate)
        {
            ResolveShutterTransform();

            if (open)
            {
                if (lightBeamVisual != null) lightBeamVisual.SetActive(true);
                if (skylightLight != null) skylightLight.enabled = true;
                if (lightShaftVFX != null) lightShaftVFX.Play();
            }
            else if (immediate || shutterVisualTransform == null)
            {
                DisableLightVisuals();
            }

            if (shutterAnimator != null && shutterAnimator.runtimeAnimatorController != null && !string.IsNullOrEmpty(isOpenBoolName))
            {
                shutterAnimator.SetBool(isOpenBoolName, open);
            }

            if (shutterVisualTransform != null)
            {
                Vector3 targetLocalPos = open
                    ? shutterClosedLocalPos + shutterOpenLocalOffset
                    : shutterClosedLocalPos;

                if (slideRoutine != null)
                {
                    StopCoroutine(slideRoutine);
                    slideRoutine = null;
                }

                if (immediate || !isActiveAndEnabled)
                {
                    shutterVisualTransform.localPosition = targetLocalPos;
                    if (!open) DisableLightVisuals();
                }
                else
                {
                    slideRoutine = StartCoroutine(SlideShutterRoutine(targetLocalPos, disableLightOnComplete: !open));
                }
            }
        }

        private IEnumerator SlideShutterRoutine(Vector3 targetLocalPos, bool disableLightOnComplete)
        {
            Vector3 startPos = shutterVisualTransform.localPosition;
            float dur = Mathf.Max(0.05f, shutterSlideDuration);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - t, 3f); // Smooth ease-out
                shutterVisualTransform.localPosition = Vector3.Lerp(startPos, targetLocalPos, eased);
                yield return null;
            }

            shutterVisualTransform.localPosition = targetLocalPos;
            slideRoutine = null;

            if (disableLightOnComplete)
            {
                DisableLightVisuals();
            }
        }

        private void DisableLightVisuals()
        {
            if (lightBeamVisual != null) lightBeamVisual.SetActive(false);
            if (skylightLight != null) skylightLight.enabled = keepSkylightLightAlwaysOn;
            if (lightShaftVFX != null) lightShaftVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
