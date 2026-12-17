using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Config;

namespace Tylerland.Office
{
    /// <summary>
    /// 30 Nov 2026 GDD Defense Matrix: Post-breach counter required when an animatronic enters
    /// the Dark Intermediate Room past an open or broken iron door.
    /// </summary>
    public enum BreachDefenseKind
    {
        BossDoorBlockOnly,        // Night 6 Vessel / Night 7 True Vessel (door block + weapons/QTEs)
        MaskOnly,                 // Sandy Normal & Shattered (Central Desk Mask)
        ThreeFlashlightPulses,    // Sandy Nightmare (3 separate OFF->ON flashlight pulses at Rear Station)
        FlashlightHold,           // Orville Normal & Shattered (Continuous Flashlight at Right Station)
        MaskNoLight,              // Orville Nightmare (Central Desk Mask; Flashlight at Right triggers IMMEDIATE attack!)
        FlashlightIdentityScan,   // Erle Normal & Shattered (Continuous Flashlight Identity Scan; Mask triggers IMMEDIATE attack!)
        ErleGoodBadCop,           // Erle Nightmare (Good Cop = Identity Scan / Mask kills; Bad Cop = Mask / Flashlight kills!)
        TylerFlashThenMask,       // Tyler Normal & Shattered (1. Continuous 5s Flashlight at Center -> 2. Central Desk Mask)
        TylerObedienceTwoCommands // Tyler Nightmare (2 random spoken commands: Look at me! / Hide your face! / Don't move!)
    }

    public enum TylerObedienceCommand
    {
        LookAtMe,      // Illuminate Tyler at Center Station with Flashlight
        HideYourFace,  // Return to Central Desk and wear Mask
        DontMove       // Remain completely still (no movement, turning, door, camera, flashlight, or mask)
    }

    /// <summary>
    /// Pending attack / dark-room breach state tracked by the AttackResolver.
    /// </summary>
    public class ActiveThreat
    {
        public string animatronicId;
        public string displayName;
        public int doorIndex;
        public float attackWindowDuration;
        public float remainingWindow;
        public float elapsedAtDoor;
        public Action<bool> onRetreatCallback; // bool wasDoorBlock (true = iron door block, false = post-breach defense)
        public bool isResolved = false;

        // 30 Nov GDD Post-Breach Defense State
        public BreachDefenseKind defenseKind = BreachDefenseKind.BossDoorBlockOnly;
        public bool isNightmare = false;
        public bool isShattered = false;
        public bool isErleBadCop = false;

        public float defenseProgress = 0f;
        public int flashPulsesCompleted = 0;
        public bool tylerLightStepDone = false;
        public float scanBeepTimer = 0f;

        // Nightmare Tyler Obedience Two-Command Sequence
        public TylerObedienceCommand[] tylerCommands;
        public int tylerCommandIndex = 0;
        public float commandGraceTimer = 0f;
        public float stillBaselineActionTime = 0f;

        public string activeSpokenCue = "";

        public ActiveThreat(string id, string name, int door, float window, BreachDefenseKind kind, bool nightmare, bool shattered, bool erleBadCop, Action<bool> onRetreat)
        {
            animatronicId = id;
            displayName = string.IsNullOrEmpty(name) ? id : name;
            doorIndex = door;
            attackWindowDuration = window;
            remainingWindow = window;
            elapsedAtDoor = 0f;
            defenseKind = kind;
            isNightmare = nightmare;
            isShattered = shattered;
            isErleBadCop = erleBadCop;
            onRetreatCallback = onRetreat;
        }
    }

    /// <summary>
    /// 30 Nov 2026 GDD Attack & Dark-Room Post-Breach Arbiter.
    /// Handles:
    /// - Boss door-block windows (Night 6 Vessel / Night 7 True Vessel)
    /// - Ordinary-night Dark Intermediate Room breaches with all 8 character/form defense counters
    /// - Electric Baton emergency QTE on lethal attack failure
    /// </summary>
    public class AttackResolver : Singleton<AttackResolver>
    {
        protected override bool PersistAcrossScenes => false;

        [Header("Default Timings")]
        [SerializeField] private float _defaultAttackWindow = 12.0f;
        [SerializeField] private float _warningCueLead = 0.5f;
        [SerializeField] private float _retreatDelayAfterBlock = 0.5f;

        [Header("Post-Breach Counter Durations (30 Nov GDD)")]
        [SerializeField] private float _maskDefenseHoldSeconds = 2.3f;
        [SerializeField] private float _orvilleFlashHoldSeconds = 2.1f;
        [SerializeField] private float _erleIdentityScanSeconds = 2.8f;
        [SerializeField] private float _tylerNormalFlashSeconds = 5.0f;
        [SerializeField] private float _tylerNormalMaskSeconds = 2.0f;
        [SerializeField] private float _tylerCommandLookSeconds = 1.3f;
        [SerializeField] private float _tylerCommandHideSeconds = 1.5f;
        [SerializeField] private float _tylerCommandStillSeconds = 2.1f;

