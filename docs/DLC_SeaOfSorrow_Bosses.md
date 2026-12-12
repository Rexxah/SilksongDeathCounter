# Sea of Sorrow (DLC) – boss mapping

Status: **implemented** in `BossDatabase` / `BossFightPatches` / `BossDefeatedEventPatches` / `DeathTracker` (2026-12-12, game build with the DLC installed, Unity 6000.0.61f1). The rebuilt `ui_bundle` has a card for each of the 7 ModKeys below.

All values below were extracted from the **game files**, not guessed:

- Journal records: `journalrecords.bundle` (the 28 DLC records are the ones whose icons live in `journal_enemy_icons_patch`)
- Titles and names: `EN_Titles` and `EN_Journal` from `resources.assets`
- Boss banners, HP and flags: PlayMaker FSMs decoded from every scene bundle (`scenes_scenes_scenes/*.bundle`), every `fsmtemplates*` bundle and every prefab/corpse bundle
- Code: decompiled `Assembly-CSharp` (`GameDisasemmbly/`, compared against the pre-DLC `SourceGameCode/`)

Each fact was then re-checked by an independent adversarial pass.

The DLC area is **Pharloom Bay**; its internal scene prefix is `Bay_`. The DLC adds **5 bosses**. They need **7 BossDefs plus 1 title alias**, because Abersham and Captain Blueblood are each fought twice under the same title key.

## Mapping

| BossKey | ModKey | EN name | JournalName | PlayerDataBool | JournalShared | Enc | Scene | HP at banner | Raw title → BossKey |
|---|---|---|---|---|---|---|---|---|---|
| `BAY_GULL_BOSS` | `Abersham_The_Insatiable_1` | Abersham the Insatiable | `Gull Boss` | `bayHugeGullChasedFromTavern` | true | 1 | `Bay_Island_Tavern` | 1000 | `BAY_GULL_BOSS` in scene `Bay_Island_Tavern` |
| `BAY_GULL_BOSS_2` | `Abersham_The_Insatiable_2` | Abersham the Insatiable | `Gull Boss` | `defeatedBayGull` | true | 2 | `Bay_Island_Pillars` | 1000 | `BAY_GULL_BOSS` in scene `Bay_Island_Pillars` |
| `BAY_PIRATE_BOSS` | `Captain_Blueblood_1` | Captain Blueblood | `Pirate Boss` | `defeatedBayTownAssault` | true | 1 | `Bay_01_boss` (additive in `Bay_01`) | 400 | `BAY_PIRATE_BOSS`, HP < 1000 / scene `Bay_01_boss` |
| `BAY_PIRATE_BOSS_2` | `Captain_Blueblood_2` | Captain Blueblood | `Pirate Boss` | `upgradedSeafarerCrest` | true | 2 | `Bay_Treasure_Island` (Hatchery Rock) | 1600 | `BAY_PIRATE_BOSS`, HP ≥ 1000 / scene `Bay_Treasure_Island` |
| `BAY_PIRATE_KELP` | `Dreadclaw` | Dreadclaw | `Pirate Boss Kelp` | `defeatedKelpPirateCrew` | false | 0 | `Bay_Cave_11` | 1100 | 1:1 |
| `BAY_BLUE_ANGEL` | `Plasmidia` | Plasmidia | `Blueblood Angel` | `defeatedBlueAngel` | false | 0 | `Bay_Cave_10` | 1750 | 1:1 |
| `BAY_BLUE_WHALE` | `Plasmalax` | Plasmalax | `Blueblood Whale` | — (journal fallback) | false | 0 | `Bay_Island_Basement_boss` (additive in `Bay_Island_Basement`) | 950 | `BAY_BLUE_WHALE`, **and `BAY_BLUE_WHALE_BC` → alias** |

`BossDatabase.All` lines:

