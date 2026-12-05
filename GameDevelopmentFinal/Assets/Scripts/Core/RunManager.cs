using System;
using System.Collections.Generic;
using UnityEngine;
using Tylerland.Config;

namespace Tylerland.Core
{
    /// <summary>
    /// Per-night performance statistics recorded at the end of each shift.
    /// </summary>
    [Serializable]
    public struct NightHistoryEntry
    {
        public int nightNumber;
        public int damageDealt;
        public float powerUsed;
        public int doorsClosed;
        public bool survived;

        public NightHistoryEntry(int night, int damage, float power, int doors, bool survived)
        {
            this.nightNumber = night;
            this.damageDealt = damage;
            this.powerUsed = power;
            this.doorsClosed = doors;
            this.survived = survived;
        }
    }

    /// <summary>
    /// Run state holding all roguelite data for the current active run.
    /// Crucial architecture rule: RunState is wiped on death / reset!
    /// </summary>
    [Serializable]
    public class RunState
    {
        public int currentNight = 1;
        public int money = 0;
        public List<string> upgrades = new List<string>();
        public List<string> weaponsOwned = new List<string>();
        public List<string> weaponsUsed = new List<string>();
        
        // Animatronic damage levels (0 = Intact, 1 = Cracked, 2 = Broken, 3 = Critical)
        public int damageTyler = 0;
        public int damageShark = 0;
        public int damageEagle = 0;
        public int damageSnake = 0;

        // Night on which each animatronic was shot (0 = never shot, 1..6 = Shattered on shot night, Nightmare on following nights)
        public int shotNightTyler = 0;
        public int shotNightShark = 0;
        public int shotNightEagle = 0;
        public int shotNightSnake = 0;

        // Damage levels inflicted specifically during the currently active night (for nightly salary repair deductions & Soul Coins)
        public int damageDealtThisNight = 0;

        // GDD §7 N02 Late Repair Kit: usable once per night after 3 AM
        public bool lateRepairKitUsedThisNight = false;

        // GDD §8 Boss progression (reset on death / new run per p.39)
        public bool hasCompletedCreateSequence = false;
        public bool hasTrueVesselWeapon = false;
        public bool trueEndingCompleted = false;

        public List<NightHistoryEntry> nightHistory = new List<NightHistoryEntry>();
        public int rngSeed;

        public void Reset(int newSeed)
        {
            currentNight = 1;
            money = 0;
            upgrades.Clear();
            weaponsOwned.Clear();
            weaponsUsed.Clear();
            damageTyler = 0;
            damageShark = 0;
            damageEagle = 0;
            damageSnake = 0;
            shotNightTyler = 0;
            shotNightShark = 0;
            shotNightEagle = 0;
            shotNightSnake = 0;
            damageDealtThisNight = 0;
            lateRepairKitUsedThisNight = false;
            hasCompletedCreateSequence = false;
            hasTrueVesselWeapon = false;
            trueEndingCompleted = false;
            nightHistory.Clear();
            rngSeed = newSeed;
        }

        public int GetTotalDamageDealt()
        {
            return damageTyler + damageShark + damageEagle + damageSnake;
        }

        private static int ResolveAnimatronicSlot(string animatronicId)
        {
            if (string.IsNullOrEmpty(animatronicId)) return -1;
            if (animatronicId.Equals("tyler", StringComparison.OrdinalIgnoreCase)) return 0;
            if (animatronicId.Equals("orville", StringComparison.OrdinalIgnoreCase) || animatronicId.Equals("shark", StringComparison.OrdinalIgnoreCase)) return 1;
            if (animatronicId.Equals("erle", StringComparison.OrdinalIgnoreCase) || animatronicId.Equals("eagle", StringComparison.OrdinalIgnoreCase)) return 2;
            if (animatronicId.Equals("sandy", StringComparison.OrdinalIgnoreCase) || animatronicId.Equals("snake", StringComparison.OrdinalIgnoreCase)) return 3;
            return -1;
        }

        public int GetAnimatronicDamage(string animatronicId)
        {
            switch (ResolveAnimatronicSlot(animatronicId))
            {
                case 0: return damageTyler;
                case 1: return damageShark;
                case 2: return damageEagle;
                case 3: return damageSnake;
                default: return 0;
            }
        }

        public void SetAnimatronicDamage(string animatronicId, int level)
        {
            level = Mathf.Clamp(level, 0, 3);
            switch (ResolveAnimatronicSlot(animatronicId))
            {
                case 0: damageTyler = level; break;
                case 1: damageShark = level; break;
                case 2: damageEagle = level; break;
                case 3: damageSnake = level; break;
            }
        }