        [Header("Fairness Guards")]
        [SerializeField] private int _simultaneousThreatCap = 3;
        [SerializeField] private float _fairnessMinGap = 1.0f;

        private static readonly string[] DoorNames = { "LEFT STATION", "CENTER STATION", "RIGHT STATION", "REAR STATION" };

        private readonly List<ActiveThreat> _activeThreats = new List<ActiveThreat>();
        private float _lastAttackReadyTimestamp = -10f;
        private string _lastBlockStatusMessage = "";
        private float _blockStatusTimer = 0f;

        public int ActiveThreatCount => _activeThreats.Count;
        public float WarningCueLead => _warningCueLead;
        public string LastBlockStatusMessage => _blockStatusTimer > 0f ? _lastBlockStatusMessage : "";

        private void Start()
        {
            GameEvents.OnNightCompleted += HandleNightCompleted;
            GameEvents.OnRunReset += ClearAllThreats;
            PlayerViewController.OnFlashlightActivated += HandleFlashlightPulse;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightCompleted -= HandleNightCompleted;
            GameEvents.OnRunReset -= ClearAllThreats;
            PlayerViewController.OnFlashlightActivated -= HandleFlashlightPulse;
        }

        private void EnsureFlashlightEventBound()
        {
            // Static event subscription is bound once in Start() and unbound in OnDestroy().
        }

        private void HandleNightCompleted(int night)
        {
            ClearAllThreats();
        }

        public void ClearAllThreats()
        {
            StopAllCoroutines();
            _activeThreats.Clear();
            _blockStatusTimer = 0f;
            _lastBlockStatusMessage = "";
        }

        public void NotifyIronDoorBlockMessage(string animatronicName, int doorIndex)
        {
            string dName = DoorNames[Mathf.Clamp(doorIndex, 0, 3)];
            _lastBlockStatusMessage = $"✔ IRON DOOR BLOCKED {animatronicName.ToUpper()} AT {dName}!";
            _blockStatusTimer = 3.2f;
        }

        /// <summary>
        /// Returns an active spoken/audio prompt from Nightmare Tyler (Obedience Commands) or Nightmare Erle (Good/Bad Cop)
        /// for display in the Office HUD.
        /// </summary>
        public string GetActiveSpokenCue(out float progress01, out string hintLine)
        {
            progress01 = 0f;
            hintLine = "";

            for (int i = 0; i < _activeThreats.Count; i++)
            {
                var t = _activeThreats[i];
                if (t.isResolved) continue;

                if (t.defenseKind == BreachDefenseKind.TylerObedienceTwoCommands)
                {
                    var cmd = t.tylerCommands[Mathf.Clamp(t.tylerCommandIndex, 0, 1)];
                    float target = GetTylerCommandDuration(cmd);
                    progress01 = target > 0f ? Mathf.Clamp01(t.defenseProgress / target) : 0f;
                    hintLine = $"Command {t.tylerCommandIndex + 1}/2  ({t.remainingWindow:F1}s left)";
                    return t.activeSpokenCue;
                }

                if (t.defenseKind == BreachDefenseKind.ErleGoodBadCop && !string.IsNullOrEmpty(t.activeSpokenCue))
                {
                    float target = t.isErleBadCop ? _maskDefenseHoldSeconds : _erleIdentityScanSeconds;
                    progress01 = target > 0f ? Mathf.Clamp01(t.defenseProgress / target) : 0f;
                    hintLine = $"Erle in Left Dark Room ({t.remainingWindow:F1}s left)";
                    return t.activeSpokenCue;
                }
            }

            return "";
        }

