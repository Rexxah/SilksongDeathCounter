using UnityEngine;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Tracks player deaths (total per save + current run) and the boss fight
    /// the player is currently in. Persistence is delegated to
    /// <see cref="DeathDataStore"/>; other mods should consume state through
    /// <see cref="DeathCounterApi"/>.
    ///
    /// The public getters are a stable API used by other mods
    /// (e.g. Rich Presence integrations) - do not rename them.
    /// </summary>
    public static class DeathTracker
    {
        private static int _runDeaths;
        private static int _currentSlot = 1;

        private static string _currentBossKey;
        private static string _currentBossDisplayName;
        private static bool _isInBossFight;

        /// <summary>Whether the current boss's PlayerData "defeated" flag was already set when the fight began.</summary>
        private static bool _defeatFlagSetAtStart;

        /// <summary>Total deaths recorded for the current save slot.</summary>
        public static int GetTotalDeaths() => DeathDataStore.GetTotalDeaths(_currentSlot);

        /// <summary>Deaths in the current play session.</summary>
        public static int GetRunDeaths() => _runDeaths;

        internal static int CurrentSlot => _currentSlot;
        internal static bool IsInBossFight => _isInBossFight;
        internal static string CurrentBossKey => _currentBossKey;
        internal static string CurrentBossDisplayName => _currentBossDisplayName;

        /// <summary>Re-reads the active save slot (call after a profile is loaded).</summary>
        internal static void OnSaveSlotChanged()
        {
            _currentSlot = GameInterop.GetCurrentSaveSlot();
            GameInterop.ClearJournalCache();
            EndBossFight(defeated: false);
            HudOverlay.UpdateCounter(GetTotalDeaths(), _runDeaths);
            ModLog.Info($"Death tracker switched to save slot {_currentSlot} ({GetTotalDeaths()} deaths).");
        }

        internal static void SetCurrentBoss(string bossKey, string displayName)
        {
            // Re-announcing the same fight (e.g. a second title banner) is not a new fight.
            if (_isInBossFight && _currentBossKey == bossKey)
                return;

            if (_isInBossFight)
                EndBossFight(defeated: false);

            _currentBossKey = bossKey;
            _currentBossDisplayName = displayName;
            _isInBossFight = true;
            _defeatFlagSetAtStart = IsDefeatFlagSet(bossKey);
            ModLog.Info($"Boss fight started: {bossKey} ({displayName})");
            DeathCounterApi.RaiseBossFightStarted(bossKey, displayName);
        }

        /// <summary>
        /// The tracked boss went down - persist the victory (self-healing
        /// defeated flag) and end the fight.
        /// </summary>
        internal static void OnBossDefeated()
        {
            if (!_isInBossFight) return;
            DeathDataStore.MarkBossDefeated(_currentSlot, _currentBossKey);
            EndBossFight(defeated: true);
        }

        /// <summary>Fight ended without a victory (death, scene change, quit).</summary>
        internal static void ClearCurrentBoss()
        {
            EndBossFight(defeated: false);
        }

        private static void EndBossFight(bool defeated)
        {
            if (!_isInBossFight) return;

            string bossKey = _currentBossKey;
            ModLog.Info($"Boss fight ended ({(defeated ? "defeated" : "aborted")}): {_currentBossDisplayName ?? bossKey ?? "unknown"}");

            _currentBossKey = null;
            _currentBossDisplayName = null;
            _isInBossFight = false;

            DeathCounterApi.RaiseBossFightEnded(bossKey, defeated);
        }

        /// <summary>Registers a player death (called from the hero death patch).</summary>
        internal static void AddDeath()
        {
            _runDeaths++;

            string bossKey = _isInBossFight ? _currentBossKey : null;
            DeathDataStore.RecordDeath(_currentSlot, bossKey, _currentBossDisplayName);

            // After dying to a boss the player respawns elsewhere - the fight is over.
            if (_isInBossFight)
                EndBossFight(defeated: false);

            HudOverlay.UpdateCounter(GetTotalDeaths(), _runDeaths);
            DeathCounterApi.RaisePlayerDied(GetTotalDeaths(), _runDeaths, bossKey);
        }

        /// <summary>Per-frame update: hotkeys + periodic data flush.</summary>
        internal static void Tick()
        {
            if (ModConfig.ResetRunKey.Value.IsDown())
            {
                _runDeaths = 0;
                HudOverlay.UpdateCounter(GetTotalDeaths(), _runDeaths);
                ModLog.Info("Run death counter reset.");
            }

            if (ModConfig.ToggleCounterKey.Value.IsDown())
            {
                ModConfig.CounterVisible.Value = !ModConfig.CounterVisible.Value;
                HudOverlay.ApplyConfiguredVisibility();
            }

            CheckDefeatFlag();
            if (DeathDataStore.Tick())
            {
                // A slot whose file was busy has been read - show the real numbers.
                HudOverlay.UpdateCounter(GetTotalDeaths(), _runDeaths);
                SaveSlotDeathLabels.RefreshAll();
            }
        }

        /// <summary>
        /// Ends the fight in victory when the boss's PlayerData "defeated"
        /// flag turns true mid-fight. Needed for fights the boss survives
        /// (Abersham flees the tavern - no death, no journal kill) and a
        /// backup end signal for every other boss with such a flag. Only a
        /// false -> true change counts, so refights of an already beaten
        /// boss are not ended on the spot.
        /// </summary>
        private static void CheckDefeatFlag()
        {
            if (!_isInBossFight || _defeatFlagSetAtStart) return;

            if (IsDefeatFlagSet(_currentBossKey))
            {
                ModLog.Debug($"Defeated flag of {_currentBossKey} was set - fight over.");
                OnBossDefeated();
            }
        }

        private static bool IsDefeatFlagSet(string bossKey)
        {
            var def = BossDatabase.ByBossKey(bossKey);
            return def != null && GameInterop.IsPlayerDataBoolSet(def.PlayerDataBool);
        }
    }
}