        /// <summary>
        /// True if this animatronic has been damaged by its special weapon at any point in the current run (Shattered OR Nightmare).
        /// </summary>
        public bool HasBeenShot(string animatronicId)
        {
            return GetShotNight(animatronicId) > 0 || GetAnimatronicDamage(animatronicId) > 0;
        }

        /// <summary>
        /// GDD §2.3 & §4.1.3: True during the SAME night the animatronic was hit by its special weapon (Shattered intermediate state).
        /// </summary>
        public bool IsShatteredState(string animatronicId, int nightNumber)
        {
            int shotNight = GetShotNight(animatronicId);
            return shotNight > 0 && nightNumber <= shotNight;
        }

        public bool IsShatteredState(string animatronicId) => IsShatteredState(animatronicId, currentNight);

        /// <summary>
        /// GDD §2.3 & §4.1.3: True starting on the FOLLOWING night after being hit (Nightmare form with unique gimmick).
        /// </summary>
        public bool IsNightmareState(string animatronicId, int nightNumber)
        {
            int shotNight = GetShotNight(animatronicId);
            if (shotNight > 0) return nightNumber > shotNight;
            return GetAnimatronicDamage(animatronicId) > 0;
        }

        public bool IsNightmareState(string animatronicId) => IsNightmareState(animatronicId, currentNight);

        public int GetShotNight(string animatronicId)
        {
            switch (ResolveAnimatronicSlot(animatronicId))
            {
                case 0: return shotNightTyler;
                case 1: return shotNightShark;
                case 2: return shotNightEagle;
                case 3: return shotNightSnake;
                default: return 0;
            }
        }

        public void MarkShotOnNight(string animatronicId, int nightNumber)
        {
            nightNumber = Mathf.Max(1, nightNumber);
            switch (ResolveAnimatronicSlot(animatronicId))
            {
                case 0:
                    if (shotNightTyler <= 0) shotNightTyler = nightNumber;
                    if (damageTyler <= 0) damageTyler = 1;
                    break;
                case 1:
                    if (shotNightShark <= 0) shotNightShark = nightNumber;
                    if (damageShark <= 0) damageShark = 1;
                    break;
                case 2:
                    if (shotNightEagle <= 0) shotNightEagle = nightNumber;
                    if (damageEagle <= 0) damageEagle = 1;
                    break;
                case 3:
                    if (shotNightSnake <= 0) shotNightSnake = nightNumber;
                    if (damageSnake <= 0) damageSnake = 1;
                    break;
            }
        }

        /// <summary>
        /// Shattered / Nightmare escalation bonus:
        /// On shot night (Shattered): +2 AI aggression. On subsequent nights (Nightmare): +4, +7, +10, +13...
        /// </summary>
        public int GetNightmareNightBonus(string animatronicId, int nightNumber)
        {
            int shotNight = GetShotNight(animatronicId);
            if (shotNight <= 0)
            {
                return GetAnimatronicDamage(animatronicId) > 0 ? 4 : 0;
            }
            int nightsSinceShot = Mathf.Max(0, nightNumber - shotNight);
            return nightsSinceShot == 0 ? 2 : (1 + nightsSinceShot * 3);
        }

        public bool HasUsedWeaponThisRun(string weaponId)
        {
            return !string.IsNullOrEmpty(weaponId) && weaponsUsed.Contains(weaponId);
        }

        /// <summary>
        /// GDD §4.6 & §6 True Ending Rule:
        /// Returns true if all FOUR regular animatronics (Tyler, Orville, Sandy, Erle)
        /// have reached their Nightmare forms (shot on earlier nights) within the SAME run.
        /// </summary>
        public bool AllFourNightmaresActive =>
            IsNightmareState("tyler") && IsNightmareState("orville") && IsNightmareState("erle") && IsNightmareState("sandy");
    }

    /// <summary>
    /// Section 3.3: Run Manager (Roguelite Layer).
    /// Holds the active run data and manages death wipe vs night progression.
    /// </summary>
    public class RunManager : Singleton<RunManager>
    {
        [Header("Run Configuration")]
        [Tooltip("Standard 5-night shift cycle (extends to Night 6 Vessel & Night 7 True Vessel if all 4 Nightmares are encountered)")]
        [SerializeField] private int _totalNights = 5;

        [Tooltip("Default Economy config for salary and repair calculations")]
        [SerializeField] private EconomyConfig _economyConfig;

        [Header("Current Run State (Read Only)")]
        [SerializeField] private RunState _runState = new RunState();

        public RunState State => _runState;
        public int CurrentNight => _runState.currentNight;
        public int TotalNights => _runState.AllFourNightmaresActive ? Mathf.Max(_totalNights, 7) : _totalNights;
        public int Money => _runState.money;
        public EconomyConfig Economy => _economyConfig;

