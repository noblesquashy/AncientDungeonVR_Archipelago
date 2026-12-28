using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(ADVRArchipelago.APClientMod), "ADVR Archipelago", ADVRArchipelago.APClientMod.Version, "ADVR-AP")]
[assembly: MelonGame("ErThu", "Ancient_Dungeon")]

namespace ADVRArchipelago
{
    /// <summary>
    /// ADVR Archipelago client. The player connects from the main menu when starting a save (SlotGate,
    /// ApMenu); MelonPreferences.cfg, section [ADVRArchipelago], keeps Enabled and the last used Server, Slot
    /// and Password (prefilled in the menu). Server "offline" = offline test mode (file inbox, tools/ap_send.py).
    /// Log lines start with "[AP]" in MelonLoader\Latest.log.
    ///
    /// AP is only active on a save bound to the seed (SaveGuard); every other save plays as vanilla.
    /// </summary>
    public class APClientMod : MelonMod
    {
        public const string Version = "0.6.0";
        /// <summary>The apworld version this build was made with (archipelago.json world_version).</summary>
        public const string WorldVersion = "0.4.0";
        // Seeds from these apworld versions play too (0.1.0: entries pay the game's amount, no home coins item;
        // 0.2.0: four beast-blood augment quests that this table no longer has, so they send nothing;
        // 0.3.x: no augment unlock items, so augments aren't locked; two Viscous Coating checks of three never sent).
        static readonly string[] OlderWorldVersions = { "0.1.0", "0.2.0", "0.3.0", "0.3.1" };

        internal static MelonLogger.Instance Log;
        static MelonPreferences_Entry<bool> _enabledPref;
        static MelonPreferences_Entry<string> _serverPref, _slotPref, _passwordPref;

        /// <summary>AP mode is on (MelonPreferences); hooks are installed.</summary>
        public static bool Enabled => _enabledPref?.Value ?? false;
        /// <summary>AP acts on the game: mode on, and the loaded save belongs to this seed.</summary>
        public static bool Active => Enabled && SaveGuard.Current == SaveGuard.Verdict.Bound && Session.Open;

        public static string ServerPref => (_serverPref?.Value ?? "").Trim();
        public static string SlotNamePref => (_slotPref?.Value ?? "").Trim();
        public static string PasswordPref => _passwordPref?.Value ?? "";
        /// <summary>Offline test mode, chosen in the connect window (server "offline"; also an empty Server in
        /// the fallback without the menu).</summary>
        public static bool OfflineMode { get; private set; }

        static APClientMod _instance;

        /// <summary>What a fresh save gets bound to: "offline" in offline mode, else "seed|slot" once connected.</summary>
        public static string WantedBinding => OfflineMode ? Session.OfflineBinding : APConnection.Binding;

        float _nextSlowTick, _nextPoll;
        DUNGEON_FLOOR _lastFloor = DUNGEON_FLOOR.NONE;
        bool _saveReady;
        IntPtr _subscribedTo = IntPtr.Zero;
        bool _scanPending;

        // The server's full item list for our slot, kept even while no save is bound yet.
        static readonly List<APConnection.NetworkItem> _serverItems = new();
        static readonly HashSet<long> _serverChecked = new();

