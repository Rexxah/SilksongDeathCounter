using HarmonyLib;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Detects player deaths. HeroVibrationController.PlayHeroDeath fires
    /// exactly once per death, which makes it a reliable hook.
    /// </summary>
    [HarmonyPatch]
    internal static class HeroDeathPatches
    {
        [HarmonyPatch(typeof(HeroVibrationController), nameof(HeroVibrationController.PlayHeroDeath))]
        [HarmonyPostfix]
        private static void AfterHeroDeath()
        {
            DeathTracker.AddDeath();
        }
    }
}