        public bool HasElectricBaton =>
            ShopCatalog.TryGetBestOwned(_runState.upgrades, ShopItemFamily.N04_ElectricBaton, out _, out _);

        public bool HasAvailableLateRepairKit =>
            !_runState.lateRepairKitUsedThisNight &&
            ShopCatalog.TryGetBestOwned(_runState.upgrades, ShopItemFamily.N02_LateRepairKit, out _, out _);

        private static readonly string[] AllSpecialWeapons = { "Electric Gun", "Shotgun", "Harpoon", "Spiked Mace" };

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicateInstance) return;
            if (_runState.rngSeed == 0)
            {
                StartNewRun();
            }
        }

        private void Start()
        {
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnNightCompleted += HandleNightCompleted;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnRunReset += HandleRunReset;

            // Ensure permanently unlocked weapons are restored even if MetaProgressionManager woke up after RunManager.Awake()
            RestoreUnlockedWeaponsFromMeta();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnNightCompleted -= HandleNightCompleted;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnRunReset -= HandleRunReset;
        }

        private void RestoreUnlockedWeaponsFromMeta()
        {
            if (!MetaProgressionManager.HasInstance) return;
            for (int i = 0; i < AllSpecialWeapons.Length; i++)
            {
                string w = AllSpecialWeapons[i];
                if (MetaProgressionManager.Instance.HasUnlockedSoulItem(w)
                    && !_runState.weaponsOwned.Contains(w)
                    && !_runState.weaponsUsed.Contains(w))
                {
                    _runState.weaponsOwned.Add(w);
                }
            }
        }

        private void HandleNightStarted(int nightNumber)
        {
            _runState.damageDealtThisNight = 0;
            _runState.lateRepairKitUsedThisNight = false;

            // GDD §4.1.2 & §8 Night 6: Separate refresh of all 4 special weapon uses specifically for Vessel boss fight
            if (nightNumber == 6)
            {
                RefreshWeaponsForNight6Vessel();
            }
            else if (nightNumber >= 7)
            {
                // Night 7 Final Boss Weapon ('Soul Breaker') automatically unlocks for True Vessel
                _runState.hasTrueVesselWeapon = true;
                if (!_runState.weaponsOwned.Contains(Tylerland.Animatronics.SpecialWeaponSystem.FinalBossWeaponId))
                {
                    _runState.weaponsOwned.Add(Tylerland.Animatronics.SpecialWeaponSystem.FinalBossWeaponId);
                }
            }

            if (nightNumber == 1 && MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockLoreFlag("CODEX_NIGHT_1");
            }
        }

        /// <summary>
        /// GDD §6 & §8 Night 6: Refreshes all 4 special weapon uses specifically for the Vessel encounter.
        /// </summary>
        public void RefreshWeaponsForNight6Vessel()
        {
            _runState.weaponsUsed.Clear();
            _runState.weaponsOwned.Clear();
            for (int i = 0; i < AllSpecialWeapons.Length; i++)
            {
                _runState.weaponsOwned.Add(AllSpecialWeapons[i]);
            }
            Debug.LogWarning("[RunManager] Night 6 Vessel: Refreshed all 4 Special Weapons!");
        }

        public void ConsumeElectricBaton()
        {
            for (int i = _runState.upgrades.Count - 1; i >= 0; i--)
            {
                if (_runState.upgrades[i].StartsWith("N04_", StringComparison.OrdinalIgnoreCase))
                {
                    _runState.upgrades.RemoveAt(i);
                    break;
                }
            }
        }

        public bool TryConsumeLateRepairKit(out float restoreFraction)
        {
            restoreFraction = 0f;
            if (_runState.lateRepairKitUsedThisNight) return false;
            if (!ShopCatalog.TryGetBestOwned(_runState.upgrades, ShopItemFamily.N02_LateRepairKit, out restoreFraction, out _))
                return false;

            _runState.lateRepairKitUsedThisNight = true;
            return true;
        }

        #region Run Controls
        /// <summary>
        /// Begins a brand new run from Night 1, resetting all run currency, damage, and Nightmare states,
        /// while restoring 1 use of each permanently unlocked special weapon (GDD §4.1.2 & §4.7).
        /// </summary>
        public void StartNewRun()
        {
            int seed = UnityEngine.Random.Range(100000, 999999);
            _runState.Reset(seed);
            UnityEngine.Random.InitState(seed);
            ShopCatalog.ResetNormalMarketCycle();

            // Restore 1 use of every permanently unlocked special weapon from MetaProgressionManager
            if (MetaProgressionManager.HasInstance)
            {
                RestoreUnlockedWeaponsFromMeta();
            }

            Debug.Log($"[RunManager] New run started. RNG Seed={seed}, Night={_runState.currentNight}, Restored Weapons={_runState.weaponsOwned.Count}");
        }

        /// <summary>
        /// Advances to the next night after salary and between-nights hub phases.
        /// </summary>
        public void AdvanceToNextNight()
        {
            if (_runState.currentNight >= TotalNights)
            {
                Debug.Log("[RunManager] Final Night survived! Run victory achieved!");
                GameEvents.TriggerRunWon();
                if (GameFlowManager.HasInstance)
                {
                    GameFlowManager.Instance.TransitionTo(GameState.Victory);
                }
                return;
            }

            _runState.currentNight++;
            Debug.Log($"[RunManager] Advancing to Night {_runState.currentNight} / {TotalNights}");
            GameEvents.TriggerNightStarted(_runState.currentNight);
        }
        #endregion

        #region Economy Operations
        public void AddMoney(int amount)
        {
            if (amount <= 0) return;
            _runState.money += amount;
            Debug.Log($"[RunManager] Added ${amount}. Total Money=${_runState.money}");
            GameEvents.TriggerMoneyChanged(_runState.money, amount);
        }

        public bool SpendMoney(int amount)
        {
            if (amount < 0 || _runState.money < amount)
            {
                Debug.LogWarning($"[RunManager] Cannot spend ${amount}. Current balance=${_runState.money}");
                return false;
            }

            _runState.money -= amount;
            Debug.Log($"[RunManager] Spent ${amount}. Remaining Money=${_runState.money}");
            GameEvents.TriggerMoneyChanged(_runState.money, -amount);
            return true;
        }

        public void AddUpgrade(string upgradeId)
        {
            if (!_runState.upgrades.Contains(upgradeId))
            {
                _runState.upgrades.Add(upgradeId);
                Debug.Log($"[RunManager] Acquired upgrade: {upgradeId}");
            }
        }

        public bool HasUpgrade(string upgradeId)
        {
            return _runState.upgrades.Contains(upgradeId);
        }

        public void AddWeapon(string weaponId)
        {
            _runState.weaponsOwned.Add(weaponId);
            Debug.Log($"[RunManager] Acquired weapon: {weaponId}");
        }

        public bool UseWeapon(string weaponId)
        {
            if (_runState.weaponsOwned.Remove(weaponId))
            {
                _runState.weaponsUsed.Add(weaponId);
                Debug.Log($"[RunManager] Expended one-use weapon: {weaponId}");
                return true;
            }
            return false;
        }

        public void InflictDamage(string animatronicId, int levels = 1)
        {
            int current = _runState.GetAnimatronicDamage(animatronicId);
            int updated = Mathf.Clamp(current + levels, 0, 3);
            int applied = updated - current;
            if (applied > 0)
            {
                _runState.SetAnimatronicDamage(animatronicId, updated);
                _runState.damageDealtThisNight += applied;
            }
            Debug.Log($"[RunManager] {animatronicId} damage increased to level {updated}/3 (this night: {_runState.damageDealtThisNight})");
        }

        public void MarkAnimatronicShot(string animatronicId, int nightNumber)
        {
            _runState.MarkShotOnNight(animatronicId, nightNumber);
            Debug.LogWarning($"[RunManager] {animatronicId} SHOT on Night {nightNumber}! Shattered for tonight, Nightmare active starting Night {nightNumber + 1}.");
        }
        #endregion

        #region Event Callbacks
        private void HandleNightCompleted(int night)
        {
            int damageThisNight = _runState.damageDealtThisNight;

            // Calculate salary if Economy config is assigned
            SalaryBreakdown breakdown;
            if (_economyConfig != null)
            {
                breakdown = _economyConfig.CalculateSalary(night, damageThisNight);
            }
            else
            {
                // Fallback default
                int @base = 100 + (night - 1) * 50;
                breakdown = new SalaryBreakdown(night, @base, 0, 0, @base);
            }

            AddMoney(breakdown.totalSalary);
            GameEvents.TriggerSalaryCalculated(breakdown);

            // Record history
            _runState.nightHistory.Add(new NightHistoryEntry(night, damageThisNight, 0f, 0, true));
        }

        private void HandlePlayerDied(string killer)
        {
            _runState.nightHistory.Add(new NightHistoryEntry(_runState.currentNight, 0, 0f, 0, false));
        }

        private void HandleRunReset()
        {
            Debug.Log("[RunManager] Death / Reset event received. Clearing RunState!");
            StartNewRun();
        }
        #endregion
    }
}
