using System;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Detects when a boss fight starts and ends.
    ///
    /// Start: the game shows the boss title banner (DisplayBossTitle FSM
    /// action) or a special boss scene is loaded (final bosses have no
    /// banner). End: the journal records the boss's kill, the boss scene
    /// reports no bosses left, the tracked boss HealthManager dies, the scene
    /// the fight belongs to is unloaded, or the player dies
    /// (<see cref="DeathTracker.AddDeath"/>). The boss's PlayerData defeat
    /// flag is polled by <see cref="DeathTracker"/>.
    ///
    /// Every game hook is its own patch class (<see cref="PatchClasses"/>):
    /// Harmony applies a class all-or-nothing, so if a game update changes
    /// one hooked method, only that signal is lost.
    /// </summary>
    internal static class BossFightPatches
    {
        internal static readonly Type[] PatchClasses =
        {
            typeof(TitleBannerPatch),
            typeof(BossSceneClearedPatch),
            typeof(BossDiesPatch),
            typeof(JournalKillPatch),
        };

        /// <summary>HealthManager of the boss currently being fought (best-effort match).</summary>
        private static HealthManager _trackedBossHealth;

        /// <summary>Scene the current fight belongs to; unloading it ends the fight.</summary>
        private static string _fightSceneName;

        private static readonly FieldInfo BossesLeftField =
            AccessTools.Field(typeof(BossSceneController), "bossesLeft");

        // ------------------------------------------------------------------ fight start

        [HarmonyPatch(typeof(DisplayBossTitle), "OnEnter")]
        internal static class TitleBannerPatch
        {
            [HarmonyPrefix]
            private static void Prefix(DisplayBossTitle __instance)
            {
                try
                {
                    string bossTitleKey = __instance.bossTitle?.Value;
                    if (string.IsNullOrEmpty(bossTitleKey)) return;

                    ModLog.Debug($"Boss title displayed: {bossTitleKey}");

                    var bossHealth = FindLikelyBossHealthManager();
                    int bossHp = GetHp(bossHealth);
                    string sceneName = GetTitleSceneName(__instance);

                    string bossKey = BossDatabase.CanonicalizeBossKey(bossTitleKey, bossHp, sceneName);

                    // Act 3 black-threaded rematches reuse the base fight's title
                    // banner; the boss itself carries a BlackThreadState. Track
                    // them separately when the database has a "_BT" entry.
                    if (IsBlackThreadedBoss(bossHealth) &&
                        BossDatabase.ByBossKey(bossKey + "_BT") != null)
                    {
                        bossKey += "_BT";
                    }

                    var def = BossDatabase.ByBossKey(bossKey);
                    string displayName = (def != null ? GameInterop.GetBossDisplayName(def) : null)
                                         ?? bossTitleKey;

                    StartFight(bossKey, displayName, bossHealth, sceneName);
                }
                catch (Exception e)
                {
                    ModLog.Error($"DisplayBossTitle patch failed: {e}");
                }
            }
        }

        private static void StartFight(string bossKey, string displayName, HealthManager bossHealth, string sceneName)
        {
            // Refreshed on every banner, also when the fight in progress shows
            // its title again (a later phase may be a new boss object).
            // SetCurrentBoss itself ignores a repeated banner.
            _trackedBossHealth = bossHealth;
            _fightSceneName = sceneName;
            DeathTracker.SetCurrentBoss(bossKey, displayName);
        }

        // ------------------------------------------------------------------ fight end

        [HarmonyPatch(typeof(BossSceneController), "CheckBossesDead")]
        internal static class BossSceneClearedPatch
        {
            [HarmonyPrefix]
            private static void Prefix(BossSceneController __instance)
            {
                try
                {
                    if (!DeathTracker.IsInBossFight || BossesLeftField == null) return;

                    int bossesLeft = (int)BossesLeftField.GetValue(__instance);
                    if (bossesLeft <= 0)
                        EndFightInVictory();
                }
                catch (Exception e)
                {
                    ModLog.Error($"CheckBossesDead patch failed: {e}");
                }
            }
        }

        [HarmonyPatch(typeof(HealthManager), nameof(HealthManager.Die),
            typeof(float?), typeof(AttackTypes), typeof(NailElements), typeof(GameObject),
            typeof(bool), typeof(float), typeof(bool), typeof(bool))]
        internal static class BossDiesPatch
        {
            [HarmonyPrefix]
            private static void Prefix(HealthManager __instance)
            {
                try
                {
                    if (_trackedBossHealth == null || !ReferenceEquals(__instance, _trackedBossHealth))
                        return;

                    // Bosses with a scripted death may survive reaching 0 HP (the
                    // FSM decides) - Die runs on every such hit while hasSpecialDeath
                    // is set, so it is not proof of a defeat for them.
                    var def = BossDatabase.ByBossKey(DeathTracker.CurrentBossKey);
                    if (def != null && def.ZeroHpIsNotDefeat && __instance.hasSpecialDeath)
                    {
                        ModLog.Debug($"{def.BossKey} reached 0 HP with a scripted death - waiting for the real defeat.");
                        return;
                    }

                    EndFightInVictory();
                }
                catch (Exception e)
                {
                    ModLog.Error($"HealthManager.Die patch failed: {e}");
                }
            }
        }

        /// <summary>
        /// The most reliable "boss defeated" signal: the game records the
        /// kill in the Enemy Journal. When the killed record is the one of
        /// the boss we are fighting, the fight is over.
        /// </summary>
        [HarmonyPatch(typeof(EnemyJournalManager), nameof(EnemyJournalManager.RecordKill),
            typeof(EnemyJournalRecord), typeof(bool), typeof(bool))]
        internal static class JournalKillPatch
        {
            [HarmonyPostfix]
            private static void Postfix(EnemyJournalRecord journalRecord)
            {
                try
                {
                    if (!DeathTracker.IsInBossFight || journalRecord == null)
                        return;

                    var def = BossDatabase.ByBossKey(DeathTracker.CurrentBossKey);
                    if (def == null) return;

                    var currentRecord = GameInterop.ResolveJournalRecord(def);
                    bool matches = (currentRecord != null && ReferenceEquals(currentRecord, journalRecord)) ||
                                   journalRecord.name == def.JournalName;
                    if (matches)
                    {
                        ModLog.Debug($"Journal kill recorded for current boss ({journalRecord.name}) - fight over.");
                        EndFightInVictory();
                    }
                }
                catch (Exception e)
                {
                    ModLog.Debug($"RecordKill patch failed: {e.Message}");
                }
            }
        }

        /// <summary>
        /// Ends the current fight as won and forgets the tracked boss. Also
        /// used by <see cref="BossDefeatedEventPatches"/>.
        /// </summary>
        internal static void EndFightInVictory()
        {
            DeathTracker.OnBossDefeated();
            ForgetFight();
        }

        private static void ForgetFight()
        {
            _trackedBossHealth = null;
            _fightSceneName = null;
        }

        // ------------------------------------------------------------------ scenes

        public static void InitSceneHook()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        public static void RemoveSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                switch (scene.name)
                {
                    // Final bosses have no boss title banner; detect their scenes directly.
                    case "Cradle_03":
                        StartSceneBoss("SILKSONG", scene.name);
                        break;
                    case "Abyss_Cocoon":
                        StartSceneBoss("LOST_LACE", scene.name);
                        break;
                    default:
                        // A fight whose scene is unknown ends on the next scene load.
                        if (DeathTracker.IsInBossFight && string.IsNullOrEmpty(_fightSceneName))
                        {
                            DeathTracker.ClearCurrentBoss();
                            ForgetFight();
                        }
                        break;
                }
            }
            catch (Exception e)
            {
                ModLog.Error($"Scene load handler failed: {e}");
            }
        }

        /// <summary>
        /// Leaving the area: the game unloads the room the fight happened in
        /// (the game loads rooms additively and unloads the previous one, so
        /// only the unload is a reliable "left the arena" signal).
        /// </summary>
        private static void OnSceneUnloaded(Scene scene)
        {
            try
            {
                if (!DeathTracker.IsInBossFight || string.IsNullOrEmpty(_fightSceneName))
                    return;

                if (string.Equals(scene.name, _fightSceneName, StringComparison.Ordinal))
                {
                    ModLog.Debug($"Fight scene {scene.name} unloaded - fight over.");
                    DeathTracker.ClearCurrentBoss();
                    ForgetFight();
                }
            }
            catch (Exception e)
            {
                ModLog.Error($"Scene unload handler failed: {e}");
            }
        }

        private static void StartSceneBoss(string bossKey, string sceneName)
        {
            var def = BossDatabase.ByBossKey(bossKey);
            string displayName = (def != null ? GameInterop.GetBossDisplayName(def) : null) ?? bossKey;
            StartFight(bossKey, displayName, null, sceneName);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Finds the boss in the current scene. In dedicated boss scenes the
        /// game hands us the exact list (BossSceneController.BossHealthLookup);
        /// elsewhere we fall back to the HealthManager with the highest HP
        /// above a boss-like threshold. Used for HP-based disambiguation
        /// (Lace, Savage Beastfly) and to notice the boss dying.
        /// </summary>
        private static HealthManager FindLikelyBossHealthManager()
        {
            try
            {
                HealthManager best = null;
                int bestHp = 50; // regular enemies stay below this

                // Exact source first: the boss scene's own registry.
                var bossScene = BossSceneController.Instance;
                if (bossScene != null && bossScene.BossHealthLookup != null)
                {
                    foreach (var hm in bossScene.BossHealthLookup.Keys)
                    {
                        if (hm != null && hm.hp > (best != null ? best.hp : 0))
                            best = hm;
                    }
                    if (best != null)
                    {
                        ModLog.Debug($"Tracking boss from BossSceneController: {best.gameObject.name} (HP {best.hp})");
                        return best;
                    }
                }

                foreach (var hm in UnityEngine.Object.FindObjectsByType<HealthManager>(FindObjectsSortMode.None))
                {
                    if (hm != null && hm.hp > bestHp)
                    {
                        best = hm;
                        bestHp = hm.hp;
                    }
                }
                ModLog.Debug(best != null
                    ? $"Tracking boss HealthManager: {best.gameObject.name} (HP {bestHp})"
                    : "No boss-like HealthManager found in scene.");
                return best;
            }
            catch (Exception e)
            {
                ModLog.Debug($"Boss HealthManager search failed: {e.Message}");
                return null;
            }
        }

        private static int GetHp(HealthManager hm)
        {
            try { return hm != null ? hm.hp : 0; }
            catch (Exception) { return 0; }
        }

        /// <summary>
        /// Scene of the GameObject whose FSM shows the boss title (normally
        /// the boss itself). Correct for additively loaded boss scenes too
        /// (e.g. Bay_01_boss inside Bay_01), unlike the active scene.
        /// </summary>
        private static string GetTitleSceneName(DisplayBossTitle action)
        {
            try
            {
                GameObject owner = action.Owner;
                if (owner != null)
                {
                    string name = owner.scene.name;
                    // Persistent objects never unload - fall back to the room.
                    if (!string.IsNullOrEmpty(name) && name != "DontDestroyOnLoad")
                        return name;
                }
            }
            catch (Exception)
            {
                // Fall through to the active scene.
            }
            return SceneManager.GetActiveScene().name;
        }

        private static bool IsBlackThreadedBoss(HealthManager hm)
        {
            try
            {
                if (hm == null) return false;
                var state = hm.GetComponent<BlackThreadState>();
                return state != null && state.IsBlackThreaded;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
