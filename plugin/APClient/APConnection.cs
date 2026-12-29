using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ADVRArchipelago
{
    /// <summary>
    /// A small Archipelago network client (protocol: docs/network protocol.md in the AP repo).
    /// Own code rather than Archipelago.MultiClient.Net, whose net6 build bundles an unsigned
    /// Newtonsoft.Json 11 that clashes with MelonLoader's Newtonsoft 13.
    ///
    /// The socket runs on a background task; packets are queued and handled on the game's main thread
    /// in Pump() (Unity and the game's objects may only be touched there). Tries wss:// then ws://,
    /// reconnects with back-off, re-sends every check after each (re)connect. items_handling 0b111:
    /// the server sends all our items, own-world and starting inventory included.
    /// </summary>
    public static class APConnection
    {
        public static readonly Version ApVersion = new(0, 6, 7);

        public enum Status { Off, Connecting, Connected, Refused }
        public static Status State { get; private set; } = Status.Off;
        public static string LastError { get; private set; }

        // From RoomInfo / Connected.
        public static string SeedName { get; private set; }
        public static int Team { get; private set; }
        public static int Slot { get; private set; }
        public static string SlotName { get; private set; }
        public static JsonElement SlotData { get; private set; }
        public static readonly Dictionary<int, string> PlayerAliases = new();
        public static readonly Dictionary<int, string> PlayerGames = new();
        /// <summary>Every location of our slot in this seed (missing + checked, from Connected).</summary>
        public static readonly HashSet<long> SlotLocations = new();

        /// <summary>The seed's check count once connected (options leave some out), else every known location.</summary>
        public static int CheckTotal => SlotLocations.Count > 0 ? SlotLocations.Count : GameData.Locations.Count;
        public static List<string> Tags { get; private set; } = new();

        /// <summary>"seed|slot": what a save gets bound to. Null until Connected.</summary>
        public static string Binding => State == Status.Connected ? $"{SeedName}|{Slot}" : null;

        public static event Action OnConnected;
        /// <summary>A Connected packet arrived, before anything of it is passed on: drop what the last slot said.</summary>
        public static event Action OnNewSlot;
        public static event Action<int, List<NetworkItem>> OnItems;
        /// <summary>Answer to ScoutLocations: the item at each scouted location.</summary>
        public static event Action<List<NetworkItem>> OnLocationInfo;
        public static event Action<List<long>> OnCheckedByServer;
        /// <summary>Every server message, as text (for the log).</summary>
        public static event Action<string> OnPrint;
        /// <summary>Server messages worth showing in the headset: items we sent, hints about us, countdowns.</summary>
        public static event Action<string> OnShow;
        /// <summary>Problems the player must see (the server refused the connection). Main thread.</summary>
        public static event Action<string> OnAlert;
        public static event Action<JsonElement> OnDeathLink;
        /// <summary>A working connection dropped (not a Stop); the loop is already trying again. Main thread.</summary>
        public static event Action OnLost;
        static bool _wasConnected; // main thread only (Pump, Stop)

        public struct NetworkItem { public long Item; public long Location; public int Player; public int Flags; }

        static string _server, _password;
        static CancellationTokenSource _cts;
        static ClientWebSocket _ws;
        static readonly ConcurrentQueue<JsonElement> _incoming = new();
        static readonly ConcurrentQueue<string> _outgoing = new();
        static readonly SemaphoreSlim _sendSignal = new(0);
        static List<string> _roomGames = new();
        static readonly Dictionary<string, Dictionary<long, string>> _itemNames = new();
        static readonly Dictionary<string, Dictionary<long, string>> _locationNames = new();

        static string DataPackageDir => Path.Combine(Session.Dir, "datapackage");

        // ---------- lifecycle ----------

        /// <summary>Starts (or restarts) the connection loop.</summary>
        public static void Start(string server, string slotName, string password)
        {
            Stop();
            LastError = null;
            while (_incoming.TryDequeue(out _)) { } // unhandled packets of the last connection (main thread, like Pump)
            _server = server.Trim();
            SlotName = slotName.Trim();
            _password = string.IsNullOrEmpty(password) ? null : password;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            // Connecting at once: Stop just set Off, and the connect window reads Off as "stopped" if it looks
            // before the loop's first line runs (fourth live test: stuck on "Connecting..." though connected).
            State = Status.Connecting;
            Task.Run(() => Loop(token));
        }

        /// <summary>A loop's socket closed or failed: back to Connecting (Refused stays). A stopped loop's
        /// late writes are dropped so they can't overwrite the next connection's state.</summary>
        static void Dropped(CancellationToken token)
        {
            if (!token.IsCancellationRequested && State != Status.Refused) State = Status.Connecting;
        }

        public static void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            _cts = null;
            State = Status.Off;
            _wasConnected = false;
        }

        static async Task Loop(CancellationToken token)
        {
            int delay = 5;
            while (!token.IsCancellationRequested)
            {
                Dropped(token);
                foreach (var uri in Candidates(_server))
                {
                    if (token.IsCancellationRequested) return;
                    try
                    {
                        using var ws = new ClientWebSocket();
                        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
                        // permessage-deflate: the AP server asks clients for compression (.NET 6+).
                        ws.Options.DangerousDeflateOptions = new WebSocketDeflateOptions();
                        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                        {
                            timeout.CancelAfter(TimeSpan.FromSeconds(15));
                            await ws.ConnectAsync(uri, timeout.Token);
                        }
                        _ws = ws;
                        while (_outgoing.TryDequeue(out _)) { } // stale packets from the last socket; all re-sent after Connected
                        Log($"socket open: {uri}");
                        delay = 5;
                        _ = Task.Run(() => SendLoop(ws, token));
                        await ReceiveLoop(ws, token);
                        _ws = null;
                        if (State == Status.Refused) return; // wrong slot/password: don't hammer the server
                        break;
                    }
                    catch (Exception e) when (!token.IsCancellationRequested)
                    {
                        LastError = e.Message;
                        Log($"connect to {uri} failed: {e.Message}");
                    }
                }
                if (token.IsCancellationRequested) return;
                Dropped(token);
                try { await Task.Delay(TimeSpan.FromSeconds(delay), token); } catch { return; }
                delay = Math.Min(delay * 2, 20); // a restarted server is found within 20 s (live test: 60 s felt long)
            }
        }

        /// <summary>"host:port" -> wss then ws; an explicit scheme is used as given. Default port 38281.</summary>
        static IEnumerable<Uri> Candidates(string server)
        {
            if (server.StartsWith("ws://") || server.StartsWith("wss://")) { yield return new Uri(server); yield break; }
            var hostPort = server.Contains(':') ? server : server + ":38281";
            yield return new Uri("wss://" + hostPort);
            yield return new Uri("ws://" + hostPort);
        }

        static async Task ReceiveLoop(ClientWebSocket ws, CancellationToken token)
        {
            var buffer = new byte[64 * 1024];
            var ms = new MemoryStream();
            while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                ms.SetLength(0);
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (r.MessageType == WebSocketMessageType.Close)
                    {
                        Log($"server closed the connection: {r.CloseStatus} {r.CloseStatusDescription}");
                        Dropped(token);
                        return;
                    }
                    ms.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);

                try
                {
                    using var doc = JsonDocument.Parse(ms.ToArray());
                    if (token.IsCancellationRequested) return; // a stopped socket's last packets: not for the next room
                    foreach (var packet in doc.RootElement.EnumerateArray()) _incoming.Enqueue(packet.Clone());
                }
                catch (Exception e) { Log("bad packet: " + e.Message); }
            }
            Dropped(token);
        }

        static async Task SendLoop(ClientWebSocket ws, CancellationToken token)
        {
            while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                try { await _sendSignal.WaitAsync(TimeSpan.FromSeconds(1), token); } catch { return; }
                while (ws.State == WebSocketState.Open && _outgoing.TryDequeue(out var text))
                {
                    try { await ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, token); }
                    catch (Exception e) { Log("send failed: " + e.Message); return; }
                }
            }
        }

        static void Log(string msg) => APClientMod.Log.Msg("[AP] net: " + msg);

        // ---------- sending ----------

        /// <summary>Queues one packet (an object with a "cmd" field); AP wants a JSON array of packets.</summary>
        public static void Send(Dictionary<string, object> packet)
        {
            _outgoing.Enqueue(JsonSerializer.Serialize(new object[] { packet }));
            _sendSignal.Release();
        }

        public static void SendChecks(IEnumerable<long> locationIds)
        {
            if (State != Status.Connected) return;
            var list = new List<long>(locationIds);
            if (list.Count == 0) return;
            Send(new() { ["cmd"] = "LocationChecks", ["locations"] = list });
        }

        /// <summary>Asks what is at these locations of ours, without making hints (answer: OnLocationInfo).</summary>
        public static void ScoutLocations(IEnumerable<long> locationIds)
        {
            if (State != Status.Connected) return;
            var list = new List<long>(locationIds);
            if (list.Count == 0) return;
            Send(new() { ["cmd"] = "LocationScouts", ["locations"] = list, ["create_as_hint"] = 0 });
        }

        public static void SendGoal()
        {
            if (State != Status.Connected) return;
            Send(new() { ["cmd"] = "StatusUpdate", ["status"] = 30 });
        }

        /// <summary>False if not connected (the death isn't kept for later: a late death would surprise
        /// the others).</summary>
        public static bool SendDeathLink(string cause)
        {
            if (State != Status.Connected) return false;
            Send(new()
            {
                ["cmd"] = "Bounce",
                ["tags"] = new[] { "DeathLink" },
                ["data"] = new Dictionary<string, object>
                {
                    ["time"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0,
                    ["source"] = SlotName,
                    ["cause"] = cause,
                },
            });
            return true;
        }

        public static void SetTags(List<string> tags)
        {
            Tags = tags;
            if (State == Status.Connected) Send(new() { ["cmd"] = "ConnectUpdate", ["tags"] = tags });
        }

        // ---------- receiving (main thread) ----------

        /// <summary>Handles queued packets; call every frame from the main thread.</summary>
        public static void Pump()
        {
            int n = 0;
            while (n++ < 50 && _incoming.TryDequeue(out var p))
            {
                try { Handle(p); }
                catch (Exception e) { APClientMod.Log.Error("[AP] net: handling packet failed: " + e); }
            }
            // The socket task sets Connecting when a connection drops; tell the game once per drop.
            var state = State;
            if (state == Status.Connected) _wasConnected = true;
            else if (_wasConnected)
            {
                _wasConnected = false;
                Log("connection lost: " + (LastError ?? "closed"));
                try { OnLost?.Invoke(); }
                catch (Exception e) { APClientMod.Log.Error("[AP] net: OnLost failed: " + e); }
            }
        }

        static void Handle(JsonElement p)
        {
            var cmd = p.GetProperty("cmd").GetString();
            switch (cmd)
            {
                case "RoomInfo": OnRoomInfo(p); break;
                case "DataPackage": OnDataPackage(p); break;
                case "Connected": OnConnectedPacket(p); break;
                case "ConnectionRefused":
                    State = Status.Refused;
                    LastError = "refused: " + (p.TryGetProperty("errors", out var errs) ? errs.ToString() : "?");
                    Log(LastError);
                    OnAlert?.Invoke("Archipelago refused the connection: " + LastError + ". Check the server, slot name and password.");
                    break;
                case "ReceivedItems":
                {
                    var index = p.GetProperty("index").GetInt32();
                    var items = new List<NetworkItem>();
                    foreach (var i in p.GetProperty("items").EnumerateArray()) items.Add(ParseItem(i));
                    OnItems?.Invoke(index, items);
                    break;
                }
                case "LocationInfo":
                {
                    var items = new List<NetworkItem>();
                    foreach (var i in p.GetProperty("locations").EnumerateArray()) items.Add(ParseItem(i));
                    OnLocationInfo?.Invoke(items);
                    break;
                }
                case "RoomUpdate":
                    if (p.TryGetProperty("checked_locations", out var cl)) OnCheckedByServer?.Invoke(ReadLongs(cl));
                    if (p.TryGetProperty("players", out var pl)) ReadPlayers(pl);
                    break;
                case "PrintJSON":
                {
                    var text = RenderPrint(p);
                    OnPrint?.Invoke(text);
                    if (WorthShowing(p)) OnShow?.Invoke(text);
                    break;
                }
                case "Bounced":
                    if (p.TryGetProperty("tags", out var tags) && HasTag(tags, "DeathLink") && p.TryGetProperty("data", out var data))
                        OnDeathLink?.Invoke(data);
                    break;
                case "InvalidPacket":
                    Log("server says invalid packet: " + p);
                    break;
            }
        }

        static void OnRoomInfo(JsonElement p)
        {
            SeedName = p.GetProperty("seed_name").GetString();
            _roomGames = new List<string>();
            foreach (var g in p.GetProperty("games").EnumerateArray()) _roomGames.Add(g.GetString());
            var checksums = p.TryGetProperty("datapackage_checksums", out var cs) ? cs : default;

            // Names of other games' items and locations, for messages. Cached per checksum.
            var missing = new List<string>();
            foreach (var game in _roomGames)
            {
                string sum = checksums.ValueKind == JsonValueKind.Object && checksums.TryGetProperty(game, out var s) ? s.GetString() : null;
                if (sum == null || !LoadCachedPackage(game, sum)) missing.Add(game);
            }
            if (missing.Count > 0) Send(new() { ["cmd"] = "GetDataPackage", ["games"] = missing });

            var tags = new List<string>(Tags);
            Send(new()
            {
                ["cmd"] = "Connect",
                ["password"] = _password ?? "",
                ["game"] = GameData.Game,
                ["name"] = SlotName,
                ["uuid"] = ClientUuid(),
                ["version"] = new Dictionary<string, object>
                    { ["major"] = ApVersion.Major, ["minor"] = ApVersion.Minor, ["build"] = ApVersion.Build, ["class"] = "Version" },
                ["items_handling"] = 0b111,
                ["tags"] = tags,
                ["slot_data"] = true,
            });
            Log($"room {SeedName}: {_roomGames.Count} games; connecting as \"{SlotName}\"");
        }

        static void OnConnectedPacket(JsonElement p)
        {
            OnNewSlot?.Invoke();
            Team = p.GetProperty("team").GetInt32();
            Slot = p.GetProperty("slot").GetInt32();
            SlotData = p.TryGetProperty("slot_data", out var sd) ? sd.Clone() : default;
            ReadPlayers(p.GetProperty("players"));
            if (p.TryGetProperty("slot_info", out var si) && si.ValueKind == JsonValueKind.Object)
                foreach (var kv in si.EnumerateObject())
                    if (int.TryParse(kv.Name, out var slot) && kv.Value.TryGetProperty("game", out var g))
                        PlayerGames[slot] = g.GetString();
            SlotLocations.Clear();
            foreach (var key in new[] { "missing_locations", "checked_locations" })
                if (p.TryGetProperty(key, out var arr)) SlotLocations.UnionWith(ReadLongs(arr));
            State = Status.Connected;
            LastError = null;
            Log($"connected: seed {SeedName}, slot {Slot} ({SlotName}), team {Team}");
            if (p.TryGetProperty("checked_locations", out var cl)) OnCheckedByServer?.Invoke(ReadLongs(cl));
            OnConnected?.Invoke();
        }

        static void ReadPlayers(JsonElement players)
        {
            foreach (var pl in players.EnumerateArray())
                if (pl.GetProperty("team").GetInt32() == Team)
                    PlayerAliases[pl.GetProperty("slot").GetInt32()] = pl.GetProperty("alias").GetString();
        }

        static List<long> ReadLongs(JsonElement arr)
        {
            var list = new List<long>();
            foreach (var e in arr.EnumerateArray()) list.Add(e.GetInt64());
            return list;
        }

        static bool HasTag(JsonElement tags, string tag)
        {
            foreach (var t in tags.EnumerateArray()) if (t.GetString() == tag) return true;
            return false;
        }

        static string ClientUuid()
        {
            var path = Path.Combine(Session.Dir, "client_uuid.txt");
            try
            {
                if (File.Exists(path)) return File.ReadAllText(path).Trim();
                var id = Guid.NewGuid().ToString();
                Directory.CreateDirectory(Session.Dir);
                File.WriteAllText(path, id);
                return id;
            }
            catch { return Guid.NewGuid().ToString(); }
        }

        // ---------- data package (names for messages) ----------

        static void OnDataPackage(JsonElement p)
        {
            var games = p.GetProperty("data").GetProperty("games");
            foreach (var g in games.EnumerateObject())
            {
                Store(g.Name, g.Value);
                try
                {
                    var sum = g.Value.TryGetProperty("checksum", out var c) ? c.GetString() : null;
                    if (sum == null) continue;
                    Directory.CreateDirectory(DataPackageDir);
                    File.WriteAllText(Path.Combine(DataPackageDir, Safe(g.Name) + "_" + Safe(sum) + ".json"), g.Value.GetRawText());
                }
                catch (Exception e) { Log("caching data package failed: " + e.Message); }
            }
        }

        static bool LoadCachedPackage(string game, string checksum)
        {
            try
            {
                var path = Path.Combine(DataPackageDir, Safe(game) + "_" + Safe(checksum) + ".json");
                if (!File.Exists(path)) return false;
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                Store(game, doc.RootElement);
                return true;
            }
            catch { return false; }
        }

        static void Store(string game, JsonElement pkg)
        {
            var items = new Dictionary<long, string>();
            var locs = new Dictionary<long, string>();
            if (pkg.TryGetProperty("item_name_to_id", out var i))
                foreach (var kv in i.EnumerateObject()) items[kv.Value.GetInt64()] = kv.Name;
            if (pkg.TryGetProperty("location_name_to_id", out var l))
                foreach (var kv in l.EnumerateObject()) locs[kv.Value.GetInt64()] = kv.Name;
            _itemNames[game] = items;
            _locationNames[game] = locs;
        }

        static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        static NetworkItem ParseItem(JsonElement i) => new()
        {
            Item = i.GetProperty("item").GetInt64(),
            Location = i.GetProperty("location").GetInt64(),
            Player = i.GetProperty("player").GetInt32(),
            Flags = i.TryGetProperty("flags", out var f) ? f.GetInt32() : 0,
        };

        public static string GameOf(int slot) => PlayerGames.TryGetValue(slot, out var g) ? g : null;
        public static string PlayerName(int slot) => PlayerAliases.TryGetValue(slot, out var a) ? a : $"Player {slot}";

        public static string ItemName(long id, int ownerSlot)
        {
            var game = GameOf(ownerSlot);
            if (game == GameData.Game || game == null) { var it = GameData.ItemById(id); if (it != null) return it.Name; }
            return game != null && _itemNames.TryGetValue(game, out var d) && d.TryGetValue(id, out var n) ? n : $"item {id}";
        }

        public static string LocationName(long id, int ownerSlot)
        {
            var game = GameOf(ownerSlot);
            if (game == GameData.Game || game == null) { var l = GameData.LocationById(id); if (l != null) return l.Name; }
            return game != null && _locationNames.TryGetValue(game, out var d) && d.TryGetValue(id, out var n) ? n : $"location {id}";
        }

        /// <summary>Items we found for others and hints about our items; our own received items get their
        /// own message (APClientMod), so they are skipped here.</summary>
        static bool WorthShowing(JsonElement p)
        {
            var type = p.TryGetProperty("type", out var t) ? t.GetString() : null;
            int receiving = p.TryGetProperty("receiving", out var r) ? r.GetInt32() : -1;
            int finder = p.TryGetProperty("item", out var it) && it.TryGetProperty("player", out var f) ? f.GetInt32() : -1;
            return type switch
            {
                "ItemSend" => finder == Slot && receiving != Slot,
                "Hint" => finder == Slot || receiving == Slot,
                "Countdown" or "ServerChat" => true,
                _ => false,
            };
        }

        /// <summary>PrintJSON parts to plain text (ids become names).</summary>
        static string RenderPrint(JsonElement p)
        {
            var sb = new StringBuilder();
            foreach (var part in p.GetProperty("data").EnumerateArray())
            {
                var text = part.TryGetProperty("text", out var t) ? t.GetString() : "";
                var type = part.TryGetProperty("type", out var ty) ? ty.GetString() : "text";
                int player = part.TryGetProperty("player", out var pp) ? pp.GetInt32() : 0;
                switch (type)
                {
                    case "player_id": sb.Append(int.TryParse(text, out var s) ? PlayerName(s) : text); break;
                    case "item_id": sb.Append(long.TryParse(text, out var iid) ? ItemName(iid, player) : text); break;
                    case "location_id": sb.Append(long.TryParse(text, out var lid) ? LocationName(lid, player) : text); break;
                    default: sb.Append(text); break;
                }
            }
            return sb.ToString();
        }
    }
}