```csharp
new BossDef("BAY_GULL_BOSS",     "Abersham_The_Insatiable_1", "bayHugeGullChasedFromTavern", "Gull Boss",        journalSharedRecord: true, encounter: 1),
new BossDef("BAY_GULL_BOSS_2",   "Abersham_The_Insatiable_2", "defeatedBayGull",             "Gull Boss",        journalSharedRecord: true, encounter: 2),
new BossDef("BAY_PIRATE_BOSS",   "Captain_Blueblood_1",       "defeatedBayTownAssault",      "Pirate Boss",      journalSharedRecord: true, encounter: 1),
new BossDef("BAY_PIRATE_BOSS_2", "Captain_Blueblood_2",       "upgradedSeafarerCrest",       "Pirate Boss",      journalSharedRecord: true, encounter: 2, zeroHpIsNotDefeat: true),
new BossDef("BAY_PIRATE_KELP",   "Dreadclaw",                 "defeatedKelpPirateCrew",      "Pirate Boss Kelp"),
new BossDef("BAY_BLUE_ANGEL",    "Plasmidia",                 "defeatedBlueAngel",           "Blueblood Angel",  zeroHpIsNotDefeat: true),
new BossDef("BAY_BLUE_WHALE",    "Plasmalax",                 null,                          "Blueblood Whale"),
```

Notable traps:

- **Both Abersham fights have 1000 HP and an identical FSM.** HP cannot split them; the **scene** can. Use the banner owner's scene, `DisplayBossTitle.Owner.scene.name`, which is also correct for additive boss scenes.
- **Plasmalax's title is a variable.** It is `BAY_BLUE_WHALE`, or `BAY_BLUE_WHALE_BC` when the *Backer Credits* option is on. The game decides this in `ConvertBoolToString($Backer Credits Enabled)`. Without the alias, those fights are saved under an unknown key.
- **Captain Blueblood has no `defeatedPirateBoss` flag.**
  - In the town assault, `defeatedBayTownAssault` is set only after you talk to the kneeling captain ("Bay Defeat NPC", state End).
  - In the final fight, `upgradedSeafarerCrest` is set by the Crest Get Shrine bind after the fight. Bay NPCs read it as `$Completed Sea of Sorrow`.
- **The "Pirate Boss" journal kill is recorded only after the final fight.** It happens after the crest bind and a scene reload (`Return Scene/Award Boss Journal Entry`, `CompleteJournalRecordV2`). That kill also auto-completes 6 pirate records, including Scourer Bosun. This is why `JournalSharedRecord` must be true.
- **Two PlayerData flags are set at fight START, not on defeat.** Never use `encounteredBlueAngel`, `encounteredKelpPirateCrew`, `blueWhale_encountered` or `bayPirateBossFinalEncountered` as defeat flags.
- **Defeat flags are set about 3.7 s after the kill, from the corpse prefab.** `defeatedBayGull`, `defeatedKelpPirateCrew` and `defeatedBlueAngel` (about 5.7 s) are set by the corpse, not by the boss. The mod's own persisted `Defeated` mark covers the gap.

## Per boss

### Abersham the Insatiable (`Gull Boss`)

**Encounter 1: tavern attack (`Bay_Island_Tavern`).** The gull attacks the Salty Shell while quest *Giant Gull Hunt Pre* is tracked, *Giant Gull Hunt* is not, and `bayHugeGullChasedFromTavern == false`. The banner shows in state `Roar 2`.

It **never dies**. Below 700 HP, or after a stun combo, it is stunned, sets `bayHugeGullChasedFromTavern = true` and flies away. That triggers **none of the mod's end signals**: no `HealthManager.Die`, no `RecordKill`, no `BossSceneController`.

→ The mod ends this fight when the PD bool turns true (`DeathTracker.CheckDefeatFlag`).

Edge case: if the `RipAndShred` music cue is still playing when the attack spawns, the banner is skipped (`QUICK ROAR`) and that attempt is not tracked.

**Encounter 2: nest at The Pillars (`Bay_Island_Pillars`).** The banner shows in state `Roar`. Abersham dies normally, so the `Die` prefix ends the fight and `RecordKill("Gull Boss")` is a backup. The corpse sets `defeatedBayGull`. It is a one-time fight (`DeactivateIfPlayerdataTrue defeatedBayGull`).

Neither fight has a `BlackThreadState`, so no `_BT` entries are needed.

