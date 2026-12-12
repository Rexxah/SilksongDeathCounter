using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TeamCherry.Localization;

namespace SilksongDeathCounter
{
    /// <summary>
    /// All direct interaction with game state (save slot, PlayerData flags,
    /// Enemy Journal records) lives here so the rest of the mod never touches
    /// game types for queries.
    /// </summary>
    internal static class GameInterop
    {
        // Journal record resolution results are cached per boss key;
        // a null value means "resolution attempted, nothing found".
        private static readonly Dictionary<string, EnemyJournalRecord> _journalCache =
            new Dictionary<string, EnemyJournalRecord>();

        /// <summary>Current save slot normalized to 1-4 (falls back to 1 when unknown).</summary>
        public static int GetCurrentSaveSlot()
        {
            try
            {
                var gm = GameManager.instance;
                if (gm == null) return 1;
                int profileId = gm.profileID;
                int slot = profileId >= 1 ? profileId : profileId + 1;
                return slot >= 1 && slot <= DeathDataStore.MaxSaveSlots ? slot : 1;
            }
            catch (Exception)
            {
                return 1;
            }
        }

        /// <summary>
        /// True when the boss has been defeated at least once on the current
        /// save: either its PlayerData "defeated" flag is set, or its Enemy
        /// Journal record has a recorded kill. For encounters that share one
        /// journal record with another fight (Lace, Savage Beastfly) only the
        /// PlayerData flag is trusted - a shared kill count cannot tell the
        /// two encounters apart.
        /// </summary>
        public static bool IsBossDefeated(BossDef def)
        {
            if (def == null) return false;

            if (IsPlayerDataBoolSet(def.PlayerDataBool))
                return true;

            if (def.JournalSharedRecord)
                return false;

            try
            {
                var record = ResolveJournalRecord(def);
                return record != null && record.KillCount > 0;
            }
            catch (Exception e)
            {
                ModLog.Debug($"Journal check failed for {def.BossKey}: {e.Message}");
                return false;
            }
        }

        /// <summary>Reads a PlayerData bool by name; false when unset, unknown or no save is loaded.</summary>
        public static bool IsPlayerDataBoolSet(string boolName)
        {
            if (string.IsNullOrEmpty(boolName)) return false;

            try
            {
                var pd = PlayerData.instance;
                return pd != null && pd.GetBool(boolName);
            }
            catch (Exception e)
            {
                ModLog.Debug($"PlayerData check failed for {boolName}: {e.Message}");
                return false;
            }
        }

        /// <summary>True when the player has at least encountered the boss (journal "seen").</summary>
        public static bool IsBossSeenInJournal(BossDef def)
        {
            try
            {
                var record = ResolveJournalRecord(def);
                return record != null && (record.SeenInJournal || record.KillCount > 0);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Localized name with the repeat-encounter numeral ("Lace II"), or
        /// null when the journal name is unavailable.
        /// </summary>
        public static string GetBossDisplayName(BossDef def)
        {
            string name = GetLocalizedBossName(def);
            return name == null ? null : name + def.EncounterSuffix;
        }

        /// <summary>
        /// Boss display name in the language currently selected in the game,
        /// taken from the Enemy Journal. Returns null when unavailable.
        /// </summary>
        public static string GetLocalizedBossName(BossDef def)
        {
            try
            {
                var record = ResolveJournalRecord(def);
                if (record == null) return null;

                var displayName = record.DisplayName;
                string text = Language.Get(displayName.Key, displayName.Sheet);
                if (string.IsNullOrEmpty(text) || text.Contains("#!#"))
                    return null;
                return text;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void ClearJournalCache() => _journalCache.Clear();

        // ------------------------------------------------------------------ journal resolution

        /// <summary>
        /// Finds the Enemy Journal record for a boss. Tries explicit names
        /// from the database first, then generated name variants, then a
        /// word-based fuzzy match over all records.
        /// </summary>
        public static EnemyJournalRecord ResolveJournalRecord(BossDef def)
        {
            if (def == null) return null;
            if (_journalCache.TryGetValue(def.BossKey, out var cached))
                return cached;

            EnemyJournalRecord record = null;

            foreach (string candidate in GetNameCandidates(def))
            {
                record = EnemyJournalManager.GetRecord(candidate);
                if (record != null) break;
            }

            if (record == null)
                record = FuzzyFindRecord(def.BossKey);

            _journalCache[def.BossKey] = record;
            if (record != null)
                ModLog.Debug($"Journal record for {def.BossKey}: '{record.name}'");
            return record;
        }

        private static IEnumerable<string> GetNameCandidates(BossDef def)
        {
            // Exact record name from the game files - normally the only one needed.
            if (!string.IsNullOrEmpty(def.JournalName))
                yield return def.JournalName;

            // Generated variants remain as a safety net in case a game update
            // renames records.
            string key = def.BossKey;
            yield return key;                                   // VAMPIRE_GNAT
            yield return ToTitleCase(key.Replace('_', ' '));    // Vampire Gnat
            yield return key.Replace('_', ' ');                 // VAMPIRE GNAT
            yield return key.ToLowerInvariant().Replace('_', ' ');
        }

        /// <summary>
        /// Word-set comparison between the boss key and record names, so keys
        /// like GREY_CORAL_WARRIOR still match a record named
        /// "Coral Warrior Grey" regardless of word order.
        /// </summary>
        private static EnemyJournalRecord FuzzyFindRecord(string bossKey)
        {
            try
            {
                var keyWords = SplitWords(bossKey);
                if (keyWords.Count == 0) return null;

                EnemyJournalRecord best = null;
                int bestScore = 0;

                foreach (var record in EnemyJournalManager.GetAllEnemies())
                {
                    if (record == null) continue;
                    var recordWords = SplitWords(record.name);
                    int overlap = keyWords.Count(w => recordWords.Contains(w));

                    // Require every key word to appear, or a full reverse match.
                    bool fullMatch = overlap == keyWords.Count ||
                                     (recordWords.Count > 0 && recordWords.All(w => keyWords.Contains(w)));
                    if (fullMatch && overlap > bestScore)
                    {
                        best = record;
                        bestScore = overlap;
                    }
                }

                return best;
            }
            catch (Exception e)
            {
                ModLog.Debug($"Fuzzy journal search failed for {bossKey}: {e.Message}");
                return null;
            }
        }

        private static HashSet<string> SplitWords(string value)
        {
            var words = new HashSet<string>();
            if (string.IsNullOrEmpty(value)) return words;
            foreach (string part in value.Split(new[] { '_', ' ', '-' }, StringSplitOptions.RemoveEmptyEntries))
                words.Add(part.ToLowerInvariant());
            return words;
        }

        private static string ToTitleCase(string value) =>
            CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
    }
}
