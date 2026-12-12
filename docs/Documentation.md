# Silksong Death Counter — Developer Documentation

Version 6.0.0. This document explains how the mod works internally, how to
maintain it (especially adding new bosses) and how other mods can integrate
with it. For the boss name/flag reference extracted from the game files see
[BossData.md](BossData.md).

---

## 1. Overview

A BepInEx 5 plugin for Hollow Knight: Silksong that:

- counts player deaths (total per save slot + per session),
- attributes deaths to the boss being fought,
- tracks which bosses were defeated / encountered / undiscovered,
- shows a HUD counter, save-slot labels and a boss statistics panel,
- is localized into every language the game supports.

Runtime requirements: BepInEx 5.x, the `ui_bundle` file next to the DLL
(the boss statistics panel; without it the panel is disabled, counting
still works).

## 2. Project layout

```
SilksongDeathCounter.csproj   SDK-style, net472; references the game + BepInEx assemblies
                              from the game folder ($(SilksongDir)); Release build creates the Nexus zip
UnityPrebUI/ui_bundle         Unity UI of the boss statistics panel (built in Unity; git-ignored -
                              it contains game art and the game font)
SourceGameCode/               decompiled game source (pre-DLC), reference only (excluded from build, git-ignored)
GameDisasemmbly/              decompiled game source (Sea of Sorrow DLC build), reference only (excluded, git-ignored)
src/
├── Api/DeathCounterApi.cs        public API + events for other mods
├── Core/
│   ├── ModInfo.cs                GUID / name / version (bump here + csproj)
│   ├── DeathCounterPlugin.cs     entry point, wires modules, applies patches
│   ├── ModConfig.cs              all BepInEx config entries
│   └── ModLog.cs                 logging (Debug gated by VerboseLogging)
├── Data/
│   ├── BossDatabase.cs           THE boss registry (one line per boss)
│   ├── SlotData.cs               data models
│   ├── SlotJson.cs               JSON writer/parser for the slot files
│   └── DeathDataStore.cs         persistence: JSON per save slot + 5.x migration
├── Game/GameInterop.cs           all game-state queries (save slot, PlayerData, journal)
├── Localization/ModLocalization.cs  mod UI strings for all game languages
├── Tracking/DeathTracker.cs      death/run counters + current fight state
├── Patches/
│   ├── HeroDeathPatches.cs       player death hook
│   ├── BossFightPatches.cs       fight start/end detection
│   ├── BossDefeatedEventPatches.cs  "BOSS DEFEATED" event (ZeroHpIsNotDefeat bosses)
│   ├── GameLifecyclePatches.cs   save load / quit / new game (one patch class per hook)
│   └── PauseMenuPatches.cs       pause menu button + navigation
└── UI/
    ├── HudOverlay.cs             corner death counter
    ├── SaveSlotDeathLabels.cs    "Deaths: N" on the save select screen
    ├── BossStatsPanel.cs         stats panel: pause + input around the view
    ├── BundleStatsView.cs        the ui_bundle panel (cards named by ModKey)
    └── BossCardStates.cs         discovered/defeated logic of one card
```

Design rules:

- **All persistence** goes through `DeathDataStore` — nothing else touches files.
- **All game-state queries** go through `GameInterop` — patches only detect events.
- Each patch class is applied independently (`DeathCounterPlugin.PatchClasses`),
  so one hook broken by a game update cannot disable the whole mod. Harmony
  applies a class all-or-nothing, so the boss-fight and lifecycle hooks are
  one nested class per hook (`BossFightPatches.PatchClasses`,
  `GameLifecyclePatches.PatchClasses`); the pause-menu hooks stay together
  because they only work as a pair.

## 3. Detection flows

### 3.1 Player death

`HeroVibrationController.PlayHeroDeath` (fires exactly once per death)
→ `DeathTracker.AddDeath()` → `DeathDataStore.RecordDeath` (immediate flush)
→ HUD update → `DeathCounterApi.PlayerDied` event.
If a boss fight is active, the death is attributed to `CurrentBossKey`.

### 3.2 Boss fight start

