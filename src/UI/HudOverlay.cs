using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace SilksongDeathCounter
{
    /// <summary>
    /// The always-on-screen death counter in the corner of the screen.
    /// Visible only while a save file is loaded ("shown by game") AND the
    /// user has it enabled in the config / via the toggle hotkey.
    /// </summary>
    internal static class HudOverlay
    {
        private const string GameFontName = "TrajanPro-Bold";

        private static Text _text;
        private static bool _gameFontApplied;
        private static bool _shownByGame;
        private static int _lastTotal;
        private static int _lastRun;

        public static void Create()
        {
            var canvasObj = new GameObject("DeathCounterCanvas");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32767;
            canvasObj.AddComponent<CanvasScaler>();
            Object.DontDestroyOnLoad(canvasObj);

            var textObj = new GameObject("DeathCounterText");
            textObj.transform.SetParent(canvasObj.transform, false);

            _text = textObj.AddComponent<Text>();
            _text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            _text.fontSize = ModConfig.FontSize.Value;
            _text.color = Color.white;
            _text.raycastTarget = false;
            _text.alignment = TextAnchor.UpperLeft;

            var rect = _text.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(400, 64);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(ModConfig.XPosition.Value, -ModConfig.YPosition.Value);

            ModLocalization.LanguageChanged += RefreshText;

            // Hidden until a save file is loaded.
            _shownByGame = false;
            UpdateCounter(0, 0);
            ApplyVisibility();
        }

        public static void UpdateCounter(int total, int run)
        {
            _lastTotal = total;
            _lastRun = run;
            RefreshText();
        }

        /// <summary>Game state gate: true while a save file is active.</summary>
        public static void SetShownByGame(bool shown)
        {
            _shownByGame = shown;
            ApplyVisibility();
        }

        /// <summary>Re-applies the user visibility setting (config/hotkey).</summary>
        public static void ApplyConfiguredVisibility() => ApplyVisibility();

        /// <summary>Per-frame update: swap in the game's font once it is loaded.</summary>
        public static void Tick()
        {
            if (_gameFontApplied || _text == null) return;

            Font gameFont = Resources.FindObjectsOfTypeAll<Font>()
                .FirstOrDefault(f => f.name == GameFontName);
            if (gameFont != null)
            {
                _text.font = gameFont;
                _gameFontApplied = true;
                ModLog.Debug("HUD: game font applied.");
            }
        }

        private static void RefreshText()
        {
            if (_text != null)
                _text.text = ModLocalization.Format(ModString.HudCounter, _lastTotal, _lastRun);
        }

        private static void ApplyVisibility()
        {
            if (_text != null)
                _text.gameObject.SetActive(_shownByGame && ModConfig.CounterVisible.Value);
        }
    }
}
