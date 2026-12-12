using System;
using HarmonyLib;
using UnityEngine;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Listens for the game's "BOSS DEFEATED" event, which boss FSMs
    /// broadcast once a boss is really beaten (e.g. Captain Blueblood after
    /// his death checks, Plasmidia's corpse). Only trusted for bosses whose
    /// 0 HP is not a defeat (<see cref="BossDef.ZeroHpIsNotDefeat"/>): it is
    /// a generic event name other fights may use differently.
    ///
    /// Kept in its own patch class so that, should a game update change
    /// EventRegister, the core fight detection in
    /// <see cref="BossFightPatches"/> keeps working.
    /// </summary>
    [HarmonyPatch]
    internal static class BossDefeatedEventPatches
    {
        private const string BossDefeatedEvent = "BOSS DEFEATED";

        // The game keys events by string.GetHashCode() (same runtime, same
        // value). SendEvent(string) forwards to SendEvent(int), and newer
        // FSM actions call the int overload directly - hooking it catches
        // every sender exactly once.
        private static readonly int BossDefeatedHash = BossDefeatedEvent.GetHashCode();

        [HarmonyPatch(typeof(EventRegister), nameof(EventRegister.SendEvent),
            typeof(int), typeof(GameObject))]
        [HarmonyPrefix]
        private static void BeforeEventRegisterSendEvent(int eventNameHash)
        {
            try
            {
                if (eventNameHash != BossDefeatedHash || !DeathTracker.IsInBossFight)
                    return;

                var def = BossDatabase.ByBossKey(DeathTracker.CurrentBossKey);
                if (def == null || !def.ZeroHpIsNotDefeat)
                    return;

                ModLog.Debug($"{BossDefeatedEvent} event received for {def.BossKey} - fight over.");
                BossFightPatches.EndFightInVictory();
            }
            catch (Exception e)
            {
                ModLog.Debug($"BOSS DEFEATED patch failed: {e.Message}");
            }
        }
    }
}
