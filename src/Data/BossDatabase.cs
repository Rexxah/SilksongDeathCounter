using System;
using System.Collections.Generic;
using System.Linq;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Static metadata for a single tracked boss.
    /// </summary>
    internal sealed class BossDef
    {
        /// <summary>In-game boss title key (e.g. "BLUE_ASSISTANT"). Used as the save-data key.</summary>
        public string BossKey;

        /// <summary>Name of the matching card GameObject in the ui_bundle stats panel.</summary>
        public string ModKey;

        /// <summary>
        /// PlayerData bool that becomes true when the boss is defeated,
        /// or null when the game has no such flag (journal fallback is used).
        /// </summary>
        public string PlayerDataBool;

        /// <summary>
        /// Exact Enemy Journal record name (asset name), extracted from the
        /// game's journalrecords bundle. Used for defeat/seen checks, the
        /// fight-over signal (journal kill) and localized display names.
        /// </summary>
        public string JournalName;

        /// <summary>
        /// True when two different encounters share one journal record
        /// (Lace 1/2, Savage Beastfly 1/2, Abersham 1/2, Captain Blueblood 1/2). The journal kill count then
        /// cannot tell the encounters apart, so only the PlayerData flag is
        /// trusted for the defeat check.
        /// </summary>
        public bool JournalSharedRecord;

        /// <summary>
        /// Which encounter with this boss the entry represents. 0 = the only
        /// encounter (no numbering). 2+ = a repeat fight: the display name
        /// gets a Roman numeral suffix ("Lace II").
        /// </summary>
        public int Encounter;

        /// <summary>
        /// True for bosses whose scripted ("special") death means reaching
        /// 0 HP is not always a defeat (Captain Blueblood's final fight can
        /// shrug off a lethal hit, Plasmidia only becomes killable near the
        /// end). For them HealthManager.Die is ignored while the boss still
        /// has hasSpecialDeath set, and the game's "BOSS DEFEATED" event is
        /// accepted as the end of the fight instead.
        /// </summary>
        public bool ZeroHpIsNotDefeat;

        public BossDef(string bossKey, string modKey, string playerDataBool, string journalName,
                       bool journalSharedRecord = false, int encounter = 0, bool zeroHpIsNotDefeat = false)
        {
            BossKey = bossKey;
            ModKey = modKey;
            PlayerDataBool = playerDataBool;
            JournalName = journalName;
            JournalSharedRecord = journalSharedRecord;
            Encounter = encounter;
            ZeroHpIsNotDefeat = zeroHpIsNotDefeat;
        }

        /// <summary>" II" / " III" suffix for repeat encounters, empty otherwise.</summary>
        public string EncounterSuffix
        {
            get
            {
                switch (Encounter)
                {
                    case 2: return " II";
                    case 3: return " III";
                    default: return "";
                }
            }
        }
    }

    /// <summary>
    /// The single source of truth for every boss the mod knows about.
    /// Adding support for a new boss means adding one line here plus a card
    /// named after its ModKey in the Unity ui_bundle (the stats panel only
    /// shows bosses that have a card).
    ///
    /// JournalName values are the exact EnemyJournalRecord asset names
    /// extracted from the game files (StreamingAssets/aa/.../journalrecords
    /// bundle), NOT guesses - e.g. Cogwork Dancers = "Clockwork Dancer",
    /// The Unravelled = "Conductor Boss", Bell Beast = "Bone Beast".
    /// </summary>
    internal static class BossDatabase
    {
        public static readonly BossDef[] All =
        {
            new BossDef("MOSSBONE_MOTHER",    "Moss_Mother",              "defeatedMossMother",              "Mossbone Mother"),
            new BossDef("BELLBEAST",          "Bell_Beast",               "defeatedBellBeast",               "Bone Beast"),
            new BossDef("LACE",               "Lace_1",                   "defeatedLace1",                   "Lace", journalSharedRecord: true, encounter: 1),
            new BossDef("LACE_2",             "Lace_2",                   "defeatedLaceTower",               "Lace", journalSharedRecord: true, encounter: 2),
            new BossDef("SONG_GOLEM",         "Fourth_Chorus",            "defeatedSongGolem",               "Song Golem"),
            new BossDef("GIANT_BONE_FLYER",   "Savage_Beastfly_1",        "defeatedBoneFlyerGiant",          "Bone Flyer Giant", journalSharedRecord: true, encounter: 1),
            new BossDef("GIANT_BONE_FLYER_2", "Savage_Beastfly_2",        "defeatedBoneFlyerGiantGolemScene","Bone Flyer Giant", journalSharedRecord: true, encounter: 2),
            new BossDef("SPLINTER_QUEEN",     "Sister_Splinter",          "defeatedSplinterQueen",           "Splinter Queen"),
            new BossDef("SKULL_KING",         "Skull_Tyrant",             "skullKingDefeated",               "Skull King", journalSharedRecord: true, encounter: 1),
            // Act 3 black-threaded rematch, detected via BlackThreadState on
            // the boss (same title banner as the base fight).
            new BossDef("SKULL_KING_BT",      "Skull_Tyrant_2",           "skullKingDefeatedBlackThreaded",  "Skull King", journalSharedRecord: true, encounter: 2),
            new BossDef("VAMPIRE_GNAT",       "Moorwing",                 "defeatedVampireGnatBoss",         "Vampire Gnat"),
            new BossDef("DRILLERS",           "Conchfly",                 "defeatedCoralDrillers",           "Coral Conch Driller"),
            new BossDef("PHANTOM",            "Phantom",                  "defeatedPhantom",                 "Phantom"),
            new BossDef("LAST_JUDGE",         "Last_Judge",               "defeatedLastJudge",               "Last Judge"),
            new BossDef("COGWORK_DANCERS",    "Cogwork_Dancers",          "defeatedCogworkDancers",          "Clockwork Dancer"),
            new BossDef("TROBBIO",            "Trobbio",                  "defeatedTrobbio",                 "Trobbio"),
            // The Forebrothers fight reports two different title keys in-game;
            // both are folded into FOREBROTHERS_FIGHT by CanonicalizeBossKey.
            new BossDef("FOREBROTHERS_FIGHT", "Forebrothers_Signis_Gron", "defeatedDockForemen",             "Dock Guard Thrower"),
            new BossDef("DOCK_GUARD_SOLO",    "Forebrothers_Signis_Gron", "defeatedDockForemen",             "Dock Guard Thrower"),
            new BossDef("DOCK_GUARD_THROWER", "Forebrothers_Signis_Gron", "defeatedDockForemen",             "Dock Guard Thrower"),
            new BossDef("CHEF",               "Disgraced_Chef_Lugoli",    "defeatedRoachkeeperChef",         "Roachkeeper Chef"),
            new BossDef("WICKER_BUG",         "Father_Of_The_Flame",      "defeatedWispPyreEffigy",          "Wisp Pyre Effigy"),
            new BossDef("SWAMP_SHAMAN",       "Groal_The_Great",          "DefeatedSwampShaman",             "Swamp Shaman"),
            new BossDef("ZAPNEST_BOSS",       "Voltvyrm",                 "defeatedZapCoreEnemy",            "Zap Core Enemy"),
            new BossDef("DRILLER_SOLO",       "Great_Conchfly",           "defeatedCoralDrillerSolo",        "Coral Conch Driller Giant"),
            new BossDef("FIRST_WEAVER",       "First_Sinner",             "defeatedFirstWeaver",             "First Weaver"),
            new BossDef("BROODMOTHER",        "Broodmother",              "defeatedBroodMother",             "Slab Fly Broodmother"),
            new BossDef("CROWFATHER",         "Crawfather",               null,                              "Crawfather"),
            new BossDef("SONG_KNIGHT",        "Second_Sentinel",          "defeatedSongChevalierBoss",       "Song Knight"),
            new BossDef("GARMOND_BT",         "Garmond_BT",               "garmondBlackThreadDefeated",      "Garmond"),
            new BossDef("CLOVER_DANCERS",     "Clover_Dancers",           "defeatedCloverDancers",           "Clover Dancer"),
            new BossDef("TORMENTED_TROBBIO",  "Tormented_Trobbio",        "defeatedTormentedTrobbio",        "Tormented Trobbio"),
            new BossDef("SPINNER",            "Widow",                    "spinnerDefeated",                 "Spinner Boss"),
            new BossDef("HUNTER_TRAPPER",     "Gurr_The_Outcast",         null,                              "Bone Hunter Trapper"),
            new BossDef("ABYSS_MASS",         "Summoned_Saviour",         null,                              "Abyss Mass"),
            new BossDef("WHITE_CLOVERSTAG",   "Palestag",                 "defeatedWhiteCloverstag",         "Cloverstag White"),
            new BossDef("GREY_CORAL_WARRIOR", "Watcher_At_The_Edge",      "defeatedGreyWarrior",             "Coral Warrior Grey"),
            new BossDef("FLOWER_QUEEN",       "Nyleth",                   "defeatedFlowerQueen",             "Flower Queen"),
            new BossDef("HUNTER_QUEEN",       "Skarrsinger_Karmelita",    null,                              "Hunter Queen"),
            new BossDef("CORAL_KING",         "Crust_King_Khann",         "defeatedCoralKing",               "Coral King"),
            new BossDef("BIG_CENTIPEDE",      "Bell_Eater",               null,                              "Giant Centipede"),
            new BossDef("BLUE_ASSISTANT",     "Plasmified_Zango",         null,                              "Blue Assistant"),
            new BossDef("PINSTRESS",          "Pinstress",                null,                              "Pinstress Boss"),
            new BossDef("SETH",               "Shrine_Guardian_Seth",     "defeatedSeth",                    "Seth"),
            new BossDef("WARD_BOSS",          "The_Unravelled",           "wardBossDefeated",                "Conductor Boss"),
            // No "defeated" flag exists: blackThreadWorld is set on the
            // ending that starts Act 3. The game also records her journal
            // kill ("Death Hit", before the ending split), which covers the
            // other endings.
            new BossDef("SILKSONG",           "Grand_Mother_Silk",        "blackThreadWorld",                "Silk Boss"),
            new BossDef("LOST_LACE",          "Lost_Lace",                null,                              "Lost Lace"),

            // ---------------------------------------------- Sea of Sorrow DLC (Pharloom Bay)
            // Full mapping and evidence: docs/DLC_SeaOfSorrow_Bosses.md.
            // Plasmalax: unlocks the submersible. No "defeated" PlayerData
            // flag exists - the journal kill marks the defeat.
            new BossDef("BAY_BLUE_WHALE",     "Plasmalax",                null,                              "Blueblood Whale"),
            // Abersham I: attacks the Salty Shell tavern and flees when
            // stunned (never dies) - the chased-off flag ends the fight.
            new BossDef("BAY_GULL_BOSS",      "Abersham_The_Insatiable_1", "bayHugeGullChasedFromTavern",    "Gull Boss", journalSharedRecord: true, encounter: 1),
            // Abersham II: the real kill at his nest (The Pillars). Same
            // title key and HP as the tavern - split by scene.
            new BossDef("BAY_GULL_BOSS_2",    "Abersham_The_Insatiable_2", "defeatedBayGull",                "Gull Boss", journalSharedRecord: true, encounter: 2),
            new BossDef("BAY_PIRATE_KELP",    "Dreadclaw",                "defeatedKelpPirateCrew",          "Pirate Boss Kelp"),
            new BossDef("BAY_BLUE_ANGEL",     "Plasmidia",                "defeatedBlueAngel",               "Blueblood Angel", zeroHpIsNotDefeat: true),
            // Captain Blueblood I: final wave of the Pharloom Bay town assault.
            // The "Pirate Boss" journal kill is only recorded after the final
            // fight, hence the shared-record flag on both encounters.
            new BossDef("BAY_PIRATE_BOSS",    "Captain_Blueblood_1",      "defeatedBayTownAssault",          "Pirate Boss", journalSharedRecord: true, encounter: 1),
            // Captain Blueblood II: final boss of the DLC (Hatchery Rock).
            // There is no "defeated" flag; the Seafarer Crest upgrade earned
            // right after the fight is what the game itself treats as
            // "Sea of Sorrow completed".
            new BossDef("BAY_PIRATE_BOSS_2",  "Captain_Blueblood_2",      "upgradedSeafarerCrest",           "Pirate Boss", journalSharedRecord: true, encounter: 2, zeroHpIsNotDefeat: true),
        };

        private static Dictionary<string, BossDef> _byBossKey;
        private static Dictionary<string, List<BossDef>> _byModKey;

        public static BossDef ByBossKey(string bossKey)
        {
            EnsureIndexes();
            if (string.IsNullOrEmpty(bossKey)) return null;
            return _byBossKey.TryGetValue(bossKey, out var def) ? def : null;
        }

        /// <summary>
        /// All defs sharing a UI card (e.g. the three Forebrothers keys).
        /// </summary>
        public static IReadOnlyList<BossDef> ByModKey(string modKey)
        {
            EnsureIndexes();
            if (string.IsNullOrEmpty(modKey)) return System.Array.Empty<BossDef>();
            return _byModKey.TryGetValue(modKey, out var list) ? (IReadOnlyList<BossDef>)list : System.Array.Empty<BossDef>();
        }

        /// <summary>
        /// Maps a raw in-game boss title key (plus the boss HP and the scene
        /// that shows the title, when relevant) to the canonical key used for
        /// tracking. Handles backer-credit title variants and the fights that
        /// reuse a single title key for two different encounters.
        /// </summary>
        public static string CanonicalizeBossKey(string bossTitleKey, int bossHp, string sceneName)
        {
            if (string.IsNullOrEmpty(bossTitleKey))
                return bossTitleKey;

            // With the game's "Backer Credits" option on, some bosses show a
            // "<KEY>_BC" title (credits the backer who designed them):
            // Plasmalax, Crust King Khann, Skarrsinger Karmelita, Seth.
            const string BackerCreditSuffix = "_BC";
            if (bossTitleKey.EndsWith(BackerCreditSuffix, StringComparison.Ordinal))
            {
                string baseKey = bossTitleKey.Substring(0, bossTitleKey.Length - BackerCreditSuffix.Length);
                if (ByBossKey(baseKey) != null)
                    bossTitleKey = baseKey;
            }

            switch (bossTitleKey)
            {
                // The Forebrothers report several keys (solo / thrower /
                // both alive) but are one fight.
                case "DOCK_GUARD_SOLO":
                case "DOCK_GUARD_THROWER":
                case "DOCK_GUARD_DUO":
                    return "FOREBROTHERS_FIGHT";

                // Lace is fought twice under the same title key; the encounters
                // are distinguished by boss HP.
                case "LACE":
                    return (bossHp >= 500) ? "LACE_2" : "LACE";

                // Savage Beastfly is also fought twice under one key.
                case "GIANT_BONE_FLYER":
                    return (bossHp >= 600) ? "GIANT_BONE_FLYER_2" : "GIANT_BONE_FLYER";

                // Abersham: tavern attack (flees) and nest fight (dies) have
                // identical HP and FSMs - only the scene tells them apart.
                case "BAY_GULL_BOSS":
                    return IsScene(sceneName, "Bay_Island_Pillars") ? "BAY_GULL_BOSS_2" : "BAY_GULL_BOSS";

                // Captain Blueblood: town assault (400 HP) and the final fight
                // at Hatchery Rock (raised to 1600 HP before the title shows).
                case "BAY_PIRATE_BOSS":
                    return (IsScene(sceneName, "Bay_Treasure_Island") || bossHp >= 1000)
                        ? "BAY_PIRATE_BOSS_2" : "BAY_PIRATE_BOSS";

                default:
                    return bossTitleKey;
            }
        }

        private static bool IsScene(string sceneName, string expected) =>
            string.Equals(sceneName, expected, StringComparison.OrdinalIgnoreCase);

        private static void EnsureIndexes()
        {
            if (_byBossKey != null) return;
            _byBossKey = All.ToDictionary(d => d.BossKey);
            _byModKey = new Dictionary<string, List<BossDef>>();
            foreach (var def in All)
            {
                if (!_byModKey.TryGetValue(def.ModKey, out var list))
                    _byModKey[def.ModKey] = list = new List<BossDef>();
                list.Add(def);
            }
        }
    }
}
