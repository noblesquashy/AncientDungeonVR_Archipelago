using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Il2Cpp;
using MelonLoader.Utils;

namespace ADVRArchipelago
{
    /// <summary>
    /// Stand-in for the AP server connection, file based so the loop can be tested
    /// before an apworld exists. Folder: &lt;game&gt;\UserData\ADVRArchipelago\
    ///   inbox.jsonl   received items, one JSON object per line: {"name":"Infested Dungeon Floor"}
    ///                 (append-only, the source of truth, like AP's ReceivedItems list)
    ///   checks.jsonl  location checks we sent, one line each (what LocationChecks would carry)
    ///   state.json    our own bookkeeping: checked locations, relic counts per floor,
    ///                 how many one-shot items (relics, coins ...) were already applied
    /// </summary>
    public static class APState
    {
        public static string Dir => Path.Combine(MelonEnvironment.UserDataDirectory, "ADVRArchipelago");
        static string InboxPath => Path.Combine(Dir, "inbox.jsonl");
        static string ChecksPath => Path.Combine(Dir, "checks.jsonl");
        static string StatePath => Path.Combine(Dir, "state.json");

        public class SaveData
        {
            public List<string> Checked { get; set; } = new();
            public Dictionary<string, int> RelicCounts { get; set; } = new();
            public int OneShotApplied { get; set; }
            public bool GoalDone { get; set; }
        }

        static SaveData _save = new();
        static readonly HashSet<string> _checked = new();

        // Derived from the inbox every poll.
        static List<string> _received = new();
        static readonly HashSet<DUNGEON_FLOOR> _unlocked = new();

        static long _inboxLength = -1;
        static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        /// <summary>Reads state.json and the inbox; called once at game start.</summary>
        public static void Load()
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(InboxPath)) File.WriteAllText(InboxPath, "");
            if (File.Exists(StatePath))
            {
                try { _save = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(StatePath)) ?? new SaveData(); }
                catch (Exception e) { APClientMod.Log.Error("[AP] state.json unreadable, starting fresh: " + e.Message); _save = new SaveData(); }
            }
            _checked.Clear();
            foreach (var c in _save.Checked) _checked.Add(c);
            PollInbox(force: true);
            APClientMod.Log.Msg($"[AP] state loaded from {Dir}: {_checked.Count} checks done, {_received.Count} items received, unlocked=[{UnlocksSummary}]");
        }

        /// <summary>Writes state.json; called after every change.</summary>
        static void Save()
        {
            _save.Checked = _checked.OrderBy(x => x).ToList();
            File.WriteAllText(StatePath, JsonSerializer.Serialize(_save, Indented));
        }

        // ---------- received items ----------

        /// <summary>True for the start floor, and for any floor or connector whose unlock item arrived.</summary>
        public static bool HasUnlock(DUNGEON_FLOOR floor) => floor == Floors.StartFloor || _unlocked.Contains(floor);

        public static int UnlockCount => _unlocked.Count;

        public static string UnlocksSummary => _unlocked.Count == 0 ? "none"
            : string.Join(", ", Floors.All.Where(f => _unlocked.Contains(f.Floor)).Select(f => f.UnlockItem));

        /// <summary>Re-reads inbox.jsonl when it changed. Returns names of newly seen items.</summary>
        public static List<string> PollInbox(bool force = false)
        {
            var fresh = new List<string>();
            try
            {
                var info = new FileInfo(InboxPath);
                if (!info.Exists) return fresh;
                if (!force && info.Length == _inboxLength) return fresh;
                _inboxLength = info.Length;

                var names = new List<string>();
                using (var fs = new FileStream(InboxPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.Length == 0) continue;
                        try
                        {
                            using var doc = JsonDocument.Parse(line);
                            names.Add(doc.RootElement.GetProperty("name").GetString());
                        }
                        catch { APClientMod.Log.Warning("[AP] skipping bad inbox line: " + line); }
                    }
                }

                for (int i = _received.Count; i < names.Count; i++)
                {
                    fresh.Add(names[i]);
                    if (!APData.IsOneShot(names[i]) && Floors.ByUnlockItem(names[i]) == null)
                        APClientMod.Log.Warning($"[AP] unknown item \"{names[i]}\" (ignored)");
                }
                _received = names;
                _unlocked.Clear();
                foreach (var n in names)
                    if (Floors.ByUnlockItem(n) is FloorInfo f) _unlocked.Add(f.Floor);
            }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] inbox read failed: " + e.Message);
            }
            return fresh;
        }

        /// <summary>The oldest one-shot item (relic, coins, key, heal) not applied yet, or null.</summary>
        public static string NextOneShot()
        {
            int seen = 0;
            foreach (var name in _received)
                if (APData.IsOneShot(name) && seen++ == _save.OneShotApplied) return name;
            return null;
        }

        /// <summary>Moves the one-shot queue on by one.</summary>
        public static void MarkOneShotApplied()
        {
            _save.OneShotApplied++;
            Save();
        }

        // ---------- location checks ----------

        /// <summary>True if this location was already sent.</summary>
        public static bool IsChecked(string location) => _checked.Contains(location);

        /// <summary>Records a check. Returns false if it was already done or isn't a known location.</summary>
        public static bool Check(string location)
        {
            if (!APData.Locations.TryGetValue(location, out var id))
            {
                APClientMod.Log.Warning("[AP] unknown location: " + location);
                return false;
            }
            if (!_checked.Add(location)) return false;
            Save();
            File.AppendAllText(ChecksPath, JsonSerializer.Serialize(new { id, name = location, time = DateTime.Now.ToString("s") }) + "\n");
            APClientMod.Log.Msg($"[AP] CHECK {id} \"{location}\" ({_checked.Count}/{APData.Locations.Count})");
            return true;
        }

        /// <summary>Counts a relic pickup on this floor and returns its number (1 = first).</summary>
        public static int NextRelicNumber(DUNGEON_FLOOR floor)
        {
            var key = floor.ToString();
            _save.RelicCounts.TryGetValue(key, out var n);
            n++;
            _save.RelicCounts[key] = n;
            Save();
            return n;
        }

        /// <summary>Set once the goal location is checked; saved.</summary>
        public static bool GoalDone
        {
            get => _save.GoalDone;
            set { _save.GoalDone = value; Save(); }
        }

        /// <summary>Number of locations sent so far.</summary>
        public static int CheckedCount => _checked.Count;
    }
}