1. `DisplayBossTitle.OnEnter` prefix — the boss title banner. The raw title
   key is canonicalized by `BossDatabase.CanonicalizeBossKey(key, bossHp,
   sceneName)`; `sceneName` is the scene of the GameObject that shows the
   title (correct for additively loaded boss scenes):
   - `<KEY>_BC` (game option *Backer Credits*) → `<KEY>` when `<KEY>` is known
     (Plasmalax, Crust King Khann, Skarrsinger Karmelita, Seth),
   - `DOCK_GUARD_SOLO`/`DOCK_GUARD_THROWER`/`DOCK_GUARD_DUO` →
     `FOREBROTHERS_FIGHT` (one fight),
   - `LACE` with boss HP ≥ 500 → `LACE_2`,
   - `GIANT_BONE_FLYER` with HP ≥ 600 → `GIANT_BONE_FLYER_2`,
   - `BAY_GULL_BOSS` in scene `Bay_Island_Pillars` → `BAY_GULL_BOSS_2`
     (both Abersham fights have 1000 HP — only the scene differs),
   - `BAY_PIRATE_BOSS` in scene `Bay_Treasure_Island` or with HP ≥ 1000 →
     `BAY_PIRATE_BOSS_2`.
2. The boss `HealthManager` is located: exact list from
   `BossSceneController.Instance.BossHealthLookup` when present, otherwise the
   highest-HP (> 50) HealthManager in the scene.
3. If the boss carries `BlackThreadState.IsBlackThreaded` **and** the database
   has a `<KEY>_BT` entry, the Act 3 rematch is tracked separately
   (e.g. `SKULL_KING_BT`).
4. Final bosses have no banner — their scenes are detected in
   `OnSceneLoaded`: `Cradle_03` → `SILKSONG`, `Abyss_Cocoon` → `LOST_LACE`.

### 3.3 Boss fight end (victory)

Any of these marks the boss defeated (`DeathTracker.OnBossDefeated`):

- `EnemyJournalManager.RecordKill` postfix with the current boss's record —
  the strongest signal (the game itself says "this boss died"),
- `BossSceneController.CheckBossesDead` with `bossesLeft <= 0`,
- `HealthManager.Die` on the tracked boss — **except** for entries with
  `ZeroHpIsNotDefeat` while the boss still has `hasSpecialDeath` set
  (Captain Blueblood II can survive a lethal hit, Plasmidia only becomes
  killable near the end); for those the game's `"BOSS DEFEATED"` event
  (`EventRegister.SendEvent` prefix, `BossDefeatedEventPatches`) ends the
  fight instead,
- the boss's PlayerData "defeated" flag turning **false → true** during the
  fight (`DeathTracker.CheckDefeatFlag`, every frame) — required for fights
  the boss survives (Abersham flees the tavern: no death, no journal kill)
  and a backup for every boss with a flag. A flag already set when the fight
  started is ignored, so refights are not ended on the spot.

Victory also sets a **persistent `Defeated` flag in the mod's own save data**
(self-healing): even if the game never records the kill (ending cutscenes),
the boss stays unlocked in the panel from then on.

A fight ends *without* victory (no flag, `BossFightEnded(defeated: false)`)
on: player death, the fight's scene being unloaded (leaving the room — the
scene of the title banner's GameObject, or `Cradle_03`/`Abyss_Cocoon`;
`SceneManager.sceneUnloaded`, so additive scene loads during a fight do not
end it), quit to menu, save slot change (load or new game).

### 3.4 "Is this boss defeated?" (panel state)

`BossCardStates.Compute` combines three sources (any one suffices):

1. **PlayerData flag** (`defeated*` bools — see BossData.md). Special cases:
   `SILKSONG` uses `blackThreadWorld` (set on the ending that starts Act 3;
   her journal kill covers the other endings), `BAY_GULL_BOSS` uses
   `bayHugeGullChasedFromTavern`, `BAY_PIRATE_BOSS_2` uses
   `upgradedSeafarerCrest`.
2. **Enemy Journal kill count** (`EnemyJournalRecord.KillCount > 0`) — skipped
   for entries with `JournalSharedRecord` (Lace, Savage Beastfly, Skull
   Tyrant BT, Abersham, Captain Blueblood share one record between two
   encounters, so the count cannot tell them apart).
3. **The mod's own `Defeated` flag** (3.3).

Card states: `Defeated` (full data, count may be 0) → `NotDefeated`
(encountered: journal-seen or died to it; dimmed) → `Undiscovered` (black
silhouette + `???`).

## 4. Data storage

One JSON file per save slot:
`<persistentDataPath>/DeathCounterData/DeathCounter_Save_<slot>.json`

```json
{
  "version": 3,
  "saveSlot": 1,
  "totalDeaths": 87,
  "lastUpdated": "2026-07-11 21:14:03",
  "bosses": [
    {
      "bossKey": "LACE_2",
      "modKey": "Lace_2",
      "deaths": 6,
      "firstDeath": "2026-07-02 18:03:11",
      "lastDeath": "2026-07-02 19:20:45",
      "defeated": true
    }
  ]
}
```

