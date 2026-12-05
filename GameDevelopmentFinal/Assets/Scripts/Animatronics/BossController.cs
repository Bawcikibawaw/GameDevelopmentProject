using UnityEngine;
using Tylerland.Core;
using Tylerland.Office;

namespace Tylerland.Animatronics
{
    /// <summary>
    /// GDD §8 (pp.36-38): Night 6 Vessel & Night 7 True Vessel Boss Controller.
    /// - Night 6 (Vessel): Mimic boss combining all 4 animatronics. Mask disabled; all 4 special weapons refreshed.
    ///   Defend the mimicked door and fire the matching weapon (Spiked Mace / Harpoon / Electric Gun / Shotgun)
    ///   to sever all 4 components. Removing all 4 reveals Percival Summers and grants the True Vessel boss weapon.
    /// - Night 7 (True Vessel): 6 hourly phases (12 AM - 6 AM), 4 health segments. Correct camera & door defenses
    ///   build Stagger -> triggers Attack QTE (max 1 critical hit per hour). Missing Stagger by hour change triggers
    ///   a forced office breach Defensive QTE (survival only). Landing 4/4 critical hits before 6 AM achieves True Ending;
    ///   reaching 6 AM with < 4 hits ends the run.
    /// </summary>
    public class BossController : MonoBehaviour
    {
        public static BossController Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        private static readonly string[] ComponentNames = { "Erle (Left)", "Tyler (Center)", "Orville (Right)", "Sandy (Rear)" };
        private static readonly string[] ComponentWeapons = { "Electric Gun", "Shotgun", "Harpoon", "Spiked Mace" };

        [Header("Boss State (Read Only)")]
        [SerializeField] private bool _isBossActive = false;
        [SerializeField] private int _bossNight = 0; // 6 = Vessel, 7 = True Vessel
        [SerializeField] private AnimatronicUnit _bossUnit;

        // Night 6 Vessel: 4 removable components (0=Erle, 1=Tyler, 2=Orville, 3=Sandy)
        private readonly bool[] _vesselComponentsRemoved = new bool[4];
        private int _vesselRemovedCount = 0;

        // Night 7 True Vessel: 4 health segments, Stagger meter, Soul Breaker final weapon
        private int _trueVesselCriticalHits = 0;
        private float _staggerProgress = 0f; // 0..100
        private bool _hitLandedThisHour = false;
        private float _camStaggerCooldown = 0f;
        private float _soulBreakerCooldown = 0f;
        private const float SoulBreakerRechargeSeconds = 4.0f;

        public bool IsBossActive => _isBossActive;
        public bool IsNight6VesselActive => _isBossActive && _bossNight == 6;
        public bool IsNight7TrueVesselActive => _isBossActive && _bossNight == 7;
        public int VesselComponentsRemovedCount => _vesselRemovedCount;
        public int TrueVesselCriticalHits => _trueVesselCriticalHits;
        public float TrueVesselStaggerNormalized => Mathf.Clamp01(_staggerProgress / 100f);
        public bool HitLandedThisHour => _hitLandedThisHour;
        public float SoulBreakerCooldownRemaining => _soulBreakerCooldown;
        public bool IsSoulBreakerReady => IsNight7TrueVesselActive && _soulBreakerCooldown <= 0f;
        public int ActiveMimicDoorIndex => _bossUnit != null ? _bossUnit.TargetDoorIndex : 1;
        public string ActiveMimicLabel => ComponentNames[Mathf.Clamp(ActiveMimicDoorIndex, 0, 3)];
        public string ActiveMimicRequiredWeapon => ComponentWeapons[Mathf.Clamp(ActiveMimicDoorIndex, 0, 3)];

