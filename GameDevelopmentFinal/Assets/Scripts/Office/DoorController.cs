using System;
using System.Collections;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Config;

namespace Tylerland.Office
{
    public enum DoorMotionStyle
    {
        VerticalRopeDrop,
        HorizontalSlideLeft,
        HorizontalSlideRight,
        CustomLocalOffsets
    }

    public enum DoorState
    {
        Open,
        Closing,
        Closed,
        Opening,
        Broken
    }

    /// <summary>
    /// GDD §2.1 & §2.7: Door Defense System (Durability Only — Energy System Removed).
    /// Each of the 4 office doors has an independent Durability value (100 = 5 bars; 1 bar = 20 durability).
    /// Blocking animatronic attacks consumes Durability; reaching 0 breaks the door shutter.
    /// Applies Normal Market (N02 Late Repair Kit, N03 Door Lubricant, N06 Quick Hinge)
    /// and Soul Shop (S01 Reinforced Frame) modifiers.
    /// </summary>
    [ExecuteAlways]
    public class DoorController : MonoBehaviour
    {
        public const float DURABILITY_PER_BAR = 20f;

        [Header("Door Identification")]
        [Tooltip("Door index: 0 = Left (Erle), 1 = Center (Tyler), 2 = Right (Orville), 3 = Rear (Sandy)")]
        [Range(0, 3)]
        [SerializeField] private int _doorIndex = 1;

        [Tooltip("Descriptive name (e.g. 'Center Door - Tyler')")]
        [SerializeField] private string _doorName = "Center Door";

        [Header("2D Hand-Drawn Sprite Support")]
        [SerializeField] private SpriteRenderer _doorSpriteRenderer;
        [SerializeField] private MeshRenderer _placeholder3DSlabRenderer;
        [SerializeField] private Vector2 _doorSpriteTargetSize = new Vector2(2.35f, 2.85f);
        [SerializeField] private Sprite _closedSprite;
        [SerializeField] private Sprite _damagedSprite;
        [SerializeField] private Sprite _openSprite;
        [SerializeField] private Sprite _brokenSprite;

        [Header("Door Motion Style")]
        [SerializeField] private DoorMotionStyle _motionStyle = DoorMotionStyle.VerticalRopeDrop;

        [Header("3D Physical Animation & Positioning")]
        [SerializeField] private Transform _doorMeshTransform;
        [SerializeField] private Vector3 _openLocalPosition = new Vector3(0, 4.5f, 0);
        [SerializeField] private Vector3 _closedLocalPosition = new Vector3(0, 1.4f, 0);

        [Header("Hallway Blindspot Light")]
        [SerializeField] private Light _hallwayLight;
        [SerializeField] private bool _isLightOn = false;

        [Header("Durability Parameters (GDD §2.1 & §2.7 — 5 Bars = 100)")]
        [SerializeField] private float _durabilityMax = 100f;
        [SerializeField] private float _currentDurability = 100f;
        [Tooltip("Base durability lost per blocked attack (20 = 1 full Durability bar, matching Sandy's GDD spec)")]
        [SerializeField] private float _durabilityLossPerBlock = 20f;
        [Tooltip("Durability drained per second while the door shutter is held closed")]
        [SerializeField] private float _durabilityLossPerSecondClosed = 0.65f;
        [Tooltip("Optional minor wear per manual close cycle (0 by default)")]
        [SerializeField] private float _durabilityLossPerCycle = 0f;

        [Header("Motion Timings")]
        [SerializeField] private float _baseCloseDuration = 0.25f;
        [SerializeField] private float _openDuration = 0.35f;
        [SerializeField] private float _closeSlamWindow = 0.1f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private DoorState _state = DoorState.Open;

        private Coroutine _movementRoutine;
        private float _durabilityMaxMultiplier = 1f;
        private float _effectiveCloseDuration = 0.25f;
        private int _lastReportedDurabilityInt = -1;

        public int DoorIndex => _doorIndex;
        public string DoorName => _doorName;
        public DoorState State => _state;
        public bool IsLightOn => _isLightOn;
        public float CurrentDurability => _currentDurability;
        public float EffectiveDurabilityMax => Mathf.Max(1f, _durabilityMax * _durabilityMaxMultiplier);
        public float DurabilityNormalized => Mathf.Clamp01(_currentDurability / EffectiveDurabilityMax);
        public int RemainingDurabilityBars => Mathf.CeilToInt(_currentDurability / DURABILITY_PER_BAR);
        public int MaxDurabilityBars => Mathf.CeilToInt(EffectiveDurabilityMax / DURABILITY_PER_BAR);
        public bool IsClosed => _state == DoorState.Closed;
        public bool IsAnimating => _state == DoorState.Closing || _state == DoorState.Opening;
        public bool IsBlocking => _state == DoorState.Closed || (_state == DoorState.Closing && _closeSlamWindow > 0f);
        public bool IsBroken => _state == DoorState.Broken;

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (_state != DoorState.Closed || _durabilityLossPerSecondClosed <= 0f) return;
            if (Time.timeScale <= 0f) return;

