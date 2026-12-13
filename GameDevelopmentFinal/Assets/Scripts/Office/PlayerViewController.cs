using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;
using Tylerland.Animatronics;

namespace Tylerland.Office
{
    public enum OfficeViewDirection
    {
        Left = 0,    // -90 degrees (Erle station)
        Center = 1,  // 0 degrees (Tyler station)
        Right = 2,   // +90 degrees (Orville station)
        Back = 3     // 180 degrees (Sandy station)
    }

    public enum OfficeLocationState
    {
        CentralOffice,      // Original 10x10 Central Office Hub: 4-direction head-turning, Desk Mask, Phone
        DirectionalStation  // Physically inside a door's 3-direction depth Dark Room: fixed forward depth POV (no head-turning), local Iron Door, local Monitor, Portable Flashlight
    }

    /// <summary>
    /// Hub-and-Station Office Controller:
    /// - Central Office (Original 10x10 4-direction room): A/D/W/S rotate to look at any of the 4 walls;
    ///   X equips/removes Central Desk Mask; Shift/Tab (or HUD Move button) physically walks through the faced archway
    ///   into that door's 3-direction depth Dark Room!
    /// - Dark Room (Directional Station): Fixed forward 3D depth POV showing 3 visible directions at once
    ///   (Left Wall, Front Iron Door/Darkness, Right Wall) — head-turning is disabled inside Dark Rooms.
    ///   E toggles Iron Door; F toggles Portable Flashlight (finite non-regenerating battery);
    ///   Space opens Local Station Monitor; Q fires weapon; R uses Late Repair Kit;
    ///   S / Shift / Tab walks back into the Central Office.
    /// </summary>
    public class PlayerViewController : Singleton<PlayerViewController>
    {
        protected override bool PersistAcrossScenes => false;

        public static event Action<int> OnFlashlightActivated; // Fired on each OFF -> ON flashlight pulse at station doorIndex

        [Header("Camera & Orientation (3D)")]
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private OfficeViewDirection _currentDirection = OfficeViewDirection.Center;

        [Header("Central Office Head-Turn Timings (Animation-Locked)")]
        [SerializeField] private float _turnDuration = 0.35f;
        [SerializeField] private float _backTurnDuration = 0.55f;

        [Header("Dark Room Physical Travel & Depth POV")]
        [SerializeField] private float _stationMoveDuration = 0.46f;
        [SerializeField] private float _walkBobAmplitude = 0.045f;
        [SerializeField] private float _centralOfficeFov = 60f;
        [SerializeField] private float _darkRoomDepthFov = 64f;

        [Header("Portable Flashlight (Finite Battery — Non-Regenerating)")]
        [SerializeField] private float _flashlightMaxBattery = 100f;
        [SerializeField] private float _flashlightDrainPerSecond = 3.6f;
        [SerializeField] private float _flashlightPulseCost = 1.5f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private OfficeLocationState _locationState = OfficeLocationState.CentralOffice;
        [SerializeField] private bool _isMonitorOpen = false;
        [SerializeField] private bool _isMaskEquipped = false;
        [SerializeField] private bool _isFlashlightOn = false;
        [SerializeField] private float _flashlightBattery = 100f;

        private Vector3 _centralDeskPosition = new Vector3(0f, 1.6f, 0f);
        private bool _hasCapturedDeskPos = false;

        private bool _isRotating = false;
        private bool _isMovingStation = false;
        private Coroutine _rotationRoutine;
        private Coroutine _stationMoveRoutine;
        private float _rotationWatchdogTimer = 0f;
        private float _moveWatchdogTimer = 0f;
        private bool _justClosedMonitorThisFrame = false;

        private float _maskEquippedDuration = 0f;
        private float _flashlightHeldDuration = 0f;
        private int _flashlightDoorIndex = -1;
        private float _lastPlayerActionTime = -10f;
        private string _actionNotice = "";
        private float _actionNoticeTimer = 0f;

        public OfficeViewDirection CurrentDirection => _currentDirection;
        public OfficeLocationState LocationState => _locationState;
        public bool IsAtCentralOffice => _locationState == OfficeLocationState.CentralOffice;
        public bool IsAtDirectionalStation => _locationState == OfficeLocationState.DirectionalStation;
        public int ActiveStationDoorIndex => IsAtDirectionalStation ? (int)_currentDirection : -1;
        public int CurrentStationDoorIndex => ActiveStationDoorIndex;
        public bool IsAtStation(int doorIndex) => IsAtDirectionalStation && !_isMovingStation && (int)_currentDirection == doorIndex;

