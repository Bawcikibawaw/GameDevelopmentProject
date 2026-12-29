# TYLERLAND: ANIMAL KINGDOM — V1 → V2 Roguelite Revamp & Concept Draft V2 Roadmap

**Scope:** Unifies the **Concept Draft V2** vision (Elliot Mercer protagonist, Dream & Reality layers, Explorable 3D HUBs) with all **19 planned V2 expansion features** (**24 total V2 tasks**), clearly divided from the **16 shipped V1 baseline systems**.  
**Rule:** Code, architecture, and systems planning only — **no additional art generated**.

---

## V1 → V2 Evolution Flow

```mermaid
flowchart TD
    V1["V1 · Shipped Unity 6 Baseline<br/>16 Core Systems (Underground Office, 4 Mascots, 4 Weapons, Mara/Soul Shops, 4 VHS, Vessel)"]
    V1 -.->|"Elliot Protagonist & Dual Layers"| C2["Concept Draft V2<br/>Elliot Mercer · Dream Phase (Lower Floor) · Dream HUB (3D Bar) · Reality Phase (Upper Floor TBD) · Reality HUB (3D Office)"]
    V1 -.->|"Data-Driven Refactor"| P1["Phase 1: Foundation<br/>New Map (Lower & Upper Floors) + UI Overhaul"]
    C2 --> P1
    P1 --> P2["Phase 2: Roster & AI<br/>Animatronic Pool + Doggy Dog + Balance"]
    P2 --> P3["Phase 3: Roguelike Core<br/>Roguelike Mechanics + Items + Tyler Coin + Meta-Upgrades"]
    P2 --> P4["Phase 4: Content & Climax<br/>New Minigames + THE BOSS (Vessel Awakening + Finale)"]
    P3 --> P5["Phase 5: Endgame & Feel<br/>Infinity Mode + Jumpscares + Audio/SFX + Soundtrack + Voices"]
    P4 --> P5
    P4 --> P6["Phase 6: Narrative & Secrets<br/>Lore Adjustment + Lore Drops + Easter Eggs + Final Balance"]
    P5 --> P6
```

---

## Concept Draft V2 — Dual-Layer Architecture & Explorable 3D HUBs

### 0.1 General Concept — Elliot Mercer Protagonist
- **Narrative Core:** Reframes **Elliot Mercer** (co-founder of Grail Robotics) as the potential protagonist. His guilt following **Percy Summers' death**, attachment to the past, and obsession with preserving his friend's legacy form the emotional foundation across two interconnected layers:
  - **Dream Phase — Lower Floor** (Chapter 1)
  - **Reality Phase — Upper Floor** (Chapter 2)

### 0.2 Dream Phase — Lower Floor
- Takes place inside Elliot's dreams in an underground security office, expanding V1 gameplay with deeper roguelite mechanics:
  - Camera & flashlight systems, door durability & mask mechanics, 4 defensive stations, animatronic-specific weapons, Normal / Shattered / Nightmare forms, night progression, and roguelite death/restart cycles.
  - **Environmental Distortion:** Player decisions and damage inflicted on animatronics gradually distort the office environment to reflect Elliot's fears and memories.
  - **Awakening Climax:** Transforming all four animatronics into their Nightmare forms within a single run unlocks **The Vessel** encounter, triggering Elliot's awakening and transition into the **Reality Phase**.

### 0.3 Reality Phase — Upper Floor *(Gameplay Mechanics — TBD)*
- After awakening, Elliot returns to the real Tylerland, starting Chapter 2 and uncovering the link between his nightmares and actual events.
- Retains the **camera system** while considering additional animatronic variants and an expanded character roster.
- **TBD:** Core gameplay loop, defensive systems, animatronic behaviors, and progression mechanics are still to be determined.

### 0.4 Explorable 3D HUB System (Between Nights)
Two compact, freely explorable 3D environments support preparation, upgrades, environmental storytelling, and character interactions:

1. **Dream HUB — The Bar (3D Explorable):**
   - Surreal bar environment between Dream nights with **free 3D movement**, **two distinct shopkeepers**, interactive objects & shops, hidden narrative elements, progressive unsettling changes across runs, psychological horror elements, and **subtle foreshadowing of The Vessel**.
