# Boss data reference

Authoritative mapping used by the mod, extracted from the **game files** (not guessed):

- Journal record names: `Hollow Knight Silksong_Data/StreamingAssets/aa/StandaloneWindows64/dataassets_assets_assets/dataassets/enemyjournal/journalrecords.bundle` (UnityPy; the bundles have their Unity version stripped, so set the fallback to the game's version, `6000.0.61f1`)
- Display names: `resources.assets` → TextAsset `EN_Journal` (base64 + AES-ECB encrypted by the game; the key is not stored in this repository)

The journal record **asset name** is what `EnemyJournalManager.GetRecord(name)` expects. The **display name** is what players see (localized per language via key `NAME_*` in sheet `Journal`).

| Boss title key (in-game) | Journal record asset | EN display name | PlayerData defeated bool |
|---|---|---|---|
| MOSSBONE_MOTHER | Mossbone Mother | Moss Mother | defeatedMossMother |
| BELLBEAST | **Bone Beast** | Bell Beast | defeatedBellBeast |
| LACE / LACE_2 | Lace *(shared, killsReq 2)* | Lace | defeatedLace1 / defeatedLaceTower |
| SONG_GOLEM | Song Golem | Fourth Chorus | defeatedSongGolem |
| GIANT_BONE_FLYER (_2) | Bone Flyer Giant *(shared)* | Savage Beastfly | defeatedBoneFlyerGiant / defeatedBoneFlyerGiantGolemScene |
| SPLINTER_QUEEN | Splinter Queen | Sister Splinter | defeatedSplinterQueen |
| SKULL_KING | Skull King *(shared)* | Skull Tyrant | skullKingDefeated |
| SKULL_KING_BT *(Act 3 rematch, mod-detected via BlackThreadState)* | Skull King *(shared)* | Skull Tyrant II | skullKingDefeatedBlackThreaded |
| VAMPIRE_GNAT | Vampire Gnat | Moorwing | defeatedVampireGnatBoss |
| DRILLERS | Coral Conch Driller | Conchfly | defeatedCoralDrillers |
| PHANTOM | Phantom | Phantom | defeatedPhantom |
| LAST_JUDGE | Last Judge | Last Judge | defeatedLastJudge |
| COGWORK_DANCERS | **Clockwork Dancer** | Cogwork Dancers | defeatedCogworkDancers |
| TROBBIO | Trobbio | Trobbio | defeatedTrobbio |
| DOCK_GUARD_* / FOREBROTHERS_FIGHT | Dock Guard Thrower | Forebrothers Signis & Gron | defeatedDockForemen |
| CHEF | Roachkeeper Chef | Disgraced Chef Lugoli | defeatedRoachkeeperChef |
| WICKER_BUG | **Wisp Pyre Effigy** | Father of the Flame | defeatedWispPyreEffigy |
| SWAMP_SHAMAN | Swamp Shaman | Groal the Great | DefeatedSwampShaman |
| ZAPNEST_BOSS | Zap Core Enemy | Voltvyrm | defeatedZapCoreEnemy |
| DRILLER_SOLO | Coral Conch Driller Giant | Great Conchfly | defeatedCoralDrillerSolo |
| FIRST_WEAVER | First Weaver | First Sinner | defeatedFirstWeaver |
| BROODMOTHER | Slab Fly Broodmother | Broodmother | defeatedBroodMother |
| CROWFATHER | Crawfather | Crawfather | — |
| SONG_KNIGHT | Song Knight | Second Sentinel | defeatedSongChevalierBoss |
| GARMOND_BT | Garmond | Lost Garmond | garmondBlackThreadDefeated |
| CLOVER_DANCERS | **Clover Dancer** *(singular!)* | Clover Dancers | defeatedCloverDancers |
| TORMENTED_TROBBIO | Tormented Trobbio | Tormented Trobbio | defeatedTormentedTrobbio |
| SPINNER | Spinner Boss | Widow | spinnerDefeated |
| HUNTER_TRAPPER | Bone Hunter Trapper | Gurr the Outcast | — |
| ABYSS_MASS | Abyss Mass | Summoned Saviour | — |
| WHITE_CLOVERSTAG | Cloverstag White | Palestag | defeatedWhiteCloverstag |
| GREY_CORAL_WARRIOR | Coral Warrior Grey | Watcher at the Edge | defeatedGreyWarrior |
| FLOWER_QUEEN | Flower Queen | Nyleth | defeatedFlowerQueen |
| HUNTER_QUEEN | Hunter Queen | Skarrsinger Karmelita | — |
| CORAL_KING | Coral King | Crust King Khann | defeatedCoralKing |
| BIG_CENTIPEDE | **Giant Centipede** | Bell Eater | — |
| BLUE_ASSISTANT | Blue Assistant | Plasmified Zango | — |
| PINSTRESS | **Pinstress Boss** | Pinstress | — |
| SETH | Seth | Shrine Guardian Seth | defeatedSeth |
| WARD_BOSS | **Conductor Boss** | The Unravelled | wardBossDefeated |
| SILKSONG | **Silk Boss** | Grand Mother Silk | **blackThreadWorld** (set on the ending that starts Act 3; her journal kill is recorded in "Death Hit" on every ending) |
| LOST_LACE | Lost Lace | Lost Lace | — (ending fight; covered by the mod's own Defeated flag) |
| **Sea of Sorrow DLC** | | | |
| BAY_BLUE_WHALE *(also `BAY_BLUE_WHALE_BC`)* | Blueblood Whale | Plasmalax | — (journal kill) |
| BAY_GULL_BOSS *(scene `Bay_Island_Tavern`, flees)* | Gull Boss *(shared)* | Abersham the Insatiable | **bayHugeGullChasedFromTavern** |
| BAY_GULL_BOSS_2 *(scene `Bay_Island_Pillars`)* | Gull Boss *(shared)* | Abersham the Insatiable II | defeatedBayGull |
| BAY_PIRATE_KELP | **Pirate Boss Kelp** | Dreadclaw | defeatedKelpPirateCrew |
| BAY_BLUE_ANGEL | **Blueblood Angel** | Plasmidia | defeatedBlueAngel |
| BAY_PIRATE_BOSS *(town assault, 400 HP)* | Pirate Boss *(shared)* | Captain Blueblood | defeatedBayTownAssault |
| BAY_PIRATE_BOSS_2 *(Hatchery Rock, 1600 HP)* | Pirate Boss *(shared)* | Captain Blueblood II | **upgradedSeafarerCrest** (no defeated flag exists) |

Notable traps (bold above):

- **"Conductor Boss" is The Unravelled**, not Trobbio (Trobbio has its own record).
- **Bell Beast = "Bone Beast"**, Bell Eater = "Giant Centipede", Father of the Flame = "Wisp Pyre Effigy".
- Dancers records are **singular** ("Clockwork Dancer", "Clover Dancer").
- Lace, Savage Beastfly, Skull Tyrant (base + Act 3 rematch), Abersham and Captain Blueblood reuse **one record for two encounters**, so the journal kill count cannot distinguish them - only the PlayerData flags can (`JournalSharedRecord` in `BossDatabase`).
- Lost Lace has no flag and her kill may never be journal-recorded (ending) - the mod additionally persists its own `defeated` flag in its save data the moment it observes the fight ending in victory.
- **DLC:** both Abersham fights have 1000 HP and an identical FSM - they are split by **scene**, not HP. The tavern fight never kills him (he flees), so its end is detected by `bayHugeGullChasedFromTavern` turning true.
- **DLC:** the "Pirate Boss" journal kill is recorded only after Captain Blueblood's final fight (crest bind), and Blueblood II / Plasmidia can reach 0 HP without being defeated (`ZeroHpIsNotDefeat`). Flags named `encountered*`, `blueWhale_encountered` and `bayPirateBossFinalEncountered` are set when the fight **starts** - never use them as defeat flags.
- Backer-credit title variants (`<KEY>_BC`, game option *Backer Credits*) are folded into `<KEY>`; the Forebrothers' "both alive" title `DOCK_GUARD_DUO` into `FOREBROTHERS_FIGHT`.

Full DLC evidence (scenes, FSM states, HP, gates): [DLC_SeaOfSorrow_Bosses.md](DLC_SeaOfSorrow_Bosses.md).

When a game update adds bosses: add one row to `BossDatabase.All` (src/Data/BossDatabase.cs) and a card named after its ModKey to the Unity `ui_bundle`. Re-extract record names with the method above if unsure.