        public bool IsRotating => _isRotating;
        public bool IsTurning => _isRotating;
        public bool IsMovingStation => _isMovingStation;
        public bool IsMonitorOpen => _isMonitorOpen;

        public bool IsMaskEquipped => _isMaskEquipped;
        public bool CanUseMaskTonight => !(BossController.HasInstance && BossController.Instance.IsNight6VesselActive);
        public float MaskEquippedDuration => _isMaskEquipped ? _maskEquippedDuration : 0f;

        public bool IsFlashlightOn => _isFlashlightOn;
        public int FlashlightDoorIndex => _isFlashlightOn ? _flashlightDoorIndex : -1;
        public float FlashlightBattery => _flashlightBattery;
        public float FlashlightBatteryPercent => FlashlightBatteryNormalized * 100f;
        public float FlashlightBatteryNormalized => Mathf.Clamp01(_flashlightBattery / Mathf.Max(1f, _flashlightMaxBattery));
        public bool IsFlashlightDepleted => _flashlightBattery <= 0.01f;
        public float FlashlightHeldDuration => _isFlashlightOn ? _flashlightHeldDuration : 0f;

        public float LastPlayerActionTime => _lastPlayerActionTime;
        public string ActionNotice => _actionNoticeTimer > 0f ? _actionNotice : "";

        private static readonly float[] TargetYRotations =
        {
            -90f,  // Left (Erle)
            0f,    // Center (Tyler)
            90f,   // Right (Orville)
            180f   // Back (Sandy)
        };

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicateInstance) return;
            ResolveCameraRefs();
            if (_cameraTransform != null && !_hasCapturedDeskPos)
            {
                _centralDeskPosition = _cameraTransform.localPosition;
                _hasCapturedDeskPos = true;
            }
        }

        private void ResolveCameraRefs()
        {
            if (_playerCamera == null) _playerCamera = Camera.main;
            if (_cameraTransform == null)
            {
                _cameraTransform = _playerCamera != null ? _playerCamera.transform : transform;
            }
            if (_playerCamera == null && _cameraTransform != null)
            {
                _playerCamera = _cameraTransform.GetComponent<Camera>();
            }
        }

        private void Start()
        {
            ResolveCameraRefs();
            ApplyOrientationImmediate(_currentDirection);
            ResetNightState();
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnNightCompleted += HandleNightCompleted;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnNightCompleted -= HandleNightCompleted;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void OnDisable()
        {
            ForceFinishRotation();
            SnapToCentralOfficeImmediate();
        }

        private void HandleNightStarted(int night) => ResetNightState();

        private void HandleNightCompleted(int night)
        {
            SetFlashlight(false, playSound: false);
            SetMaskEquipped(false, playSound: false);
            SetMonitorState(false);
            SnapToCentralOfficeImmediate();
        }

        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.NightActive)
            {
                SetFlashlight(false, playSound: false);
                SetMaskEquipped(false, playSound: false);
                SetMonitorState(false);
                SnapToCentralOfficeImmediate();
            }
        }

        public void ResetNightState()
        {
            _flashlightBattery = _flashlightMaxBattery;
            _isFlashlightOn = false;
            _flashlightDoorIndex = -1;
            _flashlightHeldDuration = 0f;
            _isMaskEquipped = false;
            _maskEquippedDuration = 0f;
            _isMonitorOpen = false;
            _lastPlayerActionTime = Time.time;
            SnapToCentralOfficeImmediate();
            SyncDoorLightsFromFlashlight();
        }

        public void RegisterPlayerAction()
        {
            _lastPlayerActionTime = Time.time;
        }

        private void ShowNotice(string msg)
        {
            _actionNotice = msg;
            _actionNoticeTimer = 2.2f;
        }

        private void Update()
        {
            if (_actionNoticeTimer > 0f)
            {
                _actionNoticeTimer = Mathf.Max(0f, _actionNoticeTimer - Time.unscaledDeltaTime);
            }

            if (CameraMonitorSystem.HasInstance)
            {
                if (_isMonitorOpen && !CameraMonitorSystem.Instance.IsMonitorRaised && CameraMonitorSystem.Instance.AnimProgress <= 0.01f)
                {
                    _isMonitorOpen = false;
                }
            }

            if (!GameStateRules.IsGameplayActive(GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive))
                return;
            if (Time.timeScale <= 0f)
                return;
            if (JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying)
                return;

            // Rotation watchdog
            if (_isRotating)
            {
                _rotationWatchdogTimer += Time.unscaledDeltaTime;
                float watchdogLimit = Mathf.Max(_turnDuration, _backTurnDuration) + 0.35f;
                if (_rotationWatchdogTimer > watchdogLimit)
                {
                    ForceFinishRotation();
                }
            }
            else
            {
                _rotationWatchdogTimer = 0f;
            }

            // Station movement watchdog
            if (_isMovingStation)
            {
                _moveWatchdogTimer += Time.unscaledDeltaTime;
                if (_moveWatchdogTimer > _stationMoveDuration + 0.45f)
                {
                    ForceFinishMovement();
                }
            }
            else
            {
                _moveWatchdogTimer = 0f;
            }

            if (_isMaskEquipped)
            {
                _maskEquippedDuration += Time.deltaTime;
            }

            // Update Portable Flashlight finite non-regenerating battery
            if (_isFlashlightOn)
            {
                if (!IsAtDirectionalStation || _isMovingStation || _isMaskEquipped || _isMonitorOpen)
                {
                    SetFlashlight(false, playSound: false);
                }
                else
                {
                    _flashlightHeldDuration += Time.deltaTime;
                    _flashlightBattery = Mathf.Max(0f, _flashlightBattery - _flashlightDrainPerSecond * Time.deltaTime);
                    if (_flashlightBattery <= 0f)
                    {
                        SetFlashlight(false, playSound: true);
                        ShowNotice("FLASHLIGHT BATTERY DEPLETED!");
                    }
                }
            }

            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive) return;

            HandleMonitorInput();
            HandleMaskAndStationHotkeys();

            bool isMonitorActivelyRaised = _isMonitorOpen || (CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.AnimProgress > 0.25f);
            if (isMonitorActivelyRaised) return;

            HandleKeyboardInput();
        }

        #region Dark Room Physical Movement, Mask, Portable Flashlight, and Local Monitor
        private void HandleMonitorInput()
        {
            _justClosedMonitorThisFrame = false;
            var keyboard = Keyboard.current;
            bool spacePressed = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!spacePressed && Input.GetKeyDown(KeyCode.Space)) spacePressed = true;
