# Silksong Death Counter 6.0.0 — Nexus release text

Changes compared with the last public release, **5.1.0**. Every entry was
checked against the 5.1.0 code (git `d738190`) and the 6.0.0 code.

---

## 1. Nexus "Changelog" tab (one line per entry)

```
NEW: Sea of Sorrow DLC bosses, each with its own card: Plasmalax, Abersham the Insatiable (tavern attack and nest fight), Dreadclaw, Plasmidia, Captain Blueblood (town assault and final fight)
NEW: Spoiler-free boss cards - bosses you have not met are blacked out (???), bosses you met but have not beaten are dimmed, beaten bosses show full stats (a proud 0 for deathless wins)
NEW: Wins are read from your save (the game's defeat flags and Enemy Journal), so bosses beaten before installing the mod count too
NEW: The mod follows your game language (11 languages); boss names come from the game's Enemy Journal, repeat fights are numbered (Lace II)
NEW: Stats panel works with a controller and keyboard - close with B/Esc, scroll with d-pad, sticks or arrow keys
NEW: [General] VerboseLogging option for troubleshooting; normal logging is much quieter
FIXED: The "Boss Death Counter" pause menu button can be selected with keyboard/controller (5.1.0: mouse only)
FIXED: Starting a NEW GAME switches the counter to the new save - 5.1.0 kept counting on the previously loaded save and hid the HUD until you reloaded
FIXED: A boss fight no longer stays "active" after a missed win - later deaths anywhere were added to that boss; fights now end on victory, death or leaving the room
FIXED: With the game's Backer Credits option on, Crust King Khann, Skarrsinger Karmelita and Seth are counted on their cards
FIXED: The Forebrothers' "both alive" phase counts as part of the Forebrothers fight
FIXED: F8 on the main menu no longer shows the counter while no save is loaded
FIXED: The Run counter no longer shows 0 after loading another save and then jumps back on the next death
FIXED: Per-boss stats from early 5.x data files and from Backer Credits / Forebrothers variants are now imported into the right cards
FIXED: The pause menu no longer disappears if the panel file (ui_bundle) is missing
CHANGED: Data is stored as one JSON file per save slot; your 5.x files are converted automatically and kept as a backup
CHANGED: Safer saving - files are never left half-written; a data file that is in use by another program is never overwritten, and an invalid file is copied aside first
CHANGED: The strongest enemy in the room is taken as the boss, so Lace II / Savage Beastfly II deaths are less likely to land on the first fight
CHANGED: The Act 3 Skull Tyrant rematch is tracked separately (no card yet - its deaths count toward your total)
CHANGED: The download contains the full BepInEx/plugins/SilksongDeathCounter path - extract it into the GAME folder
CHANGED: Rewritten under the hood; each game hook loads independently, so one broken hook after a game update does not disable the rest
REMOVED: Import of pre-5.0 totals stored in the BepInEx config file ([Save_N] TotalDeaths)
MODDERS: New public API DeathCounterApi (boss fight / death events, current boss, attempt number, per-boss stats) - used by Silksong Rich Presence
```

---

## 2. Update post / description section (Nexus BBCode)

```
[size=5][b]Version 6.0.0 - Sea of Sorrow update[/b][/size]

[b]New[/b]
[list]
[*][b]Sea of Sorrow DLC bosses[/b], each with its own card: Plasmalax, Abersham the Insatiable (tavern attack and nest fight), Dreadclaw, Plasmidia and Captain Blueblood (town assault and final fight).
[*][b]Spoiler-free boss cards:[/b] bosses you have not met are blacked out as ???, bosses you met but have not beaten are dimmed and show your deaths, beaten bosses show full stats - including a proud 0 for deathless wins. Wins are read from your save, so bosses beaten before you installed the mod count too.
[*][b]Your language:[/b] the HUD, save-slot labels, pause-menu button and panel follow the game language (11 languages). Boss names come from the game's own Enemy Journal; repeat fights are numbered (Lace II).
[*][b]Controller and keyboard support[/b] in the stats panel: close with B/Esc, scroll with the d-pad, sticks or arrow keys.
[*]New [i][General] VerboseLogging[/i] option for troubleshooting; normal logging is much quieter.
[/list]

[b]Fixed[/b]
[list]
[*]The "Boss Death Counter" pause-menu button can be selected and opened with keyboard and controller (5.1.0 only worked with the mouse).
[*]Starting a [b]new game[/b] now switches the counter to the new save. 5.1.0 kept counting on the previously loaded save and hid the HUD until you reloaded.
[*]Boss fights no longer get stuck: in 5.1.0 a missed win left the fight active and later deaths anywhere were added to that boss. Fights now end on victory, on death or when you leave the room.
[*]With the game's [i]Backer Credits[/i] option on, Crust King Khann, Skarrsinger Karmelita and Seth are counted on their cards. The Forebrothers' "both alive" phase counts as part of their fight.
[*]F8 on the main menu no longer shows the counter without a loaded save; the Run counter no longer shows 0 after loading another save.
[*]Per-boss stats from early 5.x data files, and deaths saved under the Backer Credits / Forebrothers variants, now show on the right cards.
[/list]

[b]Changed[/b]
[list]
[*]Data is stored as one JSON file per save slot (same DeathCounterData folder). Your 5.x data is converted automatically and the old files are kept as a backup. Saving is safer: files are never left half-written, a data file that is in use by another program (backup or sync tool) is never overwritten, and an invalid file is copied aside first.
[*]The strongest enemy in the room is taken as the boss, so Lace II / Savage Beastfly II deaths are less likely to land on the first fight.
[*]The Act 3 Skull Tyrant rematch is tracked separately (no card yet - its deaths count toward your total).
[*]The mod was rewritten under the hood; each game hook loads independently, so a game update that breaks one hook does not disable the rest.
[/list]

[b]Upgrading from 5.x[/b]
[list]
[*]Extract the archive into the [b]game folder[/b] (the one that contains BepInEx) and overwrite the old files - the folder and file names are the same, nothing needs to be deleted. 5.x archives were copied into BepInEx/plugins; this one is not. Vortex installs it automatically.
[*]Your total deaths and per-boss statistics are migrated automatically; your hotkeys and HUD settings are kept.
[*]Requires BepInEx 5 and the current game version (with or without the Sea of Sorrow DLC).
[/list]

[b]Known limitations[/b]
[list]
[*]Summoned Saviour and the Act 3 Skull Tyrant rematch have no card yet (their deaths count toward your total).
[*]Deaths before a boss's title banner appears (e.g. the waves before Captain Blueblood or Dreadclaw) count toward your total, not the boss.
[*]Deaths in memory sequences count like normal deaths.
[*]Changing the HUD position or font size in the config needs a game restart.
[/list]
```

---

## 3. Upgrade notes in short (for the comments / sticky post)

- Extract into the **game folder** and overwrite. Do not extract into
  `BepInEx/plugins` (that was the 5.x way).
- Data and settings carry over automatically. The old
  `DeathCounterData_Save_N.txt` files stay as a backup but are no longer
  updated — going back to 5.1.0 would show the old numbers.
- Modders: `DeathCounterApi` is the supported integration point;
  `DeathTracker.GetTotalDeaths()` / `GetRunDeaths()` still work.
