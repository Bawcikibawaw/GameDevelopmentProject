using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Tylerland.Config;

namespace Tylerland.Core
{
    /// <summary>
    /// Unified single-source-of-truth form state for every animatronic across all systems.
    /// </summary>
    public enum AnimatronicForm
    {
        Normal = 0,
        Shattered = 1,
        Nightmare = 2
    }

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
        public List<string> damagedAnimatronicsThisNight = new List<string>();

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
            damagedAnimatronicsThisNight.Clear();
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
        /// Single-source-of-truth form evaluation for any animatronic on a given night:
        /// Normal -> Shattered (same night weapon hit) -> Nightmare (all subsequent nights in the run).
        /// </summary>
        public AnimatronicForm GetAnimatronicForm(string animatronicId, int nightNumber)
        {
            int shotNight = GetShotNight(animatronicId);
            if (shotNight > 0)
            {
                return nightNumber > shotNight ? AnimatronicForm.Nightmare : AnimatronicForm.Shattered;
            }
            return GetAnimatronicDamage(animatronicId) > 0 ? AnimatronicForm.Nightmare : AnimatronicForm.Normal;
        }

        public AnimatronicForm GetAnimatronicForm(string animatronicId) => GetAnimatronicForm(animatronicId, currentNight);

        /// <summary>
        /// GDD §2.3 & §4.1.3: True during the SAME night the animatronic was hit by its special weapon (Shattered intermediate state).
        /// </summary>
        public bool IsShatteredState(string animatronicId, int nightNumber)
        {
            return GetAnimatronicForm(animatronicId, nightNumber) == AnimatronicForm.Shattered;
        }

        public bool IsShatteredState(string animatronicId) => IsShatteredState(animatronicId, currentNight);

        /// <summary>
        /// GDD §2.3 & §4.1.3: True starting on the FOLLOWING night after being hit (Nightmare form with unique gimmick).
        /// </summary>
        public bool IsNightmareState(string animatronicId, int nightNumber)
        {
            return GetAnimatronicForm(animatronicId, nightNumber) == AnimatronicForm.Nightmare;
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
        private const string ACTIVE_RUN_FILE_NAME = "tylerland_active_run.json";

        // Start-of-night JSON snapshot so RestartCurrentNight cleanly rolls back mid-night weapon hits & damage
        private string _nightStartSnapshotJson = null;
        private int _nightStartSnapshotNight = -1;
        private SalaryBreakdown? _lastSalaryBreakdown;

        public SalaryBreakdown? LastSalaryBreakdown => _lastSalaryBreakdown;
        public static string ActiveRunSavePath => Path.Combine(Application.persistentDataPath, ACTIVE_RUN_FILE_NAME);

        public static bool TryLoadActiveRunFromDisk(out RunState loadedState)
        {
            loadedState = null;
            try
            {
                string path = ActiveRunSavePath;
                if (!File.Exists(path)) return false;

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;

                var parsed = JsonUtility.FromJson<RunState>(json);
                if (parsed == null || parsed.currentNight < 1 || parsed.currentNight > 7) return false;

                if (parsed.upgrades == null) parsed.upgrades = new List<string>();
                if (parsed.weaponsOwned == null) parsed.weaponsOwned = new List<string>();
                if (parsed.weaponsUsed == null) parsed.weaponsUsed = new List<string>();
                if (parsed.damagedAnimatronicsThisNight == null) parsed.damagedAnimatronicsThisNight = new List<string>();
                if (parsed.nightHistory == null) parsed.nightHistory = new List<NightHistoryEntry>();

                loadedState = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RunManager] Failed to read active run save: {ex.Message}");
                return false;
            }
        }

