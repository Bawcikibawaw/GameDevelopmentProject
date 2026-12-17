using System;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Config;
using Tylerland.Office;

namespace Tylerland.Animatronics
{
    /// <summary>
    /// Section 4 GDD: Individual Animatronic AI Unit & Nightmare State Handler (4-Room 2D Sprite System).
    /// Implements exact GDD mechanics for:
    /// - Erle the Eagle (Left Door 0 / CAM 01): Night 3+, 5 stages, 15s window, Electric Gun -> Nightmare Good Cop / Bad Cop & Broken Authority (12s window)
    /// - Tyler the Lion (Center Door 1 / CAM 02): Passive Nights 1-3, attacks Night 4+, 4 stages, 10s window, Shotgun -> Nightmare Destroys Camera (audio-only)
    /// - Orville the Orca (Right Door 2 / CAM 03): Night 2+, 6 stages, 20s window, 80% retreat / 20% +2 advance on camera view, Harpoon -> Nightmare Reversal (watching advances him + 30s/60s unattended timers)
    /// - Sandy the Snake (Rear Door 3 / CAM 04): Night 1+, 4 stages, 20s window, Spiked Mace -> Nightmare 5 stages, Shedding Decoy Shells & 8s window
    /// </summary>
    public class AnimatronicUnit : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private AnimatronicConfig _config;

        [Header("Runtime AI State (Read Only)")]
        [SerializeField] private int _currentNight = 1;
        [SerializeField] private int _baseAILevel = 0;
        [SerializeField] private int _effectiveAILevel = 0;
        [SerializeField] private int _currentStage = 0;
        [SerializeField] private int _damageLevel = 0;
        [SerializeField] private bool _isShattered = false;
        [SerializeField] private bool _isNightmare = false;
        [SerializeField] private bool _isPassiveObserver = false;
        [SerializeField] private bool _preventAttacksRestOfNight = false;
        [SerializeField] private float _tickTimer = 0f;
        [SerializeField] private bool _isAtDoorBlindspot = false;
        [SerializeField] private bool _isStalledByCamera = false;
        [SerializeField] private int _dynamicDoorOverride = -1;

        private static readonly string[] TylerTaunts =
        {
            "\"You dare look upon a king?\"",
            "\"Stay at your desk, little guard.\"",
            "\"Your center door won't save you forever!\"",
            "\"BOW BEFORE TYLER!\" *HEAVY METALLIC FOOTSTEPS*"
        };

        [Header("Character-Specific GDD States (Read Only)")]
        [Tooltip("Tyler Nightmare (§4.2.5): True when Nightmare Tyler has destroyed his room camera (CAM 02)")]
        [SerializeField] private bool _isCameraDestroyed = false;

        [Tooltip("Orville (§4.3.2 & §4.3.4): Tracks whether the player was viewing Orville's camera last frame and unattended duration")]
        [SerializeField] private bool _wasWatchedLastFrame = false;
        [SerializeField] private float _orvilleUnattendedTimer = 0f;
        [SerializeField] private bool _orvilleRetreatedAt30s = false;
        private float _orvilleNightmareWatchTimer = 0f;
        private float _orvilleNightmareCooldown = 0f;
        private float _orvilleNormalCamCooldown = 0f;
        private const float OrvilleNightmareWatchDelay = 1.0f;
        private const float OrvilleNormalCamRetreatCooldown = 11.0f;

        [Tooltip("Sandy Nightmare (§4.4.4): Tracks whether Nightmare Sandy has left a shed decoy shell in CAM 04")]
        [SerializeField] private bool _hasActiveDecoyShell = false;
        [SerializeField] private int _decoyStageIndex = 1;
        private float _visibleTracesTimer = 0f;
        private float _visibleTracesRevealRemaining = 0f;

        [Tooltip("Erle (§4.5.3 - §4.5.6): Identity scanner cooldown & Nightmare Good Cop / Bad Cop mode")]
        [SerializeField] private bool _isBadCopMode = false;
        [SerializeField] private float _erleModeSwitchTimer = 18f;
        [SerializeField] private float _erleScanCooldownTimer = 0f;
        private bool _erleFalseAuthorityUsedThisNight = false;
        private float _erleGraceTimer = 0f;
        private float _tylerAmbientVoiceTimer = 18f;
        private float _orvilleIdleCallTimer = 22f;
        [SerializeField] private string _statusCallout = "";

        private AudioSource _audioSource;
        private AudioSource _sandyHissLoopSource;

        public AnimatronicConfig Config => _config;
        public string AnimatronicId => _config != null ? _config.animatronicId : "unknown";
        public string DisplayName => _config != null ? _config.displayName : "Unknown";
        public int BaseAILevel => _baseAILevel;
        public int EffectiveAILevel => _effectiveAILevel;
        public int CurrentStage => _currentStage;

        /// <summary>
        /// Total room stages before entering the doorway blindspot (Tyler=4, Orville=6, Sandy=4 Normal / 5 Nightmare, Erle=5).
        /// </summary>
        public int MaxStage
        {
            get
            {
                if (_config == null) return 4;
                return IsNightmare ? Mathf.Max(1, _config.nightmareStageCount) : Mathf.Max(1, _config.normalStageCount);
            }
        }

        public int DamageLevel => _damageLevel;

        /// <summary>
        /// Single-source-of-truth live form query evaluated directly against RunManager.State + CurrentNight
        /// so cameras, doorway sprites, AttackResolver, AI, and HUD can never disagree across night transitions.
        /// </summary>
        public AnimatronicForm CurrentForm
        {
            get
            {
                if (RunManager.HasInstance && _config != null)
                {
                    int night = RunManager.Instance.CurrentNight;
                    var form = RunManager.Instance.State.GetAnimatronicForm(_config.animatronicId, night);
                    _currentNight = night;
                    _damageLevel = RunManager.Instance.State.GetAnimatronicDamage(_config.animatronicId);
                    _isShattered = (form == AnimatronicForm.Shattered);
                    _isNightmare = (form == AnimatronicForm.Nightmare);
                    return form;
                }
                if (_isNightmare) return AnimatronicForm.Nightmare;
                if (_isShattered) return AnimatronicForm.Shattered;
                return AnimatronicForm.Normal;
            }
        }

