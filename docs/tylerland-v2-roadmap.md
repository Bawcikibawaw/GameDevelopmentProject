# TYLERLAND: ANIMAL KINGDOM — v2.0 Expansion Roadmap

**Scope:** Next major milestone covering all 19 planned systems, content expansions, audio upgrades, lore realignment, and endless replayability.  
**Rule:** Code, architecture, and systems planning only — **no additional art generated** (art/audio assets will be plugged into data-driven slots as your team produces them).

---

## High-Level Dependency Flow

```mermaid
flowchart LR
    P1["Phase 1: Foundation<br/>New Map + UI Overhaul"] --> P2["Phase 2: Roster & AI<br/>Animatronic Pool + Doggy Dog + Balance"]
    P2 --> P3["Phase 3: Roguelike Core<br/>Roguelike Mechanics + Items + Tyler Coin + Meta-Upgrades"]
    P2 --> P4["Phase 4: Content & Climax<br/>New Minigames + THE BOSS"]
    P3 --> P5["Phase 5: Endgame & Feel<br/>Infinity Mode + Jumpscares + Audio/SFX + Soundtrack + Voices"]
    P4 --> P5
    P4 --> P6["Phase 6: Narrative & Secrets<br/>Lore Adjustment + Lore Drops + Easter Eggs + Final Balance"]
    P5 --> P6
```

---

## Phase 1 — Core Foundation (New Map & UI Overhaul)
*Build the flexible spatial and visual shell first so every new animatronic, item, currency, and mode plugs in without rewrites.*

### 1.1 New Map Architecture
- **Goal:** Replace hardcoded 4-direction (`0..3`) station assumptions with a data-driven `MapDefinition` ScriptableObject supporting new rooms, corridors, camera nodes, and doorway mounts.
- **Unity Integration:**
  - Refactor `OfficeArtManager`, `PlayerViewController`, `DoorSystemManager`, and `CameraMonitorSystem` to read station count, camera feeds, and adjacency from `MapDefinition`.
  - Support dynamic camera routing, dark-room depth anchors, and station-specific environmental hooks (for Doggy Dog, Boss phases, and Easter Eggs).
- **Done When:** A new map layout loads cleanly in `SampleScene` and supports arbitrary station/camera bindings with zero hardcoded `doorIndex < 4` crashes.

### 1.2 UI Overhaul
- **Goal:** Redesign HUD, Main Menu, Status/Camera rear panels, Shop interfaces, Paycheck summary, and Pause/Codex screens into a cohesive, scalable UI system ready for Items, Tyler Coin, Meta-Upgrades, and Infinity Mode.
- **Unity Integration:**
  - Modularize `OfficeHUD`, `MainMenuController`, and `BetweenNightsUI` into clean prefab/theme-driven widgets.
  - Add dedicated HUD slots for **Active Items**, **Tyler Coin**, **Infinity Mode threat meter / wave counter**, and clean non-intrusive status indicators.
  - Ensure all screens lock inputs cleanly during transitions and scale cleanly across 16:9 / ultrawide resolutions.
- **Done When:** All core screens use the new UI shell with clean currency, item, and mode visibility.

---

## Phase 2 — Roster Architecture, Doggy Dog & Initial Balance
*Decouple the cast from fixed slots so runs can draft varied threats and welcome Doggy Dog.*

### 2.1 Pool of Animatronics
- **Goal:** Introduce `AnimatronicPoolConfig` so each run (or night) drafts an active subset of mascots from a growing pool instead of always running the same fixed 4.
- **Unity Integration:**
  - Extend `AnimatronicManager` + `AnimatronicConfig` with pool tags (e.g., *Starter*, *Mid-Run*, *Late Threat*, *Special*), station-compatibility rules, and run-roster selection.
  - Ensure `RunManager` (`tylerland_active_run.json`) persists the drafted roster and each mascot's `Normal / Shattered / Nightmare` form across Continue saves.
  - Make `ShopCatalog` dynamically roll Mara's Shop & Soul Shop tabs based on the active/unlocked pool rather than 4 hardcoded IDs.
- **Done When:** A run can swap any pooled animatronic into a map station, track its camera/door/form state, and surface its shop upgrades automatically.

