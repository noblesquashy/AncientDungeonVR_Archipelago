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
    ///   inbox.jsonl   received items, one JSON object per line: {"name":"Progressive Depth"}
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
        public static int Depth { get; private set; }
        static readonly HashSet<string> _keys = new();

        static long _inboxLength = -1;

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
            APClientMod.Log.Msg($"[AP] state loaded from {Dir}: {_checked.Count} checks done, {_received.Count} items received, depth={Depth}, keys=[{string.Join(", ", _keys)}]");
        }

        static void Save()
        {
            _save.Checked = _checked.OrderBy(x => x).ToList();
            File.WriteAllText(StatePath, JsonSerializer.Serialize(_save, new JsonSerializerOptions { WriteIndented = true }));
        }

        // ---------- received items ----------

        public static bool HasConnectorKey(DUNGEON_FLOOR connector)
            => APData.ConnectorKeyItem.TryGetValue(connector, out var item) && _keys.Contains(item);

        public static string KeysSummary => _keys.Count == 0 ? "none" : string.Join(", ", _keys.Select(k => k.Replace("Connector Key: ", "")));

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

                for (int i = _received.Count; i < names.Count; i++) fresh.Add(names[i]);
                _received = names;
                Depth = names.Count(n => n == "Progressive Depth");
                _keys.Clear();
                foreach (var n in names.Where(n => n.StartsWith("Connector Key: "))) _keys.Add(n);
            }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] inbox read failed: " + e.Message);
            }
            return fresh;
        }

        public static bool IsOneShot(string name) => name.StartsWith("Relic: ") || name == "Coins x10" || name == "Key" || name == "Heal";

        /// <summary>One-shot items (relics, coins, keys, heals) received but not applied yet, in order.</summary>
        public static List<(int index, string name)> PendingOneShots()
        {
            var list = new List<(int, string)>();
            int seen = 0;
            for (int i = 0; i < _received.Count; i++)
            {
                if (!IsOneShot(_received[i])) continue;
                if (seen++ >= _save.OneShotApplied) list.Add((i, _received[i]));
            }
            return list;
        }

        public static void MarkOneShotApplied()
        {
            _save.OneShotApplied++;
            Save();
        }

        // ---------- location checks ----------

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

        public static int NextRelicNumber(DUNGEON_FLOOR floor)
        {
            var key = floor.ToString();
            _save.RelicCounts.TryGetValue(key, out var n);
            n++;
            _save.RelicCounts[key] = n;
            Save();
            return n;
        }

        public static bool GoalDone
        {
            get => _save.GoalDone;
            set { _save.GoalDone = value; Save(); }
        }

        public static int CheckedCount => _checked.Count;
    }
}