### Captain Blueblood (`Pirate Boss`) – the final boss of the DLC

**Encounter 1: Pharloom Bay assault (`Bay_01_boss`).** This is a 4-wave `BattleScene`, and Blueblood (400 HP) appears in Wave 4. The banner shows only then (state `Intro Roar`), so deaths in waves 1–3 do not count toward the boss. At 0 HP he always goes to "Die", so the `Die` prefix is correct. No journal kill is recorded.

Gate: `defeatedBayTownAssault == false`, `UnlockedBaySubmersible`, `completedMemory_seafarer`.

**Encounter 2: final fight at Hatchery Rock (`Bay_Treasure_Island`).** The prefab has 400 HP, but `SetHP 1600` runs in `Final Idle`, before the banner (state `Final Roar`).

⚠ **The `Die` prefix ends this fight too early.** At 0 HP the boss checks its X position. Outside [277.29, 305.61] it goes to "Stay Alive" (+5 HP) and the fight continues. The mod would already have recorded a false defeat.

→ For this key, ignore `Die` and end on the `"BOSS DEFEATED"` event (`EventRegister.SendEvent`, hooked on its `int` overload so every sender is caught), which is sent after the check passes.

### Dreadclaw (`Pirate Boss Kelp`)

This is the 4th wave ("Wave Final") of the Kelp Pirate Crew battle in `Bay_Cave_11`. The boss is `Bay Pirate Hulk Kelp Variant` (1100 HP) and the banner shows in state `Wake Roar`. It dies normally, and the corpse sets `defeatedKelpPirateCrew`.

The same FSM template (`bay_pirate_hulk_control`) is also used by the **Scourer Bosun** (170 HP) in `Bay_Armada` and `Bay_Fort_08`. There the `Wake Roar` state cannot be reached (`Is Kelp = false`), but you can add an optional guard that ignores `BAY_PIRATE_KELP` when HP < 500.

Do not detect this fight by scene: `Bay_Cave_11` has a bench.

### Plasmidia (`Blueblood Angel`)

`Bay_Cave_10`, 1750 HP. The first fight starts after hooking her with the Linecaster. Refights start from a trigger, and the banner shows on every attempt.

⚠ `hasSpecialDeath = 1` until "Allow Defeat" (below about 20% HP) or the first "Grab Hero End". A `Die` before then is not a real defeat.

→ For this key, skip the `Die` prefix while `__instance.hasSpecialDeath` is true. The real kill comes later, and `RecordKill("Blueblood Angel")` from the corpse is a backup.

The corpse sets `defeatedBlueAngel`. Achievement: `BAY_DEFEAT_ANGEL`.

### Plasmalax (`Blueblood Whale`)

The boss scene `Bay_Island_Basement_boss` is loaded additively under Gamorga island while `BaySubmersibleDidFirstTravel == false`. The boss object is `Head`, with 950 HP. 0 HP always leads to "Death Hit", so the `Die` prefix is correct, and the journal kill is recorded.

There is **no defeat PD bool**, so the card relies on the journal (`KillCount > 0`). Defeating Plasmalax unlocks the submersible, which is required before the town assault.

## Checked: not bosses

