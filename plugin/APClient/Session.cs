using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Il2Cpp;
using MelonLoader.Utils;

namespace ADVRArchipelago
{
    /// <summary>
    /// What one AP seed has done on one save: items received, locations checked, one-shot items
    /// applied. Lives next to the game, never in the game's save:
    ///   UserData\ADVRArchipelago\seeds\&lt;seed&gt;_&lt;slot&gt;\state.json
    /// Written atomically (temp file, then replace) after every change. Opened by SaveGuard once the
    /// loaded save is bound to the seed; until then nothing here is active.
    ///
    /// Offline test mode (no server set): the seed is "offline" and items come from the file inbox
    /// seeds\offline\inbox.jsonl (one {"name": "..."} per line, see tools/ap_send.py).
    /// </summary>
    public static class Session
    {
        public static string Dir => Path.Combine(MelonEnvironment.UserDataDirectory, "ADVRArchipelago");
        public const string OfflineBinding = "offline";

        public class State
        {
            public string Binding { get; set; }
            public string SlotName { get; set; }
            public string Server { get; set; }
            public List<long> Received { get; set; } = new();
            public List<long> Checked { get; set; } = new();
            public int OneShotsApplied { get; set; }
            public bool GoalSent { get; set; }
            public int RunHearts { get; set; }
            public string SlotDataJson { get; set; }
        }

        static State _s;
        static string _dir;
        static readonly HashSet<long> _checked = new();
        static readonly Dictionary<long, int> _counts = new();
        static long _inboxLength = -1;
        static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        /// <summary>A number from the seed's slot data: live when connected, else as last seen for this session.</summary>
        public static int SlotInt(string name, int fallback)
        {
            try
            {
                var sd = APConnection.SlotData;
                if (sd.ValueKind != JsonValueKind.Object && !string.IsNullOrEmpty(_s?.SlotDataJson))
                    sd = JsonDocument.Parse(_s.SlotDataJson).RootElement;
                if (sd.ValueKind == JsonValueKind.Object && sd.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number)
                    return v.GetInt32();
            }
            catch { }
            return fallback;
        }

        /// <summary>A text from the seed's slot data, as SlotInt.</summary>
        public static string SlotString(string name)
        {
            try
            {
                var sd = APConnection.SlotData;
                if (sd.ValueKind != JsonValueKind.Object && !string.IsNullOrEmpty(_s?.SlotDataJson))
                    sd = JsonDocument.Parse(_s.SlotDataJson).RootElement;
                if (sd.ValueKind == JsonValueKind.Object && sd.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
                    return v.GetString();
            }
            catch { }
            return null;
        }

        /// <summary>The seed was made with at least this apworld version (older seeds lack newer items).</summary>
        public static bool WorldAtLeast(string version)
            => Version.TryParse(SlotString("world_version") ?? "", out var have) && have >= new Version(version);

        /// <summary>Keeps the seed's slot data with the session (for play while the server is away).</summary>
        public static void KeepSlotData(JsonElement sd)
        {
            if (_s == null || sd.ValueKind != JsonValueKind.Object) return;
            var text = sd.GetRawText();
            if (text == _s.SlotDataJson) return;
            _s.SlotDataJson = text;
            Save();
        }

        public static bool Open => _s != null;
        public static string Binding => _s?.Binding;
        public static bool Offline => _s?.Binding == OfflineBinding;
        public static State Data => _s;

        /// <summary>Folder name for a binding: "seed|slot" -> "seed_slot", file-name safe.</summary>
        public static string FolderFor(string binding)
        {
            var sb = new StringBuilder();
            foreach (var c in binding) sb.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
            return Path.Combine(Dir, "seeds", sb.ToString());
        }

        public static bool Exists(string binding) => File.Exists(Path.Combine(FolderFor(binding), "state.json"));

        /// <summary>A binding's stored state without opening it (the connect window's prefill), or null.</summary>
        public static State Peek(string binding)
        {
            try
            {
                var path = Path.Combine(FolderFor(binding), "state.json");
                return File.Exists(path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(path)) : null;
            }
            catch { return null; }
        }

        /// <summary>Opens (or creates) the state for a binding. Never deletes an existing one.</summary>
        public static void OpenFor(string binding, string slotName, string server)
        {
            if (_s != null && _s.Binding == binding) return;
            _dir = FolderFor(binding);
            Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, "state.json");
            State s = null;
            if (File.Exists(path))
            {
                try { s = JsonSerializer.Deserialize<State>(File.ReadAllText(path)); }
                catch (Exception e)
                {
                    // Keep the unreadable file for inspection; start from the backup copy if there is one.
                    APClientMod.Log.Error($"[AP] {path} unreadable: {e.Message}");
                    var bad = path + $".unreadable_{DateTime.Now:yyyyMMdd_HHmmss}";
                    File.Copy(path, bad, overwrite: false);
                    var prev = path + ".prev";
                    if (File.Exists(prev))
                        try { s = JsonSerializer.Deserialize<State>(File.ReadAllText(prev)); } catch { }
                }
            }
            _s = s ?? new State { Binding = binding };
            _s.Binding = binding;
            if (slotName != null) _s.SlotName = slotName;
            if (server != null) _s.Server = server;
            _checked.Clear();
            foreach (var id in _s.Checked) _checked.Add(id);
            RecountItems();
            _inboxLength = -1;
            if (Offline)
            {
                var inbox = Path.Combine(_dir, "inbox.jsonl");
                if (!File.Exists(inbox)) File.WriteAllText(inbox, "");
                PollInbox();
            }
            Save();
            APClientMod.Log.Msg($"[AP] session {binding}: {_checked.Count} checks done, {_s.Received.Count} items received ({_dir})");
        }