2. **Reality HUB — Security Office (3D Explorable):**
   - Free 3D exploration of the security office before each Reality shift to physically apply upgrades:
     - Reinforcing doors with a hammer
     - Installing additional batteries
     - Repairing damaged equipment
     - Placing defensive tools
     - Examining documents and objects connected to the past

---

## Phase 1 — Core Foundation (New Map & UI Overhaul)
- **1.1 A New Map (Lower & Upper Floors):** Data-driven `MapDefinition` ScriptableObject supporting both Lower Floor (Dream) and Upper Floor (Reality) rooms, corridors, cameras, and doorway mounts beyond hardcoded `0..3` indices.
- **1.2 Change the UI:** Modular UI overhaul across HUD, Main Menu, Rear Panels, 3D HUB interaction prompts, Shops, Paycheck, Codex, Active Items, Tyler Coin, Meta-Upgrades, and Infinity Mode.

## Phase 2 — Roster Architecture, Doggy Dog & Balance
- **2.1 Pool of Animatronics:** `AnimatronicPoolConfig` for run-time roster drafting across Dream & Reality floors, station/camera binding, Continue save persistence, and pool-aware shops.
- **2.2 Implementation of Doggy Dog:** `DoggyDog.asset` + `DoggyDogController`, unique Normal & Nightmare counters, camera AI, signature weapon, shop entries, VHS tape, and voicelines.
- **2.3 Balance of the Animatronics:** Data-driven difficulty curves, tick pacing, retreat cooldowns, simultaneous-breach caps, and door-wear parity across the full pool and Infinity Mode.

## Phase 3 — Roguelike Depth, Items, Tyler Coin & Meta-Upgrades
- **3.1 General Rogue-like Mechanics:** Shift mutators, build synergies (Door / Optics / Stealth), shop rerolls, branching intermission events, and run-history tracking.
- **3.2 Items System:** `ItemDefinition` + `PlayerInventoryManager` for active consumables and passive gadgets usable during shifts and physically placed in the Reality HUB.
- **3.3 TYLER COIN:** Dedicated meta/skill currency separate from Salary (`$`) and Soul Coins, awarded for clean nights, Infinity milestones, challenges, and secrets.
- **3.4 Meta-Upgrades:** Tiered permanent upgrade tree / prize counter persisted in `tylerland_meta.json` v2.

## Phase 4 — New Minigames & THE BOSS
- **4.1 New Minigames for New Animatronics:** Modular `MinigameDefinition` VHS tape registry for Doggy Dog and every new pool mascot (unskippable tape → 2-page Gazette → weapon unlock → Codex archive).
- **4.2 THE BOSS (Vessel Awakening + Finale):** Multi-phase boss centerpiece where **The Vessel** bridges Dream Phase → Elliot's Awakening into Reality Phase, plus expanded final boss mechanics using New Map, Items, and Pool callbacks.

## Phase 5 — Infinity Mode, Jumpscares & Full Audio/Voice Stack
- **5.1 Infinity Mode (Rising Aggressiveness):** Endless shift loop where AI (>20), tick speed, multi-threat overlap, and pool rotations escalate indefinitely with wave drafts, boss waves, high scores, and Tyler Coin milestones.
- **5.2 Jumpscares:** Multi-frame/procedural jumpscare pipeline covering the full pool, Doggy Dog, and THE BOSS (Normal & Nightmare kill variants).
- **5.3 Sound Effects & Audio System:** Unified `AudioSystem` with `AudioMixer` buses, 3D spatial panning across New Map & 3D HUBs, tactile hammer/repair SFX, and priority ducking.
- **5.4 Soundtrack:** Adaptive `MusicDirector` covering Dream vs. Reality chapters, surreal Bar HUB ambience, shift tension layers, VHS tapes, Infinity heat, and THE BOSS.
- **5.5 Voices for Voicelines:** Recorded cast across Elliot, original 4, Doggy Dog, new pool mascots, 2 Bar shopkeepers, and THE BOSS with subtitle sync and priority queueing.