- **Scourer Bosun** (`Pirate Huge`, 170 HP, kills 2), **Laomuu** (`Jelly Giant`, 90 HP), **Heavy Groll** (75 HP) and other DLC enemies: regular or elite enemies, with no banner.
- **`BAY_ARMADA` "Blueblood Armada"**: the key exists in `EN_Titles` but **no FSM uses it**.
- **`BAY_BLUEISLAND` "Storm Cursed Gamorga"**: an area title, not a boss banner.
- Wave battles (Blueblood Armada, Scourer's Fort 04/08/12, crashed airship at Sharpshoal Reef, galleon, raft, Drowned Depths): no banner and no boss flag.
- Outside the Bay scenes: no new or changed boss encounter. Every non-Bay title key and every HealthManager with 300+ HP is from the base game.
- Of the 28 DLC journal records, only the 5 above have `killsRequired = 1`.
- Both DLC "defeat X" achievements (Blueblood, Plasmidia) are covered.

## How the mod handles them

1. **`CanonicalizeBossKey(key, hp, sceneName)`** - the scene is the one of the GameObject showing the title (`DisplayBossTitle.Owner`), so additive boss scenes report correctly:
   - `BAY_GULL_BOSS` in `Bay_Island_Pillars` → `BAY_GULL_BOSS_2`
   - `BAY_PIRATE_BOSS` in `Bay_Treasure_Island` or HP ≥ 1000 → `BAY_PIRATE_BOSS_2`
   - `*_BC` → base key (Plasmalax; also fixes Crust King Khann, Skarrsinger Karmelita, Seth)
   - `DOCK_GUARD_DUO` → `FOREBROTHERS_FIGHT` (pre-existing bug)
2. **Abersham I (tavern):** `DeathTracker.CheckDefeatFlag` ends a fight in victory when the boss's PlayerData flag turns false → true mid-fight. It covers the tavern chase-off and is a backup for every boss with a flag.
3. **`zeroHpIsNotDefeat: true`** on `BAY_PIRATE_BOSS_2` and `BAY_BLUE_ANGEL`:
   - `HealthManager.Die` is ignored while the boss has `hasSpecialDeath` set.
   - The game's `"BOSS DEFEATED"` event (`EventRegister.SendEvent` prefix) ends the fight instead.
   - Base-game bosses are unaffected.
4. **ui_bundle cards** (named exactly like the ModKey) are in the rebuilt bundle: `Plasmalax`, `Abersham_The_Insatiable_1`, `Abersham_The_Insatiable_2`, `Dreadclaw`, `Plasmidia`, `Captain_Blueblood_1`, `Captain_Blueblood_2`. It was built with Unity 6000.2.5f1, like the 5.1.0 bundle that worked on the game's 6000.0.x runtime.

Known limits: deaths in the waves **before** the title (Blueblood I waves 1-3, Dreadclaw waves 1-2a) are not counted toward the boss, which matches how the mod treats every banner fight. If the tavern attack is re-entered while its music still plays, the game skips the banner and that attempt is not tracked.

Patch points that are **unchanged** in the DLC build: `DisplayBossTitle.OnEnter`/`bossTitle`, `BossSceneController.CheckBossesDead`/`bossesLeft`/`BossHealthLookup`, the 8-argument `HealthManager.Die`, `EnemyJournalManager.RecordKill(rec, bool, bool)`, `BlackThreadState.IsBlackThreaded`.

Other DLC code changes relevant to the mod:

- The new `DeathTypes.Salt` still goes through `PlayHeroDeath`, so salt-water deaths are counted.
- `MapZone` gained `KELP_FOREST`, `BAY_FORT` and `UNDERSEA` at the end of the enum.
- The new decompile has an **empty `GameManager.cs`**. A reflection check showed the methods the mod patches still exist, but it is worth re-decompiling.

## Open questions (in-game test)

Worth verifying in game: the end of each fight in `BepInEx/LogOutput.log` with `VerboseLogging = true` (`Boss fight ended (defeated)`).


1. How often does Blueblood II hit "Stay Alive"? Log X at each `Die`.
2. Can Plasmidia reach 0 HP before "Allow Defeat" (burst damage below 350 HP)?
3. Does `QUICK ROAR` in the tavern really skip the banner?
4. Can Plasmalax be refought if you quit before the first submersible ride? This is harmless for the mod.

## Pre-existing issues found along the way (not DLC) - fixed

- Backer-credit variants `HUNTER_QUEEN_BC`, `CORAL_KING_BC` and `SETH_BC` were untracked with *Backer Credits* on; `CanonicalizeBossKey` now folds every `<KEY>_BC` into `<KEY>`.
- The Forebrothers variant `DOCK_GUARD_DUO` (`dock_09`, `$Friend Active`) now folds into `FOREBROTHERS_FIGHT`.
- The `ui_bundle` still has no cards for `Skull_Tyrant_2` and `Summoned_Saviour` (base game); their deaths are tracked but not shown.
