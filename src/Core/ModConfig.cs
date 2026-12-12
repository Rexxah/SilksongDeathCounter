using BepInEx.Configuration;
using UnityEngine;

namespace SilksongDeathCounter
{
    /// <summary>
    /// All BepInEx configuration entries. Bound once in the plugin Awake.
    /// </summary>
    internal static class ModConfig
    {
        public static ConfigEntry<KeyboardShortcut> ResetRunKey;
        public static ConfigEntry<KeyboardShortcut> BossStatsKey;
        public static ConfigEntry<KeyboardShortcut> ToggleCounterKey;
        public static ConfigEntry<int> FontSize;
        public static ConfigEntry<int> XPosition;
        public static ConfigEntry<int> YPosition;
        public static ConfigEntry<bool> CounterVisible;
        public static ConfigEntry<bool> VerboseLogging;

        public static void Init(ConfigFile config)
        {
            ResetRunKey = config.Bind("Hotkeys", "ResetRunDeaths",
                new KeyboardShortcut(KeyCode.F10),
                "Reset the current run (session) death counter.");

            BossStatsKey = config.Bind("Hotkeys", "BossStats",
                new KeyboardShortcut(KeyCode.None),
                "Show/hide boss statistics (optional - also available in the pause menu).");

            ToggleCounterKey = config.Bind("Hotkeys", "ToggleCounter",
                new KeyboardShortcut(KeyCode.F8),
                "Toggle death counter HUD visibility.");

            XPosition = config.Bind("UI", "XPosition", 12,
                "Horizontal offset of the HUD counter from the screen edge.");

            YPosition = config.Bind("UI", "YPosition", 12,
                "Vertical offset of the HUD counter from the screen edge.");

            FontSize = config.Bind("UI", "FontSize", 16,
                "Font size of the HUD death counter text.");

            CounterVisible = config.Bind("UI", "CounterVisible", true,
                "Whether the HUD death counter is visible.");

            VerboseLogging = config.Bind("General", "VerboseLogging", false,
                "Enable detailed diagnostic logging (for debugging only).");
        }
    }
}