#endif
            if (!spacePressed) return;

            if (_isMonitorOpen)
            {
                _justClosedMonitorThisFrame = true;
                RegisterPlayerAction();
                SetMonitorState(false);
                return;
            }

            if (IsAtDirectionalStation && !_isMovingStation && !_isRotating && !_isMaskEquipped)
            {
                RegisterPlayerAction();
                SetMonitorState(true);
            }
            else if (IsAtCentralOffice && !_isMaskEquipped)
            {
                ShowNotice("Move into a Dark Room [SHIFT / TAB] to use its local camera monitor!");
            }
        }

        private void HandleMaskAndStationHotkeys()
        {
            var keyboard = Keyboard.current;
            bool maskPressed = keyboard != null && keyboard.xKey.wasPressedThisFrame;
            bool movePressed = keyboard != null && (keyboard.tabKey.wasPressedThisFrame || keyboard.leftShiftKey.wasPressedThisFrame);
#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!maskPressed && Input.GetKeyDown(KeyCode.X)) maskPressed = true;
            if (!movePressed && (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.LeftShift))) movePressed = true;
#endif

            if (maskPressed)
            {
                ToggleMask();
            }
            else if (movePressed)
            {
                ToggleStationPosition();
            }
        }

        public void ToggleStationPosition()
        {
            if (_isMovingStation || _isRotating) return;
            if (_isMaskEquipped)
            {
                ShowNotice("Remove the Mask [X] before leaving the Central Desk!");
                return;
            }
            if (_isMonitorOpen)
            {
                SetMonitorState(false);
            }

            if (IsAtCentralOffice) MoveToFacedStation();
            else ReturnToCentralOffice();
        }

        /// <summary>
        /// Physically walks the player forward through the faced Central Office archway INTO that door's
        /// 3-direction depth Dark Room (fixed forward POV with Left Wall, Center Iron Door, and Right Wall visible).
        /// </summary>
        public void MoveToFacedStation()
        {
            if (_isMovingStation || _isRotating || IsAtDirectionalStation) return;
            if (_isMaskEquipped)
            {
                ShowNotice("Remove the Mask [X] before entering a Dark Room!");
                return;
            }

            RegisterPlayerAction();
            int dirIdx = Mathf.Clamp((int)_currentDirection, 0, 3);
            Vector3 targetPos = OfficeArtManager.GetDarkRoomCameraPosition(dirIdx);

            if (_stationMoveRoutine != null) StopCoroutine(_stationMoveRoutine);
            _stationMoveRoutine = StartCoroutine(MoveStationRoutine(targetPos, _darkRoomDepthFov, OfficeLocationState.DirectionalStation));
        }

        /// <summary>
        /// Physically walks the player backwards out of the Dark Room into the Central Office Hub (original 4-direction POV).
        /// </summary>
        public void ReturnToCentralOffice()
        {
            if (_isMovingStation || IsAtCentralOffice) return;

            RegisterPlayerAction();
            SetFlashlight(false, playSound: false);
            if (_isMonitorOpen) SetMonitorState(false);

            // Immediately transition out of DirectionalStation on frame 0 so Dark Room wall buttons & station UI hide immediately upon exit!
            _locationState = OfficeLocationState.CentralOffice;

            if (_stationMoveRoutine != null) StopCoroutine(_stationMoveRoutine);
            _stationMoveRoutine = StartCoroutine(MoveStationRoutine(_centralDeskPosition, _centralOfficeFov, OfficeLocationState.CentralOffice));
        }

        private IEnumerator MoveStationRoutine(Vector3 targetPos, float targetFov, OfficeLocationState targetLocation)
        {
            _isMovingStation = true;
            _moveWatchdogTimer = 0f;
            ResolveCameraRefs();

            Vector3 startPos = _cameraTransform != null ? _cameraTransform.localPosition : _centralDeskPosition;
            float startFov = _playerCamera != null ? _playerCamera.fieldOfView : _centralOfficeFov;
            float dur = Mathf.Max(0.12f, _stationMoveDuration);
            float elapsed = 0f;

            try
            {
                while (elapsed < dur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float rawT = Mathf.Clamp01(elapsed / dur);
                    float smoothT = Mathf.SmoothStep(0f, 1f, rawT);
                    float bobY = Mathf.Sin(rawT * Mathf.PI * 2f) * _walkBobAmplitude * (1f - Mathf.Abs(rawT - 0.5f) * 1.4f);

                    if (_cameraTransform != null)
                    {
                        Vector3 pos = Vector3.Lerp(startPos, targetPos, smoothT);
                        pos.y += Mathf.Max(-0.02f, bobY);
                        _cameraTransform.localPosition = pos;
                    }
                    if (_playerCamera != null)
                    {
                        _playerCamera.fieldOfView = Mathf.Lerp(startFov, targetFov, smoothT);
                    }
                    yield return null;
                }

                if (_cameraTransform != null) _cameraTransform.localPosition = targetPos;
                if (_playerCamera != null) _playerCamera.fieldOfView = targetFov;
                _locationState = targetLocation;
            }
            finally
            {
                _isMovingStation = false;
                _stationMoveRoutine = null;
                _moveWatchdogTimer = 0f;
            }
        }

        private void ForceFinishMovement()
        {
            if (_stationMoveRoutine != null)
            {
                StopCoroutine(_stationMoveRoutine);
                _stationMoveRoutine = null;
            }
            _isMovingStation = false;
            _moveWatchdogTimer = 0f;
            ResolveCameraRefs();
            if (_cameraTransform != null)
            {
                _cameraTransform.localPosition = IsAtDirectionalStation
                    ? OfficeArtManager.GetDarkRoomCameraPosition((int)_currentDirection)
                    : _centralDeskPosition;
            }
            if (_playerCamera != null)
            {
                _playerCamera.fieldOfView = IsAtDirectionalStation ? _darkRoomDepthFov : _centralOfficeFov;
            }
        }

        private void SnapToCentralOfficeImmediate()
        {
            if (_stationMoveRoutine != null)
            {
                StopCoroutine(_stationMoveRoutine);
                _stationMoveRoutine = null;
            }
            _isMovingStation = false;
            _moveWatchdogTimer = 0f;
            _locationState = OfficeLocationState.CentralOffice;
            ResolveCameraRefs();
            if (_cameraTransform != null && _hasCapturedDeskPos)
            {
                _cameraTransform.localPosition = _centralDeskPosition;
            }
            if (_playerCamera != null)
            {
                _playerCamera.fieldOfView = _centralOfficeFov;
            }
        }

        public bool ToggleMask()
        {
            return SetMaskEquipped(!_isMaskEquipped, playSound: true);
        }

        public bool SetMaskEquipped(bool equip, bool playSound = true)
        {
            if (equip == _isMaskEquipped) return true;

            if (equip)
            {
                if (BossController.HasInstance && BossController.Instance.IsNight6VesselActive)
                {
                    ShowNotice("Mask is unavailable during Night 6 (Vessel)!");
                    return false;
                }
                if (!IsAtCentralOffice || _isMovingStation || _isRotating)
                {
                    ShowNotice("Step back to the Central Desk [S / SHIFT / TAB] to equip the Mask!");
                    return false;
                }
                if (_isMonitorOpen) SetMonitorState(false);
                SetFlashlight(false, playSound: false);
            }

            RegisterPlayerAction();
            _isMaskEquipped = equip;
            _maskEquippedDuration = 0f;

            if (playSound && Application.isPlaying)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetMaskToggleClip(equip), 0.90f);
            }
            return true;
        }

        public bool ToggleFlashlight()
        {
            return SetFlashlight(!_isFlashlightOn, playSound: true);
        }

        public bool SetFlashlight(bool turnOn, bool playSound = true)
        {
            if (turnOn == _isFlashlightOn) return true;

            if (turnOn)
            {
                if (_isMaskEquipped)
                {
                    ShowNotice("Cannot use Flashlight while wearing the Mask!");
                    return false;
                }
                if (!IsAtDirectionalStation || _isMovingStation || _isRotating)
                {
                    ShowNotice("Enter a Dark Room [SHIFT / TAB] to shine your Portable Flashlight!");
                    return false;
                }
                if (_isMonitorOpen)
                {
                    return false;
                }
                if (_flashlightBattery <= 0.05f)
                {
                    ShowNotice("Flashlight battery is empty until next night!");
                    return false;
                }

                _flashlightBattery = Mathf.Max(0f, _flashlightBattery - _flashlightPulseCost);
                _flashlightDoorIndex = (int)_currentDirection;
                _flashlightHeldDuration = 0f;
                _isFlashlightOn = true;
                RegisterPlayerAction();
                SyncDoorLightsFromFlashlight();

                if (playSound && Application.isPlaying)
                {
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetFlashlightClickClip(true), 0.90f);
                }

                OnFlashlightActivated?.Invoke(_flashlightDoorIndex);
                return true;
            }
            else
            {
                _isFlashlightOn = false;
                _flashlightDoorIndex = -1;
                _flashlightHeldDuration = 0f;
                RegisterPlayerAction();
                SyncDoorLightsFromFlashlight();

                if (playSound && Application.isPlaying)
                {
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetFlashlightClickClip(false), 0.85f);
                }
                return true;
            }
        }

        private void SyncDoorLightsFromFlashlight()
        {
            if (!DoorSystemManager.HasInstance) return;
            for (int i = 0; i < 4; i++)
            {
                var door = DoorSystemManager.Instance.GetDoor(i);
                if (door != null)
                {
                    bool shouldLight = _isFlashlightOn && _flashlightDoorIndex == i;
                    door.SetLight(shouldLight, playSound: false);
                }
            }
        }

        public void ToggleMonitor()
        {
            SetMonitorState(!_isMonitorOpen);
        }

        public void SetMonitorState(bool open)
        {
            if (open)
            {
                if (_isMaskEquipped || !IsAtDirectionalStation || _isMovingStation || _isRotating)
                {
                    return;
                }
                SetFlashlight(false, playSound: false);
            }

            _isMonitorOpen = open;

            if (CameraMonitorSystem.HasInstance)
            {
                if (open)
                {
                    CameraMonitorSystem.Instance.OpenLocalStationMonitor((int)_currentDirection);
                }
                else if (CameraMonitorSystem.Instance.IsMonitorRaised)
                {
                    CameraMonitorSystem.Instance.SetMonitorRaised(false);
                }
            }
        }
        #endregion

        #region Central Office 4-Direction Head Turning (Disabled Inside Dark Rooms!)
        private void HandleKeyboardInput()
        {
            if (_justClosedMonitorThisFrame || _isRotating || _isMovingStation || _isMaskEquipped) return;

            var keyboard = Keyboard.current;
            bool turnLeft = false;
            bool turnRight = false;
            bool turnBack = false;
            bool turnCenter = false;

            if (keyboard != null)
            {
                turnLeft = keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame;
                turnRight = keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;
                turnBack = keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame;
                turnCenter = keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame;
            }

#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!turnLeft && (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))) turnLeft = true;
            if (!turnRight && (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))) turnRight = true;
            if (!turnBack && (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))) turnBack = true;
            if (!turnCenter && (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))) turnCenter = true;
