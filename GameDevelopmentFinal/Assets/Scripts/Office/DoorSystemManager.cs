using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;

namespace Tylerland.Office
{
    /// <summary>
    /// Section 4.3: Door System Coordinator.
    /// Manages the 4 office security doors:
    /// Door 0: Left (Shark)
    /// Door 1: Center (Tyler)
    /// Door 2: Right (Eagle)
    /// Door 3: Back (Snake)
    /// Provides hotkey mapping (1-4 or 'E' for currently faced door).
    /// </summary>
    public class DoorSystemManager : Singleton<DoorSystemManager>
    {
        protected override bool PersistAcrossScenes => false;

        [Header("Door References (Left=0, Center=1, Right=2, Back=3)")]
        [Tooltip("The 4 DoorController instances in the scene")]
        [SerializeField] private DoorController[] _doors = new DoorController[4];

        [Header("Interaction Settings")]
        [Tooltip("Allow pressing 'E' to toggle the door the player is currently facing in 3D")]
        [SerializeField] private bool _allowFacingInteraction = true;

        private void Start()
        {
            AutoFindDoorsIfEmpty();
            GameEvents.OnNightStarted += HandleNightStarted;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightStarted -= HandleNightStarted;
        }

        private void HandleNightStarted(int night)
        {
            RefreshAllUpgradesAndResetForNight();
        }

        public void RefreshAllUpgradesAndResetForNight()
        {
            AutoFindDoorsIfEmpty();
            if (_doors == null) return;
            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null)
                {
                    _doors[i].ApplyUpgradeModifiers();
                    _doors[i].ResetDoor();
                }
            }
        }

        public void RepairAllDoors()
        {
            AutoFindDoorsIfEmpty();
            if (_doors == null) return;
            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null)
                {
                    _doors[i].ApplyUpgradeModifiers();
                    _doors[i].RepairDoor();
                }
            }
        }

        public void ApplyUpgradesToAllDoors()
        {
            AutoFindDoorsIfEmpty();
            if (_doors == null) return;
            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null)
                {
                    _doors[i].ApplyUpgradeModifiers();
                }
            }
        }

        private void Update()
        {
            if (!GameStateRules.IsGameplayActive(GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive))
                return;
            if (Time.timeScale <= 0f)
                return;

            HandleDoorHotkeys();
        }

        private void HandleDoorHotkeys()
        {
            // Block door/flashlight/repair hotkeys while a QTE is running, monitor is raised, or player is masked/at central desk
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive) return;
            if (CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.IsMonitorRaised) return;
            if (!PlayerViewController.HasInstance) return;

            var pvc = PlayerViewController.Instance;
            if (pvc.IsMaskEquipped || pvc.IsMovingStation || pvc.IsRotating) return;

            var keyboard = Keyboard.current;
            bool kE = false, kF = false, kR = false;

            if (keyboard != null)
            {
                kE = keyboard.eKey.wasPressedThisFrame;
                kF = keyboard.fKey.wasPressedThisFrame;
                kR = keyboard.rKey.wasPressedThisFrame;
            }

#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!kE && Input.GetKeyDown(KeyCode.E)) kE = true;
            if (!kF && Input.GetKeyDown(KeyCode.F)) kF = true;
            if (!kR && Input.GetKeyDown(KeyCode.R)) kR = true;
#endif

            // GDD p.5: Local iron door ('E'), portable flashlight ('F'), and Late Repair Kit ('R') operate at a Directional Station
            if (_allowFacingInteraction && kE)
            {
                if (pvc.IsAtDirectionalStation)
                {
                    pvc.RegisterPlayerAction();
                    ToggleDoor((int)pvc.CurrentDirection);
                }
            }

            if (kF)
            {
                pvc.ToggleFlashlight();
            }

            // GDD p.7 & p.31 N02 Late Repair Kit ('R'): Restores an INTACT door once after 3 AM (never revives broken doors)
            if (kR && pvc.IsAtDirectionalStation)
            {
                TryUseLateRepairKit((int)pvc.CurrentDirection);
            }
        }

        public bool TryUseLateRepairKit(int doorIndex)
        {
            if (!RunManager.HasInstance || !NightClock.HasInstance) return false;
            if (NightClock.Instance.CurrentHourProgress < 3.0f) return false;

            var door = GetDoor(doorIndex);
            if (door == null || door.IsBroken) return false; // Never consume kit on a broken door!

            if (RunManager.Instance.TryConsumeLateRepairKit(out float restoreFraction))
            {
                if (PlayerViewController.HasInstance) PlayerViewController.Instance.RegisterPlayerAction();
                return door.RestoreDurabilityPercent(restoreFraction);
            }
            return false;
        }

        public void ToggleDoorLight(int doorIndex)
        {
            // Fixed door lights removed (30 Nov 2026 GDD): wall light button activates the guard's portable flashlight at that station!
            if (PlayerViewController.HasInstance)
            {
                if (!PlayerViewController.Instance.IsAtStation(doorIndex)) return;
                PlayerViewController.Instance.ToggleFlashlight();
            }
        }

        public void ToggleDoor(int doorIndex)
        {
            if (PlayerViewController.HasInstance)
            {
                if (PlayerViewController.Instance.IsMaskEquipped || !PlayerViewController.Instance.IsAtStation(doorIndex))
                    return;
                PlayerViewController.Instance.RegisterPlayerAction();
            }

            var door = GetDoor(doorIndex);
            if (door != null)
            {
                door.ToggleDoor();
            }
        }

        public DoorController GetDoor(int index)
        {
            if (_doors != null && index >= 0 && index < _doors.Length)
            {
                return _doors[index];
            }
            return null;
        }

        public bool IsDoorClosed(int doorIndex)
        {
            var door = GetDoor(doorIndex);
            return door != null && door.IsClosed;
        }

        public bool IsDoorBlocking(int doorIndex)
        {
            var door = GetDoor(doorIndex);
            return door != null && door.IsBlocking;
        }

        public bool TryBlockAnimatronic(int doorIndex, string animatronicId)
        {
            var door = GetDoor(doorIndex);
            if (door != null)
            {
                return door.TryBlockAttack(animatronicId);
            }
            return false;
        }

        [ContextMenu("Auto-Find Doors in Scene")]
        public void AutoFindDoorsIfEmpty()
        {
            bool anyMissing = _doors == null || _doors.Length < 4;
            if (!anyMissing)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (_doors[i] == null)
                    {
                        anyMissing = true;
                        break;
                    }
                }
            }
            if (!anyMissing) return;

            if (_doors == null || _doors.Length != 4) _doors = new DoorController[4];
            var foundDoors = FindObjectsByType<DoorController>(FindObjectsSortMode.None);
            foreach (var d in foundDoors)
            {
                if (d.DoorIndex >= 0 && d.DoorIndex < _doors.Length)
                {
                    _doors[d.DoorIndex] = d;
                }
            }
        }
    }
}
