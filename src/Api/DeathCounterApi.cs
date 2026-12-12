using System;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Public integration API for other mods (e.g. Discord Rich Presence).
    ///
    /// Reference SilksongDeathCounter.dll (or resolve the types via
    /// reflection) and either poll the getters or subscribe to the events.
    /// All events are raised on Unity's main thread; handler exceptions are
    /// caught so a broken consumer cannot break the death counter.
    ///
    /// Example (Rich Presence):
    /// <code>
    /// DeathCounterApi.BossFightStarted += (bossKey, name) =>
    ///     SetPresence($"Fighting {name} - attempt {DeathCounterApi.CurrentBossAttempt}");
    /// DeathCounterApi.BossFightEnded += (bossKey, defeated) =>
    ///     SetPresence(defeated ? "Boss defeated!" : "Exploring Pharloom");
    /// DeathCounterApi.PlayerDied += (total, run, bossKey) =>
    ///     SetPresence($"Deaths: {total}");
    /// </code>
    /// </summary>
    public static class DeathCounterApi
    {
        // ------------------------------------------------------------------ events

        /// <summary>
        /// A boss fight started. Args: boss key (stable identifier, e.g.
        /// "LACE_2" - see docs/BossData.md) and the display name localized to
        /// the game language (e.g. "Lace II").
        /// </summary>
        public static event Action<string, string> BossFightStarted;

        /// <summary>
        /// The current boss fight ended. Args: boss key and whether the boss
        /// was defeated (false = player died, left the arena or quit).
        /// </summary>
        public static event Action<string, bool> BossFightEnded;

        /// <summary>
        /// The player died. Args: total deaths on this save, deaths this
        /// session, and the boss key when the death happened during a boss
        /// fight (null otherwise).
        /// </summary>
        public static event Action<int, int, string> PlayerDied;

        // ------------------------------------------------------------------ state

        /// <summary>True while a boss fight is being tracked.</summary>
        public static bool IsInBossFight => DeathTracker.IsInBossFight;

        /// <summary>Stable key of the boss being fought, or null.</summary>
        public static string CurrentBossKey => DeathTracker.CurrentBossKey;

        /// <summary>Localized display name of the boss being fought, or null.</summary>
        public static string CurrentBossDisplayName => DeathTracker.CurrentBossDisplayName;

        /// <summary>
        /// Which attempt at the current boss this is (1 = first try,
        /// previous deaths + 1). Returns 0 when no fight is active.
        /// </summary>
        public static int CurrentBossAttempt
        {
            get
            {
                if (!DeathTracker.IsInBossFight) return 0;
                return GetBossDeaths(DeathTracker.CurrentBossKey) + 1;
            }
        }

        /// <summary>Total deaths recorded on the current save slot.</summary>
        public static int GetTotalDeaths() => DeathTracker.GetTotalDeaths();

        /// <summary>Deaths in the current play session.</summary>
        public static int GetRunDeaths() => DeathTracker.GetRunDeaths();

        /// <summary>Deaths against one specific boss on the current save (by boss key).</summary>
        public static int GetBossDeaths(string bossKey) =>
            DeathDataStore.GetDeathsForBossKey(DeathTracker.CurrentSlot, bossKey);

        /// <summary>Whether a boss has ever been defeated on the current save (by boss key).</summary>
        public static bool IsBossDefeated(string bossKey)
        {
            var def = BossDatabase.ByBossKey(bossKey);
            return (def != null && GameInterop.IsBossDefeated(def)) ||
                   DeathDataStore.IsBossMarkedDefeated(DeathTracker.CurrentSlot, bossKey);
        }

        // ------------------------------------------------------------------ internal raisers

        internal static void RaiseBossFightStarted(string bossKey, string displayName) =>
            SafeInvoke(() => BossFightStarted?.Invoke(bossKey, displayName), nameof(BossFightStarted));

        internal static void RaiseBossFightEnded(string bossKey, bool defeated) =>
            SafeInvoke(() => BossFightEnded?.Invoke(bossKey, defeated), nameof(BossFightEnded));

        internal static void RaisePlayerDied(int totalDeaths, int runDeaths, string bossKey) =>
            SafeInvoke(() => PlayerDied?.Invoke(totalDeaths, runDeaths, bossKey), nameof(PlayerDied));

        private static void SafeInvoke(Action invoke, string eventName)
        {
            try
            {
                invoke();
            }
            catch (Exception e)
            {
                ModLog.Warn($"A {eventName} subscriber threw an exception: {e}");
            }
        }
    }
}
