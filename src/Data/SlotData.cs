using System;
using System.Collections.Generic;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Per-boss death statistics. Public so other mods can consume the data
    /// through the public API on <see cref="DeathTracker"/>.
    /// </summary>
    public class BossDeathInfo
    {
        /// <summary>In-game boss title key (e.g. "BLUE_ASSISTANT").</summary>
        public string BossKey { get; set; }

        /// <summary>Card name in the stats UI (e.g. "Plasmified_Zango").</summary>
        public string ModKey { get; set; }

        public int DeathsCount { get; set; }
        public DateTime FirstDeath { get; set; }
        public DateTime LastDeath { get; set; }

        /// <summary>
        /// Set by the mod itself the moment it observes the fight ending in
        /// victory. Works even for bosses the game never marks as killed in
        /// the Enemy Journal (ending cutscenes etc.).
        /// </summary>
        public bool Defeated { get; set; }
    }

    /// <summary>
    /// All death data for one save slot.
    /// </summary>
    public class SlotDeathData
    {
        public int SaveSlot { get; set; }
        public int TotalDeaths { get; set; }
        public DateTime LastUpdated { get; set; }
        public Dictionary<string, BossDeathInfo> BossDeaths { get; set; } = new Dictionary<string, BossDeathInfo>();
    }
}
