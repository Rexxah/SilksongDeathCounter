using BepInEx.Logging;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Thin wrapper around the BepInEx logger so every class can log without
    /// holding a plugin reference. <see cref="Debug"/> messages are only
    /// emitted when the "VerboseLogging" config option is enabled.
    /// </summary>
    internal static class ModLog
    {
        private static ManualLogSource _log;

        public static void Init(ManualLogSource log) => _log = log;

        public static void Info(string msg) => _log?.LogInfo(msg);
        public static void Warn(string msg) => _log?.LogWarning(msg);
        public static void Error(string msg) => _log?.LogError(msg);

        public static void Debug(string msg)
        {
            if (ModConfig.VerboseLogging != null && ModConfig.VerboseLogging.Value)
                _log?.LogInfo(msg);
        }
    }
}