        public override void OnInitializeMelon()
        {
            _instance = this;
            Log = LoggerInstance;
            var cat = MelonPreferences.CreateCategory("ADVRArchipelago");
            _enabledPref = cat.CreateEntry("Enabled", true, description: "Archipelago mode. false = vanilla game (also: py tools/game_mode.py vanilla).");
            _serverPref = cat.CreateEntry("Server", "", description: "Last server used in the game's Archipelago menu (prefilled there), e.g. archipelago.gg:38281. \"offline\" = offline test mode (file inbox).");
            _slotPref = cat.CreateEntry("Slot", "", description: "Last slot name used (the name in your YAML).");
            _passwordPref = cat.CreateEntry("Password", "", description: "Last room password used, if the room has one.");
            Messages.Init(cat);
            Log.Msg($"[AP] ADVR Archipelago {Version} loaded, enabled={Enabled}, last used: server \"{ServerPref}\", slot \"{SlotNamePref}\"");
            Log.Msg($"[AP] {GameData.Locations.Count} locations, {GameData.Items.Count} item kinds");

            SaveGuard.Init(HarmonyInstance); // backups before deletes, whatever the mode
            if (!Enabled) return;
            Probe.Init(cat, HarmonyInstance);
            Scout.Init(cat, HarmonyInstance);
            ItemLocks.Init(HarmonyInstance);
            Checks.Init(HarmonyInstance);
            Grants.Init(HarmonyInstance);
            Anvil.Init(HarmonyInstance);
            SlotGate.Init(HarmonyInstance);
            Insight.Init(HarmonyInstance);
            Scouts.Init();
            SoulDelves.Init(HarmonyInstance);

            APConnection.OnConnected += OnConnected;
            APConnection.OnItems += OnServerItems;
            APConnection.OnCheckedByServer += OnServerChecked;
            APConnection.OnPrint += text => { Log.Msg("[AP] server: " + text); };
            APConnection.OnShow += text => Messages.Show(text);
            APConnection.OnDeathLink += Grants.OnDeathLink;
            APConnection.OnLost += OnConnectionLost;
            // No connection yet: the player connects from the main menu when starting a save (SlotGate).
        }

        /// <summary>Connects with what the player entered (or stops, for offline test mode) and keeps it as the
        /// last used settings.</summary>
        public static void Connect(string server, string slotName, string password)
        {
            server = (server ?? "").Trim();
            slotName = (slotName ?? "").Trim();
            OfflineMode = server.Equals(Session.OfflineBinding, StringComparison.OrdinalIgnoreCase);
            try
            {
                _serverPref.Value = server;
                _slotPref.Value = slotName;
                _passwordPref.Value = password ?? "";
                MelonPreferences.Save();
            }
            catch (Exception e) { Log.Warning("[AP] can't save the connection settings: " + e.Message); }
            if (OfflineMode)
            {
                APConnection.Stop();
                Log.Msg("[AP] offline test mode");
                return;
            }
            Log.Msg($"[AP] connecting to {server} as \"{slotName}\"");
            _reconnecting = false;
            APConnection.Start(server, slotName, password);
        }

        /// <summary>Without the menu (it failed to build): the last used settings, as before 0.6.</summary>
        public static void ConnectWithLastUsed()
        {
            if (ServerPref.Length == 0) { OfflineMode = true; APConnection.Stop(); return; }
            Connect(ServerPref, SlotNamePref, PasswordPref);
        }

        /// <summary>The player chose for the loaded slot on the main menu: decide again.</summary>
        public static void SaveChosen() => _instance?.OnSaveReady("slot chosen");

        public override void OnUpdate()
        {
            if (!Enabled) return;
            Insight.FrameReset();
            Messages.Tick();
            APConnection.Pump();
            ApMenu.Tick();
            if (Time.unscaledTime < _nextSlowTick) return;
            _nextSlowTick = Time.unscaledTime + 0.5f;

            try
            {
                Subscribe();
                if (Active && Session.Offline)
                    foreach (var id in Session.PollInbox()) AnnounceItem(id, -1);

                var floor = Checks.PlayerFloor();
                if (floor != _lastFloor)
                {
                    _lastFloor = floor;
                    OnFloorChanged(floor);
                }

                if (_scanPending && Active)
                {
                    _scanPending = false;
                    Checks.Scan();
                }
                if (Time.unscaledTime >= _nextPoll)
                {
                    _nextPoll = Time.unscaledTime + 3f;
                    Checks.Poll();
                }

                SoulDelves.Tick();
                Gates.Tick();
                Scout.Tick();
                ItemLocks.Tick();
                Grants.Tick(floor);
                Insight.Tick(floor);
            }
            catch (Exception e)
            {
                Log.Error("[AP] update failed: " + e);
            }
        }