### 2.2 Implementation of Doggy Dog
- **Goal:** Fully implement **Doggy Dog** as a first-class animatronic in the new pool with distinct identity, Normal & Nightmare behaviors, counter-weapon, voiceline bank, and lore tie-in.
- **Unity Integration:**
  - Create `DoggyDog.asset` (`AnimatronicConfig`), register a unique `BreachDefenseKind` (Normal + Nightmare rule) in `AttackResolver`, and add Doggy Dog's camera behavior in `AnimatronicUnit`.
  - Wire Doggy Dog's counter-weapon into `SpecialWeaponSystem`, Mara's Shop / Soul Shop pool entries into `ShopCatalog`, and voice slots into `AnimatronicVoicelineBank`.
  - Hook Doggy Dog into the **New Minigames** pipeline (Phase 4) and **Easter Eggs / Lore Drops** (Phase 6).
- **Done When:** Doggy Dog can be drafted into a run, tracked on the new map, countered in Normal/Shattered/Nightmare forms, and damaged with its signature weapon.

### 2.3 Animatronic Balance (Pass 1 — Core Roster & Pool Parity)
- **Goal:** Eliminate passive/unfair edge cases across all existing and new pool animatronics.
- **Unity Integration:**
  - Standardize tick curves, retreat cooldowns, reaction windows, simultaneous-breach fairness caps (`AttackResolver`), and door-wear budgets per threat tier.
  - Add a data-driven difficulty curve asset so balancing edits require zero C# recompiles.
- **Done When:** Every animatronic in the pool applies fair, readable pressure on Nights 1–5 without dead nights or unavoidable double-kills.

---

## Phase 3 — Roguelike Depth, Items, Tyler Coin & Meta-Upgrades
*Transform the between-night layer into a deep, high-replayability roguelite loop.*

### 3.1 General Roguelike Mechanics
- **Goal:** Expand run-to-run variance beyond fixed night order and simple stat buffs.
- **Systems:**
  - **Run Modifiers / Night Events:** Random positive/negative shift mutators (e.g., *Power Fluctuation*, *Double Pay*, *Aggressive Patrol*, *Foggy Optics*) with clear risk–reward tradeoffs.
  - **Shop Rerolls & Build Synergies:** Synergy tags (Door, Optics, Stealth, Aggression) that reward focused builds; optional reroll mechanic powered by Salary or Tyler Coin.
  - **Drafting & Choice Variety:** Expand the 6:00 AM intermission with meaningful branching events alongside Mara's Shop and VHS/Soul Shop.

### 3.2 Items System
- **Goal:** Add tangible active/passive **Items** (consumables, gadgets, charms, and deployables) usable during shifts or held in an inventory bar.
- **Unity Integration:**
  - Create `ItemDefinition` ScriptableObject + `PlayerInventoryManager` integrated with `RunManager` (run-scoped vs. permanent unlock flag).
  - Support hotkeys/UI triggers (e.g., battery cell, emergency jammer, decoy lure, quick-patch kit, sensor ping) cleanly alongside existing `Q`/`R` tools.
- **Done When:** Players can acquire, inspect, carry, and trigger Items inside shifts with proper save/reset lifecycle.

### 3.3 TYLER COIN Economy
- **Goal:** Introduce **Tyler Coin** as a distinct signature currency with clear earning loops and exclusive sinks.
- **Design Role:**
  - Keep **Salary (`$`)** for standard run-scoped Mara's Shop survival gear and **Soul Coins (`✦`)** for cursed/damage-driven Soul Relics.
  - Position **Tyler Coin** as a reward for high-skill play, clean nights, Infinity Mode milestones, Easter Eggs, and Doggy Dog / special challenges—spent on **Meta-Upgrades**, **Item unlocks**, **Pool unlocks**, shop rerolls, or special arcade/prize-counter perks.
- **Unity Integration:** Add `tylerCoins` to `MetaProgressionManager` (`tylerland_meta.json`), add UI counters in the new UI shell, and emit `GameEvents.OnTylerCoinsChanged`.

