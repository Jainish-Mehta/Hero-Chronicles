# Hero Chronicles

![Unity](https://img.shields.io/badge/Unity-6%20(URP%202D)-black?logo=unity)
![Version](https://img.shields.io/badge/Version-v0.0.2-blue)
![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20Android-brightgreen)

**Hero Chronicles** (*Islands of the Fallen Keep*) is a 2D top-down Action RPG built in **Unity 6 (URP 2D)** and **C#**.

---

## Key Features (v0.0.2)

- **Seven Interconnected Islands:** Hearthvale Crossing, Sunwashed Sands, Windspire Isle, Redfang Camp, Stormridge, Shattered Skyreach, and Tidewatch Port, linked by 12 bridges, 5 Teleport Waypoints, and walkable coastal beaches.
- **Combat & Magic:** 3 weapon styles (`Sword [1]`, `Bow [2]`, `Spear [3]`), 3 active spells (`Fireball [Q]`, `Ice Shard [E]`, `Thunder Drop [R]`), passive `Venom Strike` poison + lifesteal, 100-point Combat Energy pool, Hybrid Defence, and world-bracket enemy scaling (`Torch Goblin`, `Elite Goblin`, `Goblin Warlord Boss`).
- **Inventory, Copy Merge & Economy:** 144-slot 4-tab Bag (`ITEMS`, `WEAPONS`, `GEAR`, `MATS`), 8 Equipped slots, Copy Merge enhancement (`+5%` all stats up to `+19` / `+100%` max, `+15` Rarity Ascension), Quick-Use slot `[V]`, Buy-Only Shops, and Material Merchants.
- **Quests, Escorts & Visual Codex:** Branching multi-chapter quest chains, Smart A* bridge trail tracking on Minimap & World Map `[M]`, checkpointed Guided Escorts, Level Challenge Trials (`Lv.5-30`), and a 7-category Genshin-style Visual Adventurer Codex `[H]`.
- **Audio & Responsive UI:** 33 wired SFX clips, live 38-channel 2-column in-game SFX Mixer (`Settings -> Audio -> MORE AUDIO`), monophonic UI clicks, spatial pickup throttling, and full landscape responsiveness (`4:3` to `21:9`).
- **Save System v2:** Atomic JSON world save (`hero_chronicles_save.json`) with independent `PlayerPrefs` audio/UI preferences.

---

## Repository Versioning

- **`main`** - Always tracks the latest active release (currently `v0.0.2`).
- **`Hero-Chronicles-v0.0.1`** - Snapshot of the initial release (`v0.0.1`).
- **`Hero-Chronicles-v0.0.2`** - Snapshot of `v0.0.2`.
- Historical/experimental branches (`Hero-Chronicles-Multiplayer-v0.0.1`, `Hero-Chronicles-Multiplayer-v0.0.2`, etc.) are preserved as **Git Tags**.