        public override void OnLateUpdate()
        {
            if (!Enabled) return;
            Messages.LateTick();
            Logos.LateTick();
        }

        public override void OnApplicationQuit()
        {
            Grants.Quitting = true; // a death while the game shuts down is never sent (user, 2026-12-27)
            Scout.WriteCounts("game closing");
            Session.Save();
            APConnection.Stop();
        }

        // ---------- game events ----------

        /// <summary>Listens to the game's own events once its GameHandler exists (again after a reload).</summary>
        void Subscribe()
        {
            var gh = GameHandler.INSTANCE;
            if (gh == null || gh.Pointer == _subscribedTo) return;
            _subscribedTo = gh.Pointer;
            void Sub(EventManager em, Action a, string name)
            {
                try { em.AddListener(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(a), int.MaxValue); }
                catch (Exception e) { Log.Warning($"[AP] can't listen to {name}: {e.Message}"); }
            }
            void Sub1<T>(EventManager<T> em, Action<T> a, string name)
            {
                try { em.AddListener(DelegateSupport.ConvertDelegate<Il2CppSystem.Action<T>>(a), int.MaxValue); }
                catch (Exception e) { Log.Warning($"[AP] can't listen to {name}: {e.Message}"); }
            }
            Sub(gh.SpawnInHomeBaseEvent, () => Safe(() => OnSaveReady("home base")), "SpawnInHomeBase");
            Sub(gh.SaveLoadedEvent, () => Safe(() => OnSaveReady("save loaded")), "SaveLoaded");
            Sub1<bool>(gh.RunStartEvent, b => Safe(() => Grants.OnRunStart(b)), "RunStart");
            Sub1<PlayerLiving>(gh.PlayerDeathEvent, p => Safe(() => Grants.OnPlayerDeath(p)), "PlayerDeath");
            Sub1<ItemUpgrade>(gh.PickupTakenEvent, u => Safe(() =>
            {
                if (Active && u?.rolledItem != null && !ItemLocks.IsGhost(u)) Checks.Send("relic", u.rolledItem.id);
            }), "PickupTaken");
            Log.Msg("[AP] listening to game events");
        }

        static void Safe(Action a)
        {
            try { a(); } catch (Exception e) { Log.Error("[AP] event handler: " + e); }
        }

        /// <summary>A save is loaded (the player spawned in the home base): decide if AP may act on it.</summary>
        void OnSaveReady(string why)
        {
            _saveReady = true;
            var wasActive = Active;
            var binding = Session.Binding;
            SaveGuard.Evaluate(why);
            if (Active && (!wasActive || binding != Session.Binding)) OnSessionOpened();
            if (why == "home base" || (why == "slot chosen" && Active)) ShowStatus();
        }

        /// <summary>A save just became active: catch up with the server and the save itself.</summary>
        void OnSessionOpened()
        {
            if (!Session.Offline && APConnection.Binding == Session.Binding)
            {
                Session.KeepSlotData(APConnection.SlotData);
                ApplyServerItems();
                Session.MergeServerChecked(_serverChecked);
                APConnection.SendChecks(Session.CheckedIds.ToList());
                if (Session.GoalSent) APConnection.SendGoal();
            }
            _scanPending = true;
        }

        void OnFloorChanged(DUNGEON_FLOOR floor)
        {
            Log.Msg($"[AP] current floor -> {floor}");
            if (!Active) return;
            Checks.OnPlayerFloorChanged(floor);
            if (Floors.Get(floor) is FloorInfo info)
                Messages.Show(info.Kind == FloorKind.Connector ? $"{info.Label} (connector)" : info.Label);
        }

