using System;
using UnityEngine;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Boss statistics panel: wraps the Unity-bundle UI
    /// (<see cref="BundleStatsView"/>) and owns the behavior around it -
    /// pausing, restoring the pause menu, and keyboard/controller input
    /// (close on Esc/B, scroll with stick/d-pad/arrows).
    /// </summary>
    internal static class BossStatsPanel
    {
        private const float ControllerScrollSpeed = 1.2f;

        private static readonly BundleStatsView _view = new BundleStatsView();

        private static bool _visible;
        private static float _previousTimeScale = 1f;

        public static bool IsVisible => _visible;

        // ------------------------------------------------------------------ lifecycle

        public static void Init()
        {
            _view.Init();
            ModLocalization.LanguageChanged += OnLanguageChanged;
        }

        public static void Cleanup()
        {
            try
            {
                if (_visible)
                    Time.timeScale = _previousTimeScale;
                _visible = false;

                ModLocalization.LanguageChanged -= OnLanguageChanged;
                _view.Cleanup();
            }
            catch (Exception e)
            {
                ModLog.Error($"Boss stats panel cleanup failed: {e}");
            }
        }

        // ------------------------------------------------------------------ show/hide

        public static void Show()
        {
            if (!_view.IsAvailable)
            {
                ModLog.Warn("Boss stats panel is unavailable (the ui_bundle could not be loaded).");
                return;
            }

            if (!_visible)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            _view.Show(DeathTracker.CurrentSlot);
            _visible = true;
        }

        public static void Hide()
        {
            if (!_visible) return;

            _visible = false;
            _view.Hide();

            Time.timeScale = _previousTimeScale;
            PauseMenuPatches.ShowPauseMenuContainer();
        }

        public static void Toggle()
        {
            if (_visible) Hide();
            else Show();
        }

        // ------------------------------------------------------------------ per-frame input

        public static void Tick()
        {
            if (ModConfig.BossStatsKey.Value.IsDown())
                Toggle();

            if (!_visible) return;

            var actions = GameManager.instance != null && GameManager.instance.inputHandler != null
                ? GameManager.instance.inputHandler.inputActions
                : null;

            // Close: Escape (keyboard) or the game's menu-cancel action
            // (controller B / bound key).
            bool cancel = Input.GetKeyDown(KeyCode.Escape) ||
                          (actions != null && actions.MenuCancel.WasPressed);
            if (cancel)
            {
                Hide();
                return;
            }

            // Scroll the list with d-pad/left stick (Up/Down actions cover
            // keyboard arrows too) or the right stick.
            var scrollRect = _view.ScrollRect;
            if (scrollRect != null && actions != null)
            {
                float move = 0f;
                if (actions.Up.IsPressed) move += 1f;
                if (actions.Down.IsPressed) move -= 1f;
                move += actions.RightStick.Y;

                if (Mathf.Abs(move) > 0.05f)
                {
                    float delta = move * ControllerScrollSpeed * Time.unscaledDeltaTime;
                    scrollRect.verticalNormalizedPosition =
                        Mathf.Clamp01(scrollRect.verticalNormalizedPosition + delta);
                }
            }
        }

        // ------------------------------------------------------------------ events

        private static void OnLanguageChanged()
        {
            // Refresh the open panel so all labels switch language instantly.
            if (_visible)
                _view.Show(DeathTracker.CurrentSlot);
        }
    }
}