        /// <summary>Closes the session (another save was loaded). The state stays on disk.</summary>
        public static void Close()
        {
            if (_s == null) return;
            Save();
            APClientMod.Log.Msg($"[AP] session {_s.Binding} closed");
            _s = null;
            _checked.Clear();
            _counts.Clear();
        }

        public static void Save()
        {
            if (_s == null) return;
            try
            {
                _s.Checked = _checked.OrderBy(x => x).ToList();
                var path = Path.Combine(_dir, "state.json");
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_s, Indented));
                if (File.Exists(path)) File.Copy(path, path + ".prev", overwrite: true);
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] saving session state failed: " + e.Message); }
        }

        /// <summary>Appends a line to the seed's own log (checks sent, items received).</summary>
        public static void Journal(string line)
        {
            if (_s == null) return;
            try { File.AppendAllText(Path.Combine(_dir, "journal.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}\n"); } catch { }
        }

        // ---------- received items ----------

        static void RecountItems()
        {
            _counts.Clear();
            if (_s == null) return;
            foreach (var id in _s.Received)
            {
                _counts.TryGetValue(id, out var n);
                _counts[id] = n + 1;
            }
        }

        public static int Count(ItemEntry item) => item != null && _counts.TryGetValue(item.Id, out var n) ? n : 0;
        public static int Count(string itemName) => Count(GameData.ItemByName(itemName));
        public static bool Has(ItemEntry item) => Count(item) > 0;
        public static int ReceivedCount => _s?.Received.Count ?? 0;

        /// <summary>True for the start floor, and for any floor or connector whose unlock item arrived.</summary>
        public static bool HasUnlock(DUNGEON_FLOOR floor) => floor == Floors.StartFloor || Has(GameData.FloorItem(floor));

        public static int UnlockCount => Floors.All.Count(f => f.Floor != Floors.StartFloor && HasUnlock(f.Floor));

        public static string UnlocksSummary
        {
            get
            {
                var names = Floors.All.Where(f => f.Floor != Floors.StartFloor && HasUnlock(f.Floor)).Select(f => f.UnlockItem).ToList();
                return names.Count == 0 ? "none" : string.Join(", ", names);
            }
        }

        /// <summary>The server's ReceivedItems: index is where this batch starts in the full list.
        /// Returns the items that are new to us, or null if there is a gap (then ask for a Sync).</summary>
        public static List<long> OnReceivedItems(int index, List<long> items)
        {
            if (_s == null) return new List<long>();
            var have = _s.Received.Count;
            if (index > have) return null;
            var fresh = new List<long>();
            for (int i = 0; i < items.Count; i++)
            {
                int pos = index + i;
                if (pos < have)
                {
                    if (_s.Received[pos] != items[i])
                        APClientMod.Log.Warning($"[AP] received item #{pos} differs from ours ({_s.Received[pos]} vs {items[i]}); keeping the server's");
                    _s.Received[pos] = items[i];
                }
                else
                {
                    _s.Received.Add(items[i]);
                    fresh.Add(items[i]);
                }
            }
            if (fresh.Count > 0 || index < have)
            {
                RecountItems();
                Save();
            }
            return fresh;
        }

        /// <summary>Offline mode: re-reads the inbox when it grew. Returns newly arrived item ids.</summary>
        public static List<long> PollInbox()
        {
            var fresh = new List<long>();
            if (_s == null || !Offline) return fresh;
            var inbox = Path.Combine(_dir, "inbox.jsonl");
            try
            {
                var info = new FileInfo(inbox);
                if (!info.Exists || info.Length == _inboxLength) return fresh;
                _inboxLength = info.Length;
                var ids = new List<long>();
                using (var fs = new FileStream(inbox, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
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
                            var name = doc.RootElement.GetProperty("name").GetString();
                            var item = GameData.ItemByName(name);
                            if (item == null) { APClientMod.Log.Warning($"[AP] inbox: unknown item \"{name}\" (skipped)"); continue; }
                            ids.Add(item.Id);
                        }
                        catch { APClientMod.Log.Warning("[AP] inbox: bad line skipped: " + line); }
                    }
                }
                if (ids.Count > _s.Received.Count)
                    fresh = OnReceivedItems(_s.Received.Count, ids.GetRange(_s.Received.Count, ids.Count - _s.Received.Count)) ?? fresh;
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] inbox read failed: " + e.Message); }
            return fresh;
        }

        /// <summary>The oldest one-shot item (coins, heal, insight, trap) not applied yet, or null.</summary>
        public static ItemEntry NextOneShot()
        {
            if (_s == null) return null;
            int seen = 0;
            foreach (var id in _s.Received)
            {
                var item = GameData.ItemById(id);
                if (GameData.IsOneShot(item) && seen++ == _s.OneShotsApplied) return item;
            }
            return null;
        }

        public static void MarkOneShotApplied()
        {
            if (_s == null) return;
            _s.OneShotsApplied++;
            Save();
        }

        public static int RunHearts
        {
            get => _s?.RunHearts ?? 0;
            set { if (_s != null && _s.RunHearts != value) { _s.RunHearts = value; Save(); } }
        }

        // ---------- location checks ----------

        public static bool IsChecked(LocationEntry loc) => loc != null && _checked.Contains(loc.Id);
        public static int CheckedCount => _checked.Count;
        /// <summary>Checks done that are in this seed (all of them until the server has listed the seed's locations).</summary>
        public static int CheckedInSeed => APConnection.SlotLocations.Count > 0 ? _checked.Count(APConnection.SlotLocations.Contains) : _checked.Count;
        public static IEnumerable<long> CheckedIds => _checked;

        /// <summary>Records a check. Returns false if it was already done.</summary>
        public static bool Check(LocationEntry loc)
        {
            if (_s == null || loc == null || !_checked.Add(loc.Id)) return false;
            Save();
            Journal($"CHECK {loc.Id} {loc.Name}");
            return true;
        }

        /// <summary>Locations the server already counts as checked (co-op, !collect, another device).</summary>
        public static void MergeServerChecked(IEnumerable<long> ids)
        {
            if (_s == null) return;
            bool changed = false;
            foreach (var id in ids) changed |= _checked.Add(id);
            if (changed) Save();
        }

        public static bool GoalSent
        {
            get => _s?.GoalSent ?? false;
            set { if (_s != null) { _s.GoalSent = value; Save(); } }
        }
    }
}