        /// <summary>
        /// Returns contextual defense progress when the player is actively executing a Flashlight counter at a station
        /// (e.g. Tyler 5s light step, Erle Identity Scan, Sandy Nightmare pulses, Orville flashlight hold).
        /// NOTE: Per 30 Nov GDD (p. 8), Mask defense completion uses an AUDIO cue rather than a text banner.
        /// </summary>
        public bool TryGetStationFlashlightProgress(int doorIndex, out string label, out float progress01)
        {
            label = "";
            progress01 = 0f;

            var t = GetActiveThreatAtDoor(doorIndex);
            if (t == null || t.isResolved) return false;

            switch (t.defenseKind)
            {
                case BreachDefenseKind.ThreeFlashlightPulses:
                    label = $"FLASHLIGHT PULSES: {t.flashPulsesCompleted}/3 (Toggle [F] OFF & ON)";
                    progress01 = t.flashPulsesCompleted / 3f;
                    return true;
                case BreachDefenseKind.FlashlightHold:
                    if (t.defenseProgress > 0.01f)
                    {
                        label = "ILLUMINATING ORVILLE...";
                        progress01 = Mathf.Clamp01(t.defenseProgress / _orvilleFlashHoldSeconds);
                        return true;
                    }
                    break;
                case BreachDefenseKind.FlashlightIdentityScan:
                    if (t.defenseProgress > 0.01f)
                    {
                        label = "ERLE IDENTITY SCAN...";
                        progress01 = Mathf.Clamp01(t.defenseProgress / _erleIdentityScanSeconds);
                        return true;
                    }
                    break;
                case BreachDefenseKind.ErleGoodBadCop:
                    if (!t.isErleBadCop && t.defenseProgress > 0.01f)
                    {
                        label = "GOOD COP IDENTITY SCAN...";
                        progress01 = Mathf.Clamp01(t.defenseProgress / _erleIdentityScanSeconds);
                        return true;
                    }
                    break;
                case BreachDefenseKind.TylerFlashThenMask:
                    if (!t.tylerLightStepDone && t.defenseProgress > 0.01f)
                    {
                        label = $"TYLER LIGHT HOLD: {t.defenseProgress:F1}s / {_tylerNormalFlashSeconds:F1}s";
                        progress01 = Mathf.Clamp01(t.defenseProgress / _tylerNormalFlashSeconds);
                        return true;
                    }
                    else if (t.tylerLightStepDone)
                    {
                        label = "LIGHT STEP COMPLETE — RETURN TO DESK & WEAR MASK [X]!";
                        progress01 = 1f;
                        return true;
                    }
                    break;
            }
            return false;
        }

        private void Update()
        {
            if (_blockStatusTimer > 0f)
            {
                _blockStatusTimer -= Time.deltaTime;
            }

            if (!GameStateRules.IsGameplayActive(GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive))
                return;
            if (Time.timeScale <= 0f)
                return;
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive)
                return;

            EnsureFlashlightEventBound();
            ProcessActiveThreats();
        }