        public static void ClearSavedActiveRun()
        {
            try
            {
                string path = ActiveRunSavePath;
                if (File.Exists(path))
                {
                    File.Delete(path);
                    Debug.Log("[RunManager] Cleared saved active run from disk.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RunManager] Failed to delete active run save: {ex.Message}");
            }
        }

        public void SaveActiveRunToDisk(int? nightOverride = null)
        {
            try
            {
                // Clone via JSON so overriding currentNight or zeroing mid-night counters never mutates live _runState
                string raw = JsonUtility.ToJson(_runState);
                var copy = JsonUtility.FromJson<RunState>(raw);
                if (copy == null) return;

                if (nightOverride.HasValue)
                {
                    copy.currentNight = Mathf.Clamp(nightOverride.Value, 1, 7);
                }
                copy.damageDealtThisNight = 0;
                if (copy.damagedAnimatronicsThisNight != null) copy.damagedAnimatronicsThisNight.Clear();
                copy.lateRepairKitUsedThisNight = false;

                File.WriteAllText(ActiveRunSavePath, JsonUtility.ToJson(copy, true));
                Debug.Log($"[RunManager] Saved active run to disk (Night {copy.currentNight}, Money=${copy.money}, Upgrades={copy.upgrades.Count}, Weapons={copy.weaponsOwned.Count}, Damage=[T:{copy.damageTyler}/S:{copy.damageSnake}/O:{copy.damageShark}/E:{copy.damageEagle}]).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RunManager] Failed to save active run: {ex.Message}");
            }
        }

        public bool LoadActiveRunFromDisk()
        {
            if (!TryLoadActiveRunFromDisk(out RunState loaded)) return false;

            _runState = loaded;
            ClearNightDamageCounters();
            _runState.lateRepairKitUsedThisNight = false;
            if (_runState.rngSeed != 0)
            {
                UnityEngine.Random.InitState(_runState.rngSeed);
            }
            RestoreUnlockedWeaponsFromMeta();
            CaptureNightStartSnapshot();

            Debug.Log($"[RunManager] Loaded saved active run: Night {_runState.currentNight}, Money=${_runState.money}, Upgrades={_runState.upgrades.Count}, WeaponsOwned={_runState.weaponsOwned.Count}, WeaponsUsed={_runState.weaponsUsed.Count}.");
            return true;
        }

        private void SaveBetweenNightsProgressIfApplicable()
        {
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.CurrentState == GameState.NightEnd)
            {
                if (_runState.currentNight < TotalNights)
                {
                    SaveActiveRunToDisk(nightOverride: _runState.currentNight + 1);
                }
            }
        }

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
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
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
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnRunReset -= HandleRunReset;
        }

        public void ClearNightDamageCounters()
        {
            _runState.damageDealtThisNight = 0;
            if (_runState.damagedAnimatronicsThisNight == null)
                _runState.damagedAnimatronicsThisNight = new List<string>();
            else
                _runState.damagedAnimatronicsThisNight.Clear();
        }

        public void CaptureNightStartSnapshot()
        {
            _nightStartSnapshotNight = _runState.currentNight;
            _nightStartSnapshotJson = JsonUtility.ToJson(_runState);
        }

        public void RestoreNightStartSnapshot()
        {
            if (!string.IsNullOrEmpty(_nightStartSnapshotJson) && _nightStartSnapshotNight == _runState.currentNight)
            {
                var restored = JsonUtility.FromJson<RunState>(_nightStartSnapshotJson);
                if (restored != null)
                {
                    _runState = restored;
                    ClearNightDamageCounters();
                    _runState.lateRepairKitUsedThisNight = false;
                    Debug.Log($"[RunManager] Restored clean start-of-night snapshot for Night {_runState.currentNight}.");
                    return;
                }
            }
            ClearNightDamageCounters();
            _runState.lateRepairKitUsedThisNight = false;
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
            ClearNightDamageCounters();
            _runState.lateRepairKitUsedThisNight = false;
            _lastSalaryBreakdown = null;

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

            // Capture clean start-of-night state AFTER any start-of-night grants/resets so RestartCurrentNight rolls back cleanly
            CaptureNightStartSnapshot();
            // Persist active run checkpoint to disk so CONTINUE always resumes this exact night with all player & animatronic stats
            SaveActiveRunToDisk(nightNumber);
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
            // Prevent double-click / concurrent transition races from incrementing currentNight twice
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsTransitioning)
            {
                Debug.LogWarning("[RunManager] Ignored AdvanceToNextNight() while transition is already in progress.");
                return;
            }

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
            SaveBetweenNightsProgressIfApplicable();
            return true;
        }

        public void AddUpgrade(string upgradeId)
        {
            if (!_runState.upgrades.Contains(upgradeId))
            {
                _runState.upgrades.Add(upgradeId);
                Debug.Log($"[RunManager] Acquired upgrade: {upgradeId}");
                SaveBetweenNightsProgressIfApplicable();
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
            SaveBetweenNightsProgressIfApplicable();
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

        private static string GetPrettyAnimatronicName(string animatronicId)
        {
            if (string.IsNullOrEmpty(animatronicId)) return "Animatronic";
            string lower = animatronicId.ToLowerInvariant();
            if (lower.Contains("sandy") || lower.Contains("snake")) return "Sandy";
            if (lower.Contains("orville") || lower.Contains("shark")) return "Orville";
            if (lower.Contains("erle") || lower.Contains("eagle")) return "Erle";
            if (lower.Contains("tyler")) return "Tyler";
            return animatronicId;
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
                if (_runState.damagedAnimatronicsThisNight == null)
                    _runState.damagedAnimatronicsThisNight = new List<string>();
                string pretty = GetPrettyAnimatronicName(animatronicId);
                if (!_runState.damagedAnimatronicsThisNight.Contains(pretty))
                {
                    _runState.damagedAnimatronicsThisNight.Add(pretty);
                }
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
        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            // Once we've finished OnNightCompleted (salary + Soul Coins already awarded) and entered NightEnd,
            // zero out per-night damage counters so they can never leak into a subsequent shift.
            if (newState == GameState.NightEnd)
            {
                ClearNightDamageCounters();
            }
            else if (newState == GameState.Victory)
            {
                // Run finished cleanly -> clear active run so Continue no longer points to the completed final night
                ClearSavedActiveRun();
            }
        }

        private void HandleNightCompleted(int night)
        {
            int damageThisNight = Mathf.Max(0, _runState.damageDealtThisNight);
            string damagedSummary = (damageThisNight > 0 && _runState.damagedAnimatronicsThisNight != null && _runState.damagedAnimatronicsThisNight.Count > 0)
                ? string.Join(", ", _runState.damagedAnimatronicsThisNight)
                : "";

            // Calculate salary if Economy config is assigned
            SalaryBreakdown breakdown;
            if (_economyConfig != null)
            {
                breakdown = _economyConfig.CalculateSalary(night, damageThisNight);
                breakdown.damagedSummary = damagedSummary;
            }
            else
            {
                // Fallback default
                int @base = 100 + (night - 1) * 50;
                breakdown = new SalaryBreakdown(night, @base, 0, 0, @base, damagedSummary);
            }

            _lastSalaryBreakdown = breakdown;
            AddMoney(breakdown.totalSalary);
            GameEvents.TriggerSalaryCalculated(breakdown);

            // Record history
            _runState.nightHistory.Add(new NightHistoryEntry(night, damageThisNight, 0f, 0, true));

            // Save next night's active run checkpoint (or clear active run if final night of this run was completed!)
            if (night >= TotalNights)
            {
                ClearSavedActiveRun();
            }
            else
            {
                SaveActiveRunToDisk(nightOverride: night + 1);
            }
        }

        private void HandlePlayerDied(string killer)
        {
            _runState.nightHistory.Add(new NightHistoryEntry(_runState.currentNight, 0, 0f, 0, false));
            // Death wipes the active roguelite run so Continue clears back to empty
            ClearSavedActiveRun();
        }

        private void HandleRunReset()
        {
            Debug.Log("[RunManager] Death / Reset event received. Clearing RunState!");
            ClearSavedActiveRun();
            StartNewRun();
        }
        #endregion
    }
}
