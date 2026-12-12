using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SilksongDeathCounter
{
    /// <summary>
    /// The single owner of all persisted death data.
    ///
    /// Data lives in one JSON file per save slot:
    ///   [persistentDataPath]/DeathCounterData/DeathCounter_Save_[slot].json
    ///
    /// Legacy text files from mod versions 5.x
    /// (DeathCounterData_Save_[slot].txt) are migrated automatically the first
    /// time a slot is read and left in place as a backup.
    ///
    /// The JSON is written and read by <see cref="SlotJson"/>, not Unity's
    /// JsonUtility (which drops the per-boss list for plugin-defined types).
    ///
    /// All reads go through an in-memory cache. Every change is written at
    /// once; failed writes are retried periodically (dirty slots).
    /// </summary>
    internal static class DeathDataStore
    {
        private const string DataDirName = "DeathCounterData";
        private const double SaveIntervalSeconds = 10.0;
        public const int MaxSaveSlots = 4;

        private static readonly Dictionary<int, SlotDeathData> _cache = new Dictionary<int, SlotDeathData>();
        private static readonly HashSet<int> _dirtySlots = new HashSet<int>();

        /// <summary>
        /// Slots whose file exists but is held by another program. Deaths are
        /// counted in memory and merged into the file's data once it can be
        /// read; until then the slot is never written.
        /// </summary>
        private static readonly HashSet<int> _pendingLoads = new HashSet<int>();
        private static double _nextPendingRetry;

        /// <summary>Set when a pending slot finished loading; reported by <see cref="Tick"/>.</summary>
        private static bool _loadedLateSignal;

        /// <summary>
        /// Slots with an invalid file that could not be copied aside. Never
        /// written this session, so the only copy of the data is not lost.
        /// </summary>
        private static readonly HashSet<int> _writeBlockedSlots = new HashSet<int>();

        /// <summary>
        /// Slots that had no JSON file when they were loaded. If one exists by
        /// the first write (e.g. access to the folder came back), it is read
        /// and merged instead of being replaced.
        /// </summary>
        private static readonly HashSet<int> _absentAtLoad = new HashSet<int>();

        /// <summary>Slots whose last write failed (logged once, then quietly retried).</summary>
        private static readonly HashSet<int> _failingWrites = new HashSet<int>();

        private const double LoadRetrySeconds = 2.0;
        private static double _nextFlushTime;

        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        /// <summary>
        /// JSON format version. 2 = files written by early 6.0.0 test builds
        /// through JsonUtility, which lost the per-boss list; 3 = SlotJson.
        /// </summary>
        private const int FormatVersion = 3;

        // ------------------------------------------------------------------ paths

        private static string GetDataDirectory()
        {
            string root;
            try
            {
                root = Application.persistentDataPath;
            }
            catch (Exception)
            {
                root = null;
            }

            if (string.IsNullOrEmpty(root))
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                root = Path.Combine(documents, "My Games", "Hollow Knight Silksong");
                if (!Directory.Exists(root))
                    root = Path.Combine(Environment.CurrentDirectory, "SaveData");
            }

            return Path.Combine(root, DataDirName);
        }

        private static string GetJsonPath(int slot) =>
            Path.Combine(GetDataDirectory(), $"DeathCounter_Save_{slot}.json");

        private static string GetLegacyTxtPath(int slot) =>
            Path.Combine(GetDataDirectory(), $"DeathCounterData_Save_{slot}.txt");

        // ------------------------------------------------------------------ public API

        /// <summary>Returns the (cached) data for a save slot, loading or migrating on demand.</summary>
        public static SlotDeathData GetSlot(int slot)
        {
            if (_cache.TryGetValue(slot, out var cached))
                return cached;

            if (TryLoadSlot(slot, out var data, out bool needsSave, out Exception readError))
            {
                _cache[slot] = data;
                if (needsSave)
                    Flush(slot);
                return data;
            }

            // The file exists but another program holds it (backup/sync tool,
            // editor). Count in memory and merge once it can be read (Tick).
            string reason = readError is UnauthorizedAccessException
                ? "access to the death data file is denied"
                : "the death data file is in use by another program";
            ModLog.Warn($"Slot {slot}: {reason} ({readError?.Message}) - " +
                        "deaths are counted in memory and saved once it can be read.");
            data = NewSlot(slot);
            _cache[slot] = data;
            if (_pendingLoads.Count == 0)
                _nextPendingRetry = Now + LoadRetrySeconds;
            _pendingLoads.Add(slot);
            return data;
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private static SlotDeathData NewSlot(int slot) => new SlotDeathData
        {
            SaveSlot = slot,
            TotalDeaths = 0,
            LastUpdated = DateTime.Now,
        };

        /// <summary>
        /// Loads a slot from its JSON file, or migrates the 5.x file when no
        /// JSON exists yet. Returns false only when a file exists but cannot be
        /// read right now (locked / access denied) - the caller retries later.
        /// </summary>
        private static bool TryLoadSlot(int slot, out SlotDeathData data, out bool needsSave, out Exception readError)
        {
            data = null;
            needsSave = false;
            readError = null;
            try
            {
                string jsonPath = GetJsonPath(slot);
                if (File.Exists(jsonPath))
                {
                    _absentAtLoad.Remove(slot);
                    data = ParseJson(slot, File.ReadAllText(jsonPath), jsonPath, out bool lostBossList);
                    if (data == null)
                    {
                        // Invalid file. The 5.x file is stale by now (a JSON
                        // only exists after migration or a new game), so the
                        // slot starts from 0 - after the original is copied aside.
                        data = NewSlot(slot);
                        if (BackUpUnreadableFile(jsonPath, out string backup))
                        {
                            needsSave = true;
                            ModLog.Error($"Slot {slot}: the death data file was not valid and was copied to {backup}; " +
                                         "the slot starts from 0. Fix the copy and rename it back (game closed) to restore it.");
                        }
                        else
                        {
                            _writeBlockedSlots.Add(slot);
                            ModLog.Error($"Slot {slot}: the death data file is not valid and could not be copied aside - " +
                                         "the mod will not save this slot until the file is fixed (or a new game is started on it).");
                        }
                    }
                    else if (lostBossList)
                    {
                        // Written by an early 6.0.0 test build whose saves
                        // dropped the boss list - recover it from the 5.x file.
                        needsSave = true;
                        RecoverBossesFromLegacy(slot, data);
                    }
                }
                else
                {
                    _absentAtLoad.Add(slot);
                    data = ParseLegacy(slot);
                    if (data != null)
                    {
                        needsSave = true;
                        ModLog.Info($"Migrated legacy death data for slot {slot}: {data.TotalDeaths} deaths, {data.BossDeaths.Count} boss records.");
                    }
                    else
                    {
                        data = NewSlot(slot);
                    }
                }

                data.SaveSlot = slot;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                readError = e;
                data = null;
                needsSave = false;
                return false;
            }
        }

        /// <summary>
        /// Retries reading a slot whose file was held by another program and
        /// folds the deaths counted in the meantime into the loaded data (in
        /// place, so the cached object stays the same). True once loaded.
        /// </summary>
        private static bool TryCompletePendingLoad(int slot)
        {
            if (!TryLoadSlot(slot, out var loaded, out bool needsSave, out _))
                return false;

            _pendingLoads.Remove(slot);
            _loadedLateSignal = true;
            var session = _cache[slot];
            int sessionDeaths = session.TotalDeaths;
            var sessionBosses = session.BossDeaths.Values.ToList();

            session.TotalDeaths = loaded.TotalDeaths + sessionDeaths;
            session.BossDeaths.Clear();
            foreach (var entry in loaded.BossDeaths.Values) AddOrMerge(session, entry);
            foreach (var entry in sessionBosses) AddOrMerge(session, entry);
            bool changedThisSession = sessionDeaths > 0 || sessionBosses.Count > 0;
            if (!changedThisSession)
                session.LastUpdated = loaded.LastUpdated;

            ModLog.Info($"Slot {slot}: death data file read late ({loaded.TotalDeaths} saved deaths + " +
                        $"{DescribeChanges(sessionDeaths, sessionBosses.Count)} counted meanwhile).");
            if (needsSave || changedThisSession)
                Flush(slot);
            return true;
        }

        public static int GetTotalDeaths(int slot) => GetSlot(slot).TotalDeaths;

        /// <summary>Sum of recorded deaths for every boss key mapped to the given UI card.</summary>
        public static int GetDeathsForModKey(int slot, string modKey)
        {
            var data = GetSlot(slot);
            int sum = 0;
            foreach (var def in BossDatabase.ByModKey(modKey))
            {
                if (data.BossDeaths.TryGetValue(def.BossKey, out var info))
                    sum += info.DeathsCount;
            }
            return sum;
        }

        /// <summary>Registers a player death (optionally during a boss fight) and flushes to disk.</summary>
        public static void RecordDeath(int slot, string bossKey, string bossDisplayName)
        {
            var data = GetSlot(slot);
            data.TotalDeaths++;
            data.LastUpdated = DateTime.Now;

            if (!string.IsNullOrEmpty(bossKey))
            {
                var info = GetOrCreateBossEntry(data, bossKey);
                info.DeathsCount++;
                if (info.FirstDeath == DateTime.MinValue)
                    info.FirstDeath = DateTime.Now;
                info.LastDeath = DateTime.Now;

                ModLog.Info($"Boss death recorded: {bossKey} ({bossDisplayName}) -> {info.DeathsCount} total");
            }

            // A death is important enough to hit the disk immediately.
            Flush(slot);
        }

        /// <summary>Number of recorded deaths against one specific boss key.</summary>
        public static int GetDeathsForBossKey(int slot, string bossKey)
        {
            if (string.IsNullOrEmpty(bossKey)) return 0;
            return GetSlot(slot).BossDeaths.TryGetValue(bossKey, out var info) ? info.DeathsCount : 0;
        }

        /// <summary>
        /// Permanently marks a boss as defeated in the mod's own data - the
        /// self-healing safety net for bosses the game never records as
        /// journal kills (e.g. ending fights).
        /// </summary>
        public static void MarkBossDefeated(int slot, string bossKey)
        {
            if (string.IsNullOrEmpty(bossKey)) return;

            var data = GetSlot(slot);
            var info = GetOrCreateBossEntry(data, bossKey);
            if (info.Defeated) return;

            info.Defeated = true;
            data.LastUpdated = DateTime.Now;
            Flush(slot);
            ModLog.Info($"Boss marked defeated (mod data): {bossKey}");
        }

        public static bool IsBossMarkedDefeated(int slot, string bossKey)
        {
            if (string.IsNullOrEmpty(bossKey)) return false;
            return GetSlot(slot).BossDeaths.TryGetValue(bossKey, out var info) && info.Defeated;
        }

        private static BossDeathInfo GetOrCreateBossEntry(SlotDeathData data, string bossKey)
        {
            if (!data.BossDeaths.TryGetValue(bossKey, out var info))
            {
                var def = BossDatabase.ByBossKey(bossKey);
                info = new BossDeathInfo
                {
                    BossKey = bossKey,
                    ModKey = def != null ? def.ModKey : bossKey,
                    DeathsCount = 0,
                    FirstDeath = DateTime.MinValue,
                    LastDeath = DateTime.MinValue,
                };
                data.BossDeaths[bossKey] = info;
            }
            return info;
        }

        /// <summary>Wipes the data for a slot (used when the player starts a new game on it).</summary>
        public static void ResetSlot(int slot)
        {
            _writeBlockedSlots.Remove(slot);
            _pendingLoads.Remove(slot);
            _absentAtLoad.Remove(slot);
            _cache[slot] = NewSlot(slot);
            Flush(slot);
            ModLog.Info($"Death data reset for save slot {slot}.");
        }

        /// <summary>
        /// Called every frame from the plugin: retries files that were held by
        /// another program and re-saves slots whose write failed. Returns true
        /// when a slot finished loading late (its numbers changed).
        /// </summary>
        public static bool Tick()
        {
            double now = Now;

            if (_pendingLoads.Count > 0 && now >= _nextPendingRetry)
            {
                _nextPendingRetry = now + LoadRetrySeconds;
                foreach (int slot in _pendingLoads.ToList())
                    TryCompletePendingLoad(slot);
            }

            if (_dirtySlots.Count > 0 && now >= _nextFlushTime)
            {
                foreach (int slot in _dirtySlots.ToList())
                    Flush(slot);
            }

            // Also covers loads completed by a save attempt (death, boss defeat).
            bool loadedLate = _loadedLateSignal;
            _loadedLateSignal = false;
            return loadedLate;
        }

        /// <summary>
        /// Every change is written at once, so only slots whose write failed
        /// or whose file has not been read yet need another attempt.
        /// </summary>
        /// <param name="shuttingDown">True on game exit: reports deaths that could not be saved.</param>
        public static void FlushAll(bool shuttingDown = false)
        {
            foreach (int slot in _cache.Keys.ToList())
            {
                if (!_dirtySlots.Contains(slot) && !_pendingLoads.Contains(slot)) continue;

                Flush(slot);
                if (!shuttingDown || !_cache.TryGetValue(slot, out var unsaved)) continue;

                if (_pendingLoads.Contains(slot) && (unsaved.TotalDeaths > 0 || unsaved.BossDeaths.Count > 0))
                {
                    ModLog.Error($"Slot {slot}: {DescribeChanges(unsaved.TotalDeaths, unsaved.BossDeaths.Count)} " +
                                 "from this session could not be saved - the death data file could not be read all session.");
                }
                else if (_dirtySlots.Contains(slot))
                {
                    ModLog.Error($"Slot {slot}: the latest death data could not be saved - writing the file kept failing " +
                                 "(see the first error above).");
                }
            }
        }

        private static string DescribeChanges(int deaths, int bossRecords) =>
            $"{deaths} death(s) and {bossRecords} boss record(s)";

        public static void Flush(int slot)
        {
            if (!_cache.TryGetValue(slot, out var data)) return;

            if (_writeBlockedSlots.Contains(slot))
            {
                _dirtySlots.Remove(slot);
                return;
            }

            if (_pendingLoads.Contains(slot))
            {
                _dirtySlots.Remove(slot); // retried on the pending schedule instead
                // The file on disk has not been read yet - writing now would
                // replace it. One more read attempt; it saves when it succeeds.
                TryCompletePendingLoad(slot);
                return;
            }

            if (_absentAtLoad.Contains(slot) && File.Exists(GetJsonPath(slot)))
            {
                // A file this session never read has appeared (e.g. access to
                // the folder came back) - merge it rather than replace it.
                _dirtySlots.Remove(slot);
                if (_pendingLoads.Count == 0)
                    _nextPendingRetry = Now + LoadRetrySeconds;
                _pendingLoads.Add(slot);
                ModLog.Warn($"Slot {slot}: a death data file appeared after the slot was loaded - merging it.");
                TryCompletePendingLoad(slot);
                return;
            }

            try
            {
                string dir = GetDataDirectory();
                Directory.CreateDirectory(dir);
                WriteFileSafely(GetJsonPath(slot), SlotJson.Write(FormatVersion, data, FormatDate));
                _absentAtLoad.Remove(slot);
                _dirtySlots.Remove(slot);
                _nextFlushTime = Now + SaveIntervalSeconds;
                if (_failingWrites.Remove(slot))
                    ModLog.Info($"Death data for slot {slot} saved again.");
                else
                    ModLog.Debug($"Death data flushed for slot {slot}.");
            }
            catch (Exception e)
            {
                // Kept dirty: retried by Tick every SaveIntervalSeconds.
                _dirtySlots.Add(slot);
                _nextFlushTime = Now + SaveIntervalSeconds;
                if (_failingWrites.Add(slot))
                    ModLog.Error($"Failed to save death data for slot {slot} - retrying every {SaveIntervalSeconds:0} s: {e.Message}");
                else
                    ModLog.Debug($"Saving slot {slot} failed again: {e.Message}");
            }
        }

        // ------------------------------------------------------------------ JSON load/save

        /// <summary>
        /// Writes to a temporary file first and then swaps it in, so a crash
        /// or power loss mid-write cannot leave a truncated data file.
        /// </summary>
        private static void WriteFileSafely(string path, string contents)
        {
            string tmp = path + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(contents);
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true); // on disk before the swap - survives a power cut
            }

            try
            {
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
            }
            catch (Exception)
            {
                // File.Replace can be refused (file lock, unusual file
                // system) - fall back to a plain overwrite.
                try
                {
                    File.Copy(tmp, path, true);
                }
                finally
                {
                    TryDelete(tmp);
                }
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // A leftover .tmp is harmless; the next save overwrites it.
            }
        }

        /// <summary>Parses a slot's JSON text. Returns null when it is not valid.</summary>
        /// <param name="lostBossList">
        /// True for files from early 6.0.0 test builds (format 2), whose boss
        /// list was never written.
        /// </param>
        private static SlotDeathData ParseJson(int slot, string text, string path, out bool lostBossList)
        {
            lostBossList = false;
            try
            {
                if (!(SlotJson.Parse(text) is Dictionary<string, object> root))
                    throw new FormatException("The file does not contain a JSON object.");

                var data = new SlotDeathData
                {
                    SaveSlot = slot,
                    TotalDeaths = Math.Max(0, SlotJson.GetInt(root, "totalDeaths")),
                    LastUpdated = ParseDate(SlotJson.GetString(root, "lastUpdated")),
                };

                bool hasBossList = root.TryGetValue("bosses", out var bossesValue) && bossesValue is List<object>;
                if (hasBossList)
                {
                    foreach (var item in (List<object>)bossesValue)
                    {
                        if (!(item is Dictionary<string, object> entry)) continue;
                        string bossKey = SlotJson.GetString(entry, "bossKey");
                        if (string.IsNullOrEmpty(bossKey)) continue;

                        AddOrMerge(data, new BossDeathInfo
                        {
                            BossKey = bossKey,
                            ModKey = SlotJson.GetString(entry, "modKey"),
                            DeathsCount = Math.Max(0, SlotJson.GetInt(entry, "deaths")),
                            FirstDeath = ParseDate(SlotJson.GetString(entry, "firstDeath")),
                            LastDeath = ParseDate(SlotJson.GetString(entry, "lastDeath")),
                            Defeated = SlotJson.GetBool(entry, "defeated"),
                        });
                    }
                }

                lostBossList = SlotJson.GetInt(root, "version", 1) < FormatVersion || !hasBossList;
                return data;
            }
            catch (Exception e)
            {
                ModLog.Error($"Death data file for slot {slot} is not valid ({path}): {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Keeps a copy of a file that could not be parsed, so a hand-edit typo
        /// never loses data. An identical earlier copy is reused.
        /// </summary>
        private static bool BackUpUnreadableFile(string path, out string backup)
        {
            backup = null;
            try
            {
                byte[] original = File.ReadAllBytes(path);
                string baseName = Path.GetFileNameWithoutExtension(path);
                string dir = Path.GetDirectoryName(path);

                foreach (string existing in Directory.GetFiles(dir, baseName + ".unreadable-*.json"))
                {
                    if (new FileInfo(existing).Length == original.Length &&
                        File.ReadAllBytes(existing).SequenceEqual(original))
                    {
                        backup = existing;
                        return true;
                    }
                }

                backup = Path.Combine(dir, baseName +
                         $".unreadable-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.json");
                File.WriteAllBytes(backup, original);
                return true;
            }
            catch (Exception e)
            {
                ModLog.Error($"Could not back up the unreadable file {path}: {e.Message}");
                backup = null;
                return false;
            }
        }

        /// <summary>
        /// Adds a boss entry, or folds it into an existing one with the same
        /// key (deaths summed, earliest first death, latest last death).
        /// </summary>
        private static void AddOrMerge(SlotDeathData data, BossDeathInfo entry)
        {
            var def = BossDatabase.ByBossKey(entry.BossKey);
            if (def != null) entry.ModKey = def.ModKey;
            if (string.IsNullOrEmpty(entry.ModKey)) entry.ModKey = entry.BossKey;

            if (!data.BossDeaths.TryGetValue(entry.BossKey, out var existing))
            {
                data.BossDeaths[entry.BossKey] = entry;
                return;
            }

            existing.DeathsCount += entry.DeathsCount;
            existing.Defeated |= entry.Defeated;
            if (entry.FirstDeath != DateTime.MinValue &&
                (existing.FirstDeath == DateTime.MinValue || entry.FirstDeath < existing.FirstDeath))
                existing.FirstDeath = entry.FirstDeath;
            if (entry.LastDeath > existing.LastDeath)
                existing.LastDeath = entry.LastDeath;
        }

        private static string FormatDate(DateTime value) =>
            value == DateTime.MinValue ? "" : value.ToString(DateFormat, CultureInfo.InvariantCulture);

        private static DateTime ParseDate(string value)
        {
            if (string.IsNullOrEmpty(value)) return DateTime.MinValue;
            if (DateTime.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
                return exact;
            return DateTime.TryParse(value, out var loose) ? loose : DateTime.MinValue;
        }

        // ------------------------------------------------------------------ legacy (5.x) migration

        /// <summary>
        /// Parses the old line-based 5.x text formats ("Boss_Key=" blocks of
        /// 5.1, "Boss=" blocks of earlier 5.x, and the one-line
        /// "Boss=KEY|Deaths=N"). Boss keys are mapped to
        /// today's canonical keys (backer-credit "_BC" titles, all Forebrothers
        /// variants), so deaths 5.x stored under them reach their card. Bosses
        /// that never caused a death are dropped - the UI no longer needs
        /// pre-seeded zero entries. Returns null when there is no 5.x file;
        /// throws IOException when it exists but cannot be read right now.
        /// </summary>
        private static SlotDeathData ParseLegacy(int slot)
        {
            string path = GetLegacyTxtPath(slot);
            try
            {
                if (!File.Exists(path)) return null;

                var data = new SlotDeathData { SaveSlot = slot, LastUpdated = DateTime.Now };
                var rawEntries = new List<BossDeathInfo>();
                bool inBossSection = false;
                BossDeathInfo currentBoss = null;

                foreach (string rawLine in File.ReadAllLines(path))
                {
                    string line = rawLine.Trim();
                    if (line == "BossDeaths_START") { inBossSection = true; continue; }
                    if (line == "BossDeaths_END") { inBossSection = false; continue; }

                    if (!inBossSection)
                    {
                        if (line.StartsWith("TotalDeaths=") &&
                            int.TryParse(line.Substring("TotalDeaths=".Length), out int total))
                            data.TotalDeaths = Math.Max(0, total);
                        else if (line.StartsWith("LastUpdated="))
                        {
                            var updated = ParseDate(line.Substring("LastUpdated=".Length).Trim());
                            if (updated != DateTime.MinValue) data.LastUpdated = updated;
                        }
                        continue;
                    }

                    // Oldest one-line form: "Boss=KEY|Deaths=N".
                    if (line.StartsWith("Boss=") && line.Contains("|Deaths="))
                    {
                        currentBoss = null;
                        string[] parts = line.Split('|');
                        string bossKey = parts[0].Substring("Boss=".Length).Trim();
                        if (parts.Length == 2 && !string.IsNullOrEmpty(bossKey) &&
                            int.TryParse(parts[1].Substring(parts[1].IndexOf('=') + 1).Trim(), out int oneLineDeaths))
                        {
                            rawEntries.Add(new BossDeathInfo { BossKey = bossKey, ModKey = bossKey, DeathsCount = Math.Max(0, oneLineDeaths) });
                        }
                    }
                    // Block start: "Boss_Key=KEY" (5.1) or "Boss=KEY" (earlier 5.x).
                    else if (line.StartsWith("Boss_Key=") || line.StartsWith("Boss="))
                    {
                        string bossKey = line.Substring(line.IndexOf('=') + 1).Trim();
                        currentBoss = string.IsNullOrEmpty(bossKey) ? null : new BossDeathInfo { BossKey = bossKey, ModKey = bossKey };
                        if (currentBoss != null) rawEntries.Add(currentBoss);
                    }
                    else if (currentBoss != null && line.StartsWith("Mod_Key="))
                    {
                        string modKey = line.Substring("Mod_Key=".Length).Trim();
                        if (!string.IsNullOrEmpty(modKey)) currentBoss.ModKey = modKey;
                    }
                    else if (currentBoss != null && (line.StartsWith("DeathsCount=") || line.StartsWith("DeathCount=")))
                    {
                        if (int.TryParse(line.Substring(line.IndexOf('=') + 1).Trim(), out int count))
                            currentBoss.DeathsCount = Math.Max(0, count);
                    }
                    else if (currentBoss != null && line.StartsWith("FirstDeath="))
                    {
                        currentBoss.FirstDeath = ParseDate(line.Substring("FirstDeath=".Length).Trim());
                    }
                    else if (currentBoss != null && line.StartsWith("LastDeath="))
                    {
                        currentBoss.LastDeath = ParseDate(line.Substring("LastDeath=".Length).Trim());
                    }
                }

                // The old files were pre-seeded with every boss at zero deaths;
                // keep only entries that carry real information.
                foreach (var entry in rawEntries.Where(e => e.DeathsCount > 0))
                {
                    entry.BossKey = BossDatabase.CanonicalizeBossKey(entry.BossKey, 0, null);
                    AddOrMerge(data, entry);
                }

                return data;
            }
            catch (Exception e) when (!(e is IOException || e is UnauthorizedAccessException))
            {
                // Read errors propagate (the load is retried); anything else
                // means the file cannot be understood - treat as absent.
                ModLog.Error($"Reading legacy death data failed for slot {slot} ({path}): {e}");
                return null;
            }
        }

        /// <summary>
        /// Early 6.0.0 test builds saved only the totals. Brings back the boss
        /// list from the 5.x file - unless the slot was restarted since (the
        /// old total is then larger than the current one).
        /// </summary>
        private static void RecoverBossesFromLegacy(int slot, SlotDeathData data)
        {
            var legacy = ParseLegacy(slot);
            if (legacy == null || legacy.BossDeaths.Count == 0) return;

            if (legacy.TotalDeaths > data.TotalDeaths)
            {
                ModLog.Info($"Slot {slot}: not restoring 5.x boss records (the slot was restarted since).");
                return;
            }

            int restored = 0;
            foreach (var entry in legacy.BossDeaths.Values)
            {
                if (data.BossDeaths.ContainsKey(entry.BossKey)) continue;
                data.BossDeaths[entry.BossKey] = entry;
                restored++;
            }
            ModLog.Info($"Slot {slot}: restored {restored} boss record(s) from the 5.x data file.");
        }
    }
}