- Written and read by `SlotJson`, **not** Unity's `JsonUtility`: for types
  from a plugin assembly loaded at runtime, JsonUtility silently drops nested
  custom classes, so the `bosses` list was never saved by early 6.0.0 test
  builds (format version 2).
- Written at once on every change (death, boss defeat, migration, new game).
  Writes go to a `.tmp` file that then replaces the data file.
- Legacy 5.x text files (`DeathCounterData_Save_<slot>.txt`) are migrated on
  first read (keys canonicalized, e.g. `*_BC` and `DOCK_GUARD_*`) and left
  in place as a backup.
- A version-2 file gets its boss list back from the 5.x text file, unless the
  text file's total is larger (the slot was restarted since).
- Legacy formats read: 5.1 `Boss_Key=`/`DeathsCount=` blocks, earlier 5.x
  `Boss=`/`DeathCount=` blocks and the one-line `Boss=KEY|Deaths=N`.
- The 5.x file is migrated only when no JSON file exists.
- A file held by another program (backup/sync tool, editor) is never
  overwritten: deaths are counted in memory, the read is retried every 2 s
  (and on every save attempt), and once it succeeds the deaths counted
  meanwhile are added to the file's data and saved. The same happens when a
  file that did not exist (or was not visible) at load appears before the
  first save. Deaths still unsaved at game exit are reported as an error.
- An invalid JSON file is copied to
  `DeathCounter_Save_<slot>.unreadable-<time>.json` (an identical earlier
  copy is reused) and the slot starts from 0. If the copy cannot be made,
  the slot is not saved for the session (a new game on it lifts this).
- Writes go to a `.tmp` file flushed to disk, which then replaces the data
  file. Every change is written at once; a failed write is logged once and
  retried every 10 s, and on quit/exit (the dirty slots only); a later
  success logs "saved again".
- Dates without a value (e.g. a boss marked defeated with 0 deaths) are
  written as `""`.
- Files may be hand-edited while the game is closed.

## 5. Localization

- Mod UI strings: `ModLocalization` ships translations for EN, FR, DE, ES,
  IT, PT-BR, RU, JA, KO, ZH-Hans, ZH-Hant. The language follows
  `Language.CurrentLanguage()` and switches live via
  `FontManager.OnLanguageChanged`. Detection is **by enum name string**, so
  game-side enum renumbering cannot break it.
- Boss names: taken from the Enemy Journal (`DisplayName` key + sheet →
  `Language.Get`) — the game translates them itself. Repeat encounters get a
  Roman numeral suffix ("Lace II"). Fallback: the card label baked in the
  bundle.

## 6. Stats panel

The panel is the hand-made Unity prefab `CanvasDeathCounterStatsMod` from
`ui_bundle` (`BundleStatsView`). Cards are baked into the prefab under
`CardPanelDCB`, one per boss, **named exactly like the boss's `ModKey`**
(children: `BossName` Text, `DeathCount` Text,
`RoundIcon/IconMask/IconImage` Image); the mod only updates texts and icon
tint. A boss without a card is tracked but not shown.

The bundle has 49 cards (the 7 Sea of Sorrow bosses included). Cards still
missing: `Skull_Tyrant_2` (Act 3 Skull Tyrant rematch) and
`Summoned_Saviour`.

Unity versions: the game runs **6000.0.61f1** (before the Sea of Sorrow
update 6000.0.50f1). The bundle is built in the Unity project
`My project` (menu **Assets → Build AssetBundles**, output
`Assets/AssetBundles/ui_bundle`, copied to the git-ignored `UnityPrebUI/ui_bundle`) with
editor 6000.2.5f1 — the 5.1.0 bundle was built the same way and worked.
Edits must be applied to the `CanvasDeathCounterStatsMod` **prefab** (scene
overrides → Apply All); Unity skips rebuilding a bundle whose prefab did
not change.

`BossStatsPanel` owns the behavior around the view: pausing, restoring the
pause menu, close on Esc/controller-B (`MenuCancel`), scrolling with
stick/d-pad/arrows.

## 7. Adding a new boss (game update checklist)

1. **Find the boss title key** — with `[General] VerboseLogging = true`, start
   the fight and read `Boss title displayed: <KEY>` from
   `BepInEx/LogOutput.log`.