        public bool IsVesselComponentRemoved(int doorIndex)
        {
            return doorIndex >= 0 && doorIndex < 4 && _vesselComponentsRemoved[doorIndex];
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void InitializeBoss(AnimatronicUnit bossUnit, bool activeOnThisNight, int nightNumber = 6)
        {
            _bossUnit = bossUnit;
            _isBossActive = activeOnThisNight;
            _bossNight = activeOnThisNight ? nightNumber : 0;

            for (int i = 0; i < 4; i++) _vesselComponentsRemoved[i] = false;
            _vesselRemovedCount = 0;

            _trueVesselCriticalHits = 0;
            _staggerProgress = 0f;
            _hitLandedThisHour = false;
            _camStaggerCooldown = 0f;
            _soulBreakerCooldown = 0f;

            if (_bossUnit != null && _isBossActive)
            {
                PickNextMimicDoor();
                if (_bossNight == 6)
                {
                    Debug.LogWarning("[BossController] NIGHT 6 — VESSEL ACTIVE! Remove all 4 components using matching refreshed weapons.");
                }
                else if (_bossNight == 7)
                {
                    // Automatically unlock the Night 7 Final Boss Weapon ('Soul Breaker')
                    if (RunManager.HasInstance)
                    {
                        RunManager.Instance.State.hasTrueVesselWeapon = true;
                        if (!RunManager.Instance.State.weaponsOwned.Contains(SpecialWeaponSystem.FinalBossWeaponId))
                        {
                            RunManager.Instance.AddWeapon(SpecialWeaponSystem.FinalBossWeaponId);
                        }
                    }
                    Debug.LogWarning("[BossController] NIGHT 7 — TRUE VESSEL ACTIVE! Soul Breaker automatically unlocked! Press [Q] when he attacks any doorway or build Stagger to land 4 critical hits!");
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnHourChanged += HandleHourChanged;
            GameEvents.OnAnimatronicStageChanged += HandleStageChanged;
            GameEvents.OnRunReset += HandleRunReset;
        }

        private void OnDisable()
        {
            GameEvents.OnHourChanged -= HandleHourChanged;
            GameEvents.OnAnimatronicStageChanged -= HandleStageChanged;
            GameEvents.OnRunReset -= HandleRunReset;
        }

        private void HandleRunReset()
        {
            _isBossActive = false;
            _bossNight = 0;
            _vesselRemovedCount = 0;
            _trueVesselCriticalHits = 0;
            _staggerProgress = 0f;
            _hitLandedThisHour = false;
        }

        private void Update()
        {
            if (!IsNight7TrueVesselActive || _bossUnit == null) return;
            var flow = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;
            if (!GameStateRules.IsGameplayActive(flow) || Time.timeScale <= 0f) return;
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive) return;

            // Recharge Soul Breaker cooldown & update camera stagger
            if (_soulBreakerCooldown > 0f) _soulBreakerCooldown = Mathf.Max(0f, _soulBreakerCooldown - Time.deltaTime);
            if (_camStaggerCooldown > 0f) _camStaggerCooldown -= Time.deltaTime;
            if (!_hitLandedThisHour && _camStaggerCooldown <= 0f
                && CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.IsMonitorRaised
                && CameraMonitorSystem.Instance.CurrentCameraIndex == _bossUnit.CurrentCameraRoomIndex)
            {
                _camStaggerCooldown = 2.0f;
                AddTrueVesselStagger(12f);
            }
        }

        /// <summary>
        /// GDD §8 Night 6 Vessel: Removes one of the 4 components when hit at the mimicked door with the matching weapon.
        /// </summary>
        public bool TryRemoveVesselComponent(int doorIndex, string weaponId, out string statusMessage)
        {
            if (!IsNight6VesselActive || _bossUnit == null)
            {
                statusMessage = "Vessel is not active.";
                return false;
            }

            if (!_bossUnit.IsAtDoorBlindspot || _bossUnit.TargetDoorIndex != doorIndex)
            {
                statusMessage = $"Vessel is currently mimicking {ActiveMimicLabel} — wait for it at that doorway!";
                return false;
            }

            if (IsVesselComponentRemoved(doorIndex))
            {
                statusMessage = $"{ComponentNames[doorIndex]} component is already removed!";
                return false;
            }

            string required = ComponentWeapons[doorIndex];
            if (!string.Equals(weaponId, required, System.StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = $"Wrong weapon! Use {required} to remove {ComponentNames[doorIndex]} from Vessel.";
                return false;
            }

            if (!RunManager.HasInstance || !RunManager.Instance.UseWeapon(required))
            {
                statusMessage = $"{required} is not available!";
                return false;
            }

            if (AttackResolver.HasInstance)
            {
                AttackResolver.Instance.CancelThreatForAnimatronic(_bossUnit.AnimatronicId);
            }

            _vesselComponentsRemoved[doorIndex] = true;
            _vesselRemovedCount++;
            _bossUnit.ForceRetreatToStage(0);

            if (_vesselRemovedCount >= 4)
            {
                _isBossActive = false;
                if (RunManager.HasInstance)
                {
                    RunManager.Instance.State.hasTrueVesselWeapon = true;
                }
                statusMessage = "★ ALL 4 VESSEL COMPONENTS REMOVED! Percival Summers revealed — Boss Weapon acquired for Night 7!";
                Debug.LogWarning("[BossController] NIGHT 6 VESSEL DEFEATED! Advancing to Night 7 (True Vessel).");
                GameEvents.TriggerNightCompleted(6);
                return true;
            }

            PickNextMimicDoor();
            statusMessage = $"⚡ SEVERED {ComponentNames[doorIndex].ToUpper()} FROM VESSEL ({_vesselRemovedCount}/4)! Now mimicking {ActiveMimicLabel}!";
            return true;
        }

        /// <summary>
        /// Called by NightClock right before triggering Night 7 completion at 6:00 AM.
        /// GDD p.38: Fight is lost if 4 critical hits are not landed by 6:00 AM.
        /// </summary>
        public bool DidTrueVesselFailBy6AM()
        {
            if (!IsNight7TrueVesselActive) return false;
            if (_trueVesselCriticalHits >= 4) return false;

            Debug.LogError($"[BossController] 6:00 AM reached with only {_trueVesselCriticalHits}/4 critical hits against True Vessel -> RUN LOST!");
            _isBossActive = false;
            if (AttackResolver.HasInstance) AttackResolver.Instance.ClearAllThreats();
            GameEvents.TriggerJumpscare("boss");
            if (!JumpscareManager.HasInstance) GameEvents.TriggerPlayerDied("boss");
            return true;
        }

        private void HandleHourChanged(int hour, float blend)
        {
            if (!IsNight7TrueVesselActive || _bossUnit == null) return;
            if (hour == 12 || hour == 6) return; // Only check transitions between phases 1..5 AM

            // GDD p.38: If Stagger was NOT converted into a hit during the completed hour, True Vessel breaches -> Defensive QTE!
            if (!_hitLandedThisHour && QteSystem.HasInstance && !QteSystem.Instance.IsQteActive)
            {
                TriggerTrueVesselDefensiveQte();
            }

            // Reset phase flags for the new hour
            _hitLandedThisHour = false;
            _staggerProgress = 0f;
        }

        private void HandleStageChanged(string animatronicId, int oldStage, int newStage)
        {
            if (!_isBossActive || _bossUnit == null) return;
            if (!string.Equals(animatronicId, _bossUnit.AnimatronicId, System.StringComparison.OrdinalIgnoreCase)) return;

            // Boss retreated after a blocked attack at the door
            if (newStage < oldStage)
            {
                if (IsNight7TrueVesselActive && !_hitLandedThisHour)
                {
                    AddTrueVesselStagger(40f);
                }
                PickNextMimicDoor();
            }
        }

        /// <summary>
        /// Night 7 Final Boss Weapon ('Soul Breaker'): automatically unlocked on Night 7 and usable at ANY doorway
        /// True Vessel is attacking. Interrupts his breach and triggers a True Vessel Attack QTE (4 critical hits win).
        /// </summary>
        public bool TryFireSoulBreakerAtDoor(int doorIndex, out string statusMessage)
        {
            if (!IsNight7TrueVesselActive || _bossUnit == null)
            {
                statusMessage = "True Vessel is not active.";
                return false;
            }

            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive)
            {
                statusMessage = "Complete the active QTE first!";
                return false;
            }

            if (_soulBreakerCooldown > 0f)
            {
                statusMessage = $"Soul Breaker recharging ({_soulBreakerCooldown:F1}s)...";
                return false;
            }

            if (!_bossUnit.IsAtDoorBlindspot || _bossUnit.TargetDoorIndex != doorIndex)
            {
                statusMessage = "True Vessel is not at this doorway! Wait until he reaches a doorway, then press [Q] to fire Soul Breaker.";
                return false;
            }

            // Interrupt his active attack at the doorway and push him back
            if (AttackResolver.HasInstance)
            {
                AttackResolver.Instance.CancelThreatForAnimatronic(_bossUnit.AnimatronicId);
            }
            _bossUnit.ForceRetreatToStage(0);
            PickNextMimicDoor();
            _soulBreakerCooldown = SoulBreakerRechargeSeconds;
            _staggerProgress = 0f;

            // Launch the Soul Breaker Critical Strike QTE (or count directly if QteSystem unavailable)
            if (QteSystem.HasInstance)
            {
                LaunchTrueVesselAttackQte();
                statusMessage = $"★ SOUL BREAKER FIRED! Complete the QTE for Critical Hit {_trueVesselCriticalHits + 1}/4!";
            }
            else
            {
                RegisterTrueVesselCriticalHit();
                statusMessage = $"★ SOUL BREAKER CRITICAL HIT {_trueVesselCriticalHits}/4!";
            }
            return true;
        }

        private void AddTrueVesselStagger(float amount)
        {
            if (!IsNight7TrueVesselActive || _hitLandedThisHour) return;
            _staggerProgress = Mathf.Clamp(_staggerProgress + amount, 0f, 100f);

            if (_staggerProgress >= 100f && QteSystem.HasInstance && !QteSystem.Instance.IsQteActive)
            {
                _staggerProgress = 0f;
                LaunchTrueVesselAttackQte();
            }
        }

        private void LaunchTrueVesselAttackQte()
        {
            if (!QteSystem.HasInstance) return;

            QteSystem.Instance.BeginQte(
                QteKind.TrueVesselAttack,
                $"⚔ SOUL BREAKER — CRITICAL STRIKE QTE ({_trueVesselCriticalHits + 1}/4) ⚔",
                "Press [SPACE] or Click inside the green zone to shatter True Vessel!",
                1.55f,
                success =>
                {
                    if (success)
                    {
                        RegisterTrueVesselCriticalHit();
                    }
                    else
                    {
                        Debug.LogWarning("[BossController] Soul Breaker Attack QTE missed! Fire again or build Stagger.");
                    }
                });
        }

        private void RegisterTrueVesselCriticalHit()
        {
            _trueVesselCriticalHits++;
            _hitLandedThisHour = true;
            Debug.LogWarning($"[BossController] CRITICAL HIT {_trueVesselCriticalHits}/4 landed on True Vessel with Soul Breaker!");

            if (_trueVesselCriticalHits >= 4)
            {
                _isBossActive = false;
                if (RunManager.HasInstance) RunManager.Instance.State.trueEndingCompleted = true;
                if (MetaProgressionManager.HasInstance)
                {
                    MetaProgressionManager.Instance.UnlockLoreFlag("CODEX_TRUE_ENDING");
                    MetaProgressionManager.Instance.SaveToDisk();
                }
                if (AttackResolver.HasInstance) AttackResolver.Instance.ClearAllThreats();
                GameEvents.TriggerNightCompleted(7);
            }
        }

        private void TriggerTrueVesselDefensiveQte()
        {
            QteSystem.Instance.BeginQte(
                QteKind.TrueVesselDefense,
                "☠ TRUE VESSEL BREACHED THE OFFICE — DEFENSIVE QTE! ☠",
                "Stagger was not reached this hour! Survive the assault (deals 0 damage).",
                1.40f,
                survived =>
                {
                    if (!survived)
                    {
                        _isBossActive = false;
                        if (AttackResolver.HasInstance) AttackResolver.Instance.ClearAllThreats();
                        GameEvents.TriggerJumpscare("boss");
                        if (!JumpscareManager.HasInstance) GameEvents.TriggerPlayerDied("boss");
                    }
                    else
                    {
                        Debug.LogWarning("[BossController] Survived True Vessel Defensive QTE! Next hourly phase begins.");
                    }
                });
        }

        private void PickNextMimicDoor()
        {
            if (_bossUnit == null) return;

            if (IsNight6VesselActive)
            {
                // Pick randomly among remaining UNREMOVED components
                int[] remaining = new int[4];
                int count = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (!_vesselComponentsRemoved[i]) remaining[count++] = i;
                }
                if (count > 0)
                {
                    int chosen = remaining[Random.Range(0, count)];
                    _bossUnit.SetDynamicDoorOverride(chosen);
                }
            }
            else
            {
                int nextDoor = Random.Range(0, 4);
                _bossUnit.SetDynamicDoorOverride(nextDoor);
            }
        }
    }
}
