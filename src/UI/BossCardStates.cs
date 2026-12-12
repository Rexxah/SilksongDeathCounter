namespace SilksongDeathCounter
{
    /// <summary>Discovery/defeat state of a boss card.</summary>
    internal enum BossCardState
    {
        /// <summary>Never fought, never died to it - show blacked-out data.</summary>
        Undiscovered,
        /// <summary>Encountered (seen or died to) but not beaten yet.</summary>
        NotDefeated,
        /// <summary>Beaten at least once - full data, count may be 0.</summary>
        Defeated,
    }

    /// <summary>Everything a view needs to render one boss card.</summary>
    internal struct BossCardInfo
    {
        public BossCardState State;
        public int Deaths;
        /// <summary>Localized journal name, or null when unavailable (the view picks its own fallback).</summary>
        public string LocalizedName;
    }

    /// <summary>
    /// Card-state logic of the boss stats panel: discovery/defeat state,
    /// death count and localized name of one card (one ModKey).
    /// </summary>
    internal static class BossCardStates
    {
        public static BossCardInfo Compute(string modKey, int slot)
        {
            var info = new BossCardInfo
            {
                State = BossCardState.Undiscovered,
                Deaths = DeathDataStore.GetDeathsForModKey(slot, modKey),
            };

            var defs = BossDatabase.ByModKey(modKey);
            if (defs.Count == 0)
                return info;

            bool defeated = false;
            bool seenInJournal = false;
            foreach (var def in defs)
            {
                // Game state (PlayerData flag / journal kill) OR the mod's own
                // record of having watched the fight end in victory.
                defeated |= GameInterop.IsBossDefeated(def) ||
                            DeathDataStore.IsBossMarkedDefeated(slot, def.BossKey);
                // A repeat encounter shares its journal entry with the first
                // fight - "seen" would reveal it right after the first one.
                if (!(def.JournalSharedRecord && def.Encounter >= 2))
                    seenInJournal |= GameInterop.IsBossSeenInJournal(def);
            }

            // A boss the player died to has clearly been encountered.
            bool discovered = defeated || seenInJournal || info.Deaths > 0;

            info.State = defeated ? BossCardState.Defeated
                       : discovered ? BossCardState.NotDefeated
                       : BossCardState.Undiscovered;

            // Repeat encounters get a numeral so "Lace" and "Lace II" are
            // distinguishable even though they share a journal record.
            if (discovered)
                info.LocalizedName = GameInterop.GetBossDisplayName(defs[0]);

            return info;
        }

        /// <summary>"Grand_Mother_Silk" -> "Grand Mother Silk" (last-resort name fallback).</summary>
        public static string PrettifyModKey(string modKey) =>
            string.IsNullOrEmpty(modKey) ? "" : modKey.Replace('_', ' ');
    }
}
