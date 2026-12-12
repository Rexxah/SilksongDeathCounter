using System;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Hooks into the game lifecycle: entering/leaving a save file, starting
    /// a new game and reaching the main menu.
    ///
    /// Every hook is its own patch class (<see cref="PatchClasses"/>), so a
    /// game update that changes one of these methods only disables that hook.
    /// </summary>
    internal static class GameLifecyclePatches
    {
        internal static readonly Type[] PatchClasses =
        {
            typeof(MainMenuPatch),
            typeof(LoadGamePatch),
            typeof(LoadGameWithDataPatch),
            typeof(QuitToMenuPatch),
            typeof(NewGamePatch),
        };

        /// <summary>The scene a new game opens with (intro cinematic).</summary>
        private const string IntroSceneName = "Opening_Sequence";

        /// <summary>Main menu reached - refresh the death labels on the save slot screen.</summary>
        [HarmonyPatch(typeof(GameManager), "Start")]
        internal static class MainMenuPatch
        {
            [HarmonyPostfix]
            private static void Postfix() => SaveSlotDeathLabels.RefreshAll();
        }

        /// <summary>A save file was loaded from the menu (plain load).</summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.LoadGameFromUI), typeof(int))]
        internal static class LoadGamePatch
        {
            [HarmonyPostfix]
            private static void Postfix() => OnProfileLoaded();
        }

        /// <summary>A save file was loaded from the menu (with preloaded data).</summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.LoadGameFromUI), typeof(int), typeof(SaveGameData))]
        internal static class LoadGameWithDataPatch
        {
            [HarmonyPostfix]
            private static void Postfix() => OnProfileLoaded();
        }

        /// <summary>Player quit to the main menu.</summary>
        [HarmonyPatch(typeof(QuitToMenu), "Start")]
        internal static class QuitToMenuPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                CancelHudAfterIntro();
                DeathTracker.ClearCurrentBoss();
                DeathDataStore.FlushAll();
                HudOverlay.SetShownByGame(false);
                ModLog.Info("Quit to menu - HUD hidden, data flushed.");
            }
        }

        /// <summary>
        /// A brand new game really starts (the game has already picked the
        /// slot and confirmed it has space): wipe that slot's mod data and
        /// switch the tracker to it. A new game never goes through
        /// LoadGameFromUI, so without this the mod would stay on the slot
        /// loaded before and count deaths there.
        /// </summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.StartNewGame), typeof(bool), typeof(bool))]
        internal static class NewGamePatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                try
                {
                    DeathDataStore.ResetSlot(GameInterop.GetCurrentSaveSlot());
                }
                catch (Exception e)
                {
                    ModLog.Error($"New game reset failed: {e}");
                }
            }

            [HarmonyPostfix]
            private static void Postfix()
            {
                try
                {
                    DeathTracker.OnSaveSlotChanged();
                    // The HUD appears once gameplay starts, not over the
                    // menu fade-out and the intro cinematic.
                    HudOverlay.SetShownByGame(false);
                    CancelHudAfterIntro();
                    SceneManager.sceneLoaded += ShowHudAfterIntro;
                }
                catch (Exception e)
                {
                    ModLog.Error($"New game slot switch failed: {e}");
                }
            }
        }

        private static void ShowHudAfterIntro(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == IntroSceneName) return;
            CancelHudAfterIntro();
            HudOverlay.SetShownByGame(true);
        }

        private static void CancelHudAfterIntro()
        {
            SceneManager.sceneLoaded -= ShowHudAfterIntro;
        }

        private static void OnProfileLoaded()
        {
            try
            {
                CancelHudAfterIntro();
                DeathTracker.OnSaveSlotChanged();
                HudOverlay.SetShownByGame(true);
            }
            catch (Exception e)
            {
                ModLog.Error($"Save slot switch failed: {e}");
            }
        }
    }
}
