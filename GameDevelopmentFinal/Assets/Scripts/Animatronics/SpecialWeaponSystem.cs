using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;
using Tylerland.Office;

namespace Tylerland.Animatronics
{
    /// <summary>
    /// Section 4.1.2 & 4.7 GDD: Permanent Weapons & Nightmare Transformations.
    /// Each character-specific minigame permanently unlocks a special weapon (stored in MetaProgressionManager),
    /// with 1 use restored every run:
    /// - Door 0 (LEFT  - Erle the Eagle):   "Electric Gun" -> Triggers Nightmare Erle (Good Cop / Bad Cop, 12s window)
    /// - Door 1 (CENTER - Tyler the Lion):  "Shotgun"      -> Triggers Nightmare Tyler (Destroys CAM 02, halts attacks tonight)
    /// - Door 2 (RIGHT - Orville the Orca): "Harpoon"      -> Triggers Nightmare Orville (Watching CAM 03 advances him)
    /// - Door 3 (REAR  - Sandy the Snake):  "Spiked Mace"  -> Triggers Nightmare Sandy (5 stages, Decoy Shells, 8s window)
    /// TRUE ENDING RULE: Transform all FOUR regular animatronics into Nightmare forms within the SAME run!
    /// </summary>
    public class SpecialWeaponSystem : Singleton<SpecialWeaponSystem>
    {
        protected override bool PersistAcrossScenes => false;
        [Header("Settings")]
        [Tooltip("Leave false for GDD progression (weapons unlock via Nights 1-4 character minigames). Enable only for quick sandbox testing.")]
        [SerializeField] private bool _unlockStarterWeaponsForTesting = false;

        private string _lastStatusMessage = "";
        private float _statusMessageTimer = 0f;

        public string LastStatusMessage => _statusMessageTimer > 0f ? _lastStatusMessage : "";

        private void Start()
        {
            if (_unlockStarterWeaponsForTesting && RunManager.HasInstance)
            {
                GrantAllWeapons();
            }
        }