        public bool IsShattered => CurrentForm == AnimatronicForm.Shattered;
        public bool IsNightmare => CurrentForm == AnimatronicForm.Nightmare;
        public bool IsDamagedForm => CurrentForm != AnimatronicForm.Normal;
        public bool IsPassiveObserver => _isPassiveObserver;
        public bool IsPassiveObserverOnly => _isPassiveObserver;
        public bool IsTemporarilyNeutralizedTonight => _preventAttacksRestOfNight;
        public bool IsAtDoorBlindspot => _isAtDoorBlindspot;
        public bool IsStalledByCamera => _isStalledByCamera;
        public bool IsCameraDestroyed => _isCameraDestroyed;
        public bool HasActiveDecoyShell => _hasActiveDecoyShell;
        public int DecoyStageIndex => _decoyStageIndex;
        public int DecoyShellStage => _decoyStageIndex;
        public bool IsNightmareSilhouetteRevealed => _visibleTracesRevealRemaining > 0f;
        public bool IsBadCopMode => _isBadCopMode;
        public string StatusCallout => _statusCallout;
        public string LastVoiceLine => _statusCallout;
        public int TargetDoorIndex => _dynamicDoorOverride >= 0 ? _dynamicDoorOverride : (_config != null ? _config.targetDoorIndex : 1);