#endif

            // Inside a Dark Room: NO head-turning (fixed 3-direction depth room POV)!
            // Pressing S steps back out of the Dark Room into the Central Office.
            if (IsAtDirectionalStation)
            {
                if (turnBack)
                {
                    ReturnToCentralOffice();
                }
                return;
            }

            // Inside the Central Office: original 4-direction head-turning!
            if (turnLeft) RequestTurn(-1);
            else if (turnRight) RequestTurn(1);
            else if (turnBack) TurnToDirection(OfficeViewDirection.Back);
            else if (turnCenter) TurnToDirection(OfficeViewDirection.Center);
        }

        public void LookInDirection(OfficeViewDirection direction)
        {
            if (IsAtDirectionalStation || _isMaskEquipped) return;
            TurnToDirection(direction);
        }

        private void RequestTurn(int delta)
        {
            if (_isRotating || _isMovingStation || IsAtDirectionalStation || _isMaskEquipped) return;

            int nextIdx = ((int)_currentDirection + (delta < 0 ? 3 : 1)) & 3;
            TurnToDirection((OfficeViewDirection)nextIdx);
        }

        public void TurnToDirection(OfficeViewDirection direction)
        {
            if (_isRotating || _isMovingStation || IsAtDirectionalStation || _currentDirection == direction) return;

            RegisterPlayerAction();
            OfficeViewDirection from = _currentDirection;
            _currentDirection = direction;

            float targetY = TargetYRotations[(int)direction];
            float duration = (from == OfficeViewDirection.Back || direction == OfficeViewDirection.Back)
                ? _backTurnDuration
                : _turnDuration;

            if (_rotationRoutine != null) StopCoroutine(_rotationRoutine);
            _rotationRoutine = StartCoroutine(SmoothRotateRoutine(targetY, duration));
        }

        private IEnumerator SmoothRotateRoutine(float targetY, float duration)
        {
            _isRotating = true;
            _rotationWatchdogTimer = 0f;
            ResolveCameraRefs();

            Quaternion startRot = _cameraTransform != null ? _cameraTransform.localRotation : Quaternion.identity;
            Quaternion targetRot = Quaternion.Euler(0f, targetY, 0f);
            duration = Mathf.Max(0.06f, duration);

            float elapsed = 0f;
            try
            {
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                    if (_cameraTransform != null)
                    {
                        _cameraTransform.localRotation = Quaternion.Slerp(startRot, targetRot, t);
                    }
                    yield return null;
                }

                if (_cameraTransform != null)
                {
                    _cameraTransform.localRotation = targetRot;
                }
            }
            finally
            {
                _isRotating = false;
                _rotationRoutine = null;
                _rotationWatchdogTimer = 0f;
            }
        }

        public void ForceFinishRotation()
        {
            if (_rotationRoutine != null)
            {
                StopCoroutine(_rotationRoutine);
                _rotationRoutine = null;
            }
            _isRotating = false;
            _rotationWatchdogTimer = 0f;
            float targetY = TargetYRotations[(int)_currentDirection];
            ResolveCameraRefs();
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = Quaternion.Euler(0f, targetY, 0f);
            }
        }

        public void ApplyOrientationImmediate(OfficeViewDirection direction)
        {
            if (_rotationRoutine != null)
            {
                StopCoroutine(_rotationRoutine);
                _rotationRoutine = null;
                _isRotating = false;
            }
            _currentDirection = direction;
            float targetY = TargetYRotations[(int)direction];
            ResolveCameraRefs();
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = Quaternion.Euler(0f, targetY, 0f);
            }
        }
        #endregion
    }
}