            var flowState = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;
            if (!GameStateRules.IsGameplayActive(flowState)) return;
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive) return;
            if (Tylerland.Animatronics.JumpscareManager.HasInstance && Tylerland.Animatronics.JumpscareManager.Instance.IsJumpscarePlaying) return;

            ApplyDurabilityWear(_durabilityLossPerSecondClosed * Time.deltaTime, forceNotify: false);
        }

        private void OnEnable()
        {
            LoadShutterSpritesIfMissing();
            UpdateSpriteForState(_state);
        }

        private void OnValidate()
        {
            LoadShutterSpritesIfMissing();
            UpdateSpriteForState(_state);
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                LoadShutterSpritesIfMissing();
                UpdateSpriteForState(_state);
                return;
            }

            if (_doorMeshTransform == null)
            {
                _doorMeshTransform = transform;
            }

            LoadShutterSpritesIfMissing();
            ApplyMotionStylePositions();
            ApplyUpgradeModifiers();
            ResetDoor();
            UpdateSpriteForState(_state);
        }

        private void LoadShutterSpritesIfMissing()
        {
            if (_doorSpriteRenderer != null)
            {
                // Keep the moving iron shutter strictly BEHIND the Dark Room Front Wall (5) and Ceiling (8),
                // and in front of the Corridor Backdrop (0), so it never clashes through walls while opening/closing!
                _doorSpriteRenderer.sortingOrder = 3;
            }
            if (_doorSpriteTargetSize.x < 2.25f)
            {
                _doorSpriteTargetSize = new Vector2(2.35f, 2.85f);
            }
#if UNITY_EDITOR
            const string folder = "Assets/Sprites/the rest of the office/";
            if (_closedSprite == null)
                _closedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(folder + "spr_door_shutter_01.png");
            if (_damagedSprite == null)
                _damagedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(folder + "spr_door_shutter_02.png");
            if (_brokenSprite == null)
                _brokenSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(folder + "spr_door_shutter_03.png");
#endif
        }

        public void ApplyMotionStylePositions()
        {
            switch (_motionStyle)
            {
                case DoorMotionStyle.VerticalRopeDrop:
                    _closedLocalPosition = new Vector3(0, 1.4f, 0);
                    _openLocalPosition = new Vector3(0, 4.5f, 0);
                    break;
                case DoorMotionStyle.HorizontalSlideLeft:
                    _closedLocalPosition = new Vector3(0, 1.4f, 0);
                    _openLocalPosition = new Vector3(-2.6f, 1.4f, 0);
                    break;
                case DoorMotionStyle.HorizontalSlideRight:
                    _closedLocalPosition = new Vector3(0, 1.4f, 0);
                    _openLocalPosition = new Vector3(2.6f, 1.4f, 0);
                    break;
            }
        }

        private void NotifyStatsIfChanged(bool force = false)
        {
            int dInt = Mathf.RoundToInt(_currentDurability);
            if (force || dInt != _lastReportedDurabilityInt)
            {
                _lastReportedDurabilityInt = dInt;
                GameEvents.TriggerDoorStatsChanged(_doorIndex, DurabilityNormalized * 100f, _currentDurability);
            }
        }

        public void ToggleLight() => SetLight(!_isLightOn, playSound: true);

        public void SetLight(bool on, bool playSound = true)
        {
            bool changed = (_isLightOn != on);
            _isLightOn = on;
            if (_hallwayLight != null)
            {
                _hallwayLight.enabled = _isLightOn;
            }
            if (playSound && changed && Application.isPlaying)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetFlashlightClickClip(on), 0.90f);
            }
        }

        #region Door Actions
        public void ToggleDoor()
        {
            // Block door button input until the current closing/opening animation finishes completely
            if (_state == DoorState.Closing || _state == DoorState.Opening || _state == DoorState.Broken)
                return;

            if (_state == DoorState.Open)
                CloseDoor();
            else if (_state == DoorState.Closed)
                OpenDoor();
        }

        public bool CloseDoor()
        {
            if (_state == DoorState.Broken)
            {
                Debug.LogWarning($"[Door {_doorIndex}] Cannot close: door is BROKEN!");
                return false;
            }
            if (_state == DoorState.Closing || _state == DoorState.Opening)
            {
                return false;
            }
            if (_state == DoorState.Closed)
            {
                return true;
            }

            if (_durabilityLossPerCycle > 0f)
            {
                ApplyDurabilityWear(_durabilityLossPerCycle);
                if (_state == DoorState.Broken) return false;
            }

            if (_movementRoutine != null) StopCoroutine(_movementRoutine);
            _movementRoutine = StartCoroutine(MoveDoorRoutine(_closedLocalPosition, _effectiveCloseDuration, DoorState.Closed, true));

            _state = DoorState.Closing;
            UpdateSpriteForState(DoorState.Closing);
            if (Application.isPlaying)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetDoorCloseClip(), 0.92f);
            }
            return true;
        }

        public bool OpenDoor()
        {
            if (_state == DoorState.Closing || _state == DoorState.Opening) return false;
            if (_state == DoorState.Open || _state == DoorState.Broken) return true;

            if (_movementRoutine != null) StopCoroutine(_movementRoutine);
            _movementRoutine = StartCoroutine(MoveDoorRoutine(_openLocalPosition, _openDuration, DoorState.Open, false));

            _state = DoorState.Opening;
            if (Application.isPlaying)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetDoorOpenClip(), 0.88f);
            }
            return true;
        }

        private IEnumerator MoveDoorRoutine(Vector3 targetPos, float duration, DoorState finalState, bool isClosing)
        {
            Vector3 startPos = _doorMeshTransform.localPosition;
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.05f, duration);

            while (elapsed < safeDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / safeDur);
                _doorMeshTransform.localPosition = Vector3.Lerp(startPos, targetPos, t);
                yield return null;
            }

            _doorMeshTransform.localPosition = targetPos;
            _state = finalState;
            UpdateSpriteForState(finalState);
            if (isClosing)
                GameEvents.TriggerDoorClosed(_doorIndex);
            else
                GameEvents.TriggerDoorOpened(_doorIndex);
            _movementRoutine = null;
        }

        private void UpdateSpriteForState(DoorState state)
        {
            if (_placeholder3DSlabRenderer != null)
            {
                _placeholder3DSlabRenderer.enabled = false;
            }

            if (_doorSpriteRenderer == null) return;

            _doorSpriteRenderer.enabled = (state != DoorState.Open);

            bool isDamaged = _currentDurability <= EffectiveDurabilityMax * 0.5f;

            Sprite activeSprite = (isDamaged && _damagedSprite != null)
                ? _damagedSprite
                : (_closedSprite != null
                    ? _closedSprite
                    : Procedural2DSpriteFactory.GetOrCreateDoorShutterSprite(_doorIndex));

            if (state == DoorState.Broken && _brokenSprite != null)
            {
                activeSprite = _brokenSprite;
            }
            else if (state == DoorState.Open && _openSprite != null)
            {
                activeSprite = _openSprite;
            }

            _doorSpriteRenderer.sprite = activeSprite;
            if (activeSprite != null)
            {
                OfficeArtManager.FitSpriteRendererToSize(_doorSpriteRenderer, _doorSpriteTargetSize);
            }
        }

        /// <summary>
        /// Absorbs a blocked animatronic blow and removes base Durability (1 bar = 20).
        /// Character-specific extra Durability wear is applied by AnimatronicUnit.HandleBlockedRetreat().
        /// </summary>
        public bool TryBlockAttack(string animatronicId)
        {
            if (IsBlocking)
            {
                Debug.Log($"[Door {_doorIndex}] BLOCKED attack from '{animatronicId}'!");
                ApplyDurabilityWear(_durabilityLossPerBlock);
                return true;
            }
            return false;
        }

        public void ApplyDurabilityWear(float amount, bool forceNotify = true)
        {
            if (_state == DoorState.Broken || amount <= 0f) return;

            bool wasAboveHalf = _currentDurability > EffectiveDurabilityMax * 0.5f;
            _currentDurability = Mathf.Max(0f, _currentDurability - amount);
            NotifyStatsIfChanged(force: forceNotify);

            if (_currentDurability <= 0f)
            {
                BreakDoor();
            }
            else if (wasAboveHalf && _currentDurability <= EffectiveDurabilityMax * 0.5f)
            {
                UpdateSpriteForState(_state);
            }
        }

        /// <summary>
        /// 30 Nov 2026 GDD p.7 & p.31 N02 Late Repair Kit: Restores a percentage of max durability to an INTACT door only.
        /// Never revives a broken door (a broken door stays broken for the rest of the night).
        /// </summary>
        public bool RestoreDurabilityPercent(float fraction)
        {
            if (fraction <= 0f) return false;
            if (_state == DoorState.Broken)
            {
                Debug.LogWarning($"[Door {_doorIndex}] Late Repair Kit cannot revive a BROKEN door!");
                return false;
            }
            float maxD = EffectiveDurabilityMax;
            _currentDurability = Mathf.Min(maxD, _currentDurability + maxD * fraction);

            UpdateSpriteForState(_state);
            NotifyStatsIfChanged(force: true);
            Debug.Log($"[Door {_doorIndex}] Late Repair Kit restored +{Mathf.RoundToInt(fraction * 100f)}% -> {_currentDurability:F0}/{maxD:F0}!");
            return true;
        }

        /// <summary>
        /// Adjusted 1C rule: If the player closed this Iron Door while an animatronic was ALREADY inside the Dark Room
        /// and then successfully completes the post-breach defense, the retreating animatronic slams straight through
        /// the shut door and breaks it immediately for the rest of the night.
        /// </summary>
        public bool ForceSlamBreakFromInside(string animatronicName)
        {
            if (_state != DoorState.Closed && _state != DoorState.Closing)
                return false;

            _currentDurability = 0f;
            BreakDoor();
            NotifyStatsIfChanged(force: true);
            Debug.LogWarning($"[Door {_doorIndex}] {animatronicName} SLAMMED through the closed door while retreating — DOOR BROKEN IMMEDIATELY!");
            return true;
        }

        private void BreakDoor()
        {
            if (_movementRoutine != null)
            {
                StopCoroutine(_movementRoutine);
                _movementRoutine = null;
            }

            _state = DoorState.Broken;
            if (_doorMeshTransform != null)
            {
                _doorMeshTransform.localPosition = _closedLocalPosition;
            }
            SetLight(false, playSound: false);
            UpdateSpriteForState(DoorState.Broken);
            if (Application.isPlaying)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetDoorBreakClip(), 1.0f);
            }
            Debug.LogError($"[Door {_doorIndex}] DURABILITY BROKEN! Shutter breached — animatronics can pass through!");
            GameEvents.TriggerDoorOpened(_doorIndex);
        }

        public void RepairDoor()
        {
            _currentDurability = EffectiveDurabilityMax;
            _state = DoorState.Open;
            if (_doorMeshTransform != null) _doorMeshTransform.localPosition = _openLocalPosition;
            UpdateSpriteForState(_state);
            NotifyStatsIfChanged(force: true);
        }

        public void ResetDoor()
        {
            if (_movementRoutine != null)
            {
                StopCoroutine(_movementRoutine);
                _movementRoutine = null;
            }
            _currentDurability = EffectiveDurabilityMax;
            _state = DoorState.Open;
            SetLight(false, playSound: false);
            if (_doorMeshTransform != null) _doorMeshTransform.localPosition = _openLocalPosition;
            UpdateSpriteForState(_state);
            NotifyStatsIfChanged(force: true);
        }
        #endregion

        #region GDD Normal Market & Soul Shop Modifiers (N03, N06, S01)
        public void ApplyUpgradeModifiers()
        {
            float duraBonus = 0f;
            float closeSpeedReduction = 0f;

            // Normal Market: N03 Door Lubricant (+4%..+12% max durability) & N06 Quick Hinge (-5%..-25% close time)
            if (RunManager.HasInstance)
            {
                var runUpgrades = RunManager.Instance.State.upgrades;
                if (ShopCatalog.TryGetBestOwned(runUpgrades, ShopItemFamily.N03_DoorLubricant, out float n03, out _))
                {
                    duraBonus += n03;
                }
                if (ShopCatalog.TryGetBestOwned(runUpgrades, ShopItemFamily.N06_QuickHinge, out float n06, out _))
                {
                    closeSpeedReduction += n06;
                }
            }

            // Soul Shop: S01 Reinforced Frame (+5%..+17% permanent max durability)
            if (MetaProgressionManager.HasInstance)
            {
                var soulItems = MetaProgressionManager.Instance.State.unlockedSoulItems;
                if (ShopCatalog.TryGetBestOwned(soulItems, ShopItemFamily.S01_ReinforcedFrame, out float s01, out _))
                {
                    duraBonus += s01;
                }
            }

            _durabilityMaxMultiplier = 1f + duraBonus;
            _effectiveCloseDuration = Mathf.Max(0.08f, _baseCloseDuration * (1f - Mathf.Clamp(closeSpeedReduction, 0f, 0.6f)));
        }
        #endregion
    }
}
