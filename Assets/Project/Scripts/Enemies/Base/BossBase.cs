using System;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Enemies.Bosses;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Enemies.Base
{
    /// <summary>
    /// Base class for TutorialDarkCore (LVL-01) and WindCoreBoss (LVL-03).
    /// Inherit from this class to implement boss-specific behavior.
    /// </summary>
    public abstract class BossBase : EnemyBase
    {
        [Header("Boss Progression & Rewards")]
        [SerializeField] protected BossPhase currentPhase = BossPhase.Phase1_Shockwaves;
        [SerializeField] protected string areaID = "";          // e.g., "AREA_Tutorial" or "AREA_Wind"
        [SerializeField] protected string rewardAbilityID = ""; // e.g., "Ability_AirDash"

        [Header("Targets Activated On Boss Defeat (e.g., Ancient Gate)")]
        [SerializeField] private List<MonoBehaviour> onDefeatTargetBehaviours = new List<MonoBehaviour>();

        private readonly List<IActivatable> onDefeatTargets = new List<IActivatable>();

        public BossPhase CurrentPhase => currentPhase;
        public string AreaID => areaID;
        public string RewardAbilityID => rewardAbilityID;

        public event Action<BossPhase> OnPhaseChanged;
        public static event Action<BossBase> OnBossDefeated;

        protected override void Awake()
        {
            hasShadowShield = false;
            base.Awake();

            onDefeatTargets.Clear();
            foreach (var mb in onDefeatTargetBehaviours)
            {
                if (mb is IActivatable activatable) onDefeatTargets.Add(activatable);
            }
        }

        public virtual void SetPhase(BossPhase nextPhase)
        {
            if (currentPhase == nextPhase) return;
            currentPhase = nextPhase;
            OnPhaseChanged?.Invoke(currentPhase);
            Debug.Log($"[BossBase] {name} transitioned to phase: {currentPhase}");
        }

        protected override void Die()
        {
            if (isDead) return;

            // Purify area and save reward ability
            if (SaveManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(areaID))
                {
                    SaveManager.Instance.WorldState.RegisterAreaPurified(areaID);
                }

                if (!string.IsNullOrEmpty(rewardAbilityID))
                {
                    var unlocked = SaveManager.Instance.CurrentData.unlockedAbilityIDs;
                    if (!unlocked.Contains(rewardAbilityID)) unlocked.Add(rewardAbilityID);
                }

                SaveManager.Instance.TriggerAutosave();
            }

            foreach (var target in onDefeatTargets)
            {
                target.Activate();
            }

            OnBossDefeated?.Invoke(this);
            base.Die();
        }
    }
}
