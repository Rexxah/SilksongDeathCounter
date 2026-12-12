using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Injects the "Boss Death Counter" button into the pause menu.
    ///
    /// The button is a clone of the Options button, so it looks and behaves
    /// like a native menu entry. To make it reachable with keyboard and
    /// controller (not just mouse) it is registered in the screen's
    /// MenuButtonList, which owns the explicit up/down navigation, and its
    /// activation is intercepted in PauseMenuButton.OnSubmit - the method the
    /// game calls for keyboard/controller submit AND mouse clicks.
    /// </summary>
    [HarmonyPatch]
    internal static class PauseMenuPatches
    {
        private const string ButtonName = "DeathCounterButton";
        private const string PauseScreenName = "NewPauseMenuScreen";

        private static GameObject _button;
        private static PauseMenuButton _buttonComponent;
        private static Text _buttonLabel;
        private static GameObject _pauseMenuContainer;
        private static bool _languageHooked;

        private static readonly MethodInfo PlaySubmitSoundMethod =
            AccessTools.Method(typeof(MenuSelectable), "PlaySubmitSound");
        private static readonly MethodInfo ForceDeselectMethod =
            AccessTools.Method(typeof(MenuSelectable), "ForceDeselect");

        // ------------------------------------------------------------------ menu shown

        [HarmonyPatch(typeof(global::UIManager), nameof(global::UIManager.ShowMenu))]
        [HarmonyPostfix]
        private static IEnumerator AfterShowMenu(IEnumerator __result, global::UIManager __instance, MenuScreen menu)
        {
            // Run the original coroutine to completion first.
            while (__result.MoveNext())
                yield return __result.Current;

            if (menu != null && menu.gameObject.name == PauseScreenName)
            {
                try
                {
                    EnsureButton(menu);
                }
                catch (Exception e)
                {
                    ModLog.Error($"Failed to add pause menu button: {e}");
                }
            }
        }

        // ------------------------------------------------------------------ button activation

        /// <summary>
        /// OnSubmit handles keyboard/controller submit, and the game's
        /// OnPointerClick delegates to it too - one interception point covers
        /// every input method.
        /// </summary>
        [HarmonyPatch(typeof(PauseMenuButton), nameof(PauseMenuButton.OnSubmit))]
        [HarmonyPrefix]
        private static bool BeforePauseButtonSubmit(PauseMenuButton __instance)
        {
            if (_buttonComponent == null || !ReferenceEquals(__instance, _buttonComponent))
                return true; // not our button - run the game's logic

            if (!__instance.interactable)
                return false;

            ModLog.Debug("Boss Death Counter button activated.");
            PlayButtonFeedback(__instance);

            // Hide the pause menu only once the panel is really up - if the
            // ui_bundle is missing the panel cannot open and the menu stays.
            BossStatsPanel.Show();
            if (BossStatsPanel.IsVisible)
                HidePauseMenuContainer();
            return false; // skip the original Options handling of the cloned button
        }

        // ------------------------------------------------------------------ container helpers (used by BossStatsPanel)

        public static void HidePauseMenuContainer()
        {
            if (_pauseMenuContainer != null)
                _pauseMenuContainer.SetActive(false);
        }

        /// <summary>Brings the pause menu back after the stats panel closes.</summary>
        public static void ShowPauseMenuContainer()
        {
            if (_pauseMenuContainer == null) return;
            _pauseMenuContainer.SetActive(true);

            // Restore controller/keyboard focus to our button.
            if (_buttonComponent != null && _buttonComponent.gameObject.activeInHierarchy)
            {
                try { global::UIManager.HighlightSelectableNoSound(_buttonComponent); }
                catch (Exception) { }
            }
        }

        // ------------------------------------------------------------------ button construction

        private static void EnsureButton(MenuScreen menu)
        {
            Transform container = menu.transform.Find("Container");
            if (container == null)
            {
                ModLog.Warn("Pause menu 'Container' not found - cannot add button.");
                return;
            }
            _pauseMenuContainer = container.gameObject;

            Transform controls = container.Find("Controls");
            if (controls == null)
            {
                ModLog.Warn("Pause menu 'Controls' not found - cannot add button.");
                return;
            }

            // Already added earlier this session?
            Transform existing = controls.Find(ButtonName);
            if (existing != null)
            {
                RefreshLabel();
                return;
            }

            Transform optionsButton = controls.Find("OptionsButton");
            if (optionsButton == null)
            {
                ModLog.Warn("Pause menu 'OptionsButton' not found - cannot add button.");
                return;
            }

            _button = UnityEngine.Object.Instantiate(optionsButton.gameObject, controls);
            _button.name = ButtonName;
            _button.transform.SetSiblingIndex(optionsButton.GetSiblingIndex() + 1);
            _buttonComponent = _button.GetComponent<PauseMenuButton>();

            SetUpLabel();
            HookLanguageChange();

            bool wired = TryRegisterInMenuButtonList(menu, optionsButton, _button);
            if (!wired)
                WireNavigationManually(optionsButton, _button);

            ModLog.Info("Boss Death Counter button added to the pause menu.");
        }

        private static void SetUpLabel()
        {
            Transform textTransform = _button.transform.Find("Menu Button Text");
            if (textTransform == null) return;

            // The clone would otherwise re-localize itself back to "Options".
            var autoLocalize = textTransform.GetComponent<AutoLocalizeTextUI>();
            if (autoLocalize != null)
                UnityEngine.Object.Destroy(autoLocalize);

            _buttonLabel = textTransform.GetComponent<Text>();
            RefreshLabel();
        }

        private static void RefreshLabel()
        {
            if (_buttonLabel != null)
                _buttonLabel.text = ModLocalization.Get(ModString.BossDeathCounter);
        }

        private static void HookLanguageChange()
        {
            if (_languageHooked) return;
            ModLocalization.LanguageChanged += RefreshLabel;
            _languageHooked = true;
        }

        // ------------------------------------------------------------------ navigation wiring

        /// <summary>
        /// Registers the cloned button in the screen's MenuButtonList. The
        /// list owns the explicit selectOnUp/selectOnDown navigation, so this
        /// is what makes the button reachable with arrow keys / d-pad. It
        /// also survives the game re-running SetupActive later, because the
        /// button is then part of the entry array like any native button.
        /// </summary>
        private static bool TryRegisterInMenuButtonList(MenuScreen menu, Transform optionsButton, GameObject ourButton)
        {
            try
            {
                var entriesField = AccessTools.Field(typeof(MenuButtonList), "entries");
                if (entriesField == null) return false;

                Type entryType = entriesField.FieldType.GetElementType();
                FieldInfo selectableField = entryType != null ? AccessTools.Field(entryType, "selectable") : null;
                if (selectableField == null) return false;

                var optionsSelectable = optionsButton.GetComponent<Selectable>();
                var ourSelectable = ourButton.GetComponent<Selectable>();
                if (optionsSelectable == null || ourSelectable == null) return false;

                foreach (var list in menu.GetComponentsInChildren<MenuButtonList>(true))
                {
                    var entries = (Array)entriesField.GetValue(list);
                    if (entries == null) continue;

                    int optionsIndex = -1;
                    for (int i = 0; i < entries.Length; i++)
                    {
                        var entrySelectable = selectableField.GetValue(entries.GetValue(i)) as Selectable;
                        if (ReferenceEquals(entrySelectable, ourSelectable))
                            return true; // already registered
                        if (ReferenceEquals(entrySelectable, optionsSelectable))
                            optionsIndex = i;
                    }
                    if (optionsIndex < 0) continue;

                    // Insert our entry right after the Options entry.
                    object newEntry = Activator.CreateInstance(entryType, true);
                    selectableField.SetValue(newEntry, ourSelectable);

                    var newEntries = Array.CreateInstance(entryType, entries.Length + 1);
                    for (int i = 0, j = 0; i < entries.Length; i++)
                    {
                        newEntries.SetValue(entries.GetValue(i), j++);
                        if (i == optionsIndex)
                            newEntries.SetValue(newEntry, j++);
                    }

                    entriesField.SetValue(list, newEntries);
                    list.SetupActive(); // rebuild active selectables + navigation
                    ModLog.Debug("Button registered in MenuButtonList navigation.");
                    return true;
                }

                return false;
            }
            catch (Exception e)
            {
                ModLog.Warn($"MenuButtonList registration failed, falling back to manual navigation: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Fallback: splice the button into the explicit navigation chain by
        /// hand (options -> ours -> whatever followed options).
        /// </summary>
        private static void WireNavigationManually(Transform optionsButton, GameObject ourButton)
        {
            var options = optionsButton.GetComponent<Selectable>();
            var ours = ourButton.GetComponent<Selectable>();
            if (options == null || ours == null) return;

            Navigation optionsNav = options.navigation;
            Selectable below = optionsNav.selectOnDown;

            Navigation ourNav = ours.navigation;
            ourNav.mode = Navigation.Mode.Explicit;
            ourNav.selectOnUp = options;
            ourNav.selectOnDown = below;
            ours.navigation = ourNav;

            optionsNav.selectOnDown = ours;
            options.navigation = optionsNav;

            if (below != null)
            {
                Navigation belowNav = below.navigation;
                belowNav.selectOnUp = ours;
                below.navigation = belowNav;
            }

            ModLog.Debug("Button navigation wired manually.");
        }

        // ------------------------------------------------------------------ feedback

        private static void PlayButtonFeedback(PauseMenuButton button)
        {
            try
            {
                if (button.flashEffect != null)
                {
                    button.flashEffect.ResetTrigger("Flash");
                    button.flashEffect.SetTrigger("Flash");
                }
                PlaySubmitSoundMethod?.Invoke(button, null);
                ForceDeselectMethod?.Invoke(button, null);
            }
            catch (Exception)
            {
                // Cosmetic only - never block the button on feedback errors.
            }
        }
    }
}