### 3.4 Meta-Upgrades
- **Goal:** Build a structured permanent **Meta-Upgrade Tree / Prize Counter** between runs (beyond the 24 Soul Shop relics).
- **Systems:**
  - Tiered permanent upgrades purchased with **Tyler Coins** & **Soul Coins**: starting loadout perks, extra item slots, flashlight battery efficiency, reroll tokens, pool roster unlocks, and Infinity Mode head-starts.
  - Clean `tylerland_meta.json` v2 migration preserving all existing player saves.

---

## Phase 4 — New Minigames & THE BOSS
*Deliver memorable narrative sequences for every new mascot and a showstopping final confrontation.*

### 4.1 New Minigames for the New Animatronics
- **Goal:** Upgrade `RetroMinigamePlayer` into a modular, registry-driven VHS tape system so **Doggy Dog** and every newly added pool animatronic gets its own unskippable retro narrative minigame.
- **Unity Integration:**
  - Define `MinigameDefinition` assets linking each mascot → VHS scene/script → 2-page *Dallas County Gazette* newspaper clipping → permanent counter-weapon unlock.
  - Ensure all new minigames archive cleanly into the Gothic Codex upon completion.

### 4.2 THE BOSS
- **Goal:** Design and implement the flagship **THE BOSS** encounter (building upon or elevating the Night 6 Vessel / Night 7 True Vessel climax into a cohesive multi-phase centerpiece on the new map).
- **Systems:**
  - Distinct multi-phase arena mechanics leveraging the **New Map**, **Items**, **Animatronic Pool** callbacks, and bespoke boss telegraphs/weakpoints.
  - Dedicated boss health/stagger/phase HUD, unique attack & defensive QTEs, custom defeat sequence, and major Tyler Coin + True Ending Codex unlocks.

---

## Phase 5 — Infinity Mode, Jumpscares & Full Audio/Voice Polish
*Maximize endless replayability and elevate horror impact through presentation and sound.*

### 5.1 Infinity Mode (Escalating Aggressiveness)
- **Goal:** Add a dedicated **Infinity Mode** unlocked from the Main Menu / Extras where shifts loop endlessly and **aggressiveness climbs higher and higher** with every hour/night cleared.
- **Systems:**
  - Continuous escalation formula: AI levels scale beyond 20, tick intervals tighten, multi-animatronic overlap increases, pool rotations shuffle in new threats (including Doggy Dog & Nightmare variants), and periodic **Boss / Mini-Boss waves** appear.
  - Between-wave roguelike draft (Items, temporary upgrades, emergency repairs) + high-score persistence (best night/hour, longest streak) + scaling **Tyler Coin** rewards.

### 5.2 Jumpscares System Upgrade
- **Goal:** Overhaul `JumpscareManager` to support richer, distinct jumpscares for the entire animatronic pool, Doggy Dog, and THE BOSS.
- **Systems:**
  - Support multi-frame sprite animation sequences, custom camera-shake/zoom curves, Normal vs. Nightmare kill variations, and cleanly timed pre-jumpscare voice stings without breaking UI cleanup or run reset.

### 5.3 Sound Effects & Audio System Overhaul
- **Goal:** Upgrade procedural/one-shot playback into a structured `AudioSystem` with Unity `AudioMixer` buses (`Master`, `SFX`, `Music`, `Voice`, `Ambience`).
- **Systems:**
  - Station-aware 3D/stereo panning (Left/Center/Right/Rear + new map rooms) so players can locate threats purely by sound.
  - Priority ducking (voicelines & warnings gently duck ambient drones), footsteps/metal scrapes, door/flashlight/item/Tyler Coin SFX banks.

### 5.4 Soundtrack
- **Goal:** Implement a multi-track **Soundtrack** controller (`MusicDirector`) covering Main Menu, Shift Ambience (with subtle tension layering as hour or Infinity aggressiveness rises), Mara's Shop, Soul Shop, VHS Minigames, **THE BOSS**, and Victory/Credits.

### 5.5 Voices for Voicelines
- **Goal:** Integrate recorded voice acting across the entire cast (Elliot Mercer, Tyler, Orville, Sandy, Erle, **Doggy Dog**, new pool animatronics, Mara, and **THE BOSS**).
- **Unity Integration:**
  - Expand `AnimatronicVoicelineBank` with subtitle timing metadata, priority queueing (preventing two characters from talking over each other), and per-character voice filter presets.

---

