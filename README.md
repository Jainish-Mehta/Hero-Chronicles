<p align="center">
  <img src="docs/media/hero_banner.jpg" alt="Hero Chronicles Title Screen" width="100%"/>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6%20(URP%202D)-000000?style=flat&logo=unity" alt="Unity 6"/>
  <img src="https://img.shields.io/badge/Language-C%23-239120?style=flat&logo=csharp&logoColor=white" alt="C#"/>
  <img src="https://img.shields.io/badge/Platform-Windows%20%7C%20Android-3DDC84?style=flat&logo=android&logoColor=white" alt="Platform"/>
  <img src="https://img.shields.io/badge/Genre-2D%20Action%20RPG-E67E22?style=flat" alt="Genre"/>
  <img src="https://img.shields.io/badge/Version-v0.0.2-2980B9?style=flat" alt="Version"/>
</p>

# Hero Chronicles - Islands of the Fallen Keep

**Hero Chronicles** is a full-scale 2D top-down Action RPG built in **Unity 6 (2D URP)** and **C#** for **Windows** and **Android**. Explore a handcrafted archipelago of seven interconnected islands, master three weapon styles and elemental magic, forge endgame loadouts through a 144-slot Copy Merge bag and regional economy, complete branching multi-chapter quests and guided escorts, and track every discovery inside a 3-pane Visual Adventurer Codex - all backed by atomic JSON persistence and an autonomous Play-Mode QA suite.

---

## Gameplay Videos

