using System;
using System.Collections.Generic;
using TeamCherry.Localization;

namespace SilksongDeathCounter
{
    /// <summary>Identifiers for every UI string the mod displays.</summary>
    internal enum ModString
    {
        /// <summary>Pause menu button + stats panel title.</summary>
        BossDeathCounter,
        /// <summary>HUD counter, args: total deaths, run deaths.</summary>
        HudCounter,
        /// <summary>Deaths label on cards/save slots, arg: count.</summary>
        Deaths,
        /// <summary>Placeholder for a boss the player has not discovered yet.</summary>
        Unknown,
    }

    /// <summary>Languages the mod ships translations for (mirrors the game's language list).</summary>
    internal enum ModLanguage
    {
        English,
        German,
        French,
        Spanish,
        Italian,
        Portuguese,
        Russian,
        Japanese,
        Korean,
        ChineseSimplified,
        ChineseTraditional,
    }

    /// <summary>
    /// Translations of the mod's own UI strings for every language the game
    /// supports. Boss names are not translated here - they come from the
    /// game's Enemy Journal, which the game localizes itself.
    ///
    /// The active language follows the in-game language setting
    /// (Language.CurrentLanguage) and updates live via
    /// FontManager.OnLanguageChanged. Detection is done by enum NAME
    /// (string), so the mod stays compatible even if the game's language
    /// enum values shift between versions.
    /// </summary>
    internal static class ModLocalization
    {
        /// <summary>Raised after the game language changes; UI classes re-apply their texts.</summary>
        public static event Action LanguageChanged;

        private static ModLanguage _language = ModLanguage.English;
        private static bool _subscribed;

        private static readonly Dictionary<ModLanguage, Dictionary<ModString, string>> Tables =
            new Dictionary<ModLanguage, Dictionary<ModString, string>>
            {
                [ModLanguage.English] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Boss Death Counter",
                    [ModString.HudCounter] = "Deaths: {0} (Run: {1})",
                    [ModString.Deaths] = "Deaths: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.German] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Boss-Todeszähler",
                    [ModString.HudCounter] = "Tode: {0} (Sitzung: {1})",
                    [ModString.Deaths] = "Tode: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.French] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Compteur de morts (boss)",
                    [ModString.HudCounter] = "Morts : {0} (session : {1})",
                    [ModString.Deaths] = "Morts : {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Spanish] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Contador de muertes de jefes",
                    [ModString.HudCounter] = "Muertes: {0} (sesión: {1})",
                    [ModString.Deaths] = "Muertes: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Italian] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Contatore morti boss",
                    [ModString.HudCounter] = "Morti: {0} (sessione: {1})",
                    [ModString.Deaths] = "Morti: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Portuguese] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Contador de mortes de chefes",
                    [ModString.HudCounter] = "Mortes: {0} (sessão: {1})",
                    [ModString.Deaths] = "Mortes: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Russian] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Счётчик смертей на боссах",
                    [ModString.HudCounter] = "Смерти: {0} (сессия: {1})",
                    [ModString.Deaths] = "Смерти: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Japanese] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "ボス死亡カウンター",
                    [ModString.HudCounter] = "デス数: {0}（セッション: {1}）",
                    [ModString.Deaths] = "デス数: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.Korean] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "보스 사망 카운터",
                    [ModString.HudCounter] = "죽음: {0} (세션: {1})",
                    [ModString.Deaths] = "죽음: {0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.ChineseSimplified] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Boss死亡统计",
                    [ModString.HudCounter] = "死亡次数：{0}（本次：{1}）",
                    [ModString.Deaths] = "死亡次数：{0}",
                    [ModString.Unknown] = "???",
                },
                [ModLanguage.ChineseTraditional] = new Dictionary<ModString, string>
                {
                    [ModString.BossDeathCounter] = "Boss死亡統計",
                    [ModString.HudCounter] = "死亡次數：{0}（本次：{1}）",
                    [ModString.Deaths] = "死亡次數：{0}",
                    [ModString.Unknown] = "???",
                },
            };

        public static void Init()
        {
            RefreshLanguage(false);
            try
            {
                FontManager.OnLanguageChanged += OnGameLanguageChanged;
                _subscribed = true;
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not subscribe to language change event: {e.Message}");
            }
        }

        public static void Cleanup()
        {
            if (!_subscribed) return;
            try { FontManager.OnLanguageChanged -= OnGameLanguageChanged; }
            catch (Exception) { }
            _subscribed = false;
        }

        public static string Get(ModString id)
        {
            if (Tables.TryGetValue(_language, out var table) && table.TryGetValue(id, out string text))
                return text;
            return Tables[ModLanguage.English][id];
        }

        public static string Format(ModString id, params object[] args) =>
            string.Format(Get(id), args);

        private static void OnGameLanguageChanged(LanguageCode newLanguage)
        {
            RefreshLanguage(true);
        }

        private static void RefreshLanguage(bool notify)
        {
            _language = DetectGameLanguage();
            ModLog.Debug($"Mod language set to {_language}.");

            if (notify)
            {
                try { LanguageChanged?.Invoke(); }
                catch (Exception e) { ModLog.Error($"Language change handler failed: {e}"); }
            }
        }

        /// <summary>
        /// Maps the game's language code to a mod language by name, so the
        /// mod does not break if the game's enum values change.
        /// </summary>
        private static ModLanguage DetectGameLanguage()
        {
            string code;
            try
            {
                code = Language.CurrentLanguage().ToString().ToUpperInvariant();
            }
            catch (Exception)
            {
                return ModLanguage.English;
            }

            switch (code)
            {
                case "DE": return ModLanguage.German;
                case "FR": return ModLanguage.French;
                case "ES": return ModLanguage.Spanish;
                case "IT": return ModLanguage.Italian;
                case "PT": case "PT_BR": return ModLanguage.Portuguese;
                case "RU": return ModLanguage.Russian;
                case "JA": case "JP": return ModLanguage.Japanese;
                case "KO": return ModLanguage.Korean;
                case "ZH": case "ZH_CN": case "ZH_HANS": return ModLanguage.ChineseSimplified;
                case "ZH_TW": case "ZH_HANT": return ModLanguage.ChineseTraditional;
                default: return ModLanguage.English;
            }
        }
    }
}