        /// <summary>
        /// Each animatronic occupies its dedicated Camera Room (0=CAM 01 Left/Erle, 1=CAM 02 Center/Tyler, 2=CAM 03 Right/Orville, 3=CAM 04 Rear/Sandy)
        /// while in stages 0..(MaxStage-1), and returns -1 once it reaches the Office Doorway Blindspot (MaxStage).
        /// </summary>
        public int CurrentCameraRoomIndex
        {
            get
            {
                if (_isAtDoorBlindspot) return -1;
                return Mathf.Clamp(TargetDoorIndex, 0, 3);
            }
        }

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0.8f;
        }

        private void OnEnable()
        {
            GameEvents.OnDoorClosed += HandleDoorClosed;
            GameEvents.OnDoorOpened += HandleDoorOpened;
        }

        private void OnDisable()
        {
            StopSandyNightmareHissLoop();
            GameEvents.OnDoorClosed -= HandleDoorClosed;
            GameEvents.OnDoorOpened -= HandleDoorOpened;
        }

        /// <summary>
        /// Initializes this animatronic for the start of a night shift according to GDD Section 4.
        /// </summary>
        public void Initialize(AnimatronicConfig config, int startingAILevel, int currentNight = 1)
        {
            StopSandyNightmareHissLoop();
            _config = config;
            _currentNight = Mathf.Max(1, currentNight);
            _baseAILevel = Mathf.Clamp(startingAILevel, 0, 20);
            _currentStage = 0;
            _isAtDoorBlindspot = false;
            _isStalledByCamera = false;
            _isCameraDestroyed = false;
            _dynamicDoorOverride = -1;
            _preventAttacksRestOfNight = false;
            _wasWatchedLastFrame = false;
            _orvilleUnattendedTimer = 0f;
            _orvilleRetreatedAt30s = false;
            _orvilleNightmareWatchTimer = 0f;
            _orvilleNightmareCooldown = 0f;
            _orvilleNormalCamCooldown = 0f;
            _hasActiveDecoyShell = false;
            _visibleTracesTimer = 0f;
            _visibleTracesRevealRemaining = 0f;
            _isBadCopMode = false;
            _erleModeSwitchTimer = 18f;
            _erleScanCooldownTimer = 0f;
            _erleFalseAuthorityUsedThisNight = false;
            _erleGraceTimer = 0f;
            _tylerAmbientVoiceTimer = UnityEngine.Random.Range(14f, 24f);
            _orvilleIdleCallTimer = UnityEngine.Random.Range(16f, 28f);
            _statusCallout = "";

            RefreshDamageAndNightmareState();

            // GDD §4.1 & §4.2.2: Tyler is passive Nights 1-3 UNLESS Shattered/Nightmare!
            if (_config != null && _config.passiveObserverBeforeActiveNight && currentNight < _config.activeFromNight && !_isNightmare && !_isShattered)
            {
                _isPassiveObserver = true;
                _baseAILevel = 0;
                _statusCallout = "Passive Observer (Watching Camera)";
            }
            else
            {
                _isPassiveObserver = false;
                if ((_isNightmare || _isShattered) && _baseAILevel <= 0)
                {
                    _baseAILevel = 2;
                }
            }

            RecalculateEffectiveAI(0f);
            ResetTickTimer();
            UpdateDoorway2DSprite();
        }

        public void SetDynamicDoorOverride(int doorIndex)
        {
            if (_isAtDoorBlindspot) return;
            _dynamicDoorOverride = Mathf.Clamp(doorIndex, 0, 3);
        }

        public void RefreshDamageAndNightmareState()
        {
            if (RunManager.HasInstance && _config != null)
            {
                var st = RunManager.Instance.State;
                _currentNight = RunManager.Instance.CurrentNight;
                _damageLevel = st.GetAnimatronicDamage(_config.animatronicId);
                var form = st.GetAnimatronicForm(_config.animatronicId, _currentNight);
                _isShattered = (form == AnimatronicForm.Shattered);
                _isNightmare = (form == AnimatronicForm.Nightmare);
            }
            else
            {
                _damageLevel = 0;
                _isShattered = false;
                _isNightmare = false;
            }
        }

        /// <summary>
        /// Backward-compatible alias for RefreshDamageAndNightmareState().
        /// </summary>
        public void RefreshDamageState() => RefreshDamageAndNightmareState();

        /// <summary>
        /// GDD §2.3 & §4.1.3: Called when hit by this character's counter-weapon at the doorway.
        /// Interrupts the current attack, immediately shifts into the more aggressive Shattered state
        /// for the rest of this night (does NOT disable the character or activate Nightmare gimmicks yet),
        /// and schedules Nightmare transformation for the following night.
        /// </summary>
        public void OnHitBySpecialWeapon()
        {
            RefreshDamageAndNightmareState();

            if (_config != null)
            {
                switch (_config.cameraBehavior)
                {
                    case CameraStallBehavior.TylerDestroysCameraInNightmare:
                        _statusCallout = "SHATTERED: Head Casing Damaged — Attacks More Aggressively! (Nightmare Next Night)";
                        break;
                    case CameraStallBehavior.ErleScannerAndGoodBadCop:
                        _isBadCopMode = false;
                        _statusCallout = "SHATTERED: Wings Scorched — Attacks More Aggressively! (Nightmare Next Night)";
                        break;
                    case CameraStallBehavior.OrvilleProbabilisticAndReversal:
                        _orvilleUnattendedTimer = 0f;
                        _orvilleRetreatedAt30s = false;
                        _statusCallout = "SHATTERED: Harpoon Lodged — Attacks More Aggressively! (Nightmare Next Night)";
                        break;
                    case CameraStallBehavior.SandyNightmareDecoys:
                        _statusCallout = "SHATTERED: Limbs Damaged — Attacks More Aggressively! (Nightmare Next Night)";
                        break;
                }
            }

            Debug.Log($"[Animatronic AI] {DisplayName} HIT BY SPECIAL WEAPON! Entered SHATTERED form (Damage={_damageLevel}, Nightmare activates next night) and relocated to Phase 2.");
            ForceRetreatToStage(Mathf.Min(1, MaxStage - 1));
        }

        public void RecalculateEffectiveAI(float hourBlendFactor)
        {
            if ((_baseAILevel <= 0 && !_isNightmare && !_isShattered) || _isPassiveObserver)
            {
                _effectiveAILevel = 0;
                return;
            }

            int rampBonus = _config != null ? Mathf.FloorToInt(hourBlendFactor * _config.lateNightAIRamp) : 0;
            int damageFormBonus = 0;
            if (_isNightmare || _isShattered)
            {
                damageFormBonus = RunManager.HasInstance
                    ? RunManager.Instance.State.GetNightmareNightBonus(AnimatronicId, _currentNight)
                    : (_isNightmare ? 4 : 2);
            }

            _effectiveAILevel = Mathf.Clamp(_baseAILevel + rampBonus + damageFormBonus, 0, 20);
        }

        private void Update()
        {
            if (_config == null) return;

            // Keep cached form fields strictly synchronized with RunManager's single source of truth
            _ = CurrentForm;

            var flowState = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;
            if (!GameStateRules.IsGameplayActive(flowState) || Time.timeScale <= 0f)
            {
                StopSandyNightmareHissLoop();
                return;
            }
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive)
            {
                StopSandyNightmareHissLoop();
                return;
            }

            // Passive observer (Tyler on Nights 1-3) or neutralized for the rest of tonight
            if (_isPassiveObserver || _preventAttacksRestOfNight || _effectiveAILevel <= 0)
            {
                StopSandyNightmareHissLoop();
                // Allow passive Normal Tyler (Nights 1-3) to deliver occasional Phase 1 stage ambiance voicelines
                if (_isPassiveObserver && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare)
                {
                    TickTylerAmbientVoiceline();
                }
                return;
            }

            // Active Tyler (Phase 1 idle or Nightmare prowling ambient random lines)
            if (_config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare && !_isAtDoorBlindspot)
            {
                TickTylerAmbientVoiceline();
            }
            // Active Orville periodic eerie idle call while lurking in CAM 03
            else if (_config.cameraBehavior == CameraStallBehavior.OrvilleProbabilisticAndReversal && !_isAtDoorBlindspot)
            {
                _orvilleIdleCallTimer -= Time.deltaTime;
                if (_orvilleIdleCallTimer <= 0f)
                {
                    _orvilleIdleCallTimer = UnityEngine.Random.Range(22f, 36f);
                    if (_currentStage <= 2)
                    {
                        AnimatronicVoicelinePlayer.PlayOrvilleIdleCall();
                    }
                }
            }

            // GDD N13 Long Sleep: Delays Normal Tyler's activation by +0.25h..+2.0h in-game hours
            if (_config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare && !_isNightmare && !_isShattered)
            {
                if (RunManager.HasInstance && NightClock.HasInstance
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N13_LongSleep, out float sleepHours, out _)
                    && NightClock.Instance.CurrentHourProgress < sleepHours)
                {
                    _statusCallout = $"Long Sleep active (Wakes at {sleepHours:0.##}h)";
                    return;
                }
            }

            // GDD N08 Visible Traces + Nightmare Sandy Continuous Final-Phase Door Hiss
            if (_config.cameraBehavior == CameraStallBehavior.SandyNightmareDecoys && _isNightmare)
            {
                UpdateSandyVisibleTraces();
                UpdateSandyNightmareDoorHissLoop();
            }
            else
            {
                StopSandyNightmareHissLoop();
            }

            // When already at the doorway blindspot, AttackResolver handles the countdown
            if (_isAtDoorBlindspot) return;

            // 1. Handle Orville the Orca camera observation & Nightmare unattended timers (§4.3.2 & §4.3.4)
            if (_config.cameraBehavior == CameraStallBehavior.OrvilleProbabilisticAndReversal)
            {
                UpdateOrvilleCameraMechanics();
            }

            // 2. Handle Erle the Eagle Identity Scanner cooldown, Good/Bad Cop & N12 False Authority grace timer
            if (_config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop)
            {
                if (!UpdateErleMechanics()) return; // In scanner cooldown
            }

            // 3. Check standard camera stalling
            _isStalledByCamera = CheckCameraStall();
            if (_isStalledByCamera) return;

            _tickTimer -= Time.deltaTime;
            if (_tickTimer <= 0f)
            {
                ResetTickTimer();
                AttemptMovementRoll();
            }
        }

        private void UpdateSandyVisibleTraces()
        {
            if (_visibleTracesRevealRemaining > 0f)
            {
                _visibleTracesRevealRemaining -= Time.deltaTime;
            }

            if (RunManager.HasInstance
                && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N08_VisibleTraces, out float interval, out _))
            {
                _visibleTracesTimer += Time.deltaTime;
                if (_visibleTracesTimer >= interval)
                {
                    _visibleTracesTimer = 0f;
                    _visibleTracesRevealRemaining = 3.0f;
                    _statusCallout = "VISIBLE TRACES: Real Nightmare Sandy revealed on feed!";
                }
            }
        }

        #region Character-Specific GDD Mechanics (Orville, Erle, Sandy, Tyler)
        private void UpdateOrvilleCameraMechanics()
        {
            if (_orvilleNightmareCooldown > 0f)
            {
                _orvilleNightmareCooldown = Mathf.Max(0f, _orvilleNightmareCooldown - Time.deltaTime);
            }
            if (_orvilleNormalCamCooldown > 0f)
            {
                _orvilleNormalCamCooldown = Mathf.Max(0f, _orvilleNormalCamCooldown - Time.deltaTime);
            }

            bool isCurrentlyWatched = CameraMonitorSystem.HasInstance
                && CameraMonitorSystem.Instance.IsMonitorRaised
                && CameraMonitorSystem.Instance.CurrentCameraIndex == CurrentCameraRoomIndex;

            if (isCurrentlyWatched)
            {
                _orvilleUnattendedTimer = 0f;
                _orvilleRetreatedAt30s = false;

                if (!IsNightmare)
                {
                    // 4A+5A: Probabilistic camera reaction with 11s cooldown & Stage > 0 guard so watching CAM 03 slows Orville
                    // instead of pinning him at Stage 1 forever (preserving Harpoon opportunities!).
                    if (!_wasWatchedLastFrame && _currentStage > 0 && _orvilleNormalCamCooldown <= 0f)
                    {
                        int oldStage = _currentStage;
                        float earlyRetreat = 0.55f;
                        if (RunManager.HasInstance
                            && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N09_CameraShyness, out float n09Prob, out _))
                        {
                            earlyRetreat = Mathf.Clamp(n09Prob - 0.15f, 0.58f, 0.78f);
                        }

                        bool isLateStage = MaxStage > 1 && _currentStage >= (MaxStage / 2);
                        float retreatChance = isLateStage ? 0.25f : earlyRetreat;

                        if (UnityEngine.Random.value < retreatChance)
                        {
                            _currentStage = Mathf.Max(0, _currentStage - 1);
                            _orvilleNormalCamCooldown = OrvilleNormalCamRetreatCooldown;
                            _statusCallout = "Camera Response: Retreated (Brief Cooldown)";
                            AnimatronicVoicelinePlayer.PlayOrvilleIdleCall();
                            Debug.Log($"[Orville AI] Watched on CAM 03 (Normal): Retreated from Stage {oldStage + 1} to Stage {_currentStage + 1} ({OrvilleNormalCamRetreatCooldown:F0}s cooldown)");
                        }
                        else
                        {
                            int next = Mathf.Min(MaxStage - 1, _currentStage + 2);
                            _currentStage = next;
                            _statusCallout = "Camera Response: Surged Forward!";
                            AnimatronicVoicelinePlayer.PlayOrvilleApproach();
                            Debug.Log($"[Orville AI] Watched on CAM 03 (Normal): Surged +2 to Stage {_currentStage + 1}/{MaxStage}!");
                        }
                        GameEvents.TriggerAnimatronicStageChanged(AnimatronicId, oldStage, _currentStage);
                    }
                }
                else
                {
                    // GDD §4.3.4 Nightmare Reversal with 1.0s delay/cooldown so Nightmare Orville never spam-smashes on camera
                    if (_orvilleNightmareCooldown <= 0f)
                    {
                        _orvilleNightmareWatchTimer += Time.deltaTime;
                        if (_orvilleNightmareWatchTimer >= OrvilleNightmareWatchDelay)
                        {
                            _orvilleNightmareWatchTimer = 0f;
                            _orvilleNightmareCooldown = OrvilleNightmareWatchDelay;
                            _statusCallout = "NIGHTMARE REVERSAL: Watching CAM 03 Moved Him Forward!";
                            Debug.LogWarning("[Nightmare Orville] Watched on CAM 03 for 1.0s -> Nightmare Reversal moved Orville 1 stage forward!");
                            AdvanceStage();
                        }
                    }
                }
            }
            else
            {
                _orvilleNightmareWatchTimer = 0f;
            }

            _wasWatchedLastFrame = isCurrentlyWatched;

            // GDD §4.3.4 Nightmare Unattended Camera Timers + N10 Delayed Attack (+5%..+25% unattended threshold)
            if (_isNightmare && !isCurrentlyWatched)
            {
                _orvilleUnattendedTimer += Time.deltaTime;

                float attackThreshold = 60f;
                if (RunManager.HasInstance
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N10_DelayedAttack, out float n10Bonus, out _))
                {
                    attackThreshold *= (1f + n10Bonus);
                }

                if (_orvilleUnattendedTimer >= 30f && !_orvilleRetreatedAt30s)
                {
                    _orvilleRetreatedAt30s = true;
                    if (_currentStage > 0)
                    {
                        int old = _currentStage;
                        _currentStage = 0;
                        _statusCallout = "30s Unattended: Retreated to Stage 1";
                        GameEvents.TriggerAnimatronicStageChanged(AnimatronicId, old, _currentStage);
                    }
                }
                else if (_orvilleUnattendedTimer >= attackThreshold)
                {
                    _orvilleUnattendedTimer = 0f;
                    _orvilleRetreatedAt30s = false;
                    _statusCallout = "Unattended Threshold Reached: AUTOMATIC NIGHTMARE ATTACK!";
                    Debug.LogWarning($"[Nightmare Orville] Left unattended for {attackThreshold:F0}s -> Automatic Attack triggered!");
                    TryEnterDoorwayBlindspot(_currentStage);
                }
            }
        }

        private bool UpdateErleMechanics()
        {
            if (_erleGraceTimer > 0f)
            {
                _erleGraceTimer -= Time.deltaTime;
                if (_erleGraceTimer <= 0f)
                {
                    // Player did not reopen the left door within N12 False Authority grace window -> trigger Bad Cop!
                    TriggerErleBadCop();
                }
            }

            if (_erleScanCooldownTimer > 0f)
            {
                _erleScanCooldownTimer -= Time.deltaTime;
                return false;
            }

            if (IsNightmare)
            {
                // GDD §4.5.5 Nightmare Erle: Alternates between Good Cop and Bad Cop
                _erleModeSwitchTimer -= Time.deltaTime;
                if (_erleModeSwitchTimer <= 0f)
                {
                    _isBadCopMode = !_isBadCopMode;
                    _erleModeSwitchTimer = UnityEngine.Random.Range(14f, 22f);
                    _statusCallout = _isBadCopMode
                        ? "BAD COP: \"You're under arrest!\" (Fast)"
                        : "GOOD COP: \"Howdy, partner!\" (Slow)";
                    AnimatronicVoicelinePlayer.PlayErleNightmareCop(_isBadCopMode, highPriority: false);
                    Debug.Log($"[Nightmare Erle] Switched state -> {_statusCallout}");
                }
            }
            return true;
        }

        private void TriggerErleBadCop()
        {
            _isBadCopMode = true;
            _erleModeSwitchTimer = 25f;
            _statusCallout = "BROKEN AUTHORITY: Unnecessary Door Close -> BAD COP! (\"You're under arrest!\")";
            AnimatronicVoicelinePlayer.PlayErleNightmareCop(isBadCop: true, highPriority: false);
            Debug.LogWarning("[Nightmare Erle] Broken Authority triggered! Unnecessary Left Door close switched Erle to BAD COP!");
        }

        /// <summary>
        /// GDD §4.5.6 Broken Authority + N12 False Authority grace window / first-error forgiveness.
        /// </summary>
        private void HandleDoorClosed(int doorIndex)
        {
            if (_config == null || _config.cameraBehavior != CameraStallBehavior.ErleScannerAndGoodBadCop) return;
            if (!_isNightmare || doorIndex != TargetDoorIndex) return;

            bool isLegitimateThreat = _isAtDoorBlindspot || (_currentStage >= MaxStage - 1);
            if (!isLegitimateThreat && !_isBadCopMode)
            {
                // GDD N12 False Authority: grace window (0.5s..2.0s) or Tier V complete forgiveness on first error
                if (!_erleFalseAuthorityUsedThisNight
                    && RunManager.HasInstance
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N12_FalseAuthority, out float graceSec, out _))
                {
                    _erleFalseAuthorityUsedThisNight = true;
                    if (graceSec < 0f)
                    {
                        _statusCallout = "FALSE AUTHORITY V: First wrongful Left Door closure FORGIVEN!";
                        return;
                    }
                    _erleGraceTimer = graceSec;
                    _statusCallout = $"FALSE AUTHORITY: Reopen Left Door within {graceSec:F1}s!";
                    return;
                }

                TriggerErleBadCop();
            }
        }

        private void HandleDoorOpened(int doorIndex)
        {
            if (_erleGraceTimer > 0f && doorIndex == TargetDoorIndex)
            {
                _erleGraceTimer = 0f;
                _statusCallout = "FALSE AUTHORITY: Door reopened in time — Erle remains Good Cop!";
            }
        }
        #endregion

        private bool CheckCameraStall()
        {
            if (_config == null || !CameraMonitorSystem.HasInstance) return false;
            var monitor = CameraMonitorSystem.Instance;
            if (!monitor.IsMonitorRaised) return false;

            if (_config.cameraBehavior == CameraStallBehavior.StalledWhenWatchedOnCamera)
            {
                return monitor.CurrentCameraIndex == CurrentCameraRoomIndex;
            }

            return false;
        }

        private void ResetTickTimer()
        {
            float interval = _config != null ? _config.baseTickInterval : 4.8f;

            // GDD §4.5.5 Nightmare Erle: Good Cop is slower (1.25x), Bad Cop is faster (0.65x)
            if (_config != null && _config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop && _isNightmare)
            {
                interval *= _isBadCopMode ? 0.65f : 1.25f;
            }

            // GDD N05 Rusty Gears & S03 Permanent Servo Damage: reduce this animatronic's movement speed
            float slowReduction = 0f;
            if (RunManager.HasInstance
                && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N05_RustyGears, out float n05, out _, AnimatronicId))
            {
                slowReduction += n05;
            }
            if (MetaProgressionManager.HasInstance
                && ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S03_PermanentServoDamage, out float s03, out _, AnimatronicId))
            {
                slowReduction += s03;
            }
            if (slowReduction > 0f)
            {
                interval /= Mathf.Max(0.45f, 1f - slowReduction);
            }

            _tickTimer = Mathf.Max(1.0f, interval + UnityEngine.Random.Range(-0.35f, 0.35f));
        }

        private void AttemptMovementRoll()
        {
            int roll = UnityEngine.Random.Range(1, 21);
            if (roll > _effectiveAILevel) return;

            // GDD §4.5.3 Erle Identity Error: Malfunctioning Scanner probability check (6A+7A tuned: 12% / 3s freeze)
            if (_config != null && _config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop && !IsNightmare)
            {
                if (UnityEngine.Random.value < 0.12f)
                {
                    _erleScanCooldownTimer = 3.0f;
                    _statusCallout = "Identity Scan: 'Authorized Staff' (Brief Pause)";
                    Debug.Log("[Erle AI] Identity Scanner read 'Authorized Staff' -> 3s progression cooldown.");
                    return;
                }
                _statusCallout = "Identity Scan: 'INTRUDER DETECTED!'";
            }

            AdvanceStage();
        }

        /// <summary>
        /// Advances this animatronic 1 stage inside its dedicated room, or into the Office Doorway Blindspot at final stage.
        /// </summary>
        public void AdvanceStage()
        {
            if (_isAtDoorBlindspot || _isPassiveObserver || _preventAttacksRestOfNight) return;

            int oldStage = _currentStage;
            int nextStage = Mathf.Min(_currentStage + 1, MaxStage);

            // GDD §4.4.4 Nightmare Sandy: Shedding Decoys
            if (_config != null && _config.cameraBehavior == CameraStallBehavior.SandyNightmareDecoys && _isNightmare)
            {
                // 45% chance when advancing to leave a shed decoy shell at the previous stage!
                if (UnityEngine.Random.value < 0.45f)
                {
                    _hasActiveDecoyShell = true;
                    _decoyStageIndex = oldStage;
                    _statusCallout = "NIGHTMARE DECOY: Shed fake shell in room!";
                }
            }

            // GDD §4.2.2 & §4.2.5 Tyler voice taunts / sound buildup as he nears the Center Door
            if (_config != null && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare)
            {
                _statusCallout = TylerTaunts[Mathf.Clamp(nextStage, 0, TylerTaunts.Length - 1)];
            }

            // If reaching the final stage (Door Approach -> Iron Door Block OR Dark Intermediate Room Breach)
            if (nextStage >= MaxStage)
            {
                if (_isNightmare && _config != null && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare)
                {
                    _statusCallout = "NIGHTMARE TYLER APPROACHES — OBEY HIS TWO COMMANDS!";
                }
                TryEnterDoorwayBlindspot(oldStage);
                return;
            }

            _currentStage = nextStage;
            PlayFootstepCue();

            Debug.Log($"[Animatronic AI] {DisplayName} moved to Fixed Anchor Stage {_currentStage + 1}/{MaxStage} in CAM {CurrentCameraRoomIndex + 1:00} (AI={_effectiveAILevel}/20)");
            GameEvents.TriggerAnimatronicStageChanged(AnimatronicId, oldStage, _currentStage);
        }

        /// <summary>
        /// Debug/Testing helper: forces this animatronic +1 stage forward (even if dormant/passive on early nights).
        /// </summary>
        public void ForceAdvanceStageForDebug()
        {
            _isPassiveObserver = false;
            _preventAttacksRestOfNight = false;
            if (_effectiveAILevel <= 0)
            {
                _baseAILevel = Mathf.Max(_baseAILevel, 4);
                _effectiveAILevel = Mathf.Max(_effectiveAILevel, 4);
            }
            if (!_isAtDoorBlindspot)
            {
                AdvanceStage();
            }
        }

        /// <summary>
        /// Debug/Testing helper: immediately moves this animatronic into its office doorway blindspot (hallway),
        /// bypassing AI level, passive observer state, and AttackResolver fairness guards.
        /// </summary>
        public void ForceMoveToDoorBlindspotForDebug()
        {
            _isPassiveObserver = false;
            _preventAttacksRestOfNight = false;
            if (_effectiveAILevel <= 0)
            {
                _baseAILevel = Mathf.Max(_baseAILevel, 6);
                _effectiveAILevel = Mathf.Max(_effectiveAILevel, 6);
            }
            if (_isAtDoorBlindspot)
            {
                UpdateDoorway2DSprite();
                return;
            }
            TryEnterDoorwayBlindspot(_currentStage, bypassFairness: true);
        }

        private bool IsBossUnit()
        {
            if (string.Equals(AnimatronicId, "boss", StringComparison.OrdinalIgnoreCase)) return true;
            if (BossController.HasInstance && BossController.Instance.IsBossActive && _dynamicDoorOverride >= 0) return true;
            return false;
        }

        private BreachDefenseKind ResolveBreachDefenseKind()
        {
            if (IsBossUnit() || _config == null)
            {
                return BreachDefenseKind.BossDoorBlockOnly;
            }

            switch (_config.cameraBehavior)
            {
                case CameraStallBehavior.SandyNightmareDecoys:
                    return _isNightmare ? BreachDefenseKind.ThreeFlashlightPulses : BreachDefenseKind.MaskOnly;
                case CameraStallBehavior.OrvilleProbabilisticAndReversal:
                    return _isNightmare ? BreachDefenseKind.MaskNoLight : BreachDefenseKind.FlashlightHold;
                case CameraStallBehavior.ErleScannerAndGoodBadCop:
                    return _isNightmare ? BreachDefenseKind.ErleGoodBadCop : BreachDefenseKind.FlashlightIdentityScan;
                case CameraStallBehavior.TylerDestroysCameraInNightmare:
                    return _isNightmare ? BreachDefenseKind.TylerObedienceTwoCommands : BreachDefenseKind.TylerFlashThenMask;
                default:
                    return BreachDefenseKind.BossDoorBlockOnly;
            }
        }

        private void TryEnterDoorwayBlindspot(int oldStage, bool bypassFairness = false)
        {
            if (!AttackResolver.HasInstance) return;

            bool isBoss = IsBossUnit();
            BreachDefenseKind defenseKind = ResolveBreachDefenseKind();

            // Nightmare Tyler breaks CAM 02 permanently for the rest of the night upon his first hallway attack!
            if (!isBoss && IsNightmare && _config != null
                && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare
                && !_isCameraDestroyed)
            {
                _isCameraDestroyed = true;
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetDoorBreakClip(), 0.58f);
                Debug.LogWarning("[Nightmare Tyler] First hallway attack -> CAM 02 camera lens DESTROYED!");
            }

            // 30 Nov 2026 GDD (p. 6): Shared Door Approach Gate!
            // If the station's iron door is CLOSED (and functional) when a regular animatronic arrives,
            // it is immediately BLOCKED and retreats without entering the Dark Intermediate Room!
            if (!isBoss && !bypassFairness && DoorSystemManager.HasInstance && DoorSystemManager.Instance.IsDoorBlocking(TargetDoorIndex))
            {
                DoorSystemManager.Instance.TryBlockAnimatronic(TargetDoorIndex, AnimatronicId);
                AttackResolver.Instance.NotifyIronDoorBlockMessage(DisplayName, TargetDoorIndex);
                HandleRetreatAfterResolution(wasDoorBlock: true);
                return;
            }

            // Door was OPEN or BROKEN -> Enemy BREACHES into the Dark Intermediate Room!
            float attackWindow = _config != null
                ? (_isNightmare ? _config.nightmareAttackWindowSeconds : _config.attackWindowSeconds)
                : 15.0f;

            // Ensure generous enough attack windows for physical Hub-and-Station travel + multi-step counters
            if (defenseKind == BreachDefenseKind.TylerFlashThenMask)
            {
                attackWindow = Mathf.Max(attackWindow, 17.0f);
            }
            else if (defenseKind == BreachDefenseKind.TylerObedienceTwoCommands)
            {
                attackWindow = Mathf.Max(attackWindow, 16.0f);
                // 30 Nov GDD N14 Loud Hunter (Revised): Extends Nightmare Tyler's command obedience window (+1.0..+3.0s)
                if (RunManager.HasInstance
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N14_LoudHunter, out float n14BonusSec, out _))
                {
                    attackWindow += n14BonusSec;
                }
            }
            else if (defenseKind == BreachDefenseKind.ThreeFlashlightPulses)
            {
                attackWindow = Mathf.Max(attackWindow, 11.0f);
            }
            else if (!isBoss)
            {
                attackWindow = Mathf.Max(attackWindow, 12.0f);
            }

            if (RunManager.HasInstance && _config != null && !_isNightmare)
            {
                if (_config.cameraBehavior == CameraStallBehavior.SandyNightmareDecoys
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N07_LooseConnections, out float n07Win, out _))
                {
                    attackWindow = Mathf.Max(attackWindow, n07Win);
                }
                else if (_config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop
                    && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N11_SlowReflexes, out float n11Win, out _))
                {
                    attackWindow = Mathf.Max(attackWindow, n11Win);
                }
            }

            bool accepted = AttackResolver.Instance.RegisterDarkRoomBreach(
                AnimatronicId,
                DisplayName,
                TargetDoorIndex,
                attackWindow,
                defenseKind,
                _isNightmare,
                _isShattered,
                _isBadCopMode,
                HandleRetreatAfterResolution,
                bypassFairness
            );

            if (!accepted)
            {
                _currentStage = Mathf.Max(0, MaxStage - 1);
                return;
            }

            _currentStage = MaxStage;
            _isAtDoorBlindspot = true;
            PlayBlindspotWarningCue();
            UpdateDoorway2DSprite();

            Debug.LogWarning($"[Animatronic AI] ⚠ {DisplayName} ({(_isNightmare ? "NIGHTMARE" : (_isShattered ? "SHATTERED" : "Normal"))}) BREACHED Station {TargetDoorIndex + 1} Dark Room! Counter={defenseKind}, Countdown={attackWindow:F1}s");
            GameEvents.TriggerAnimatronicStageChanged(AnimatronicId, oldStage, _currentStage);
        }

        /// <summary>
        /// 30 Nov 2026 GDD (p. 6): Distinct retreat destinations for Iron-Door Block vs Post-Breach Defense Success!
        /// - Iron-Door Block: Normal -> Phase 1 (stage 0) without a roll; Shattered -> Phase 2 (stage 1) minimum.
        /// - Post-Breach Defense Success: Uniform random roll among the character's valid LATER phases (never immediately re-attacking).
        /// </summary>
        private void HandleRetreatAfterResolution(bool wasDoorBlock)
        {
            if (wasDoorBlock)
            {
                PlayDoorBangCue();

                if (DoorSystemManager.HasInstance && _config != null)
                {
                    var door = DoorSystemManager.Instance.GetDoor(TargetDoorIndex);
                    if (door != null && _config.extraDurabilityLossOnBlock > 0f)
                    {
                        door.ApplyDurabilityWear(_config.extraDurabilityLossOnBlock);
                    }
                }
            }

            int retreatStage;
            bool damagedForm = IsDamagedForm;
            if (wasDoorBlock || IsBossUnit())
            {
                // Door Block: Normal resets straight to Phase 1 (stage 0); Shattered & Nightmare reset to Phase 2 (stage 1) minimum.
                retreatStage = damagedForm ? Mathf.Min(1, MaxStage - 1) : 0;
            }
            else
            {
                // Post-Breach Defense Succeeded: Roll uniformly among later phases!
                // 4-phase Tyler/Sandy Normal -> Phases 2..4 (stages 1..3)
                // 5-phase Erle/Sandy Nightmare -> Phases 3..5 (stages 2..4)
                // 6-phase Orville -> Phases 4..6 (stages 3..5)
                int minLater = Mathf.Clamp(MaxStage - 3, 1, Mathf.Max(1, MaxStage - 1));
                if (damagedForm) minLater = Mathf.Max(1, minLater);
                retreatStage = UnityEngine.Random.Range(minLater, Mathf.Max(minLater + 1, MaxStage));
                retreatStage = Mathf.Clamp(retreatStage, 0, MaxStage - 1);
            }

            if (_config != null && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare)
            {
                // Play Tyler Defend voiceline (Normal or Nightmare pool) when repelled by door block or post-breach counter
                AnimatronicVoicelinePlayer.PlayTylerDefend(IsNightmare);
            }
            else if (_config != null && _config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop)
            {
                _erleScanCooldownTimer = 2.5f;
                if (IsNightmare)
                    AnimatronicVoicelinePlayer.PlayErleNightmareCop(_isBadCopMode, highPriority: false);
                else
                    AnimatronicVoicelinePlayer.PlayErleNormal(highPriority: false);
            }
            if (_config != null && _config.cameraBehavior == CameraStallBehavior.OrvilleProbabilisticAndReversal)
            {
                _orvilleNightmareWatchTimer = 0f;
                _orvilleNightmareCooldown = OrvilleNightmareWatchDelay;
            }

            ForceRetreatToStage(retreatStage);
        }

        /// <summary>
        /// Relocates the animatronic back into its dedicated room at the specified fixed anchor stage index.
        /// (Called upon door block or special weapon damage reaction: Form Change + Location Change).
        /// </summary>
        public void ForceRetreatToStage(int targetStage)
        {
            int oldStage = _currentStage;
            _isAtDoorBlindspot = false;
            _hasActiveDecoyShell = false;
            _currentStage = Mathf.Clamp(targetStage, 0, MaxStage - 1);
            StopSandyNightmareHissLoop();
            ResetTickTimer();
            UpdateDoorway2DSprite();

            Debug.Log($"[Animatronic AI] {DisplayName} relocated to Fixed Room Anchor Stage {_currentStage + 1}/{MaxStage} (Damage Level {_damageLevel}, Nightmare={_isNightmare}).");
            GameEvents.TriggerAnimatronicStageChanged(AnimatronicId, oldStage, _currentStage);
        }

        #region 100% 2D Doorway Blindspot Sprite
        private void UpdateDoorway2DSprite()
        {
            var artMgr = OfficeArtManager.Instance;
            if (artMgr == null) return;

            if (!_isAtDoorBlindspot)
            {
                artMgr.SetBlindspotAnimatronicSprite(TargetDoorIndex, null, isShattered: false);
                return;
            }

            // 6A+6B: Only true NIGHTMARE switches to Nightmare doorway sprites; SHATTERED keeps Normal sprite with heavy shading + cracks
            bool isShatteredOnly = _isShattered && !_isNightmare;
            Sprite doorwaySprite = _config != null ? _config.GetBlindspotSpriteForDamage(_isNightmare ? 1 : 0) : null;
            if (doorwaySprite == null)
            {
                Color theme = _config != null ? _config.themeColor : Color.red;
                doorwaySprite = Procedural2DSpriteFactory.GetOrCreateAnimatronic2DSprite(AnimatronicId, theme, _isNightmare ? 1 : 0, 1.0f);
            }

            artMgr.SetBlindspotAnimatronicSprite(TargetDoorIndex, doorwaySprite, isShatteredOnly);
        }
        #endregion

        #region Audio Cues
        private float GetAudioCueMultiplier()
        {
            float mult = AudioSettingsManager.SfxVolume;
            // N14 Loud Hunter now extends Nightmare Tyler's command obedience reaction window (+1.0..+3.0s)
            // and also gives a subtle +15% clarity boost to his audio cues.
            if (_isNightmare && _config != null && _config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare && RunManager.HasInstance)
            {
                if (ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N14_LoudHunter, out _, out _))
                {
                    mult *= 1.15f;
                }
            }
            return Mathf.Clamp(mult, 0f, 1.5f);
        }

        private void TickTylerAmbientVoiceline()
        {
            _tylerAmbientVoiceTimer -= Time.deltaTime;
            if (_tylerAmbientVoiceTimer > 0f) return;

            if (IsNightmare)
            {
                _tylerAmbientVoiceTimer = UnityEngine.Random.Range(16f, 28f);
                AnimatronicVoicelinePlayer.PlayTylerNightmareRandom();
            }
            else if (_currentStage == 0)
            {
                _tylerAmbientVoiceTimer = UnityEngine.Random.Range(20f, 34f);
                AnimatronicVoicelinePlayer.PlayTylerPhase(0);
            }
            else
            {
                _tylerAmbientVoiceTimer = UnityEngine.Random.Range(18f, 28f);
            }
        }

        private void PlayFootstepCue()
        {
            if (_config == null) return;

            if (IsNightmare && _config.cameraBehavior == CameraStallBehavior.SandyNightmareDecoys)
            {
                // Toned-down phase-scaled Nightmare Sandy slither/hiss cue (8A: atmospheric without ear fatigue)
                var phaseClip = ProceduralAudioFactory.GetSandyNightmarePhaseClip(_currentStage);
                float phaseVol = Mathf.Lerp(0.18f, 0.46f, Mathf.Clamp01(_currentStage / 4f));
                ProceduralAudioFactory.PlayOneShotSfx(phaseClip, phaseVol);
                return;
            }

            if (_config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare)
            {
                if (IsNightmare)
                    AnimatronicVoicelinePlayer.PlayTylerNightmareRandom();
                else
                    AnimatronicVoicelinePlayer.PlayTylerPhase(_currentStage);
            }
            else if (_config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop)
            {
                if (IsNightmare)
                    AnimatronicVoicelinePlayer.PlayErleNightmareCop(_isBadCopMode, highPriority: false);
                else
                    AnimatronicVoicelinePlayer.PlayErleNormal(highPriority: false);
            }
            else if (_config.cameraBehavior == CameraStallBehavior.OrvilleProbabilisticAndReversal)
            {
                AnimatronicVoicelinePlayer.PlayOrvilleApproach();
            }

            if (_audioSource != null && _config.footstepSound != null)
            {
                _audioSource.PlayOneShot(_config.footstepSound, 0.7f * GetAudioCueMultiplier());
            }
        }

        private void PlayBlindspotWarningCue()
        {
            if (_config == null) return;

            if (IsNightmare && _config.cameraBehavior == CameraStallBehavior.SandyNightmareDecoys)
            {
                // Toned-down final-phase arrival cue + directional hiss loop
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetSandyNightmarePhaseClip(4), 0.55f);
                UpdateSandyNightmareDoorHissLoop();
                return;
            }

            // Hallway breach voicelines / warnings:
            // - Normal/Shattered Tyler -> TylerAttack1..3 pool (Nightmare Tyler plays its exact Gimmick Order in AttackResolver)
            // - Normal/Shattered Erle  -> Erle1..5 pool (Nightmare Erle plays Good/Bad Cop in AttackResolver)
            // - Orville (Normal/Shattered/Nightmare) -> Orville_03_Siren_Warning.mp3
            if (_config.cameraBehavior == CameraStallBehavior.TylerDestroysCameraInNightmare && !IsNightmare)
            {
                AnimatronicVoicelinePlayer.PlayTylerAttack();
            }
            else if (_config.cameraBehavior == CameraStallBehavior.ErleScannerAndGoodBadCop && !IsNightmare)
            {
                AnimatronicVoicelinePlayer.PlayErleNormal(highPriority: true);
            }
            else if (_config.cameraBehavior == CameraStallBehavior.OrvilleProbabilisticAndReversal)
            {
                AnimatronicVoicelinePlayer.PlayOrvilleSirenWarning();
            }

            if (_audioSource != null && _config.blindspotWarningSound != null)
            {
                _audioSource.PlayOneShot(_config.blindspotWarningSound, 0.9f * GetAudioCueMultiplier());
            }
        }

        private void UpdateSandyNightmareDoorHissLoop()
        {
            bool jumpscare = JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying;
            // In 30 Nov GDD, once Nightmare Sandy breaches into the Dark Intermediate Room, she hisses continuously until repelled by 3 flashlight pulses (or jumpscare)
            bool shouldHiss = _isNightmare
                && _isAtDoorBlindspot
                && !jumpscare;

            if (!shouldHiss)
            {
                StopSandyNightmareHissLoop();
                return;
            }

            if (_sandyHissLoopSource == null)
            {
                _sandyHissLoopSource = gameObject.AddComponent<AudioSource>();
                _sandyHissLoopSource.playOnAwake = false;
                _sandyHissLoopSource.loop = true;
                _sandyHissLoopSource.spatialBlend = 0f;
            }

            if (_sandyHissLoopSource.clip == null)
            {
                _sandyHissLoopSource.clip = ProceduralAudioFactory.GetSandyNightmareDoorHissLoop();
            }

            // Directional volume attenuation (8A): louder inside Rear Dark Room, softer facing Rear, subtle distant hiss elsewhere
            float dirFactor = 0.14f;
            if (PlayerViewController.HasInstance)
            {
                var pvc = PlayerViewController.Instance;
                if (pvc.IsAtStation(TargetDoorIndex))
                    dirFactor = 0.42f;
                else if ((int)pvc.CurrentDirection == TargetDoorIndex && pvc.IsAtCentralOffice)
                    dirFactor = 0.26f;
            }

            float targetVol = Mathf.Clamp01(dirFactor * AudioSettingsManager.SfxVolume);
            _sandyHissLoopSource.volume = Mathf.MoveTowards(_sandyHissLoopSource.volume, targetVol, Time.unscaledDeltaTime * 1.6f);
            if (!_sandyHissLoopSource.isPlaying)
            {
                _sandyHissLoopSource.volume = targetVol;
                _sandyHissLoopSource.Play();
            }
        }

        private void StopSandyNightmareHissLoop()
        {
            if (_sandyHissLoopSource != null && _sandyHissLoopSource.isPlaying)
            {
                _sandyHissLoopSource.Stop();
            }
        }

        private void PlayDoorBangCue()
        {
            if (_audioSource != null && _config != null && _config.doorBlockedBangSound != null)
            {
                _audioSource.PlayOneShot(_config.doorBlockedBangSound, 1.0f * GetAudioCueMultiplier());
            }
        }
        #endregion
    }
}