2. **Find the journal record name** — extract with UnityPy (see BossData.md
   for the exact script/paths; addressable bundles have their Unity version
   stripped, so set `UnityPy.config.FALLBACK_UNITY_VERSION`, e.g.
   `"6000.0.61f1"`), or check the log: the mod prints resolved records at
   Debug level.
3. **Find the PlayerData flag (optional)** — search the decompiled
   `GameDisasemmbly/Assembly-CSharp/PlayerData.cs` for `defeated*`, then make
   sure the game sets it on **defeat**, not when the fight starts
   (`encountered*` flags are set at the title). No flag is fine — the
   journal + the mod's own Defeated flag cover it.
4. **Add one line to `BossDatabase.All`:**
   ```csharp
   new BossDef("NEW_BOSS_KEY", "New_Boss_ModKey", "defeatedNewBoss", "Journal Record Name"),
   ```
   - `ModKey` = card object name in the bundle.
   - Repeat encounter? Set `encounter: 2` (adds " II") and, if it shares the
     journal record with the base fight, `journalSharedRecord: true`.
   - Black-thread rematch? Name the key `<BASE>_BT` — detection is automatic.
   - Scripted death where 0 HP is not always a defeat? `zeroHpIsNotDefeat: true`
     (see 3.3).
5. **Stats panel**: add a card GameObject named exactly like `ModKey`
   (see section 6) in the Unity project and rebuild `ui_bundle`.
6. Special cases (same title key for two fights) → extend
   `BossDatabase.CanonicalizeBossKey` (HP and/or scene name).

## 8. API for other mods (Rich Presence etc.)

Reference `SilksongDeathCounter.dll`; everything lives in
`SilksongDeathCounter.DeathCounterApi`:

```csharp
using SilksongDeathCounter;

// Events (main thread; your exceptions are caught and logged):
DeathCounterApi.BossFightStarted += (bossKey, displayName) =>
    Presence.Set($"Walczy z {displayName} — podejście {DeathCounterApi.CurrentBossAttempt}");

DeathCounterApi.BossFightEnded += (bossKey, defeated) =>
    Presence.Set(defeated ? "Boss pokonany!" : "Eksploruje Pharloom");

DeathCounterApi.PlayerDied += (totalDeaths, runDeaths, bossKey) =>
    Presence.Set($"Śmierci: {totalDeaths} (sesja: {runDeaths})");

// Polling / state:
bool fighting  = DeathCounterApi.IsInBossFight;
string key     = DeathCounterApi.CurrentBossKey;         // e.g. "LACE_2"
string name    = DeathCounterApi.CurrentBossDisplayName; // localized, "Lace II"
int attempt    = DeathCounterApi.CurrentBossAttempt;     // deaths on boss + 1
int total      = DeathCounterApi.GetTotalDeaths();
int run        = DeathCounterApi.GetRunDeaths();
int bossDeaths = DeathCounterApi.GetBossDeaths("LACE_2");
bool beaten    = DeathCounterApi.IsBossDefeated("LACE_2");
```

Event semantics:

| Event | When | Args |
|---|---|---|
| `BossFightStarted` | title banner / boss scene entered | bossKey, localized name |
| `BossFightEnded` | victory, death, leaving the fight's room, quit, slot change | bossKey, `defeated` bool |
| `PlayerDied` | every death | total, run, bossKey or null |

A fight interrupted by death raises `PlayerDied` (with the boss key) and then
`BossFightEnded(key, false)`. Boss keys are stable across game languages —
use `CurrentBossDisplayName` only for display.

`DeathTracker.GetTotalDeaths()` / `GetRunDeaths()` remain for backwards
compatibility with existing integrations.

## 9. Build & release

The repository holds no game, Unity or BepInEx files. The project references
them from the game folder: `Hollow Knight Silksong_Data/Managed/*.dll` and
`BepInEx/core/{BepInEx,0Harmony}.dll`. Default game folder: the Steam
install; override with `-p:SilksongDir="..."`, an environment variable
`SilksongDir`, or a git-ignored `SilksongDeathCounter.csproj.user`. A missing
game or BepInEx stops the build with a clear error.

```
dotnet build -c Release
```

The release package takes the panel from `UnityPrebUI/ui_bundle`
(override: `-p:UiBundlePath=...`); without it the build warns and the zip
has no statistics panel.

produces `bin/Release/SilksongDeathCounter.dll` and
`bin/SilksongDeathCounter-<version>.zip` with the `BepInEx/plugins/...`
layout (Vortex-ready). Version bump: `src/Core/ModInfo.cs` + `<Version>` in
the csproj.