        private void Update()
        {
            if (_statusMessageTimer > 0f)
            {
                _statusMessageTimer -= Time.deltaTime;
            }

            var flowState = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;
            if (!GameStateRules.IsGameplayActive(flowState) || Time.timeScale <= 0f) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // 'Q' Key: Fire Special Weapon at the currently faced doorway!
            if (keyboard.qKey.wasPressedThisFrame)
            {
                int facedDoor = PlayerViewController.HasInstance
                    ? (int)PlayerViewController.Instance.CurrentDirection
                    : 1;
                TryUseWeaponAtDoor(facedDoor);
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // 'G' Key (Cheat): Permanently unlock & restore all 4 counter-weapons
            if (keyboard.gKey.wasPressedThisFrame)
            {
                GrantAllWeapons();
                ShowStatus("[CHEAT] Unlocked & restored all 4 Special Weapons (Electric Gun, Shotgun, Harpoon, Spiked Mace)!");
                var overlay = FindFirstObjectByType<CoreDebugOverlay>();
                if (overlay != null) overlay.ShowCheatToast("[CHEAT] Unlocked & Restored All 4 Weapons!");
            }
#endif
        }

        public const string FinalBossWeaponId = "Soul Breaker";
        private static readonly string[] AllWeapons = { "Electric Gun", "Shotgun", "Harpoon", "Spiked Mace" };

        [ContextMenu("Unlock & Grant All 4 Weapons")]
        public void GrantAllWeapons()
        {
            if (!RunManager.HasInstance) return;
            for (int i = 0; i < AllWeapons.Length; i++)
            {
                string w = AllWeapons[i];
                if (MetaProgressionManager.HasInstance)
                {
                    MetaProgressionManager.Instance.UnlockSoulItem(w);
                }
                if (!RunManager.Instance.State.weaponsOwned.Contains(w) && !RunManager.Instance.State.weaponsUsed.Contains(w))
                {
                    RunManager.Instance.AddWeapon(w);
                }
            }
        }

        /// <summary>
        /// Permanently unlocks a weapon from a post-night minigame so it is available (1 use per run) in all future runs.
        /// </summary>
        public void UnlockWeaponFromMinigame(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return;
            if (MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockSoulItem(weaponId);
            }
            if (RunManager.HasInstance && !RunManager.Instance.State.weaponsOwned.Contains(weaponId) && !RunManager.Instance.State.weaponsUsed.Contains(weaponId))
            {
                RunManager.Instance.AddWeapon(weaponId);
            }
            ShowStatus($"★ Permanently Unlocked Weapon: {weaponId} (1 use per run)!");
        }

        /// <summary>
        /// Deploys the matching counter-weapon against an animatronic attacking the specified doorway.
        /// Interrupts the attack, causes visible damage (reducing salary), and triggers its Nightmare state!
        /// </summary>
        public bool TryUseWeaponAtDoor(int doorIndex)
        {
            if (!AnimatronicManager.HasInstance || !RunManager.HasInstance) return false;

            // 30 Nov GDD: Weapons cannot be fired while wearing the Central Desk Mask or while seated at the Central Desk.
            if (PlayerViewController.HasInstance)
            {
                if (PlayerViewController.Instance.IsMaskEquipped)
                {
                    ShowStatus("Remove your Mask [X] before firing a weapon!");
                    return false;
                }
                if (!PlayerViewController.Instance.IsAtStation(doorIndex))
                {
                    ShowStatus("Enter the Dark Room [W] to fire at this doorway!");
                    return false;
                }
            }

            // GDD §8 Night 6 — Vessel Boss Fight: fire matching refreshed weapon to sever each of Vessel's 4 components
            if (BossController.HasInstance && BossController.Instance.IsNight6VesselActive)
            {
                string neededWeapon = GetDefaultWeaponForDoor(doorIndex);
                if (BossController.Instance.TryRemoveVesselComponent(doorIndex, neededWeapon, out string bossMsg))
                {
                    ShowStatus(bossMsg);
                    return true;
                }
                ShowStatus(bossMsg);
                return false;
            }

            // Night 7 — True Vessel Boss Fight: automatically uses the Night 7 Final Weapon ('Soul Breaker') at ANY doorway
            if (BossController.HasInstance && BossController.Instance.IsNight7TrueVesselActive)
            {
                bool fired = BossController.Instance.TryFireSoulBreakerAtDoor(doorIndex, out string bossMsg);
                ShowStatus(bossMsg);
                return fired;
            }

            var unit = AnimatronicManager.Instance.GetAnimatronicAtDoorBlindspot(doorIndex);
            if (unit == null)
            {
                ShowStatus("No animatronic attacking this doorway to use a weapon on!");
                return false;
            }

            string requiredWeapon = unit.Config != null && !string.IsNullOrEmpty(unit.Config.counterWeaponId)
                ? unit.Config.counterWeaponId
                : GetDefaultWeaponForDoor(doorIndex);

            if (RunManager.Instance.State.HasUsedWeaponThisRun(requiredWeapon))
            {
                ShowStatus($"{requiredWeapon} already spent for this run! Restores next run (and refreshes for Night 6 Vessel).");
                return false;
            }

            if (RunManager.Instance.State.HasBeenShot(unit.AnimatronicId))
            {
                ShowStatus($"{unit.DisplayName} is already damaged (Shattered / Nightmare)!");
                return false;
            }

            if (!RunManager.Instance.State.weaponsOwned.Contains(requiredWeapon))
            {
                ShowStatus($"Locked: '{requiredWeapon}'! Unlock it in the Soul Coin Shop or Between-Nights Minigame.");
                return false;
            }

            // 1. Consume the 1-per-run weapon use
            RunManager.Instance.UseWeapon(requiredWeapon);

            // 2. Interrupt active kill countdown in AttackResolver
            if (AttackResolver.HasInstance)
            {
                AttackResolver.Instance.CancelThreatForAnimatronic(unit.AnimatronicId);
            }

            // 3. Inflict damage -> enters Shattered state tonight, Nightmare activates next night (GDD §2.3 & §4.1.3)
            //    Soul Coin reward is awarded cleanly by MetaProgressionManager upon surviving the night (no double-award).
            int shotNight = RunManager.Instance.CurrentNight;
            RunManager.Instance.InflictDamage(unit.AnimatronicId, 1);
            RunManager.Instance.MarkAnimatronicShot(unit.AnimatronicId, shotNight);
            unit.OnHitBySpecialWeapon();
            unit.RecalculateEffectiveAI(NightClock.HasInstance ? NightClock.Instance.HourBlendFactor : 0f);

            string msg = $"Fired {requiredWeapon} (SPENT FOR RUN) at {unit.DisplayName}! SHATTERED tonight -> NIGHTMARE on Night {shotNight + 1}!";
            if (RunManager.Instance.State.AllFourNightmaresActive)
            {
                msg = "ALL 4 NIGHTMARES ACTIVE IN THIS RUN! TRUE ENDING ROUTE UNLOCKED!";
            }

            ShowStatus(msg);
            Debug.LogWarning($"[SpecialWeaponSystem] {msg}");
            return true;
        }

        public static string GetDefaultWeaponForDoor(int doorIndex)
        {
            switch (doorIndex)
            {
                case 0: return "Electric Gun"; // Left Door (Erle the Eagle)
                case 1: return "Shotgun";      // Center Door (Tyler the Lion)
                case 2: return "Harpoon";      // Right Door (Orville the Orca)
                case 3: return "Spiked Mace";  // Rear Door (Sandy the Snake)
                default: return "Shotgun";
            }
        }

        private void ShowStatus(string msg)
        {
            _lastStatusMessage = msg;
            _statusMessageTimer = 4.5f;
        }
    }
}
