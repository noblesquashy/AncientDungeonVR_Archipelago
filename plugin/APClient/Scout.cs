using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;

namespace ADVRArchipelago
{
    /// <summary>
    /// Scout recorder (test build): logs everything the game unlocks, finds or records during play,
    /// to find candidate AP locations and items on a fresh save (user request, 2026-12-25).
    /// Output: &lt;game&gt;\UserData\ADVRArchipelago\scout\scout_&lt;time&gt;.log, one line per event:
    ///   HH:mm:ss [where] CATEGORY detail
    /// Sources: the GameHandler event managers (the same events Lua mods get) plus Harmony hooks on
    /// the bestiary, quests, lore pages, POIs, special events, crystals, memories, arena and NPCs.
    /// Repeats are throttled (first few logged, the rest counted; counts are written at each return
    /// to the home base and at exit). Turn off with Scout = false in MelonPreferences.cfg.
    /// Nothing here changes the game: listeners run last and return nothing.
    /// </summary>
    public static class Scout
    {
        static MelonPreferences_Entry<bool> _pref;
        public static bool On => APClientMod.Enabled && (_pref?.Value ?? false);

        static StreamWriter _out;
        static readonly Dictionary<string, int> _counts = new();
        static IntPtr _subscribedTo = IntPtr.Zero;

        static bool _partTableLogged;

        /// <summary>Logs the game's weapon part table once, Scout on or off: the floors each weapon's parts may spawn
        /// on (SpecialEventGraph._weaponPartsSpawnData). Seen so far: crossbow OG/SC/FL, tome ID/NS/FL/WR, flail LD;
        /// the metadata suggests more floors, so this settles the logic's part rules (rules.py part_access).</summary>
        public static void LogWeaponPartTable()
        {
            if (_partTableLogged) return;
            try
            {
                var table = SpecialEventGraph._weaponPartsSpawnData;
                if (table == null) return; // not built yet: try again at the next poll
                _partTableLogged = true;
                foreach (var kv in table)
                {
                    var floors = new List<string>();
                    var allowed = kv.Value?.AllowedFloors;
                    if (allowed != null)
                        foreach (var f in allowed) floors.Add(f.ToString());
                    APClientMod.Log.Msg($"[AP] weapon parts {kv.Key} ({kv.Value?.ObjectMapperEntry}): {string.Join(", ", floors)}");
                }
            }
            catch (Exception e)
            {
                _partTableLogged = true;
                APClientMod.Log.Warning("[AP] weapon part table: " + e.Message);
            }
        }

        /// <summary>Creates the Scout setting; if on, opens a new log and installs the hooks.</summary>
        public static void Init(MelonPreferences_Category cat, HarmonyLib.Harmony harmony)
        {
            _pref = cat.CreateEntry("Scout", true, description: "Test build: record unlocks, discoveries and events to UserData\\ADVRArchipelago\\scout.");
            if (!On) return;
            var dir = Path.Combine(Session.Dir, "scout");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"scout_{DateTime.Now:yyyyMMdd_HHmmss}.log");
            _out = new StreamWriter(path, append: true) { AutoFlush = true };
            _out.WriteLine($"# ADVR scout log, plugin {APClientMod.Version}, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            APClientMod.Log.Msg($"[AP] scout log: {path}");
            InstallHooks(harmony);
        }

        // ---------- output ----------

        /// <summary>The player's floor, plus the game mode when it isn't a regular run.</summary>
        static string Where()
        {
            try
            {
                var floor = Checks.PlayerFloor();
                var mode = GameHandler.GetCurrentGameMode();
                return mode == GameMode.RegularDungeon || mode == GameMode.Unknown ? floor.ToString() : $"{floor}/{mode}";
            }
            catch { return "?"; }
        }

        /// <summary>Logs a line; with a key, only the first `limit` lines per key, the rest are counted.</summary>
        public static void Log(string category, string detail, string key = null, int limit = int.MaxValue)
        {
            if (_out == null) return;
            var k = category + "|" + (key ?? detail);
            _counts.TryGetValue(k, out var n);
            _counts[k] = ++n;
            if (n > limit) return;
            try { _out.WriteLine($"{DateTime.Now:HH:mm:ss} [{Where()}] {category} {detail}{(n == limit && limit < int.MaxValue ? "  (further repeats only counted)" : "")}"); }
            catch { }
        }

        /// <summary>Writes how often each throttled event happened.</summary>
        public static void WriteCounts(string why)
        {
            if (_out == null) return;
            try
            {
                _out.WriteLine($"# counts so far ({why}):");
                foreach (var kv in _counts.Where(kv => kv.Value > 1).OrderBy(kv => kv.Key))
                    _out.WriteLine($"#   {kv.Value,6}  {kv.Key}");
            }
            catch { }
        }