## Phase 6 — Lore Adjustment, Lore Drops, Easter Eggs & Final Balance
*Tie every new character, currency, and secret into a unified narrative and tune the finished game.*

### 6.1 Lore Adjustment
- **Goal:** Reconcile all new additions—**New Map**, **Animatronic Pool**, **Doggy Dog**, **Tyler Coin**, **Items**, and **THE BOSS**—with existing Grail Robotics / Percival Summers / Elliot Mercer canon so phone calls, newspapers, and endings remain 100% consistent.

### 6.2 Lore Drops
- **Goal:** Add structured **Lore Drops** across runs: new 2-page *Dallas County Gazette* articles for Doggy Dog & new mascots, hidden maintenance logs, rare radio/phone intercepts, and expanded **Gothic Codex** categories (Mascots, Incidents, Grail Files, Bosses, Relics).

### 6.3 Easter Eggs
- **Goal:** Seed memorable, discoverable **Easter Eggs** across the game:
  - Rare camera/poster hallucinations and low-probability corridor appearances.
  - Secret desk/Mara Tip Jar/Tyler Coin interactions and Main Menu diorama secrets.
  - Hidden audio cues, rare Doggy Dog moments, and secret Codex entries.

### 6.4 Final Animatronic & Economy Balance Pass
- **Goal:** Full end-to-end tuning across Nights 1–7, **THE BOSS**, **Infinity Mode** escalation curves, **Tyler Coin** earn/spend rates, **Item** synergies, and **Meta-Upgrade** caps before release.

---

## Master Tracking Checklist (19 / 19 Requested Features)

| # | Requested Feature | Phase | Primary Unity Systems |
|---|---|---|---|
| 1 | Change the UI | Phase 1 | `OfficeHUD`, `MainMenuController`, `BetweenNightsUI` |
| 2 | A new map | Phase 1 | `MapDefinition`, `OfficeArtManager`, `PlayerViewController`, `CameraMonitorSystem` |
| 3 | Pool of animatronics | Phase 2 | `AnimatronicPoolConfig`, `AnimatronicManager`, `RunManager` |
| 4 | Implementation of Doggy Dog | Phase 2 | `DoggyDog.asset`, `AnimatronicUnit`, `AttackResolver`, `SpecialWeaponSystem` |
| 5 | Balance of the animatronics | Phase 2 & 6 | `AnimatronicConfig`, `NightConfig`, `AttackResolver` |
| 6 | General Rogue-like mechanics | Phase 3 | `RunModifierSystem`, `RunManager`, `BetweenNightsUI` |
| 7 | Items | Phase 3 | `ItemDefinition`, `PlayerInventoryManager`, `OfficeHUD` |
| 8 | TYLER COIN | Phase 3 | `MetaProgressionManager`, `EconomyConfig`, `GameEvents` |
| 9 | Meta-upgrades | Phase 3 | `MetaUpgradeCatalog`, `MetaProgressionManager`, `tylerland_meta.json` |
| 10 | New minigames for new animatronics | Phase 4 | `RetroMinigamePlayer`, `MinigameDefinition`, `BetweenNightsUI` |
| 11 | THE BOSS | Phase 4 | `BossController`, `QteSystem`, `MapDefinition` |
| 12 | Infinity Mode (rising aggressiveness) | Phase 5 | `InfinityModeController`, `NightClock`, `AnimatronicManager` |
| 13 | Jumpscares | Phase 5 | `JumpscareManager`, `AnimatronicConfig` |
| 14 | Sound effects & audio system | Phase 5 | `AudioSystem`, `ProceduralAudioFactory`, `AudioMixer` |
| 15 | Soundtrack | Phase 5 | `MusicDirector`, `MenuMusicManager` |
| 16 | Voices for voicelines | Phase 5 | `AnimatronicVoicelineBank`, `AnimatronicVoicelinePlayer`, `PhoneSystem` |
| 17 | Lore adjustment | Phase 6 | Phone transcripts, Newspapers, GDD canon alignment |
| 18 | Lore Drops | Phase 6 | `CodexCatalog`, `BetweenNightsUI` (2-page Gazette & Gothic Codex) |
| 19 | Easter Eggs | Phase 6 | `EasterEggDirector`, `CameraMonitorSystem`, `MainMenuOfficeDiorama` |