        private void HandleFlashlightPulse(int doorIndex)
        {
            if (!GameStateRules.IsGameplayActive(GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive))
                return;

            for (int i = _activeThreats.Count - 1; i >= 0; i--)
            {
                var threat = _activeThreats[i];
                if (threat.isResolved || threat.doorIndex != doorIndex) continue;

                // Nightmare Sandy: 3 separate OFF->ON flashlight pulses at Rear Station!
                if (threat.defenseKind == BreachDefenseKind.ThreeFlashlightPulses)
                {
                    threat.flashPulsesCompleted++;
                    Debug.Log($"[AttackResolver] Nightmare Sandy flashlight pulse {threat.flashPulsesCompleted}/3 at Rear Station!");

                    if (threat.flashPulsesCompleted >= 3)
                    {
                        CompletePostBreachDefense(i, threat, playAudioCueOnly: false, customMsg: "✔ NIGHTMARE SANDY REPELLED (3 Flashlight Pulses)!");
                    }
                    else
                    {
                        ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetCommandStepChimeClip(), 0.85f);
                    }
                }
            }
        }

        private void ProcessActiveThreats()
        {
            var view = PlayerViewController.HasInstance ? PlayerViewController.Instance : null;
            bool isMasked = view != null && view.IsMaskEquipped;
            bool isFlashOn = view != null && view.IsFlashlightOn;
            int flashDoor = view != null ? view.FlashlightDoorIndex : -1;

            for (int i = _activeThreats.Count - 1; i >= 0; i--)
            {
                var threat = _activeThreats[i];
                if (threat.isResolved) continue;

                threat.elapsedAtDoor += Time.deltaTime;

                // 0. BOSSES (Night 6 Vessel / Night 7 True Vessel): Keep classic door-block rules per GDD p. 26
                if (threat.defenseKind == BreachDefenseKind.BossDoorBlockOnly)
                {
                    bool doorBlocking = DoorSystemManager.HasInstance && DoorSystemManager.Instance.IsDoorBlocking(threat.doorIndex);
                    if (doorBlocking)
                    {
                        threat.isResolved = true;
                        DoorSystemManager.Instance.TryBlockAnimatronic(threat.doorIndex, threat.animatronicId);
                        NotifyIronDoorBlockMessage(threat.displayName, threat.doorIndex);
                        StartCoroutine(ExecuteRetreatRoutine(threat, wasDoorBlock: true));
                        _activeThreats.RemoveAt(i);
                        continue;
                    }

                    threat.remainingWindow -= Time.deltaTime;
                    if (threat.remainingWindow <= 0f)
                    {
                        _activeThreats.RemoveAt(i);
                        ResolveUnblockedAttack(threat);
                        return;
                    }
                    continue;
                }

                // 1. ORDINARY ANIMATRONICS IN DARK INTERMEDIATE ROOM (30 Nov GDD Defense Matrix)
                bool shiningAtThisThreat = isFlashOn && flashDoor == threat.doorIndex;

                switch (threat.defenseKind)
                {
                    case BreachDefenseKind.MaskOnly:
                        // 2B: Sandy Normal & Shattered — must be at Central Desk, FACING Rear (Sandy), and wearing Mask until audio cue.
                        bool facingSandy = view != null && (int)view.CurrentDirection == threat.doorIndex;
                        if (isMasked && facingSandy)
                        {
                            threat.defenseProgress += Time.deltaTime;
                            if (threat.defenseProgress >= _maskDefenseHoldSeconds)
                            {
                                CompletePostBreachDefense(i, threat, playAudioCueOnly: true);
                                continue;
                            }
                        }
                        else
                        {
                            threat.defenseProgress = 0f;
                        }
                        break;

                    case BreachDefenseKind.ThreeFlashlightPulses:
                        // Sandy Nightmare: Handled on discrete OFF->ON pulses in HandleFlashlightPulse.
                        // Mask does nothing; continuous light alone does not increment pulses.
                        break;

                    case BreachDefenseKind.FlashlightHold:
                        // Orville Normal & Shattered: Continuous Flashlight at Right Station.
                        if (shiningAtThisThreat)
                        {
                            threat.defenseProgress += Time.deltaTime;
                            if (threat.defenseProgress >= _orvilleFlashHoldSeconds)
                            {
                                CompletePostBreachDefense(i, threat, playAudioCueOnly: false, customMsg: "✔ ORVILLE REPELLED BY FLASHLIGHT!");
                                continue;
                            }
                        }
                        else
                        {
                            threat.defenseProgress = Mathf.Max(0f, threat.defenseProgress - Time.deltaTime * 1.5f);
                        }
                        break;

                    case BreachDefenseKind.MaskNoLight:
                        // Orville Nightmare: Shining flashlight on him IMMEDIATELY triggers attack!
                        if (shiningAtThisThreat)
                        {
                            Debug.LogWarning("[AttackResolver] Player shone flashlight on NIGHTMARE ORVILLE -> IMMEDIATE ATTACK!");
                            _activeThreats.RemoveAt(i);
                            ResolveUnblockedAttack(threat);
                            return;
                        }
                        if (isMasked)
                        {
                            threat.defenseProgress += Time.deltaTime;
                            if (threat.defenseProgress >= _maskDefenseHoldSeconds)
                            {
                                CompletePostBreachDefense(i, threat, playAudioCueOnly: true);
                                continue;
                            }
                        }
                        else
                        {
                            threat.defenseProgress = 0f;
                        }
                        break;

                    case BreachDefenseKind.FlashlightIdentityScan:
                        // Erle Normal & Shattered: Mask conceals identity -> IMMEDIATE ATTACK!
                        if (isMasked)
                        {
                            Debug.LogWarning("[AttackResolver] Player wore Mask against ERLE -> Identity Concealed -> IMMEDIATE ATTACK!");
                            _activeThreats.RemoveAt(i);
                            ResolveUnblockedAttack(threat);
                            return;
                        }
                        if (shiningAtThisThreat)
                        {
                            threat.defenseProgress += Time.deltaTime;
                            threat.scanBeepTimer -= Time.deltaTime;
                            if (threat.scanBeepTimer <= 0f)
                            {
                                threat.scanBeepTimer = 0.8f;
                                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetIdentityScanBeepClip(), 0.72f);
                            }
                            if (threat.defenseProgress >= _erleIdentityScanSeconds)
                            {
                                CompletePostBreachDefense(i, threat, playAudioCueOnly: false, customMsg: "✔ ERLE IDENTITY VERIFIED — AUTHORIZED STAFF!");
                                continue;
                            }
                        }
                        else
                        {
                            threat.defenseProgress = Mathf.Max(0f, threat.defenseProgress - Time.deltaTime * 1.2f);
                        }
                        break;

                    case BreachDefenseKind.ErleGoodBadCop:
                        if (!threat.isErleBadCop)
                        {
                            // GOOD COP: Flashlight Identity Scan (Mask triggers IMMEDIATE ATTACK!)
                            if (isMasked)
                            {
                                Debug.LogWarning("[AttackResolver] Player wore Mask against NIGHTMARE ERLE (GOOD COP) -> IMMEDIATE ATTACK!");
                                _activeThreats.RemoveAt(i);
                                ResolveUnblockedAttack(threat);
                                return;
                            }
                            if (shiningAtThisThreat)
                            {
                                threat.defenseProgress += Time.deltaTime;
                                threat.scanBeepTimer -= Time.deltaTime;
                                if (threat.scanBeepTimer <= 0f)
                                {
                                    threat.scanBeepTimer = 0.8f;
                                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetIdentityScanBeepClip(), 0.75f);
                                }
                                if (threat.defenseProgress >= _erleIdentityScanSeconds)
                                {
                                    CompletePostBreachDefense(i, threat, playAudioCueOnly: false, customMsg: "✔ GOOD COP ERLE SCAN PASSED!");
                                    continue;
                                }
                            }
                            else
                            {
                                threat.defenseProgress = Mathf.Max(0f, threat.defenseProgress - Time.deltaTime * 1.2f);
                            }
                        }
                        else
                        {
                            // BAD COP: Mask at Central Desk (Flashlight triggers IMMEDIATE ATTACK!)
                            if (shiningAtThisThreat)
                            {
                                Debug.LogWarning("[AttackResolver] Player shone Flashlight on NIGHTMARE ERLE (BAD COP) -> IMMEDIATE ATTACK!");
                                _activeThreats.RemoveAt(i);
                                ResolveUnblockedAttack(threat);
                                return;
                            }
                            if (isMasked)
                            {
                                threat.defenseProgress += Time.deltaTime;
                                if (threat.defenseProgress >= _maskDefenseHoldSeconds)
                                {
                                    CompletePostBreachDefense(i, threat, playAudioCueOnly: true);
                                    continue;
                                }
                            }
                            else
                            {
                                threat.defenseProgress = 0f;
                            }
                        }
                        break;

                    case BreachDefenseKind.TylerFlashThenMask:
                        // Tyler Normal & Shattered: Exact 2-step combo:
                        // 1. Illuminate continuously with Flashlight at Center Station for 5.0 seconds
                        // 2. Return to Central Desk & equip Mask until audio cue
                        if (!threat.tylerLightStepDone)
                        {
                            if (shiningAtThisThreat)
                            {
                                threat.defenseProgress += Time.deltaTime;
                                if (threat.defenseProgress >= _tylerNormalFlashSeconds)
                                {
                                    threat.tylerLightStepDone = true;
                                    threat.defenseProgress = 0f;
                                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetCommandStepChimeClip(), 0.90f);
                                    _lastBlockStatusMessage = "⚡ TYLER STEP 1/2 COMPLETE — RETURN TO DESK & WEAR MASK [X]!";
                                    _blockStatusTimer = 3.0f;
                                }
                            }
                            else
                            {
                                // Must be continuous 5 seconds
                                threat.defenseProgress = 0f;
                            }
                        }
                        else
                        {
                            if (isMasked)
                            {
                                threat.defenseProgress += Time.deltaTime;
                                if (threat.defenseProgress >= _tylerNormalMaskSeconds)
                                {
                                    CompletePostBreachDefense(i, threat, playAudioCueOnly: true);
                                    continue;
                                }
                            }
                            else
                            {
                                threat.defenseProgress = 0f;
                            }
                        }
                        break;

                    case BreachDefenseKind.TylerObedienceTwoCommands:
                        if (ProcessNightmareTylerCommand(i, threat, view, isMasked, shiningAtThisThreat))
                        {
                            // Threat either completed or killed player
                            if (_activeThreats.Count == 0) return;
                            continue;
                        }
                        break;
                }

                // 2. Independent dark-room attack countdown continues regardless of whether player checks the room!
                threat.remainingWindow -= Time.deltaTime;
                if (threat.remainingWindow <= 0f)
                {
                    _activeThreats.RemoveAt(i);
                    ResolveUnblockedAttack(threat);
                    return;
                }
            }
        }

        /// <summary>
        /// 30 Nov GDD (p. 25): Nightmare Tyler's Two-Command Obedience Sequence.
        /// Returns true if the threat was resolved (completed or triggered immediate kill).
        /// </summary>
        private bool ProcessNightmareTylerCommand(int listIndex, ActiveThreat threat, PlayerViewController view, bool isMasked, bool shiningAtTyler)
        {
            if (threat.tylerCommands == null || threat.tylerCommands.Length < 2)
            {
                RollTylerObedienceCommands(threat);
            }

            var cmd = threat.tylerCommands[Mathf.Clamp(threat.tylerCommandIndex, 0, 1)];
            bool inGrace = threat.commandGraceTimer > 0f;
            if (inGrace)
            {
                threat.commandGraceTimer -= Time.deltaTime;
                if (threat.commandGraceTimer <= 0f && cmd == TylerObedienceCommand.DontMove && view != null)
                {
                    threat.stillBaselineActionTime = view.LastPlayerActionTime;
                }
            }

            switch (cmd)
            {
                case TylerObedienceCommand.LookAtMe:
                    if (!inGrace && isMasked)
                    {
                        Debug.LogWarning("[Nightmare Tyler] Disobeyed 'LOOK AT ME!' (Equipped Mask) -> IMMEDIATE ATTACK!");
                        _activeThreats.RemoveAt(listIndex);
                        ResolveUnblockedAttack(threat);
                        return true;
                    }
                    if (shiningAtTyler)
                    {
                        threat.defenseProgress += Time.deltaTime;
                        if (threat.defenseProgress >= _tylerCommandLookSeconds)
                        {
                            return AdvanceOrFinishTylerCommand(listIndex, threat, view);
                        }
                    }
                    else
                    {
                        threat.defenseProgress = 0f;
                    }
                    break;

                case TylerObedienceCommand.HideYourFace:
                    if (!inGrace && shiningAtTyler)
                    {
                        Debug.LogWarning("[Nightmare Tyler] Disobeyed 'HIDE YOUR FACE!' (Shone Flashlight) -> IMMEDIATE ATTACK!");
                        _activeThreats.RemoveAt(listIndex);
                        ResolveUnblockedAttack(threat);
                        return true;
                    }
                    if (isMasked)
                    {
                        threat.defenseProgress += Time.deltaTime;
                        if (threat.defenseProgress >= _tylerCommandHideSeconds)
                        {
                            return AdvanceOrFinishTylerCommand(listIndex, threat, view);
                        }
                    }
                    else
                    {
                        threat.defenseProgress = 0f;
                    }
                    break;

                case TylerObedienceCommand.DontMove:
                    if (!inGrace)
                    {
                        bool playerMoved = view != null && (view.LastPlayerActionTime > threat.stillBaselineActionTime + 0.01f || view.IsTurning || view.IsMovingStation);
                        if (playerMoved)
                        {
                            Debug.LogWarning("[Nightmare Tyler] Disobeyed 'DON'T MOVE!' (Player acted/moved) -> IMMEDIATE ATTACK!");
                            _activeThreats.RemoveAt(listIndex);
                            ResolveUnblockedAttack(threat);
                            return true;
                        }

                        threat.defenseProgress += Time.deltaTime;
                        if (threat.defenseProgress >= _tylerCommandStillSeconds)
                        {
                            return AdvanceOrFinishTylerCommand(listIndex, threat, view);
                        }
                    }
                    break;
            }

            return false;
        }

        private bool AdvanceOrFinishTylerCommand(int listIndex, ActiveThreat threat, PlayerViewController view)
        {
            if (threat.tylerCommandIndex == 0)
            {
                threat.tylerCommandIndex = 1;
                threat.defenseProgress = 0f;
                threat.commandGraceTimer = 0.85f;
                threat.stillBaselineActionTime = view != null ? view.LastPlayerActionTime : Time.time;
                threat.activeSpokenCue = FormatTylerCommandCue(threat.tylerCommands[1], 2);
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetCommandStepChimeClip(), 0.72f);
                AnimatronicVoicelinePlayer.PlayTylerNightmareGimmick(threat.tylerCommands[1]);
                Debug.Log($"[Nightmare Tyler] Command 1/2 obeyed! Next command -> {threat.activeSpokenCue}");
                return false;
            }

            CompletePostBreachDefense(listIndex, threat, playAudioCueOnly: false, customMsg: "✔ OBEYED NIGHTMARE TYLER — HE RETREATS!");
            return true;
        }

        private bool TrySlamBreakClosedDoorOnRetreat(int doorIndex, string displayName)
        {
            if (!DoorSystemManager.HasInstance) return false;
            var door = DoorSystemManager.Instance.GetDoor(doorIndex);
            if (door != null && door.ForceSlamBreakFromInside(displayName))
            {
                return true;
            }
            return false;
        }

        private void CompletePostBreachDefense(int listIndex, ActiveThreat threat, bool playAudioCueOnly, string customMsg = "")
        {
            threat.isResolved = true;
            _activeThreats.RemoveAt(listIndex);

            // Adjusted 1C: If the player shut the iron door while this animatronic was already inside the Dark Room,
            // completing the defense makes the retreating animatronic slam straight through the closed door and break it immediately!
            bool slammedDoor = TrySlamBreakClosedDoorOnRetreat(threat.doorIndex, threat.displayName);

            // 30 Nov GDD (p. 8): Always play unmistakable Defense Success audio cue!
            // For Mask completions, rely on audio cue rather than a text banner.
            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetDefenseSuccessCueClip(), 0.92f);

            if (slammedDoor)
            {
                if (!playAudioCueOnly)
                {
                    _lastBlockStatusMessage = $"💥 {threat.displayName.ToUpper()} SLAMMED THROUGH THE CLOSED DOOR — DOOR BROKEN!";
                    _blockStatusTimer = 3.8f;
                }
            }
            else if (!playAudioCueOnly && !string.IsNullOrEmpty(customMsg))
            {
                _lastBlockStatusMessage = customMsg;
                _blockStatusTimer = 3.2f;
            }

            StartCoroutine(ExecuteRetreatRoutine(threat, wasDoorBlock: false));
        }

        private float GetTylerCommandDuration(TylerObedienceCommand cmd)
        {
            switch (cmd)
            {
                case TylerObedienceCommand.LookAtMe: return _tylerCommandLookSeconds;
                case TylerObedienceCommand.HideYourFace: return _tylerCommandHideSeconds;
                default: return _tylerCommandStillSeconds;
            }
        }

        private void RollTylerObedienceCommands(ActiveThreat threat)
        {
            TylerObedienceCommand[] pool =
            {
                TylerObedienceCommand.LookAtMe,
                TylerObedienceCommand.HideYourFace,
                TylerObedienceCommand.DontMove
            };

            int first = UnityEngine.Random.Range(0, pool.Length);
            int second = (first + UnityEngine.Random.Range(1, pool.Length)) % pool.Length;

            threat.tylerCommands = new[] { pool[first], pool[second] };
            threat.tylerCommandIndex = 0;
            threat.commandGraceTimer = 0.75f;
            threat.stillBaselineActionTime = PlayerViewController.HasInstance ? PlayerViewController.Instance.LastPlayerActionTime : Time.time;
            threat.activeSpokenCue = FormatTylerCommandCue(threat.tylerCommands[0], 1);
        }

        private static string FormatTylerCommandCue(TylerObedienceCommand cmd, int stepNumber)
        {
            switch (cmd)
            {
                case TylerObedienceCommand.LookAtMe:
                    return $"NIGHTMARE TYLER ({stepNumber}/2): \"LOOK AT ME!\"";
                case TylerObedienceCommand.HideYourFace:
                    return $"NIGHTMARE TYLER ({stepNumber}/2): \"HIDE YOUR FACE!\"";
                default:
                    return $"NIGHTMARE TYLER ({stepNumber}/2): \"DON'T MOVE!\"";
            }
        }

        private void ResolveUnblockedAttack(ActiveThreat threat)
        {
            // Electric Baton emergency QTE (N04)
            if (RunManager.HasInstance && RunManager.Instance.HasElectricBaton && QteSystem.HasInstance && !QteSystem.Instance.IsQteActive)
            {
                string attackerId = threat.animatronicId;
                string attackerName = threat.displayName;
                int doorIdx = threat.doorIndex;
                var retreatCb = threat.onRetreatCallback;

                bool started = QteSystem.Instance.BeginQte(
                    QteKind.ElectricBaton,
                    "⚡ ELECTRIC BATON — EMERGENCY QTE! ⚡",
                    $"{attackerName.ToUpper()} struck from {DoorNames[Mathf.Clamp(doorIdx, 0, 3)]}! Strike now to survive!",
                    1.45f,
                    success =>
                    {
                        RunManager.Instance.ConsumeElectricBaton();
                        if (success)
                        {
                            bool slammedDoor = TrySlamBreakClosedDoorOnRetreat(doorIdx, attackerName);
                            _lastBlockStatusMessage = slammedDoor
                                ? $"⚡ BATON SAVED YOU — BUT {attackerName.ToUpper()} SLAMMED & BROKE THE CLOSED DOOR!"
                                : $"⚡ ELECTRIC BATON SAVED YOU! Interrupted {attackerName.ToUpper()} (Baton Consumed)";
                            _blockStatusTimer = 4.0f;
                            retreatCb?.Invoke(false);
                        }
                        else
                        {
                            ExecuteKill(new ActiveThreat(attackerId, attackerName, doorIdx, 0f, BreachDefenseKind.BossDoorBlockOnly, false, false, false, null));
                        }
                    });

                if (started) return;
            }

            ExecuteKill(threat);
        }

        /// <summary>
        /// Registers a Dark Intermediate Room breach (or Boss doorway arrival) with its exact 30 Nov GDD counter rule.
        /// </summary>
        public bool RegisterDarkRoomBreach(
            string animatronicId,
            string displayName,
            int doorIndex,
            float attackWindow,
            BreachDefenseKind defenseKind,
            bool isNightmare,
            bool isShattered,
            bool isErleBadCop,
            Action<bool> onRetreatCallback,
            bool bypassFairnessGuards = false)
        {
            if (!bypassFairnessGuards)
            {
                if (_activeThreats.Count >= _simultaneousThreatCap)
                {
                    Debug.Log($"[AttackResolver] Fairness guard rejected '{animatronicId}': Active threat cap ({_simultaneousThreatCap}) reached.");
                    return false;
                }

                if (Time.time - _lastAttackReadyTimestamp < _fairnessMinGap)
                {
                    Debug.Log($"[AttackResolver] Fairness guard delayed '{animatronicId}': Min gap ({_fairnessMinGap}s) not yet elapsed.");
                    return false;
                }
            }

            CancelThreatForAnimatronic(animatronicId);

            _lastAttackReadyTimestamp = Time.time;
            float window = attackWindow > 0f ? attackWindow : _defaultAttackWindow;

            var threat = new ActiveThreat(
                animatronicId,
                displayName,
                doorIndex,
                window,
                defenseKind,
                isNightmare,
                isShattered,
                isErleBadCop,
                onRetreatCallback);

            if (defenseKind == BreachDefenseKind.TylerObedienceTwoCommands)
            {
                RollTylerObedienceCommands(threat);
                if (!AnimatronicVoicelinePlayer.PlayTylerNightmareGimmick(threat.tylerCommands[0]))
                {
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetCommandStepChimeClip(), 0.90f);
                }
            }
            else if (defenseKind == BreachDefenseKind.ErleGoodBadCop)
            {
                threat.activeSpokenCue = isErleBadCop
                    ? "NIGHTMARE ERLE (BAD COP): \"DROP IT! YOU'RE UNDER ARREST!\""
                    : "NIGHTMARE ERLE (GOOD COP): \"Howdy, partner! Step into the light for inspection.\"";
                if (!AnimatronicVoicelinePlayer.PlayErleNightmareCop(isErleBadCop, highPriority: true))
                {
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetErleCopCueClip(isErleBadCop), 0.90f);
                }
            }

            _activeThreats.Add(threat);

            Debug.LogWarning($"[AttackResolver] DARK ROOM BREACH: '{displayName}' at Door {doorIndex} | Defense={defenseKind} | Countdown={window:F1}s");
            return true;
        }

        /// <summary>
        /// Backward-compatible overload for boss or legacy callers.
        /// </summary>
        public bool RegisterAttackArrival(string animatronicId, int doorIndex, float attackWindow, Action onRetreatCallback, bool bypassFairnessGuards = false)
        {
            return RegisterDarkRoomBreach(
                animatronicId,
                animatronicId,
                doorIndex,
                attackWindow,
                BreachDefenseKind.BossDoorBlockOnly,
                false,
                false,
                false,
                _ => onRetreatCallback?.Invoke(),
                bypassFairnessGuards);
        }

        private IEnumerator ExecuteRetreatRoutine(ActiveThreat threat, bool wasDoorBlock)
        {
            yield return new WaitForSeconds(_retreatDelayAfterBlock);
            threat.onRetreatCallback?.Invoke(wasDoorBlock);
        }

        private void ExecuteKill(ActiveThreat threat)
        {
            string killerId = threat.animatronicId;
            int doorIndex = threat.doorIndex;

            ClearAllThreats();

            Debug.LogError($"[AttackResolver] ATTACK RESOLUTION at Station {doorIndex}: '{killerId}' kills the player!");
            GameEvents.TriggerJumpscare(killerId);

            if (!Tylerland.Animatronics.JumpscareManager.HasInstance)
            {
                GameEvents.TriggerPlayerDied(killerId);
            }
        }

        public ActiveThreat GetActiveThreatAtDoor(int doorIndex)
        {
            for (int i = 0; i < _activeThreats.Count; i++)
            {
                if (_activeThreats[i].doorIndex == doorIndex && !_activeThreats[i].isResolved)
                {
                    return _activeThreats[i];
                }
            }
            return null;
        }

        public float GetRemainingWindowForDoor(int doorIndex)
        {
            var t = GetActiveThreatAtDoor(doorIndex);
            return t != null ? Mathf.Max(0f, t.remainingWindow) : 0f;
        }

        public bool CancelThreatForAnimatronic(string animatronicId)
        {
            for (int i = _activeThreats.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_activeThreats[i].animatronicId, animatronicId, StringComparison.OrdinalIgnoreCase))
                {
                    var threat = _activeThreats[i];
                    _activeThreats.RemoveAt(i);
                    if (threat.defenseKind != BreachDefenseKind.BossDoorBlockOnly)
                    {
                        TrySlamBreakClosedDoorOnRetreat(threat.doorIndex, threat.displayName);
                    }
                    return true;
                }
            }
            return false;
        }
    }
}