        /// <summary>Reads a game value for the log; "?" if reading it throws.</summary>
        static string S(Func<object> f)
        {
            try { return f()?.ToString() ?? "null"; } catch { return "?"; }
        }

        // ---------- GameHandler events (subscribed once per GameHandler instance) ----------

        /// <summary>Subscribes to the events of each new GameHandler.</summary>
        public static void Tick()
        {
            if (!On) return;
            var gh = GameHandler.INSTANCE;
            if (gh == null || gh.Pointer == _subscribedTo) return;
            _subscribedTo = gh.Pointer;
            Subscribe(gh);
        }

        const int Last = -100000; // run after every other listener

        /// <summary>Adds a listener that runs after every other one.</summary>
        static void Sub(string name, EventManager em, Action a)
        {
            try { em.AddListener(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(a), Last); }
            catch (Exception e) { APClientMod.Log.Warning($"[AP] scout: can't listen to {name}: {e.Message}"); }
        }

        static void Sub<T>(string name, EventManager<T> em, Action<T> a)
        {
            try { em.AddListener(DelegateSupport.ConvertDelegate<Il2CppSystem.Action<T>>(a), Last); }
            catch (Exception e) { APClientMod.Log.Warning($"[AP] scout: can't listen to {name}: {e.Message}"); }
        }

        /// <summary>One listener per event worth recording.</summary>
        static void Subscribe(GameHandler gh)
        {
            Log("SESSION", $"listening to GameHandler {gh.Pointer}");
            Sub("RunStart", gh.RunStartEvent, (bool b) => Log("RUN_START", $"arg={b} mode={S(() => GameHandler.GetCurrentGameMode())}"));
            Sub("RunComplete", gh.RunCompleteEvent, () => Log("RUN_COMPLETE", ""));
            Sub("PreRunWon", gh.PreRunWonEvent, () => Log("RUN_WON", ""));
            Sub("PartyDeath", gh.PartyDeathEvent, () => Log("PARTY_DEATH", ""));
            Sub("PlayerDeath", gh.PlayerDeathEvent, (PlayerLiving p) => Log("PLAYER_DEATH", ""));
            Sub("NewGamePlus", gh.PlayerEnteredNewGamePlusEvent, (int lvl) => Log("NEW_GAME_PLUS", $"level={lvl}"));
            Sub("ArenaWaveCleared", gh.ArenaWaveClearedEvent, () => Log("ARENA_WAVE_CLEARED", S(() => ArenaManager.INSTANCE?._networkedCurrentWave)));
            Sub("SpawnInHomeBase", gh.SpawnInHomeBaseEvent, () => { Log("HOME_BASE", ""); WriteCounts("home base"); });
            Sub("SaveLoaded", gh.SaveLoadedEvent, () => Log("SAVE_LOADED", ""));
            Sub("PostRunSave", gh.PostRunSaveEvent, (bool b) => Log("RUN_SAVED", $"arg={b}", "save", 5));
            Sub("HomeBaseStoriesRefreshed", gh.HomeBaseStoriesRefreshedEvent, () => Log("NPC_STORIES_REFRESHED", "", "x", 10));
            Sub("DungeonGenerated", gh.DungeonGeneratedEvent, (WorldGeneratorEvolved g) => LogFloor(g));
            Sub("RoomEntered", gh.RoomEnteredEvent, (RoomCreator.RoomFile r) =>
            {
                if (r == null) return;
                var type = S(() => r.type);
                var boring = type == "enemy" || type == "corridor" || type == "start";
                Log("ROOM", $"type={type} name=\"{S(() => r.name)}\" id={S(() => r.id)} variant={S(() => r.variant)} theme={S(() => r.theme)}{(string.IsNullOrEmpty(r.unlockReq) ? "" : " unlockReq=" + r.unlockReq)}",
                    key: $"{type}|{S(() => r.id)}", limit: boring ? 1 : 3);
            });
            Sub("ObjectCollected", gh.ObjectCollectedEvent, (string s) => Log("COLLECT", s, s, 3));
            Sub("PlayerInteract", gh.PlayerInteractEvent, (InteractObjectParams p) =>
            {
                var it = p?.Interactable;
                var what = it == null ? "?" : $"{S(() => it.GetIl2CppType().Name)} \"{S(() => it.gameObject.name)}\"";
                Log("INTERACT", what, what, 2);
            });
            Sub("ButtonPressed", gh.ButtonPressedEvent, (ButtonPressParams p) => Log("BUTTON", $"{S(() => p.Button)} pressed={S(() => p.Pressed)}", S(() => p.Button), 2));
            Sub("BoughtProgress", gh.BoughtProgressEvent, (ProgressBoughtParams p) =>
                Log("PROGRESS_BOUGHT", $"npc={S(() => p.NpcId)} id={S(() => p.Progress.id)} price={S(() => p.Progress.price)} {S(() => p.Progress.currency)}"));
            Sub("ItemBought", gh.PlayerItemBoughtEvent, (ItemBoughtParams p) => Log("SHOP_BUY", $"\"{S(() => p.Item.gameObject.name)}\" nth={S(() => p.AmountBoughtInRoom)}"));
            Sub("SlotMachineUsed", gh.SlotMachineUsedEvent, (ShopGimmickUsedParams p) =>
                Log("GAMBLE", $"type={S(() => p.ShopGimmick.gimmickType)} won={S(() => p.WonAnything)} coins={S(() => p.CoinsWon)}", S(() => p.ShopGimmick.gimmickType), 5));
            Sub("FoodEaten", gh.PlayerFoodEatenEvent, (ItemFood f) => Log("FOOD", $"type={S(() => f.type)} heal={S(() => f.healAmount)}", S(() => f.type), 3));
            Sub("PickupTaken", gh.PickupTakenEvent, (ItemUpgrade u) => Log("RELIC_TAKEN", S(() => u.rolledItem.id)));
            Sub("PostMarkTriggered", gh.PostMarkTriggeredEvent, (ItemInterpreter.PickupDiskRepresentation p) => Log("MARK_USED", S(() => p.id), S(() => p.id), 3));
            Sub("PotionEffectStarted", gh.PotionEffectStartedEvent, (PotionAppliedParams p) => Log("ORB_EFFECT", S(() => p.Potion.id), S(() => p.Potion.id), 3));
            Sub("RoomObjectBroken", gh.RoomObjectBrokenEvent, (RoomObjectBrokenParams p) => Log("BROKEN", S(() => p.Name), S(() => p.Name), 1));
            Sub("PlayerValueChanged", gh.PlayerValueChangedEvent, (string s) => Log("PLAYER_VALUE", s, s, 2));
            Sub("PostScryingGlassDonation", gh.PostScryingGlassDonationEvent, (PropDonationScryingGlass g) => Log("DONATION", "scrying glass", "x", 5));
            Sub("WishingWellSpawned", gh.WishingWellSpawnedEvent, (PropWishingWell w) => Log("WISHING_WELL", "spawned"));
            Sub("WishGranted", gh.WishGrantedEvent, (PropWishingWell w) => Log("WISHING_WELL", "wish granted"));
            Sub("PostPlayerTeleport", gh.PostPlayerTeleportEvent, (PlayerTeleportParams p) => Log("TELEPORT", $"to {S(() => p.TeleportLocation)}", "x", 5));
        }

