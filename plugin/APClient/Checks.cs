using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Location checks. Every check is (category, key) from the apworld's table, key = the game's own id.
    ///   floor / boss       RunRouteSession.RecordFloorEntered, connector position, BossRoom.BossDeathEvent
    ///   goal               BossBeastStage3 death (not a location: a goal StatusUpdate)
    ///   relic              ItemUpgrade.PickUpUpgrade (owned relics); AP-logo relics in ItemLocks
    ///   quest              AchievementDiskRepresentation.Unlock (first time only)
    ///   bestiary           Bestiary.RecordKill with a kill count of 0 before
    ///   poi                POIDiskRepresentation.SetFound (first time only)
    ///   talk               HomeBaseStoryHandler.StoryEventEnded ("npc:event"). Hunter talks are out for now:
    ///                      HunterTrail.Visits rose without a talk (live test 2026-12-26)
    ///   crystal            SpecialEventGraph.CollectCrystal (AugmentCrystalId name)
    ///   weapon_part        WeaponUnlockItem.OnPickedUp (the save's pickup count says which part)
    ///   augment_slot       scan: WeaponComboDiskRepresentation.augmentSlots[i].IsSlotBought
    ///   augment            ProgressDiskRepresentation.OnBuy ("npcId:id")
    /// Scan() re-finds everything the save already shows as done (quests, bestiary, POIs, crystals,
    /// parts, slots, augments, Hunter visits), so a check missed by a hook, a crash or a closed game is
    /// still sent. It only runs on a save bound to the seed. Nothing counts in arena mode or a Soul Delve.
    /// </summary>
    public static class Checks
    {
        // ---------- sending ----------

        static readonly HashSet<long> _notInSeed = new(); // logged once each

        public static void Send(string category, string key)
        {
            var loc = GameData.Location(category, key);
            if (loc == null)
            {
                APClientMod.Log.Msg($"[AP] not a check: {category} \"{key}\"");
                return;
            }
            Send(loc);
        }

        /// <summary>Sends a location check once, with a message.</summary>
        public static void Send(LocationEntry loc)
        {
            if (!APClientMod.Active || loc == null) return;
            // Arena (Horde) mode walks through the floors too (currentFloor follows the waves), so nothing
            // counts there or in a Soul Delve: both are out of the first pass (user, 2026-12-26).
            if (InSideMode()) { APClientMod.Log.Msg($"[AP] check \"{loc.Name}\" ignored: arena or Soul Delve"); return; }
            // The seed's options leave some locations out (Difficult Quests off, ...): those aren't checks. Friends
            // test 2027-01-01: "Quest: A Contract Breached" counted as 27/411 and was sent for nothing. Until the
            // server has listed the seed's locations (offline since the game started) everything is kept.
            if (APConnection.SlotLocations.Count > 0 && !APConnection.SlotLocations.Contains(loc.Id))
            {
                if (_notInSeed.Add(loc.Id)) APClientMod.Log.Msg($"[AP] \"{loc.Name}\" isn't in this seed: not a check");
                return;
            }
            if (!Session.Check(loc)) return;
            APClientMod.Log.Msg($"[AP] CHECK {loc.Id} \"{loc.Name}\" ({Session.CheckedInSeed}/{APConnection.CheckTotal})");
            // One message per check (user, 2026-12-28): connected, the server's answer says it, "ADVR1 sent X to
            // ADVR2 (check)" for someone else's item or "Found X (check)" for our own (APClientMod.AnnounceItem).
            // Offline (test mode or connection lost) nothing answers yet, so the check says it itself.
            if (Session.Offline || APConnection.State != APConnection.Status.Connected) Messages.Show($"Check: {loc.Name}");
            APConnection.SendChecks(new[] { loc.Id });
        }

        /// <summary>The Beast is dead: the goal (a status update, not a location).</summary>
        public static void Goal()
        {
            if (!APClientMod.Active || InSideMode()) return;
            if (!Session.GoalSent)
            {
                Session.GoalSent = true;
                Session.Journal("GOAL");
                Messages.Notice("GOAL COMPLETE! The Beast is slain.");
            }
            APConnection.SendGoal();
        }

        /// <summary>Arena (Horde) or a Soul Delve: not part of AP. No checks, locks, grants or DeathLink there
        /// (user, 2026-12-26: "Arena mode must never fire checks").</summary>
        public static bool InSideMode()
        {
            try
            {
                if (GameHandler.INSTANCE == null) return false;
                var mode = GameHandler.GetCurrentGameMode();
                return mode == GameMode.Arena || mode == GameMode.Challenge;
            }
            catch { return false; }
        }

        // ---------- where the player is ----------

        /// <summary>The game's current floor. Inside a connector this stays the floor the connector hangs off
        /// (the game never "enters" a connector): use PlayerFloor for connectors.</summary>
        public static DUNGEON_FLOOR CurrentFloor()
        {
            var game = GameHandler.INSTANCE;
            return game == null ? DUNGEON_FLOOR.NONE : game.currentFloor;
        }

        static DUNGEON_FLOOR FloorAt(Vector3 position)
        {
            try
            {
                var g = WorldGeneratorEvolved.GetGeneratorAtRealPosAndHeight(position) ?? WorldGeneratorEvolved.GetGeneratorAtRealPos(position);
                if (g != null && Floors.Get(g.worldGeneratorFloor)?.Kind == FloorKind.Connector) return g.worldGeneratorFloor;
            }
            catch { }
            return CurrentFloor();
        }

        /// <summary>Where the local player is, connector-aware.</summary>
        public static DUNGEON_FLOOR PlayerFloor()
        {
            var player = GameHandler.INSTANCE?.playerLiving;
            if (player == null) return CurrentFloor();
            return FloorAt(player.transform.position);
        }

        /// <summary>Connectors are never "entered" by the game (no RecordFloorEntered), so their Reach check
        /// fires when the player's position is first inside one.</summary>
        public static void OnPlayerFloorChanged(DUNGEON_FLOOR floor)
        {
            var info = Floors.Get(floor);
            if (info == null || info.Kind != FloorKind.Connector) return;
            APClientMod.Log.Msg($"[AP] floor entered: {floor} (connector, by position)");
            Gates.ReportBreachIfLocked(info);
            Send("floor", floor.ToString());
        }

        // ---------- hooks without a fixed signature (installed by hand, a missing one only skips it) ----------

        public static void Init(HarmonyLib.Harmony h)
        {
            int ok = 0;
            void Hook(Type type, string method, string prefix, string postfix)
            {
                HarmonyMethod Get(string n) => n == null ? null : new HarmonyMethod(typeof(Checks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
                foreach (var mi in AccessTools.GetDeclaredMethods(type))
                {
                    if (mi.Name != method) continue;
                    try { h.Patch(mi, Get(prefix), Get(postfix)); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] checks: can't hook {type.Name}.{method}: {e.Message}"); }
                }
            }
            Hook(typeof(AchievementInterpreter.AchievementDiskRepresentation), "Unlock", nameof(QuestPre), nameof(QuestPost));
            Hook(typeof(Bestiary), "RecordKill", nameof(KillPre), nameof(KillPost));
            Hook(typeof(POIInterpreter.POIDiskRepresentation), "SetFound", nameof(PoiPre), nameof(PoiPost));
            Hook(typeof(HomeBaseStoryHandler), "StoryEventEnded", nameof(TalkPre), nameof(TalkPost));
            Hook(typeof(SpecialEventGraph), "CollectCrystal", null, nameof(CrystalPost));
            Hook(typeof(WeaponUnlockItem), "OnPickedUp", null, nameof(PartPost));
            Hook(typeof(ProgressHandler.ProgressDiskRepresentation), "OnBuy", null, nameof(AugmentPost));
            APClientMod.Log.Msg($"[AP] check hooks installed on {ok} methods");
        }

        static void QuestPre(AchievementInterpreter.AchievementDiskRepresentation __instance, out bool __state)
        {
            __state = true;
            try { __state = __instance.Unlocked; } catch { }
        }

        static void QuestPost(AchievementInterpreter.AchievementDiskRepresentation __instance, bool __state)
        {
            if (__state || !APClientMod.Active) return; // Unlock can fire twice for one quest
            try
            {
                var id = __instance.id;
                APClientMod.Log.Msg($"[AP] quest done: {id}");
                Send("quest", id);
                // Repairing the anvil counts as the anvil talk (user, 2026-12-26: the quest itself is not a check).
                if (id == "the_blacksmiths_anvil") Send("talk", "blacksmith:anvilunlock");
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] quest hook: " + e); }
        }

        static void KillPre(string enemyId, out int __state)
        {
            __state = -1;
            try { __state = Bestiary.GetKillCount(enemyId); } catch { }
        }

        static void KillPost(string enemyId, int __state)
        {
            if (__state != 0 || !APClientMod.Active) return;
            try { Send("bestiary", enemyId); } catch (Exception e) { APClientMod.Log.Error("[AP] bestiary hook: " + e); }
        }

        static void PoiPre(POIInterpreter.POIDiskRepresentation __instance, out bool __state)
        {
            __state = true;
            try { __state = __instance.HasFound; } catch { }
        }

        static void PoiPost(POIInterpreter.POIDiskRepresentation __instance, bool __state)
        {
            if (__state || !APClientMod.Active) return;
            try { Send("poi", __instance.id); } catch (Exception e) { APClientMod.Log.Error("[AP] POI hook: " + e); }
        }

        /// <summary>The event that is ending is still the NPC's current one in the prefix.</summary>
        static void TalkPre(HomeBaseStoryHandler __instance, string npcId, out string __state)
        {
            __state = null;
            try { __state = __instance.GetStoryData(npcId)?.CurrentEvent; } catch { }
        }

        static void TalkPost(string npcId, string __state)
        {
            if (!APClientMod.Active || string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(__state)) return;
            try
            {
                var key = $"{npcId.ToLowerInvariant()}:{__state.ToLowerInvariant()}";
                APClientMod.Log.Msg($"[AP] NPC talk ended: {key}");
                Send("talk", key);
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] talk hook: " + e); }
        }

        static void CrystalPost(AugmentCrystalId id)
        {
            if (!APClientMod.Active) return;
            try { Send("crystal", id.ToString()); } catch (Exception e) { APClientMod.Log.Error("[AP] crystal hook: " + e); }
        }

        static void PartPost(WeaponUnlockItem __instance)
        {
            if (!APClientMod.Active) return;
            try
            {
                var countKey = __instance.PickupCountSaveKey; // story_crossbow_pickup_count, ...
                var combo = ComboForPartKey(countKey);
                int count = GameHandler.LoadInt(countKey, 0);
                APClientMod.Log.Msg($"[AP] weapon part picked up: {countKey} = {count} ({combo})");
                if (combo != null) for (int n = 1; n <= count; n++) Send("weapon_part", $"{combo}:{n}");
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] weapon part hook: " + e); }
        }

        static void AugmentPost(ProgressHandler.ProgressDiskRepresentation __instance)
        {
            if (!APClientMod.Active) return;
            try
            {
                var key = $"{__instance.npcId}:{__instance.id}";
                APClientMod.Log.Msg($"[AP] progress bought: {key}");
                if (__instance.npcId == "acolyte") Send("insight_upgrade", __instance.id); // the insight board
                else Send(GameData.AugmentLocation(__instance.npcId, __instance.id));
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] augment hook: " + e); }
        }

        /// <summary>A quest is done: completed, claimed or not. Unlocked alone isn't it: the repaired anvil's quest
        /// read Unlocked = false with status CompletedButNotClaimed (third live test 2026-12-27), so its 2 free
        /// crystals were never counted.</summary>
        public static bool QuestDone(string id)
        {
            try
            {
                var a = GameHandler.INSTANCE?.achievementInterpreter?.GetAchievementById(id);
                if (a == null) return false;
                return a.Unlocked || a.CompletionStatus >= AchievementInterpreter.AchievementDiskRepresentation.CompletionStatusEnum.CompletedButNotClaimed;
            }
            catch { return false; }
        }

        /// <summary>Save key of a weapon's part count -> weapon combo id.</summary>
        public static string ComboForPartKey(string key) => key switch
        {
            "story_crossbow_pickup_count" => "crossbowdagger",
            "story_tome_pickup_count" => "magicwand",
            "story_flail_pickup_count" => "flailbomb",
            _ => null,
        };

        static readonly (string combo, string key)[] PartKeys =
        {
            ("crossbowdagger", "story_crossbow_pickup_count"),
            ("magicwand", "story_tome_pickup_count"),
            ("flailbomb", "story_flail_pickup_count"),
        };

        // ---------- scan: what the save already shows as done ----------

        /// <summary>Cheap checks done every few seconds: bought augment slots.</summary>
        public static void Poll()
        {
            if (!APClientMod.Active) return;
            ScanSlots();
            Scout.LogWeaponPartTable();
        }

        static void ScanSlots()
        {
            var combos = GameHandler.INSTANCE?.weaponComboInterpreter?.weaponCombosOnDisk;
            if (combos == null) return;
            foreach (var combo in combos)
            {
                try
                {
                    if (combo?.augmentSlots == null) continue;
                    foreach (var slot in combo.augmentSlots)
                        if (slot != null && slot.IsSlotBought) Send("augment_slot", $"{combo.id}:{slot.index + 1}");
                }
                catch { }
            }
        }

        /// <summary>Full scan, after a save is bound or loaded. Sends whatever the save shows as done.</summary>
        public static void Scan()
        {
            if (!APClientMod.Active) return;
            var gh = GameHandler.INSTANCE;
            if (gh == null) return;
            int before = Session.CheckedCount;
            foreach (var loc in GameData.Locations)
            {
                if (Session.IsChecked(loc)) continue;
                try
                {
                    switch (loc.Category)
                    {
                        case "quest":
                            if (QuestDone(loc.Key)) Send(loc);
                            break;
                        case "bestiary":
                            if (Bestiary.GetKillCount(loc.Key) > 0) Send(loc);
                            break;
                        case "poi":
                            var poi = gh.poiInterpreter?.GetPOIById(loc.Key);
                            if (poi != null && poi.HasFound) Send(loc);
                            break;
                        case "crystal":
                            var found = gh.specialEventsGraph?.FoundCrystals;
                            if (found != null && Enum.TryParse<AugmentCrystalId>(loc.Key, out var cid) && found.Contains(cid)) Send(loc);
                            break;
                    }
                }
                catch { }
            }
            if (QuestDone("the_blacksmiths_anvil")) Send("talk", "blacksmith:anvilunlock");
            foreach (var (combo, key) in PartKeys)
            {
                int count = 0;
                try { count = GameHandler.LoadInt(key, 0); } catch { }
                for (int n = 1; n <= count; n++) Send("weapon_part", $"{combo}:{n}");
            }
            try
            {
                var progresses = gh.progressHandler?.progressesOnDisk;
                if (progresses != null)
                    foreach (var pr in progresses)
                    {
                        if (pr == null) continue;
                        if (pr.npcId == "acolyte") { if (Insight.Purchased(pr)) Send("insight_upgrade", pr.id); }
                        else if (pr.IsBought()) Send(GameData.AugmentLocation(pr.npcId, pr.id));
                    }
            }
            catch { }
            Poll();
            int added = Session.CheckedCount - before;
            APClientMod.Log.Msg($"[AP] scan: {added} checks found in the save");
        }
    }

    [HarmonyPatch(typeof(RunRouteSession), nameof(RunRouteSession.RecordFloorEntered))]
    static class FloorEnteredHook
    {
        static void Postfix(DUNGEON_FLOOR pFloor)
        {
            if (!APClientMod.Active) return;
            try
            {
                APClientMod.Log.Msg($"[AP] floor entered: {pFloor}");
                var info = Floors.Get(pFloor);
                if (info == null) return;
                Gates.ReportBreachIfLocked(info);
                if (pFloor != Floors.StartFloor) Checks.Send("floor", pFloor.ToString());
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] FloorEnteredHook: " + e); }
        }
    }

    [HarmonyPatch(typeof(BossRoom), nameof(BossRoom.BossDeathEvent))]
    static class BossDeathHook
    {
        static void Postfix()
        {
            if (!APClientMod.Active) return;
            try
            {
                var floor = Checks.CurrentFloor();
                APClientMod.Log.Msg($"[AP] boss died on {floor}");
                var info = Floors.Get(floor);
                if (info != null && info.HasBoss) Checks.Send("boss", floor.ToString());
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] BossDeathHook: " + e); }
        }
    }

    /// <summary>The goal: The Beast's last stage dies (BossDeathEvent may not fire for it).</summary>
    [HarmonyPatch(typeof(BossBeastStage3), nameof(BossBeastStage3.BossBeastStage3_DeathEvent))]
    static class BeastDeathHook
    {
        static void Postfix()
        {
            if (!APClientMod.Active) return;
            try
            {
                APClientMod.Log.Msg("[AP] The Beast died (stage 3)");
                Checks.Goal();
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] BeastDeathHook: " + e); }
        }
    }

    /// <summary>An owned relic was taken: its check, if it wasn't found as a logo before.</summary>
    [HarmonyPatch(typeof(ItemUpgrade), nameof(ItemUpgrade.PickUpUpgrade))]
    static class RelicPickupHook
    {
        static void Postfix(ItemUpgrade __instance)
        {
            if (!APClientMod.Active) return;
            try
            {
                // Postfixes run even when a lock prefix skipped the pickup: only count a real one.
                if (!__instance._pickedUp) return;
                var relic = __instance.rolledItem?.id ?? "?";
                APClientMod.Log.Msg($"[AP] relic taken: {relic} on {Checks.PlayerFloor()}");
                if (ItemLocks.IsGhost(__instance)) { APClientMod.Log.Warning("[AP] a locked relic was taken anyway"); return; }
                Checks.Send("relic", relic);
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] RelicPickupHook: " + e); }
        }
    }
}
