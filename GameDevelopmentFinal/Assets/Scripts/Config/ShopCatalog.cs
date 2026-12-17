using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tylerland.Config
{
    public enum ShopItemFamily
    {
        // Normal Market — General Buffs & Debuffs
        N01_StaticFilter,
        N02_LateRepairKit,
        N03_DoorLubricant,
        N04_ElectricBaton,
        N05_RustyGears,
        N06_QuickHinge,

        // Normal Market — Character-Specific Counters
        N07_LooseConnections,
        N08_VisibleTraces,
        N09_CameraShyness,
        N10_DelayedAttack,
        N11_SlowReflexes,
        N12_FalseAuthority,
        N13_LongSleep,
        N14_LoudHunter,

        // Soul Shop — Permanent Upgrades (24 total: 6 per animatronic; never sells special weapons)
        S01_ReinforcedFrame,
        S02_CleanSignal,
        S03_PermanentServoDamage,
        S04_FastVideoLink,
        S05_SteelReflexes
    }

    public readonly struct ShopItemVariant
    {
        public readonly string Id;
        public readonly ShopItemFamily Family;
        public readonly int Tier; // 1..4 for Normal Market, 1..2 for Soul Shop
        public readonly bool IsSoulShop;
        public readonly string AnimatronicId;    // "sandy", "orville", "erle", "tyler"
        public readonly string AnimatronicLabel; // "Sandy", "Orville", "Erle", "Tyler"
        public readonly string FamilyName;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly int Cost;
        public readonly float Value;
        public readonly bool TargetsAnimatronicOnly; // True for speed debuffs (N05, S03) scoped to AnimatronicId

        public ShopItemVariant(
            string id,
            ShopItemFamily family,
            int tier,
            bool isSoulShop,
            string animatronicId,
            string animatronicLabel,
            string familyName,
            string description,
            int cost,
            float value,
            bool showRomanTier = true,
            bool targetsAnimatronicOnly = false)
        {
            Id = id;
            Family = family;
            Tier = tier;
            IsSoulShop = isSoulShop;
            AnimatronicId = animatronicId;
            AnimatronicLabel = animatronicLabel;
            FamilyName = familyName;
            DisplayName = showRomanTier ? $"{familyName} {ToRoman(tier)}" : familyName;
            Description = description;
            Cost = cost;
            Value = value;
            TargetsAnimatronicOnly = targetsAnimatronicOnly;
        }

        public static string ToRoman(int tier)
        {
            switch (tier)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                default: return tier.ToString();
            }
        }
    }

    public readonly struct CodexEntryDefinition
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly string Body;

        public CodexEntryDefinition(string id, string title, string subtitle, string body)
        {
            Id = id;
            Title = title;
            Subtitle = subtitle;
            Body = body;
        }
    }

    /// <summary>
    /// Shop Catalog & Nightly RNG Shuffle-Bag Cycle:
    /// - Normal Market (Mara's Shop): 80 total items (20 per animatronic: Sandy, Orville, Erle, Tyler), 5 offered per night.
    /// - Soul Shop: 24 total permanent items (6 per animatronic: Sandy, Orville, Erle, Tyler), 3 offered per night.
    /// Both shops cycle through their full shuffled pool across nights before repeating.
    /// </summary>
    public static class ShopCatalog
    {
        public const int NormalMarketTotalCount = 80;
        public const int NormalMarketPerAnimatronic = 20;
        public const int NormalMarketOffersPerNight = 5;

        public const int SoulShopTotalCount = 24;
        public const int SoulShopPerAnimatronic = 6;
        public const int SoulShopOffersPerNight = 3;

        private static readonly List<ShopItemVariant> _normalMarketPool = new List<ShopItemVariant>(NormalMarketTotalCount);
        private static readonly List<ShopItemVariant> _soulShopPool = new List<ShopItemVariant>(SoulShopTotalCount);
        private static readonly Dictionary<string, ShopItemVariant> _byId =
            new Dictionary<string, ShopItemVariant>(NormalMarketTotalCount + SoulShopTotalCount, StringComparer.OrdinalIgnoreCase);

        // RNG shuffle-bag cycle queues (per-animatronic bags for Normal Market 5x4=20/night and Soul Shop 3x4=12/night)
        private static readonly Dictionary<string, List<ShopItemVariant>> _normalCycleBagsByAnim =
            new Dictionary<string, List<ShopItemVariant>>(4, StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<ShopItemVariant>> _soulCycleBagsByAnim =
            new Dictionary<string, List<ShopItemVariant>>(4, StringComparer.OrdinalIgnoreCase);
        private static readonly List<ShopItemVariant> _normalCycleBag = new List<ShopItemVariant>(NormalMarketTotalCount);
        private static readonly List<ShopItemVariant> _soulCycleBag = new List<ShopItemVariant>(SoulShopTotalCount);

        private static bool _initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            _normalMarketPool.Clear();
            _soulShopPool.Clear();
            _byId.Clear();
            _normalCycleBagsByAnim.Clear();
            _soulCycleBagsByAnim.Clear();
            _normalCycleBag.Clear();
            _soulCycleBag.Clear();
        }

        public static IReadOnlyList<ShopItemVariant> NormalMarketPool { get { EnsureInitialized(); return _normalMarketPool; } }
        public static IReadOnlyList<ShopItemVariant> SoulShopPool { get { EnsureInitialized(); return _soulShopPool; } }

        public static readonly CodexEntryDefinition[] CodexEntries =
        {
            new CodexEntryDefinition(
                "CODEX_NIGHT_1",
                "Shift Log: Night 1",
                "Underground Maintenance Office",
                "The new security station was built beneath the main stage inside the old animatronic maintenance area. Management left the hanging ladder and stage lift intact, locking the guard between the mascots and the restaurant upstairs."),
            new CodexEntryDefinition(
                "CODEX_SANDY_NEWSPAPER",
                "Dallas County Gazette — Maintenance Accident at Reopened Tylerland",
                "May 12, 1988 • Unlocked via Sandy's Minigame",
                "Only months after its reopening, Tylerland: Animal Kingdom has reported a serious incident involving Sandy the Snake, its popular maintenance animatronic. Witnesses claim that Sandy repeatedly identified an employee's arm as a damaged mechanical component before attempting to repair it. \"She wasn't attacking him. She thought she was fixing him,\" an employee stated.\n\n[CONFIDENTIAL — UNIT S-01] Following severe structural damage, Sandy may leave deceptive copies of herself visible on surveillance cameras. The mask is no longer effective. Three separate bursts of bright light appear to interrupt her behavior. One flash is not enough."),
            new CodexEntryDefinition(
                "CODEX_ORVILLE_NEWSPAPER",
                "Dallas County Gazette — Medical Mascot Under Investigation",
                "August 3, 1988 • Unlocked via Orville's Minigame",
                "Several children were injured following a malfunction involving Orville the Orca, Tylerland's automated first-aid mascot. According to witnesses, the animatronic continued its medical procedures despite repeated attempts by employees to interrupt the treatment. \"He kept telling them everything would be all right. He never stopped smiling,\" one witness reported.\n\n[CONFIDENTIAL — UNIT O-02] Orville's damaged medical sensors display unusual reactions to surveillance. Watching him for too long accelerates his movement. Leaving him unobserved for extended periods is equally dangerous. Direct flashlight exposure provokes an immediate hostile response. Concealing the face with a mask appears to interrupt patient recognition. Do not let the doctor identify you."),
            new CodexEntryDefinition(
                "CODEX_ERLE_NEWSPAPER",
                "Dallas County Gazette — Tylerland Sheriff Linked to Fatal Incident",
                "February 17, 1989 • Unlocked via Erle's Minigame",
                "A fatal incident involving Sheriff Erle, Tylerland's law enforcement-themed animatronic, has raised further concerns regarding the restaurant's safety. Investigators believe that the animatronic incorrectly identified an individual as a criminal during a routine patrol. Employees reported that Erle repeatedly announced that a criminal had been apprehended, even after the incident had ended.\n\n[CONFIDENTIAL — UNIT E-03] Following severe damage, Erle appears to alternate between two behavioral routines. GOOD COP — Allow facial identification using a flashlight. BAD COP — Conceal your identity using the mask. The active routine can be identified through his voice. Listen carefully before responding. Not every sheriff wants to see your face."),
            new CodexEntryDefinition(
                "CODEX_TYLER_NEWSPAPER",
                "Dallas County Gazette — The End of an Animal Kingdom",
                "June 21, 1990 • Unlocked via Tyler's Minigame",
                "Tylerland: Animal Kingdom has announced its indefinite closure following a fatal incident involving its flagship animatronic, Tyler the Lion. Originally designed by the late Percival Summers, Tyler had remained the company's most recognizable character since 1978. Grail Robotics co-founder Elliot Mercer declined to discuss the future of the establishment. For now, the kingdom has fallen silent.\n\n[CONFIDENTIAL — UNIT T-04] Tyler no longer follows his original performance routine. Instead, he issues verbal commands: \"LOOK AT ME.\" (Use the flashlight), \"HIDE YOUR FACE.\" (Equip the mask), \"DON'T MOVE.\" (Remain completely still). Tyler may issue two consecutive commands; both must be followed in order. Do not interrupt his performance. LONG LIVE THE KING."),
            new CodexEntryDefinition(
                "CODEX_VESSEL_REVEAL",
                "Underground Record — CREATE",
                "Unlocked after Night 5 True Route",
                "\"WE ARE THE ONE. WE ARE TOGETHER. WE ARE PERCY. PERCIVAL SUMMERS.\" Beneath the four separate mascots lies a single fractured will attempting to reassemble itself and return above."),
            new CodexEntryDefinition(
                "CODEX_TRUE_ENDING",
                "Final Record — True Vessel",
                "Unlocked upon True Ending (Night 7)",
                "All four fractured components were severed from Vessel, exposing True Vessel beneath. Four critical strikes before 6:00 AM finally silenced the underground stage.")
        };

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _normalMarketPool.Clear();
            _soulShopPool.Clear();
            _byId.Clear();

            // =========================================================================
            // NORMAL MARKET (MARA'S SHOP): 80 ITEMS TOTAL (20 PER ANIMATRONIC)
            // 5 Buff/Debuff Families x 4 Tiers (I-IV) per animatronic = 20 each.
            // =========================================================================

            // --- 1. SANDY THE SNAKE (20 Normal items) ---
            AddNormal4Tier("NS01", "sandy", "Sandy", ShopItemFamily.N05_RustyGears, "Tangled Coils",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 55, 90, 130, 175 },
                v => $"Reduces Sandy's movement speed by -{Mathf.RoundToInt(v * 100f)}%.",
                targetsAnimatronicOnly: true);

            AddNormal4Tier("NS02", "sandy", "Sandy", ShopItemFamily.N07_LooseConnections, "Loose Connections",
                new[] { 21f, 23f, 25f, 27f }, new[] { 45, 75, 115, 160 },
                v => $"Extends Normal Sandy's rear-door attack response window to {v:F0} s.");

            AddNormal4Tier("NS03", "sandy", "Sandy", ShopItemFamily.N08_VisibleTraces, "Visible Traces",
                new[] { 18f, 15f, 11f, 8f }, new[] { 55, 90, 130, 180 },
                v => $"Reveals Nightmare Sandy's real silhouette every {v:F0} s on CAM 04.");

            AddNormal4Tier("NS04", "sandy", "Sandy", ShopItemFamily.N03_DoorLubricant, "Serpent Oil Lubricant",
                new[] { 0.05f, 0.08f, 0.11f, 0.14f }, new[] { 50, 85, 125, 170 },
                v => $"Increases maximum durability of all doors by +{Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NS05", "sandy", "Sandy", ShopItemFamily.N01_StaticFilter, "Coil Static Filter",
                new[] { 0.12f, 0.24f, 0.36f, 0.48f }, new[] { 45, 75, 115, 160 },
                v => $"Shortens camera-opening static duration by -{Mathf.RoundToInt(v * 100f)}%.");

            // --- 2. ORVILLE THE ORCA (20 Normal items) ---
            AddNormal4Tier("NO01", "orville", "Orville", ShopItemFamily.N05_RustyGears, "Corroded Fin Gears",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 55, 90, 130, 175 },
                v => $"Reduces Orville's movement speed by -{Mathf.RoundToInt(v * 100f)}%.",
                targetsAnimatronicOnly: true);

            AddNormal4Tier("NO02", "orville", "Orville", ShopItemFamily.N09_CameraShyness, "Camera Shyness",
                new[] { 0.83f, 0.86f, 0.89f, 0.92f }, new[] { 50, 80, 120, 165 },
                v => $"Raises Normal Orville's early-stage camera retreat probability to {Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NO03", "orville", "Orville", ShopItemFamily.N10_DelayedAttack, "Delayed Attack",
                new[] { 0.06f, 0.12f, 0.18f, 0.25f }, new[] { 55, 90, 130, 180 },
                v => $"Extends Nightmare Orville's unattended-camera attack threshold by +{Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NO04", "orville", "Orville", ShopItemFamily.N03_DoorLubricant, "Marine Door Sealant",
                new[] { 0.05f, 0.08f, 0.11f, 0.14f }, new[] { 50, 85, 125, 170 },
                v => $"Increases maximum durability of all doors by +{Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NO05", "orville", "Orville", ShopItemFamily.N02_LateRepairKit, "Med-Bay Repair Kit",
                new[] { 0.12f, 0.18f, 0.24f, 0.30f }, new[] { 55, 90, 135, 185 },
                v => $"Restores +{Mathf.RoundToInt(v * 100f)}% durability to an intact door once after 3 AM [Press R]. Never revives a broken door.");

            // --- 3. ERLE THE EAGLE (20 Normal items) ---
            AddNormal4Tier("NE01", "erle", "Erle", ShopItemFamily.N05_RustyGears, "Rusted Sheriff Spurs",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 55, 90, 130, 175 },
                v => $"Reduces Erle's movement speed by -{Mathf.RoundToInt(v * 100f)}%.",
                targetsAnimatronicOnly: true);

            AddNormal4Tier("NE02", "erle", "Erle", ShopItemFamily.N11_SlowReflexes, "Slow Reflexes",
                new[] { 13f, 15f, 16f, 18f }, new[] { 50, 85, 125, 170 },
                v => $"Extends Normal Erle's left-door attack response window to {v:F0} s.");

            AddNormal4Tier("NE03", "erle", "Erle", ShopItemFamily.N12_FalseAuthority, "False Authority",
                new[] { 0.7f, 1.4f, 2.0f, -1f }, new[] { 55, 90, 135, 195 },
                v => v < 0f
                    ? "Completely forgives the first wrongful left-door closure against Nightmare Erle."
                    : $"Grants {v:F1} s to reopen and correct the first wrongful left-door closure vs. Nightmare Erle.");

            AddNormal4Tier("NE04", "erle", "Erle", ShopItemFamily.N06_QuickHinge, "Sheriff's Quick Hinge",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 45, 75, 115, 160 },
                v => $"Reduces door closing time by -{Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NE05", "erle", "Erle", ShopItemFamily.N01_StaticFilter, "Patrol Signal Filter",
                new[] { 0.12f, 0.24f, 0.36f, 0.48f }, new[] { 45, 75, 115, 160 },
                v => $"Shortens camera-opening static duration by -{Mathf.RoundToInt(v * 100f)}%.");

            // --- 4. TYLER THE LION (20 Normal items) ---
            AddNormal4Tier("NT01", "tyler", "Tyler", ShopItemFamily.N05_RustyGears, "Heavy Stage Gears",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 55, 90, 130, 175 },
                v => $"Reduces Tyler's movement speed by -{Mathf.RoundToInt(v * 100f)}%.",
                targetsAnimatronicOnly: true);

            AddNormal4Tier("NT02", "tyler", "Tyler", ShopItemFamily.N13_LongSleep, "Long Sleep",
                new[] { 0.50f, 1.00f, 1.50f, 2.00f }, new[] { 55, 95, 140, 190 },
                v => $"Delays Normal Tyler's activation by +{v:0.##} in-game hours.");

            AddNormal4Tier("NT03", "tyler", "Tyler", ShopItemFamily.N14_LoudHunter, "Loud Hunter",
                new[] { 1.0f, 1.5f, 2.2f, 3.0f }, new[] { 50, 85, 125, 175 },
                v => $"Extends Nightmare Tyler's command obedience reaction window by +{v:0.#} s and clarifies his voice cues.");

            AddNormal4Tier("NT04", "tyler", "Tyler", ShopItemFamily.N06_QuickHinge, "Spotlight Quick Hinge",
                new[] { 0.06f, 0.12f, 0.18f, 0.24f }, new[] { 45, 75, 115, 160 },
                v => $"Reduces door closing time by -{Mathf.RoundToInt(v * 100f)}%.");

            AddNormal4Tier("NT05", "tyler", "Tyler", ShopItemFamily.N04_ElectricBaton, "Ringmaster Electric Baton",
                new[] { 0.10f, 0.20f, 0.30f, 0.40f }, new[] { 75, 115, 160, 210 },
                v => $"One emergency QTE save against a missed attack (+{Mathf.RoundToInt(v * 100f)}% QTE window).");

            // =========================================================================
            // SOUL SHOP: 24 PERMANENT ITEMS TOTAL (6 PER ANIMATRONIC — NO WEAPONS)
            // Each animatronic has the exact same 6 permanent buffs/debuffs (themed names):
            //   1-2: Permanent Servo Damage I & II (for that animatronic)
            //   3:   Reinforced Frame Relic (+5% permanent door durability, stacks up to +20%)
            //   4:   Clean Signal Relic     (-12% permanent camera static, stacks up to -48%)
            //   5:   Fast Video Link Relic  (-10% permanent cam-switch delay, stacks up to -40%)
            //   6:   Steel Reflexes Relic   (+6% permanent QTE window, stacks up to +24%)
            // =========================================================================
            AddSoulSetForAnimatronic(
                "SS", "sandy", "Sandy",
                servoName: "Sandy's Fractured Servo",
                frameName: "Serpent Iron Frame",
                signalName: "Workshop Clean Signal",
                videoName: "Backstage Video Link",
                reflexName: "Mechanic's Steel Reflex");

            AddSoulSetForAnimatronic(
                "SO", "orville", "Orville",
                servoName: "Orville's Fractured Servo",
                frameName: "Bulkhead Steel Frame",
                signalName: "Sonar Clean Signal",
                videoName: "Med-Bay Video Link",
                reflexName: "Surgeon's Steel Reflex");

            AddSoulSetForAnimatronic(
                "SE", "erle", "Erle",
                servoName: "Erle's Fractured Servo",
                frameName: "Precinct Vault Frame",
                signalName: "Dispatch Clean Signal",
                videoName: "Patrol Video Link",
                reflexName: "Quickdraw Steel Reflex");

            AddSoulSetForAnimatronic(
                "ST", "tyler", "Tyler",
                servoName: "Tyler's Fractured Servo",
                frameName: "Main-Stage Heavy Frame",
                signalName: "Broadcast Clean Signal",
                videoName: "Spotlight Video Link",
                reflexName: "Showtime Steel Reflex");
        }

        private static void AddNormal4Tier(
            string code,
            string animId,
            string animLabel,
            ShopItemFamily family,
            string name,
            float[] vals,
            int[] costs,
            Func<float, string> descFn,
            bool targetsAnimatronicOnly = false)
        {
            for (int t = 1; t <= 4; t++)
            {
                string id = $"{code}_{t}";
                var item = new ShopItemVariant(
                    id, family, t, false, animId, animLabel, name,
                    descFn(vals[t - 1]), costs[t - 1], vals[t - 1],
                    showRomanTier: true,
                    targetsAnimatronicOnly: targetsAnimatronicOnly);
                _normalMarketPool.Add(item);
                _byId[id] = item;
            }
        }

        private static void AddSoulSetForAnimatronic(
            string prefix,
            string animId,
            string animLabel,
            string servoName,
            string frameName,
            string signalName,
            string videoName,
            string reflexName)
        {
            // 1 & 2: Permanent Servo Damage I (-8%) & II (-16%) scoped to this animatronic
            AddSoulSingle($"{prefix}01_1", animId, animLabel, ShopItemFamily.S03_PermanentServoDamage, 1, servoName,
                $"Permanently reduces {animLabel}'s movement speed by -8%.", 3, 0.08f, showRomanTier: true, targetsAnimatronicOnly: true);

            AddSoulSingle($"{prefix}01_2", animId, animLabel, ShopItemFamily.S03_PermanentServoDamage, 2, servoName,
                $"Permanently reduces {animLabel}'s movement speed by -16%.", 6, 0.16f, showRomanTier: true, targetsAnimatronicOnly: true);

            // 3: Reinforced Frame Relic (stackable across all 4 animatronics: +5% each -> up to +20%)
            AddSoulSingle($"{prefix}02", animId, animLabel, ShopItemFamily.S01_ReinforcedFrame, 1, frameName,
                "Permanently increases maximum door durability by +5% (stacks across all 4 Soul Relics).", 4, 0.05f, showRomanTier: false);

            // 4: Clean Signal Relic (stackable: -12% each -> up to -48%)
            AddSoulSingle($"{prefix}03", animId, animLabel, ShopItemFamily.S02_CleanSignal, 1, signalName,
                "Permanently reduces camera-opening static by -12% (stacks across all 4 Soul Relics).", 3, 0.12f, showRomanTier: false);

            // 5: Fast Video Link Relic (stackable: -10% each -> up to -40%)
            AddSoulSingle($"{prefix}04", animId, animLabel, ShopItemFamily.S04_FastVideoLink, 1, videoName,
                "Permanently reduces local station monitor opening delay by -10% (stacks across all 4 Soul Relics).", 3, 0.10f, showRomanTier: false);

            // 6: Steel Reflexes Relic (stackable: +6% each -> up to +24%)
            AddSoulSingle($"{prefix}05", animId, animLabel, ShopItemFamily.S05_SteelReflexes, 1, reflexName,
                "Permanently extends all QTE response windows by +6% (stacks across all 4 Soul Relics).", 4, 0.06f, showRomanTier: false);
        }

        private static void AddSoulSingle(
            string id,
            string animId,
            string animLabel,
            ShopItemFamily family,
            int tier,
            string name,
            string desc,
            int cost,
            float value,
            bool showRomanTier,
            bool targetsAnimatronicOnly = false)
        {
            var item = new ShopItemVariant(
                id, family, tier, true, animId, animLabel, name, desc, cost, value,
                showRomanTier: showRomanTier,
                targetsAnimatronicOnly: targetsAnimatronicOnly);
            _soulShopPool.Add(item);
            _byId[id] = item;
        }

        /// <summary>
        /// Resets all Normal Market RNG cycle bags at the start of a fresh run.
        /// </summary>
        public static void ResetNormalMarketCycle()
        {
            _normalCycleBag.Clear();
            _normalCycleBagsByAnim.Clear();
        }

        public static bool TryGetItem(string baseId, out ShopItemVariant variant)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(baseId))
            {
                variant = default;
                return false;
            }
            int colon = baseId.IndexOf(':');
            string clean = colon >= 0 ? baseId.Substring(0, colon) : baseId;
            return _byId.TryGetValue(clean, out variant);
        }

        /// <summary>
        /// Draws N distinct offers (default 5) from the 80-item Normal Market RNG cycle.
        /// </summary>
        public static List<ShopItemVariant> RollNormalMarketOffers(int count = NormalMarketOffersPerNight, IReadOnlyList<string> alreadyOwnedThisRun = null)
        {
            EnsureInitialized();
            return DrawFromCycleBag(_normalMarketPool, _normalCycleBag, alreadyOwnedThisRun, count);
        }

        /// <summary>
        /// Draws N distinct offers (default 5) specifically from one animatronic's 20-item Normal Market RNG cycle
        /// ("sandy", "orville", "erle", or "tyler"). Across all 4 tabs this produces 5x4 = 20 items per night.
        /// </summary>
        public static List<ShopItemVariant> RollNormalMarketOffersForAnimatronic(string animatronicId, int count = NormalMarketOffersPerNight, IReadOnlyList<string> alreadyOwnedThisRun = null)
        {
            EnsureInitialized();
            var animPool = new List<ShopItemVariant>(NormalMarketPerAnimatronic);
            for (int i = 0; i < _normalMarketPool.Count; i++)
            {
                if (string.Equals(_normalMarketPool[i].AnimatronicId, animatronicId, StringComparison.OrdinalIgnoreCase))
                {
                    animPool.Add(_normalMarketPool[i]);
                }
            }

            if (!_normalCycleBagsByAnim.TryGetValue(animatronicId, out var bag))
            {
                bag = new List<ShopItemVariant>(NormalMarketPerAnimatronic);
                _normalCycleBagsByAnim[animatronicId] = bag;
            }

            return DrawFromCycleBag(animPool, bag, alreadyOwnedThisRun, count);
        }

        /// <summary>
        /// Draws N distinct unowned offers (default 3) from the 24-item Soul Shop RNG cycle.
        /// </summary>
        public static List<ShopItemVariant> RollSoulShopOffers(IReadOnlyList<string> alreadyOwned, int count = SoulShopOffersPerNight)
        {
            EnsureInitialized();
            return DrawFromCycleBag(_soulShopPool, _soulCycleBag, alreadyOwned, count);
        }

        /// <summary>
        /// Draws N distinct unowned offers (default 3) specifically from one animatronic's 6-item Soul Shop RNG cycle
        /// ("sandy", "orville", "erle", or "tyler"). Across all 4 tabs this produces up to 3x4 = 12 offers per night.
        /// </summary>
        public static List<ShopItemVariant> RollSoulShopOffersForAnimatronic(string animatronicId, IReadOnlyList<string> alreadyOwned, int count = SoulShopOffersPerNight)
        {
            EnsureInitialized();
            var animPool = new List<ShopItemVariant>(SoulShopPerAnimatronic);
            for (int i = 0; i < _soulShopPool.Count; i++)
            {
                if (string.Equals(_soulShopPool[i].AnimatronicId, animatronicId, StringComparison.OrdinalIgnoreCase))
                {
                    animPool.Add(_soulShopPool[i]);
                }
            }

            if (!_soulCycleBagsByAnim.TryGetValue(animatronicId, out var bag))
            {
                bag = new List<ShopItemVariant>(SoulShopPerAnimatronic);
                _soulCycleBagsByAnim[animatronicId] = bag;
            }

            return DrawFromCycleBag(animPool, bag, alreadyOwned, count);
        }

        private static List<ShopItemVariant> DrawFromCycleBag(
            List<ShopItemVariant> masterPool,
            List<ShopItemVariant> cycleBag,
            IReadOnlyList<string> excludeOwned,
            int count)
        {
            var result = new List<ShopItemVariant>(count);
            var pickedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Remove any already-owned items currently sitting in the bag
            if (excludeOwned != null && excludeOwned.Count > 0)
            {
                for (int i = cycleBag.Count - 1; i >= 0; i--)
                {
                    if (ContainsId(excludeOwned, cycleBag[i].Id))
                    {
                        cycleBag.RemoveAt(i);
                    }
                }
            }

            // Draw from current shuffle bag; refill and reshuffle automatically when empty
            int safetyRefills = 0;
            while (result.Count < count && safetyRefills < 2)
            {
                if (cycleBag.Count == 0)
                {
                    RefillAndShuffleBag(masterPool, cycleBag, excludeOwned, pickedIds);
                    safetyRefills++;
                    if (cycleBag.Count == 0) break;
                }

                int lastIdx = cycleBag.Count - 1;
                var candidate = cycleBag[lastIdx];
                cycleBag.RemoveAt(lastIdx);

                if (pickedIds.Add(candidate.Id))
                {
                    result.Add(candidate);
                }
            }

            return result;
        }

        private static void RefillAndShuffleBag(
            List<ShopItemVariant> masterPool,
            List<ShopItemVariant> bag,
            IReadOnlyList<string> excludeOwned,
            HashSet<string> excludeInCurrentDraw)
        {
            bag.Clear();
            for (int i = 0; i < masterPool.Count; i++)
            {
                var item = masterPool[i];
                if (excludeOwned != null && ContainsId(excludeOwned, item.Id)) continue;
                if (excludeInCurrentDraw != null && excludeInCurrentDraw.Contains(item.Id)) continue;
                bag.Add(item);
            }

            // Fisher-Yates shuffle
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = bag[i];
                bag[i] = bag[j];
                bag[j] = tmp;
            }
        }

        private static bool ContainsId(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                string raw = list[i];
                if (string.IsNullOrEmpty(raw)) continue;
                int colon = raw.IndexOf(':');
                string clean = colon >= 0 ? raw.Substring(0, colon) : raw;
                if (string.Equals(clean, id, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool IsStackableSoulRelic(ShopItemFamily family)
        {
            return family == ShopItemFamily.S01_ReinforcedFrame
                || family == ShopItemFamily.S02_CleanSignal
                || family == ShopItemFamily.S04_FastVideoLink
                || family == ShopItemFamily.S05_SteelReflexes;
        }

        /// <summary>
        /// Queries the effective owned value for a given item family from a list of owned IDs.
        /// - For stackable 4-animatronic Soul Relics (S01, S02, S04, S05), sums all distinct owned relics in that family.
        /// - For tiered or animatronic-targeted items (N01-N14, S03), returns the highest owned tier value.
        /// </summary>
        public static bool TryGetBestOwned(IReadOnlyList<string> ownedIds, ShopItemFamily family, out float bestValue, out int bestTier, string targetAnimId = null)
        {
            EnsureInitialized();
            bestValue = 0f;
            bestTier = 0;
            if (ownedIds == null) return false;

            if (IsStackableSoulRelic(family))
            {
                int count = 0;
                float sum = 0f;
                for (int i = 0; i < ownedIds.Count; i++)
                {
                    string raw = ownedIds[i];
                    if (string.IsNullOrEmpty(raw)) continue;
                    int colon = raw.IndexOf(':');
                    string itemId = colon >= 0 ? raw.Substring(0, colon) : raw;

                    if (!_byId.TryGetValue(itemId, out var variant) || variant.Family != family) continue;
                    sum += variant.Value;
                    count++;
                }

                if (count > 0)
                {
                    bestValue = sum;
                    bestTier = count;
                    return true;
                }
                return false;
            }

            for (int i = 0; i < ownedIds.Count; i++)
            {
                string raw = ownedIds[i];
                if (string.IsNullOrEmpty(raw)) continue;

                int colon = raw.IndexOf(':');
                string itemId = colon >= 0 ? raw.Substring(0, colon) : raw;
                string legacySuffix = colon >= 0 ? raw.Substring(colon + 1) : null;

                if (!_byId.TryGetValue(itemId, out var variant) || variant.Family != family) continue;

                if (variant.TargetsAnimatronicOnly)
                {
                    string boundTarget = !string.IsNullOrEmpty(variant.AnimatronicId) ? variant.AnimatronicId : legacySuffix;
                    if (string.IsNullOrEmpty(targetAnimId) || !string.Equals(boundTarget, targetAnimId, StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                if (variant.Tier > bestTier)
                {
                    bestTier = variant.Tier;
                    bestValue = variant.Value;
                }
            }

            return bestTier > 0;
        }

        /// <summary>
        /// Counts how many of the 24 Soul Shop items are currently owned.
        /// </summary>
        public static int CountOwnedSoulShopItems(IReadOnlyList<string> unlockedSoulItems)
        {
            EnsureInitialized();
            if (unlockedSoulItems == null) return 0;
            int owned = 0;
            for (int i = 0; i < _soulShopPool.Count; i++)
            {
                if (ContainsId(unlockedSoulItems, _soulShopPool[i].Id)) owned++;
            }
            return owned;
        }
    }
}