        void ShowStatus()
        {
            if (!Active)
            {
                var why = SaveGuard.Explain();
                if (why != null) Messages.Show(why);
                return;
            }
            var net = Session.Offline ? "offline test mode"
                : APConnection.State == APConnection.Status.Connected ? "connected"
                : APConnection.State == APConnection.Status.Refused ? "connection refused (check settings)" : "connecting...";
            Messages.Show($"Archipelago: {net}. Floors {Session.UnlockCount}/{Floors.All.Count - 1}, checks {Session.CheckedCount}/{APConnection.CheckTotal}");
        }

        // ---------- connection events ----------

        static bool _reconnecting;

        /// <summary>The connection dropped while playing. Nothing stops: checks stay in the seed's record and
        /// all go out on reconnect, received items are caught up then (APConnection retries 5 s, 10 s, then
        /// every 20 s).</summary>
        static void OnConnectionLost()
        {
            _reconnecting = true;
            if (Active && !OfflineMode)
                Messages.Show("Archipelago: connection lost. Reconnecting... Your checks are kept and sent once it's back.");
        }

        void OnConnected()
        {
            _serverItems.Clear(); // the server re-sends the full list right after Connected
            var sd = APConnection.SlotData;
            if (sd.ValueKind == JsonValueKind.Object && sd.TryGetProperty("world_version", out var wv)
                && wv.GetString() != WorldVersion && Array.IndexOf(OlderWorldVersions, wv.GetString()) < 0)
            {
                Log.Warning($"[AP] the seed was made with apworld {wv.GetString()}, this plugin expects {WorldVersion}");
                Messages.Show($"Warning: seed made with apworld {wv.GetString()}, plugin expects {WorldVersion}.");
            }
            APConnection.SetTags(Grants.DeathLinkOn ? new List<string> { "DeathLink" } : new List<string>());
            if (_saveReady)
            {
                var wasActive = Active;
                SaveGuard.Evaluate("connected");
                if (Active) OnSessionOpened();
                else if (wasActive) Log.Msg("[AP] connected to another seed than this save's; AP is off for it");
            }
            Messages.Show(_reconnecting ? "Reconnected to Archipelago: checks sent, items caught up." : "Connected to Archipelago.");
            _reconnecting = false;
        }

        void OnServerItems(int index, List<APConnection.NetworkItem> items)
        {
            if (index == 0) _serverItems.Clear();
            if (index > _serverItems.Count)
            {
                APConnection.Send(new() { ["cmd"] = "Sync" });
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (index + i < _serverItems.Count) _serverItems[index + i] = items[i];
                else _serverItems.Add(items[i]);
            }
            if (Active && !Session.Offline && APConnection.Binding == Session.Binding) ApplyServerItems();
        }

        /// <summary>Gives the session every server item it hasn't seen yet.</summary>
        static void ApplyServerItems()
        {
            var ids = _serverItems.Select(i => i.Item).ToList();
            var fresh = Session.OnReceivedItems(0, ids);
            if (fresh == null) return;
            int start = ids.Count - fresh.Count;
            for (int i = 0; i < fresh.Count; i++) AnnounceItem(fresh[i], _serverItems[start + i].Player);
        }

        static void AnnounceItem(long id, int fromSlot)
        {
            var item = GameData.ItemById(id);
            var name = item?.Name ?? $"item {id}";
            Log.Msg($"[AP] RECEIVED \"{name}\"{(fromSlot >= 0 ? $" from slot {fromSlot}" : "")}");
            Session.Journal($"ITEM {id} {name}");
            if (GameData.IsOneShot(item)) return; // shown when applied inside a run
            bool fromOther = fromSlot > 0 && fromSlot != APConnection.Slot;
            int insight = Insight.ValueOf(item);
            var text = insight > 0 ? $"Received {name} (+{insight} insight)" : $"Received {name}";
            Messages.Show(fromOther ? $"{text} from {APConnection.PlayerName(fromSlot)}" : text);
        }

        void OnServerChecked(List<long> ids)
        {
            foreach (var id in ids) _serverChecked.Add(id);
            if (Active && !Session.Offline && APConnection.Binding == Session.Binding) Session.MergeServerChecked(ids);
        }
    }
}
