using System;
using System.Linq;
using BepInEx;
using HarmonyLib;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Plugin entry point. Only wires the modules together - all logic lives
    /// in the dedicated classes (see src/ folder structure).
    /// </summary>
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    public class DeathCounterPlugin : BaseUnityPlugin
    {
        internal static DeathCounterPlugin Instance { get; private set; }

        private Harmony _harmony;

        // Each patch class is applied independently so a single incompatible
        // patch (e.g. after a game update) cannot take the whole mod down.
        // Harmony applies one class all-or-nothing, hence one class per hook
        // - except the pause menu, whose two hooks only work together.
        private static readonly Type[] PatchClasses =
            new[] { typeof(HeroDeathPatches) }
            .Concat(BossFightPatches.PatchClasses)
            .Concat(new[] { typeof(BossDefeatedEventPatches) })
            .Concat(GameLifecyclePatches.PatchClasses)
            .Concat(new[] { typeof(PauseMenuPatches) })
            .ToArray();

        private void Awake()
        {
            Instance = this;

            ModLog.Init(Logger);
            ModConfig.Init(Config);
            ModLocalization.Init();
            HudOverlay.Create();
            BossStatsPanel.Init();
            BossFightPatches.InitSceneHook();

            _harmony = new Harmony(ModInfo.Guid);
            foreach (var patchClass in PatchClasses)
            {
                try
                {
                    _harmony.CreateClassProcessor(patchClass).Patch();
                    ModLog.Debug($"Applied patches: {patchClass.Name}");
                }
                catch (Exception e)
                {
                    ModLog.Error($"Failed to apply {patchClass.Name}: {e}");
                }
            }

            ModLog.Info($"{ModInfo.Name} {ModInfo.Version} loaded.");
        }

        private void Update()
        {
            DeathTracker.Tick();
            HudOverlay.Tick();
            BossStatsPanel.Tick();
        }

        private void OnDestroy()
        {
            DeathDataStore.FlushAll(shuttingDown: true);
            BossStatsPanel.Cleanup();
            ModLocalization.Cleanup();
            BossFightPatches.RemoveSceneHook();
            _harmony?.UnpatchSelf();
        }
    }
}