> **Video Showcase** *(Add YouTube links or drag-and-drop MP4 clips directly into GitHub's README editor below)*

| Full Gameplay Trailer | Combat, Magic & Boss Arena | Quests, Escorts & Visual Codex |
| :---: | :---: | :---: |
| *Coming Soon - Gameplay Overview & Seven Islands Tour* | *Coming Soon - Sword/Bow/Spear, Spells & Goblin Warlord* | *Coming Soon - A\* Quest Tracking, Shops & Codex* |

---

## Core Gameplay Highlights

<table>
  <tr>
    <th align="center">Live Gameplay HUD &amp; Combat</th>
    <th align="center">Interactive World Map &amp; Quest Tracking</th>
  </tr>
  <tr>
    <td><img src="docs/media/01_gameplay_hud.jpg" alt="Live Gameplay HUD" width="100%"/></td>
    <td><img src="docs/media/02_world_map.jpg" alt="Interactive World Map" width="100%"/></td>
  </tr>
  <tr>
    <th align="center">Quest Log &amp; Objectives</th>
    <th align="center">Multi-Tier Skill Tree</th>
  </tr>
  <tr>
    <td><img src="docs/media/03_quest_log.jpg" alt="Active Quest Log" width="100%"/></td>
    <td><img src="docs/media/04_skill_tree.jpg" alt="Skill Tree" width="100%"/></td>
  </tr>
</table>

---

## Visual Feature Showcase (5 Curated Sheets)

### 1. Seven-Island World, Quests & Branching Dialogue
Full archipelago overview (`Hearthvale Crossing`, `Sunwashed Sands`, `Windspire Isle`, `Redfang Camp`, `Stormridge`, `Shattered Skyreach`, and `Tidewatch Port`), quest offers, NPC story dialogue, and multi-option branching dialogue choices.

<p align="center">
  <img src="docs/media/sheet_01_world_and_quests.jpg" alt="World, Quests and Branching Dialogue Showcase" width="100%"/>
</p>

### 2. Character Stats, Skill Upgrades & Combat Flow
Tabbed character statistics (Core, Magic & Skills, Active Buffs), Skill Tree upgrade confirmation modals, and the full-screen medieval Death & Respawn overlay with world pause.

<p align="center">
  <img src="docs/media/sheet_02_stats_skills_combat.jpg" alt="Character Stats, Skill Upgrades and Death Screen Showcase" width="100%"/>
</p>

### 3. 144-Slot 4-Tab Bag, Single Items & Equipped Gear
Scrollable 4-category inventory (`Items`, `Weapons`, `Gear`, `Materials`) with 36 slots per tab, 8-slot Equipped Gear bar, live item inspector, rarity-colored inner wells, and Copy Merge enhancement (`+19` / `+100% MAX`).

<p align="center">
  <img src="docs/media/sheet_03_bag_and_items.jpg" alt="4-Tab Bag, Individual Items and Equipment Showcase" width="100%"/>
</p>

### 4. Regional Buy-Only Shops & Material Merchant Economy
Hearthvale & Stormridge regional shops with `(i)` item stat popups, paired with Material Merchants (`Tolan` & `Corin`) featuring a center-aligned Left-Docked Bag, bulk selection, daily gold cap tracking, and a medieval Confirm Sale modal.

<p align="center">
  <img src="docs/media/sheet_04_shops_and_merchant.jpg" alt="Regional Shops and Material Merchant Economy Showcase" width="100%"/>
</p>

### 5. 7-Category Visual Adventurer Codex (`[H]`)
Interactive 3-pane visual handbook displaying live spell ranks, full Armory & Item catalogs, discovered islands & unlocked ally NPCs, Bestiary enemy brackets with clickable drop chips, and Level Challenge Trials (`Lv.5-30`).

<p align="center">
  <img src="docs/media/sheet_05_visual_codex_handbook.jpg" alt="7-Category Visual Adventurer Codex Showcase" width="100%"/>
</p>

---

## Key Features

### World Architecture & Navigation
* **Seven Interconnected Islands:** `Hearthvale Crossing`, `Sunwashed Sands`, `Windspire Isle`, `Redfang Camp`, `Stormridge`, `Shattered Skyreach`, and `Tidewatch Port` linked by **12 bridges** (6 horizontal + 6 vertical) and **5 Teleport Waypoint Towers** with fast travel and tip loading screens (`FadeInOut.cs`, `TeleportPoint.cs`).
* **Airtight Tilemap Colliders & Walkable Beaches:** Flood-filled coastal yellow beaches sealed with `1x1` `ColliderType.Grid` `WaterBoundary` tiles, straight bridge guardrails, sealed unstaired stone mountains, and elevation stair triggers (`NewElevationEntry.cs`, `NewElevationExit.cs`).
* **Smart A* Bridge Pathfinding (`Grid2DPathfinder.cs`, `WorldMapController.cs`, `MinimapController.cs`):** Tracking any quest in `[J]` computes a bridge-aware path across islands and draws a live golden guide trail and rim directional arrow on both the Minimap and Interactive World Map `[M]`.

### Combat, Weapons, Magic & Skill Tree
* **Three Swappable Weapon Styles (`Player_ChangeEquipment.cs`):** Instant weapon switching between **Sword `[1]`** (`+14 Energy`/hit), **Bow `[2]`** (`+10 Energy`/hit), and **Spear `[3]`** (`+14 Energy`/hit) across 9 tiered Weapon ScriptableObjects (`IronSword` through `TridentPike` and `RecurveWarbow`). Only the active weapon applies weapon stats while all 5 Gear slots apply continuously.
* **Shared 100-Point Combat Energy & Elemental Spells (`PlayerMagicController.cs`, `MagicProjectile.cs`):** Passive `+2E/s` recharge boosted by weapon hits and enemy kills (`+12 / +20 / +35E` for Normal / Elite / Boss).

| Ability | Key | Cost & Cooldown | Effect & Scaling |
| :--- | :---: | :--- | :--- |
| **Fireball** | `Q` | `35 Energy` / `6-5s CD` | `15 -> 153` AOE Fire damage with detonation-synced SFX & explosion VFX |
| **Ice Shard** | `E` | `40 Energy` / `9-8s CD` | `6 + 3x3 -> 50 + 9x3` Ice damage + Freeze CC (non-Boss) & shatter VFX |
| **Thunder Drop** | `R` | `45 Energy` / `8-7s CD` | `15 -> 153` AOE Thunder damage + Stun with frame-0 lightning strike SFX |
| **Venom Strike** | *Passive* | - | `3 -> 20` Poison DPS with `35% - 45%` Lifesteal on hit |

* **Multi-Stage Skill Tree (`SkillTreeManager.cs`, `SkillManager.cs`):** Stage 1 (`1 SP`), Stage 2 (`3 SP`), and Stage 3 (`6 SP`) nodes. Earn Skill Points from Level-Ups (`+1 / +2 / +3 SP`), Level Challenge Trials (`Lv.5-30`), and one-time World Feats (Island discovery `+1 SP`, Waypoint attunement `+1 SP`, First Bracket Elite/Boss `+3 / +5 SP`).
* **Hybrid Defence & Level-Scaled Healing (`StatsManager.cs`):** Smooth damage mitigation across normal hits and heavy boss strikes (minimum 1 DMG), paired with food/potions scaling as `Flat + % Base Max HP`.

### Enemy Roster & World-Bracket Scaling (`EnemyTierController.cs`)
Enemies scale dynamically across player progression brackets and regenerate health if kited without taking damage for `4.5s`:

| Enemy Tier | Scaling & Stats (Live Brackets) | Traits & Anti-Kite |
| :--- | :--- | :--- |
| **Torch Goblin** *(Normal)* | Scales with Player Level (`Lv.1`: 24 HP / 3 DMG; smooth ramps at `Lv.11+`, `Lv.21+`, `Lv.41+`) | Vulnerable to all CC; `5% HP/s` anti-kite regen |
| **Elite Goblin** *(Elite)* | `Lv.20` (123 HP / 9 DMG / 28 EXP / 5G) / `Lv.40` (320 HP / 24 DMG / 55 EXP) / `Lv.60` (600 HP / 40 DMG / 95 EXP) | **Knockback Immune**; `3% HP/s` anti-kite regen |
| **Goblin Warlord** *(Boss)* | `Lv.20` (334 HP / 18 DMG / 80 EXP / 15G) / `Lv.40` (646 HP / 36 DMG / 160 EXP) / `Lv.60` (1207 HP / 59 DMG / 280 EXP) | **Full CC Immune**; Dedicated Boss HUD Bar (`BossHudBarUI.cs`); `3% HP/s` regen |

### Inventory, Copy Merge & Economy
* **144-Slot 4-Tab Bag (`InventoryManager.cs`, `BagInspectorUI.cs`, `EquipmentManager.cs`):** 36 scrollable slots per category (`ITEMS`, `WEAPONS`, `GEAR`, `MATS`) with auto-compacting, 8 Equipped slots (3 weapons + 5 gear), 5 rarity tiers (`Common` -> `Uncommon` -> `Rare` -> `Epic` -> `Legendary`), and Quick-Use NRE `[V]` (`QuickUseSlotUI.cs`).
* **Copy Merge Enhancement & Rarity Ascension:** Merge duplicate Weapons or Gear directly from Bag or Equipped slots for **`+5%` to all stats per copy** up to **`+19` (`+100% MAX`)**, with **Rarity Ascension** at `+15`.
* **128x128 Drop Spawn Animations (`Loot.cs`):** 7-frame `128x128` drop bounce animations for Gold, Meat, and Wood (`G_Spawn`, `M_Spawn`, `W_Spawn`) with clean mid-air pickup interruption.
* **Buy-Only Shops & Material Merchants (`ShopManager.cs`, `GameCycleManager.cs`):** `Hearthvale Shop` and `Stormridge Shop` stock regional gear and 5-minute UTC-tracked buff consumables, while `Merchant Tolan` and `Merchant Corin` buy surplus materials up to a shared `20 G/day` global cap (Weapons & Gear sell with **no daily cap**).

### Quests, Escorts & Visual Adventurer Codex
* **Branching & Multi-Chapter Quests (`QuestManager.cs`, `QuestLogUI.cs`, `DialogueManager.cs`):** Includes `Ember Watch`, `Chronicles of the Seven Isles` (3 chapters), `Warlord's Reckoning` (3 chapters), `Lost Brothers`, regional bounties, and auto-unlocked `Lv.5 / 10 / 15 / 20 / 25 / 30` Level Challenge Trials (`ProgressionMilestoneManager.cs`).
* **Checkpointed Guided Escorts (`EscortCompanion.cs`, `EscortQuestManager.cs`):** Multi-checkpoint routes (`Cedric`, `Mira`) with two-zone ambushes, safe invulnerable pausing if the player steps away, and automatic bridge anti-deadlock collision handling (`NPC.cs`).
* **7-Category Visual Codex (`AdventurerHandbookUI.cs`):** Interactive 3-pane visual handbook with tight-mesh sprite auto-fit, live unlock states (blue discovered islands, attuned waypoints, and completed-quest Ally NPCs), and cross-linked Bestiary drop chips.

### Audio, Responsive UI & Persistence
* **33-Clip SFX Architecture & 38-Channel In-Game Mixer (`SFXManager.cs`, `BGMManager.cs`):** 33 wired clips across UI, progression, 4-surface footsteps (`Grass`, `Sand`, `Wood`, `Stone`), weapons, and precision-trimmed magic SFX; monophonic `uiClickSource` (zero rapid-click trailing); spatial/temporal pickup throttling (no stacked audio blasts); and a live 2-column 38-channel mixer persisted via `PlayerPrefs`.
* **Landscape Responsiveness & Mobile Sharp Text (`LandscapeResponsivenessGuard.cs`):** Enforces `CanvasScaler.ScreenMatchMode.Expand` (`1920x1080`) across `4:3`, `16:10`, `16:9`, `19.5:9`, `20:9`, and `21:9` with center-anchored Merchant + Docked Bag layout and crisp bold SDF text sizing.
* **Atomic Save System v2 (`SaveSystem.cs`, `SaveAssetRegistry.cs`):** Debounced atomic JSON persistence (`hero_chronicles_save.json`) saving exact position, elevation, HP, level, EXP, SP, 144-slot Bag, 8 equipped slots, Copy Merge levels, active/completed/tracked quests, Level Trials, World Feats, UTC buff timers, collected pickups, and waypoints.

### Custom Unity Editor Tools & Automated QA Suite
Built-in tooling under the **`Hero Chronicles`** Unity menu bar accelerates content creation and end-to-end verification:
* **Control Hub (`Assets/Editor/AuditTools/AuditToolboxWindow.cs`):** Unified 4-tab editor hub (`Audits & Exports`, `Quests & NPCs`, `Scene & UI`, `Balance`).
* **Autonomous Play-Mode QA Suite (`Assets/Editor/AutoTest/` & `Assets/Scripts/AutoTest/`):**
  * **Gameplay Auto-Test Bot (`DungeonAutoTestBot.cs`):** 3-part save-isolated end-to-end run testing Home Scene, combat, skills, bag, shops, merchants, quests, escorts, elites, boss arena, death, and save/reload.
  * **Collider & Reachability Bot (`ColliderLeakTestBot.cs`):** 0.5-unit `Physics2D.CircleCast` BFS from initial spawn verifying all 7 islands, 12 bridge guardrails, and every outer shoreline edge.
  * **Audio Verification Bot (`AudioAutoTestBot.cs`):** Verifies all 33 SFX clips live in Play Mode + Soundboard & Bug Scanner (`SFXAuditTesterWindow.cs`).
  * **UI Screen Gallery Bot (`UIScreenGalleryBot.cs`):** Captures clean full-resolution PNG screenshots of all game screens, tabs, and modals + `INDEX_UI_Gallery.html`.
* **Visual & Data Exporters:** `WorldMapSnapshotTool.cs` (clean, marked & collider maps), `UsedGameImagesSheetExporter.cs` (categorized sprite contact sheets), `BalanceSheetPngExporter.cs` (8 balance PNGs), `AIQuestGeneratorWindow.cs`, `QuestExistingAuditTool.cs`, `QuestAutoFixWindow.cs`, and `FixBangersFontAndEncoding.cs`.

---

## Controls

| Action | Keyboard / Mouse | Mobile / Touch |
| :--- | :--- | :--- |
| **Move** | `W A S D` / Arrow Keys | Left Virtual Joystick |
| **Attack** | `Space` | Attack Button |
| **Interact (NPC / Shop / Waypoint)** | `F` | Tap Interact Prompt |
| **Switch Weapons** | `1` Sword / `2` Bow / `3` Spear | Weapon Switch HUD |
| **Cast Magic** | `Q` Fireball / `E` Ice Shard / `R` Thunder | Magic Skill Buttons |
| **Quick-Use Consumable (NRE)** | `V` *(Tap to use / Hold to swap)* | Quick-Use Slot |
| **Menus** | `B`/`I` Bag, `C` Stats, `K` Skills, `J` Quests, `M` Map, `H` Codex, `Esc` Settings / Close | Top-Right HUD Icons |

---

## Project Structure

```text
Hero-Chronicles/
|-- Assets/
|   |-- Editor/
|   |   |-- AuditTools/          # Control Hub, WorldMapSnapshot, UsedImagesSheets, BalanceSheets, SFX Tools
|   |   |-- AutoTest/            # Save-safe Play-Mode launchers (Gameplay, Audio, Collider, UI Gallery)
|   |   |-- QuestGenerator/      # AI Quest & NPC JSON generator
|   |   |-- QuestTools/          # Quest auditor, auto-fixer, NPC name sync, cascade delete, prefab sync
|   |   +-- FixBangersFontAndEncoding.cs
|   |-- Audio/SFX/               # 33 tuned WAV sound effects
|   |-- BGM/                     # Background music track
|   |-- GameQuests/              # Story, Phase 4, Escort & Lv.5-30 Level Challenge QuestSOs
|   |-- Prefabs/                 # Enemies (Torch/Elite/Warlord), 9 Magic VFX, UI & World prefabs
|   |-- Resources/               # SaveAssetRegistry.asset, SceneLoaderConfig.asset, Fonts & Shaders
|   |-- Scenes/
|   |   |-- Home Scene.unity     # Title Screen & Boot Loader (Build Index 0)
|   |   +-- SinglePlayerScene.unity  # Complete 7-Island Open World
|   |-- Scripts/
|   |   |-- AutoTest/            # Runtime Play-Mode QA bots (Gameplay, Audio, Collider, UI Gallery)
|   |   |-- BGM/                 # BGMManager & 38-channel SFXManager
|   |   |-- Combat/              # PlayerMagicController, MagicProjectile, VfxAutoDestroy
|   |   |-- Enemy/               # EnemyTierController, EnemyHealth, Status, Combat, Movement, LootTable
|   |   |-- Inventory&Shop/      # 144-slot InventoryManager, EquipmentManager, Copy Merge, ShopManager, Loot
|   |   |-- Navigation/          # Grid2DPathfinder (Smart A* bridge-aware quest routing)
|   |   |-- NPC/                 # QuestManager, DialogueManager, EscortCompanion, LocationHistoryTracker
|   |   |-- Player/              # Movement, Combat, Bow/Spear, PlayerHealth (Full-Screen Death UI), Footsteps
|   |   |-- Save/                # SaveSystem v2 (atomic JSON), SaveAssetRegistry, PersistentPickup
|   |   |-- Scene/               # HomeScreenController, SceneLoaderOverlay, SceneLoaderConfig
|   |   |-- SkillTree/           # SkillTreeManager, SkillManager, SkillSlot, SkillSOs
|   |   |-- Stats/               # StatsManager (Hybrid Defence, scaling), ExpManager, StatsUI
|   |   |-- System/              # PauseManager, ProgressionMilestoneManager, GameCycleManager
|   |   |-- Teleport/            # TeleportPoint, FadeInOut (clean white tip loading screens)
|   |   |-- Terrain/             # NewElevationEntry, NewElevationExit
|   |   +-- UI/                  # UIManager, AdventurerHandbookUI (Codex), WorldMap, Minimap, Guard, Settings
|   |-- Settings/Build Profiles/ # Windows & Android Unity 6 Build Profiles
|   +-- Terrain/                 # Island ground, elevation, bridge & SolidWaterBoundary_GridTile assets
|-- docs/
|   +-- media/                   # README Hero Banner, standalone highlights & 5 curated feature sheets
|-- Packages/
+-- ProjectSettings/
```

---

## Getting Started

### Prerequisites
* **Unity 6** (2D URP) with Windows / Android Build Support installed via Unity Hub.
* **Git LFS** installed (`git lfs install`) to pull PNG/JPG/WAV binary assets cleanly.

### Setup & Running Locally
1. Clone the repository:
   ```bash
   git clone https://github.com/Jainish-Mehta/Hero-Chronicles.git
   ```
2. Open the **`Hero-Chronicles`** folder in **Unity Hub** using Unity 6.
3. Open `Assets/Scenes/Home Scene.unity` and press **Play** (starting from `Home Scene` initializes `SaveSystem`, `SFXManager`, and `SceneLoaderOverlay`).
4. Optional: Open **`Hero Chronicles -> Control Hub`** or **`Hero Chronicles -> Auto-Test Suite`** to run automated QA verification bots or export fresh world/UI sheets.

### Building for Windows / Android
Switch to your target profile via **File -> Build Profiles** (`Windows` or `Android`) and click **Build** (or **Build and Run**).

> **Windows Tip:** Exclude your local project directory from Windows Security / real-time antivirus scanning to prevent `Library/Bee` DLL file-locking slowdowns during compilation and builds.

---

## Versioning & Branches

* **`main`** - Latest active development release (currently **`v0.0.2`**).
* **`Hero-Chronicles-v0.0.1`** - Archived snapshot of the initial `v0.0.1` release (tag `v0.0.1`).
* **`Hero-Chronicles-v0.0.2`** - Snapshot of `v0.0.2` (tag `v0.0.2`).
* Historical & multiplayer experiment snapshots (`Hero-Chronicles-Multiplayer-v0.0.1`, `Hero-Chronicles-Multiplayer-v0.0.2`, `archive/*`) are preserved as **Git Tags**.

---

## Roadmap

- [x] Seven-island open world, 12 bridges, 5 teleport waypoints, walkable beaches & airtight `1x1` Grid colliders
- [x] 3 weapon styles (Sword, Bow, Spear), 3 active spells, Poison passive, Combat Energy & Hybrid Defence
- [x] 144-slot 4-tab Bag, 8 Equipped slots, Copy Merge (`+19` / `+15` Rarity Ascension) & 128x128 drop animations
- [x] Branching multi-chapter quests, Smart A* bridge routing, Guided Escorts & `Lv.5-30` Level Challenge Trials
- [x] 7-category 3-pane Visual Adventurer Codex `[H]` & multi-ratio landscape responsiveness (`4:3` to `21:9`)
- [x] 33 wired SFX clips, 38-channel in-game SFX mixer, monophonic UI clicks & spatial pickup throttling
- [x] Atomic Save System v2 (`hero_chronicles_save.json`) & autonomous Play-Mode QA bots
- [ ] Windows Standalone `.exe` & Android `.apk` release packages (GitHub Releases)
- [ ] Gameplay trailer & combat showcase videos embedded in README
- [ ] Post-v0.0.2 asset polish (HD gathered-material icons, texture size pass & windowed desktop resize toggle)
- [ ] Co-op Multiplayer integration (building on Netcode for GameObjects prototype tags)