        /// <summary>Summary of a generated floor: room types, special rooms, POIs.</summary>
        static void LogFloor(WorldGeneratorEvolved g)
        {
            if (g == null) return;
            try
            {
                var types = new Dictionary<string, int>();
                var special = new List<string>();
                var rooms = g.roomFiles;
                if (rooms != null)
                {
                    for (int i = 0; i < rooms.Count; i++)
                    {
                        var r = rooms[i];
                        if (r == null) continue;
                        var t = r.type ?? "";
                        types.TryGetValue(t, out var n);
                        types[t] = n + 1;
                        if (t is "secret" or "lore" or "sealed" or "locked_loot" or "challenge_chest" or "sacrifice" or "shop" or "boss" or "connector_entrance" || t.Contains("poi"))
                            special.Add($"{t}:{r.id}");
                    }
                }
                var pois = new List<string>();
                try
                {
                    var list = g.typesOfPOIsToSpawn;
                    if (list != null) for (int i = 0; i < list.Count; i++) pois.Add(S(() => list[i]));
                }
                catch { }
                Log("FLOOR_GENERATED", $"{g.worldGeneratorFloor} connector={S(() => g.IsConnectorFloor)} rooms={rooms?.Count} " +
                    $"types=[{string.Join(", ", types.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"))}] " +
                    $"special=[{string.Join(", ", special)}] poisToSpawn=[{string.Join(", ", pois)}] configuredPOI={S(() => g._configuredPOI?.id)}");
            }
            catch (Exception e) { Log("FLOOR_GENERATED", $"{S(() => g.worldGeneratorFloor)} (summary failed: {e.Message})"); }
        }

        // ---------- Harmony hooks (installed one by one; a missing method only skips that hook) ----------

        /// <summary>Hooks on the systems that have no event: bestiary, quests, lore, POIs, crystals, memories, arena, NPCs.</summary>
        static void InstallHooks(HarmonyLib.Harmony h)
        {
            Hook(h, typeof(Bestiary), "RecordKill", nameof(RecordKillPre), nameof(RecordKillPost));
            Hook(h, typeof(Bestiary), "HasUnlockedArena", null, nameof(HasUnlockedArenaPost));
            Hook(h, typeof(AchievementInterpreter.AchievementDiskRepresentation), "Unlock", nameof(QuestUnlockPre), nameof(QuestUnlockPost));
            Hook(h, typeof(JournalInterpreter.JournalPage), "CollectPage", null, nameof(CollectPagePost));
            Hook(h, typeof(POIInterpreter.POIDiskRepresentation), "SetFound", nameof(PoiFoundPre), nameof(PoiFoundPost));
            Hook(h, typeof(POIInterpreter), "RegisterEventsOfPlacedPOIs", null, nameof(PoiPlacedPost));
            Hook(h, typeof(SpecialEventGraph), "CollectedSpecialEvent", null, nameof(SpecialEventPost));
            Hook(h, typeof(SpecialEventGraph), "CollectCrystal", null, nameof(CrystalPost));
            Hook(h, typeof(SpecialEventGraph), "GetPotentialWeaponUnlock", null, nameof(WeaponUnlockPost));
            Hook(h, typeof(SpecialEventGraph), "GetPotentialSpecialEvent", null, nameof(PotentialSpecialEventPost));
            Hook(h, typeof(ChallengeInterpreter), "RegisterSelectedChallenge", null, nameof(MemoryStartPost));
            Hook(h, typeof(ChallengeInterpreter.ChallengeDiskRepresentation), "CompleteChallenge", null, nameof(MemoryCompletePost));
            Hook(h, typeof(ChallengeChest), "RpcChallengeChestCompleted", null, nameof(ChallengeChestPost));
            Hook(h, typeof(ArenaManager), "RpcWaveCleared", null, nameof(ArenaWavePost));
            Hook(h, typeof(ArenaManager), "PlayerLivingOnRunEnded", null, nameof(ArenaEndPost));
            Hook(h, typeof(HomeBaseStoryHandler), "AddNewNpc", null, nameof(NewNpcPost));
            Hook(h, typeof(HomeBaseStoryHandler), "StoryEventEnded", null, nameof(StoryEndedPost));
            Hook(h, typeof(ShopGimmick), "GiveReward", null, nameof(GimmickRewardPost));
        }

        /// <summary>Patches one method; a missing one only skips that hook.</summary>
        static void Hook(HarmonyLib.Harmony h, Type type, string method, string prefix, string postfix)
        {
            try
            {
                var target = AccessTools.GetDeclaredMethods(type).FirstOrDefault(m => m.Name == method);
                if (target == null) { APClientMod.Log.Warning($"[AP] scout: {type.Name}.{method} not found"); return; }
                HarmonyMethod Get(string n) => n == null ? null : new HarmonyMethod(typeof(Scout).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
                h.Patch(target, Get(prefix), Get(postfix));
            }
            catch (Exception e) { APClientMod.Log.Warning($"[AP] scout: hook {type.Name}.{method} failed: {e.Message}"); }
        }

        /// <summary>Kill count before the kill: 0 means a new bestiary entry.</summary>
        static void RecordKillPre(string enemyId, out int __state)
        {
            __state = -1;
            try { __state = Bestiary.GetKillCount(enemyId); } catch { }
        }

        static void RecordKillPost(string enemyId, int __state)
        {
            if (!On) return;
            if (__state == 0) Log("BESTIARY_NEW", enemyId);
            else Log("KILL", enemyId, enemyId, 0);
        }

        static bool? _arenaUnlocked;
        static void HasUnlockedArenaPost(bool __result)
        {
            if (!On || _arenaUnlocked == __result) return;
            _arenaUnlocked = __result;
            Log("ARENA_UNLOCKED", __result.ToString());
        }

        /// <summary>Was the quest already done? (Unlock can fire twice for one quest.)</summary>
        static void QuestUnlockPre(AchievementInterpreter.AchievementDiskRepresentation __instance, out bool __state)
        {
            __state = false;
            try { __state = __instance.Unlocked; } catch { }
        }

        static void QuestUnlockPost(AchievementInterpreter.AchievementDiskRepresentation __instance, bool __state)
        {
            if (!On) return;
            Log(__state ? "QUEST_UNLOCK_AGAIN" : "QUEST_DONE",
                $"{S(() => __instance.id)} reward={S(() => __instance.unlocksItem)} category={S(() => __instance.category)} main={S(() => __instance.isMainQuest)}",
                S(() => __instance.id), __state ? 1 : int.MaxValue);
        }

        static void CollectPagePost(JournalInterpreter.JournalPage __instance, DUNGEON_FLOOR foundFloor)
        {
            if (!On) return;
            Log("LORE_PAGE", $"{S(() => __instance.belongsTo)} #{S(() => __instance.journalId)} \"{S(() => __instance.journalTitle)}\" file={S(() => __instance.fileID)} found_on={foundFloor}");
        }

        /// <summary>Was the POI already found before?</summary>
        static void PoiFoundPre(POIInterpreter.POIDiskRepresentation __instance, out bool __state)
        {
            __state = false;
            try { __state = __instance.HasFound; } catch { }
        }

        static void PoiFoundPost(POIInterpreter.POIDiskRepresentation __instance, bool __state)
        {
            if (!On) return;
            Log(__state ? "POI_VISIT" : "POI_FOUND_FIRST", $"{S(() => __instance.id)} floor={S(() => __instance.correspondingFloor)} insight={S(() => __instance.insightOnFind)}");
        }

        static void PoiPlacedPost(WorldGeneratorEvolved generator)
        {
            if (!On) return;
            Log("POI_PLACED", $"on {S(() => generator.worldGeneratorFloor)} configured={S(() => generator._configuredPOI?.id)} didNotFit={S(() => generator._poiDidNotFit)}");
        }

        static void SpecialEventPost(SpecialEventGraph __instance, int id, DUNGEON_FLOOR foundFloor)
        {
            if (!On) return;
            string type = "?", req = "", floor = "";
            try
            {
                if (__instance.TryGetEntryById(id, out var e) && e != null)
                {
                    type = e.type.ToString();
                    req = e.customRequirement ?? "";
                    floor = e.floorToSpawn.ToString();
                }
            }
            catch { }
            Log("SPECIAL_EVENT", $"id={id} type={type} found_on={foundFloor} spawn_floor={floor}{(req != "" ? " req=" + req : "")}");
        }

        static void CrystalPost(AugmentCrystalId id, bool duplicateAllowed)
        {
            if (!On) return;
            Log("AUGMENT_CRYSTAL", $"{id} duplicateAllowed={duplicateAllowed}");
        }

        static void WeaponUnlockPost(string __result, DUNGEON_FLOOR floor)
        {
            if (!On || string.IsNullOrEmpty(__result)) return;
            Log("WEAPON_UNLOCK_OFFERED", $"{__result} on {floor}", __result + floor, 2);
        }

        static void PotentialSpecialEventPost(SpecialEventGraph.SpecialEventEntry __result, DUNGEON_FLOOR currentFloor)
        {
            if (!On || __result == null) return;
            Log("SPECIAL_EVENT_ROLLED", $"id={S(() => __result.id)} type={S(() => __result.type)} on {currentFloor}", S(() => __result.id), 2);
        }

        static void MemoryStartPost(ChallengeInterpreter.ChallengeDiskRepresentation challenge)
        {
            if (!On) return;
            Log("MEMORY_START", S(() => challenge.id));
        }

        static void MemoryCompletePost(ChallengeInterpreter.ChallengeDiskRepresentation __instance)
        {
            if (!On) return;
            Log("MEMORY_COMPLETE", $"{S(() => __instance.id)} insight={S(() => __instance.insightReward)} crystal={S(() => __instance.crystalAward)}");
        }

        static void ChallengeChestPost() { if (On) Log("CHALLENGE_CHEST_DONE", ""); }

        static void ArenaWavePost(ArenaManager __instance)
        {
            if (!On) return;
            Log("ARENA_WAVE", $"wave={S(() => __instance._networkedCurrentWave)}/{S(() => __instance._networkedWaveCount)} encounter={S(() => __instance._Encounter)}");
        }

        static void ArenaEndPost() { if (On) Log("ARENA_RUN_ENDED", ""); }

        static void NewNpcPost(string id) { if (On) Log("NPC_NEW", id); }

        static void StoryEndedPost(string npcId) { if (On) Log("NPC_STORY_ENDED", npcId); }

        static void GimmickRewardPost(ShopGimmick __instance)
        {
            if (!On) return;
            Log("SHOP_GIMMICK_REWARD", $"type={S(() => __instance.gimmickType)} reward={S(() => __instance.rewardAmount)} price={S(() => __instance.price)}", S(() => __instance.gimmickType), 5);
        }
    }
}
