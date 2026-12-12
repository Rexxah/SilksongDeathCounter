# 💀 Silksong Death Counter

**Version 6.0.0**

[![Nexus Mods](https://img.shields.io/badge/Nexus%20Mods-Download-orange)](https://www.nexusmods.com/hollowknightsilksong/mods/18)

A BepInEx plugin for Hollow Knight: Silksong that tracks and displays player deaths — globally, per save slot and per boss — with a native-looking pause menu integration.

![Death Counter Preview](18-1757103880-30576942.webp)

## ✨ Features

- **On-screen HUD** — persistent death counter (`Deaths: X (Run: Y)`), toggle with **F8**
- **Per-save tracking** — each save slot has independent counters, shown on the save selection screen
- **Boss death statistics** — a full-screen panel listing every boss with your death count
  - Bosses you have **not discovered yet** appear blacked out as `???`
  - Bosses you fought but **have not defeated** show a darkened icon with your current death count
  - **Defeated** bosses show full data — including a proud `0` for hitless-run victories
- **Pause menu button** — "Boss Death Counter" entry in the pause menu, fully usable with **mouse, keyboard and controller** (d-pad/arrow navigation, A/Enter to open, B/Esc to close, stick/arrows to scroll)
- **Sea of Sorrow DLC support** — the Pharloom Bay bosses are tracked too: Abersham the Insatiable (both encounters), Captain Blueblood (town assault + final fight), Dreadclaw, Plasmidia and Plasmalax
- **Localized UI** — the mod follows the language selected in the game: English, French, German, Spanish, Italian, Portuguese (BR), Russian, Japanese, Korean, Chinese (Simplified & Traditional). Boss names come from the game's own Enemy Journal, so they are always translated correctly.
- **Run counter** — session deaths, reset with **F10**

![Boss Statistics UI](18-1757540562-901675842.webp)

## 📦 Installation

### Vortex / Nexus Mod Manager (recommended)

1. Install **BepInEx 5** for Silksong (once).
2. Click **"Mod Manager Download"** on the [Nexus Mods page](https://www.nexusmods.com/hollowknightsilksong/mods/18?tab=files) — the archive uses the standard `BepInEx/plugins/...` layout, so Vortex installs it automatically.

### Manual

1. Install **BepInEx 5** (latest stable) into your Silksong installation directory and run the game once.
2. Download the mod archive and extract it into the **game folder** — it already contains the correct structure:

```
Hollow Knight Silksong/
└── BepInEx/
    └── plugins/
        └── SilksongDeathCounter/
            ├── SilksongDeathCounter.dll
            ├── ui_bundle
            └── LICENSE.md
```

**Upgrading from 5.x:** extract the new archive into the game folder and let it overwrite the old files (same folder and file names — there is nothing to delete). Note that 5.x archives were copied into `BepInEx/plugins`; the 6.0.0 archive goes into the **game folder**. Your deaths and per-boss statistics are migrated automatically.

> ⚠️ **Official distribution is ONLY via [Nexus Mods](https://www.nexusmods.com/hollowknightsilksong/mods/18).** Re-uploads and mirrors are unauthorized.

![In-Game HUD](18-1759228755-832890113.webp)

## 🎮 Controls

| Input | Action |
|---|---|
| **F8** | Toggle the HUD death counter |
| **F10** | Reset the run (session) counter |
| **Esc → Boss Death Counter** | Open boss statistics (mouse, keyboard or controller) |
| **B / Esc** | Close the statistics panel |
| **D-pad / stick / arrows** | Scroll the statistics panel |

## ⚙️ Configuration

`BepInEx/config/com.peacestudio.silksongdeathcounter.cfg`

```ini
[Hotkeys]
ResetRunDeaths = F10   # Reset run counter
BossStats = None       # Optional hotkey for the stats panel
ToggleCounter = F8     # Toggle HUD visibility

[UI]
XPosition = 12         # HUD offset from the screen edge
YPosition = 12
FontSize = 16
CounterVisible = true

[General]
VerboseLogging = false # Detailed logs for debugging
```

## 💾 Data storage

Death data is stored as **one JSON file per save slot**:

```
<persistentDataPath>/DeathCounterData/DeathCounter_Save_<slot>.json
```

(on Windows: `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight Silksong\DeathCounterData\`)

Data from mod versions 5.x (`DeathCounterData_Save_<slot>.txt`) is **migrated automatically** the first time 6.0.0 reads a slot (normally when the main menu loads); the old files are left in place as a backup but are no longer updated. The JSON files are human-readable and can be edited while the game is closed — a file held by another program is read again later instead of being overwritten, and an invalid file is copied aside (`*.unreadable-*.json`) before the slot starts again.

## 🏗️ Architecture (for developers)

```
src/
├── Core/            ModInfo, ModLog, ModConfig, DeathCounterPlugin (entry point)
├── Data/            BossDatabase (single boss registry), SlotData models, DeathDataStore (JSON persistence + 5.x migration)
├── Game/            GameInterop – all game-state queries (save slot, PlayerData flags, Enemy Journal)
├── Localization/    ModLocalization – translated UI strings, follows the in-game language
├── Tracking/        DeathTracker – death/run counters + current boss fight state
├── Patches/         Harmony patches: hero death, boss fight detection, game lifecycle, pause menu button
└── UI/              HudOverlay, SaveSlotDeathLabels, BossStatsPanel (pause + input)
                     ├─ BundleStatsView – the ui_bundle panel (cards named by ModKey)
                     └─ BossCardStates  – discovery/defeat logic of a card
```

Design rules that keep the mod easy to update:

- **Adding a boss** = one line in `BossDatabase` (+ a card in the Unity `ui_bundle` project if it should appear in the panel).
- **All persistence** goes through `DeathDataStore`; nothing else touches files.
- **All game-state queries** go through `GameInterop`; patches only detect events.
- Every game hook is applied independently — one hook broken by a game update won't disable the rest of the mod.
- Boss defeat detection uses the game's own data first: `PlayerData` "defeated" flags with an Enemy Journal (`KillCount`) fallback, plus the mod's own record of fights it saw you win.

### Building from source

Requirements: **.NET SDK** (or Visual Studio 2022) and the game with **BepInEx 5** installed. The repository contains no game, Unity or BepInEx files — the project references them straight from your game folder (default: the Steam install).

```
dotnet build -c Release
dotnet build -c Release -p:SilksongDir="D:\Games\Hollow Knight Silksong"   # game installed elsewhere
```

A Release build automatically produces a Nexus/Vortex-ready archive at `bin/SilksongDeathCounter-<version>.zip`. The boss statistics panel (`ui_bundle`) is built separately in Unity and is not in the repository (it contains game art); put it in `UnityPrebUI/ui_bundle` before building the release package.

### Public API for other mods

`DeathCounterApi` exposes events and state for integrations such as Discord
Rich Presence — current boss, attempt number, death counters:

```csharp
using SilksongDeathCounter;

DeathCounterApi.BossFightStarted += (bossKey, name) =>
    SetPresence($"Fighting {name} — attempt {DeathCounterApi.CurrentBossAttempt}");
DeathCounterApi.PlayerDied += (total, run, bossKey) => SetPresence($"Deaths: {total}");

int totalDeaths = DeathCounterApi.GetTotalDeaths();
```

Full API reference, architecture guide and the "adding a new boss" checklist:
[docs/Documentation.md](docs/Documentation.md) · boss data reference:
[docs/BossData.md](docs/BossData.md).
(`DeathTracker.GetTotalDeaths()` / `GetRunDeaths()` still work for older integrations.)

## 📝 Changelog

### 6.0.0
Compared with 5.1.0 (full list: [docs/NEXUS_CHANGELOG_6.0.0.md](docs/NEXUS_CHANGELOG_6.0.0.md)):

- **New:** Sea of Sorrow DLC bosses — Plasmalax, Abersham the Insatiable (tavern + nest), Dreadclaw, Plasmidia, Captain Blueblood (town assault + final fight)
- **New:** spoiler-free boss cards — undiscovered bosses are blacked out (`???`), undefeated bosses are dimmed, defeated bosses show full stats (0 deaths included); wins are read from your save
- **New:** UI in all game languages; boss names from the game's Enemy Journal, repeat fights numbered ("Lace II")
- **New:** controller/keyboard support in the stats panel (B/Esc to close, stick/d-pad/arrows to scroll)
- **New:** `[General] VerboseLogging`; public API `DeathCounterApi` for other mods (used by Silksong Rich Presence)
- **Fixed:** the pause-menu button works with keyboard and controller
- **Fixed:** starting a new game switches the counter to the new save (5.1.0 kept counting on the previously loaded one)
- **Fixed:** boss fights no longer get stuck after a missed win; they end on victory, death or leaving the room
- **Fixed:** *Backer Credits* fights (Crust King Khann, Skarrsinger Karmelita, Seth) and the Forebrothers' "both alive" phase are counted on their cards
- **Fixed:** F8 on the main menu, the Run counter after loading another save, the pause menu when `ui_bundle` is missing
- **Changed:** JSON data per save slot with automatic migration of all 5.x formats; safer saving (no half-written files; a file in use by another program is never overwritten; an invalid file is copied aside first)
- **Changed:** the archive contains `BepInEx/plugins/SilksongDeathCounter/` — extract it into the game folder
- **Changed:** full code refactor (modular `src/`, SDK-style project); every game hook loads independently
- **Removed:** import of pre-5.0 totals from the BepInEx config (`[Save_N] TotalDeaths`)

## 📜 License & Distribution

**Proprietary — All Rights Reserved.** Source available for viewing and educational purposes only. Redistribution, re-uploading, mirroring, mod-pack inclusion and commercial use are prohibited. Official distribution **only** through [Nexus Mods](https://www.nexusmods.com/hollowknightsilksong/mods/18). See [LICENSE.md](LICENSE.md).

## 🙏 Credits

**Author:** [Rexxah (PeaceStudio)](https://www.nexusmods.com/hollowknightsilksong/users/54723662)

Special thanks: **Team Cherry** (Hollow Knight: Silksong), **BepInEx Team**, **HarmonyX**.

*Hollow Knight: Silksong © Team Cherry. This mod is not affiliated with or endorsed by Team Cherry.*