## Phase 6 — Lore Adjustment, Lore Drops & Easter Eggs
- **6.1 Lore Adjustment:** Full canon reconciliation uniting Elliot Mercer as protagonist, Percy Summers, Dream & Reality layers, Doggy Dog, the animatronic pool, Tyler Coins, and THE BOSS.
- **6.2 Lore Drops:** New 2-page *Dallas County Gazette* articles, Reality Office interactive documents, Bar HUB memories, and expanded Gothic Codex tabs.
- **6.3 Easter Eggs:** Rare camera/poster hallucinations, Bar HUB psychological shifts, Reality Office secrets, Tyler Coin secrets, and hidden Doggy Dog moments.

---

## Master Tracking Checklist (24 V2 Tasks)

| # | Version / Phase | Feature | Primary Unity Systems |
|---|---|---|---|
| 1 | Concept Draft V2 | Elliot Mercer Protagonist (Dual-Layer) | Dual-Layer Arc, Canon Transcripts & Newspapers |
| 2 | Concept Draft V2 | Dream Phase — Lower Floor | `DreamPhaseDistortionController`, `OfficeArtManager`, `RunManager` |
| 3 | Concept Draft V2 | Dream HUB — The Bar (3D Explorable) | `DreamHubBarController`, `FirstPersonHubMover`, `BarShopkeeperNPC` |
| 4 | Concept Draft V2 | Reality Phase — Upper Floor *(TBD)* | `RealityPhaseDirector`, `UpperFloorMap` *(TBD)* |
| 5 | Concept Draft V2 | Reality HUB — Security Office (3D) | `RealityHubOfficeController`, `InteractiveUpgradeProp` |
| 6 | Phase 1 | A New Map (Lower & Upper Floors) | `MapDefinition`, `OfficeArtManager`, `PlayerViewController`, `CameraMonitorSystem` |
| 7 | Phase 1 | Change the UI | `OfficeHUD`, `MainMenuController`, `BetweenNightsUI`, `HubInteractionHUD` |
| 8 | Phase 2 | Pool of Animatronics | `AnimatronicPoolConfig`, `AnimatronicManager`, `RunManager` |
| 9 | Phase 2 | Implementation of Doggy Dog | `DoggyDog.asset`, `DoggyDogController`, `AttackResolver`, `SpecialWeaponSystem` |
| 10 | Phase 2 & 6 | Balance of the Animatronics | `AnimatronicConfig`, `NightConfig`, `AttackResolver`, `DifficultyCurveAsset` |
| 11 | Phase 3 | General Rogue-like Mechanics | `RunModifierSystem`, `RunManager`, `BetweenNightsUI` |
| 12 | Phase 3 | Items System | `ItemDefinition`, `PlayerInventoryManager`, `InteractiveUpgradeProp` |
| 13 | Phase 3 | TYLER COIN | `TylerCoinEconomy`, `MetaProgressionManager`, `GameEvents` |
| 14 | Phase 3 | Meta-Upgrades | `MetaUpgradeCatalog`, `MetaProgressionManager`, `tylerland_meta.json` |
| 15 | Phase 4 | New Minigames (New Animatronics) | `RetroMinigamePlayer`, `MinigameDefinition`, `BetweenNightsUI` |
| 16 | Phase 4 | THE BOSS (Vessel Awakening + Finale) | `BossController`, `QteSystem`, `MapDefinition`, `RealityPhaseDirector` |
| 17 | Phase 5 | Infinity Mode (Rising Aggressiveness) | `InfinityModeController`, `NightClock`, `AnimatronicManager` |
| 18 | Phase 5 | Jumpscares | `JumpscareManager`, `AnimatronicConfig` |
| 19 | Phase 5 | Sound Effects & Audio System | `AudioSystem`, `AudioMixer`, `ProceduralAudioFactory` |
| 20 | Phase 5 | Soundtrack | `MusicDirector`, `MenuMusicManager` |
| 21 | Phase 5 | Voices for Voicelines | `AnimatronicVoicelineBank`, `AnimatronicVoicelinePlayer`, `PhoneSystem` |
| 22 | Phase 6 | Lore Adjustment | Phone Transcripts, Newspapers, GDD Canon |
| 23 | Phase 6 | Lore Drops | `CodexCatalog`, `RealityHubOfficeController`, `DreamHubBarController` |
| 24 | Phase 6 | Easter Eggs | `EasterEggDirector`, `DreamHubBarController`, `CameraMonitorSystem` |
