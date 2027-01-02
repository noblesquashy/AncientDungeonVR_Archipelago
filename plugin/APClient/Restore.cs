using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Restore on bind and co-op catch-up (user, 2026-12-28: option A, "both from the start", no question).
    /// A save bound to a seed plays from the seed's record (checks and items, per seed), but the game keeps its
    /// own progress in the save: talks, quests, the bestiary, points of interest, crystals found, weapon part
    /// pickups, augment slots and augments bought. A fresh save joining a seed that already has checks (a lost
    /// save, another computer, a co-op partner on the same slot), or a save whose seed got checks elsewhere
    /// meanwhile (the partner; the server's checked_locations are merged into the seed's record), would replay
    /// all of it. So at the home base, outside runs and talks, every check the seed has done is written into
    /// the save the way the game itself would have left it:
    ///   talk            the talk's own save flag (the speech bubble Lua's end handler: story_introduction,
    ///                   story_insightshop + PlayerController.networkHasUnlockedInsightShop, story_weaponpart_dialogue,
    ///                   story_crossbow/tome/flail_dialogue, story_blacksmith_augment_crystal_introduction);
    ///                   the anvil repair is its quest (the_blacksmiths_anvil) plus story_augmentshop
    ///   quest           status CompletedButNotClaimed (the player claims the reward on the board; Unlock() is
    ///                   not called: it also sets the Steam achievement), predecessors first
    ///   bestiary        kill count 1 (Bestiary.SetKillCount + SaveKillCounts)
    ///   poi             save bool poi_&lt;id&gt; (SetFound would show its message and play its sound)
    ///   crystal         SpecialEventGraph.FoundCrystals + SaveFoundCrystals (found crystals don't spawn again)
    ///   weapon_part     story_X_pickup_count = the highest part checked, story_X once complete (the game's own
    ///                   table: crossbow 3, tome 4, flail 6)
    ///   augment_slot    AugmentSlotInfo.IsSlotBought
    ///   augment         ProgressDiskRepresentation.OnBuy (the shop's own step after payment; no coins taken)
    ///   insight_upgrade the board's purchase, the same OnBuy (the board shows real purchases; the upgrade's effect
    ///                   still follows its item). Restored purchases count as spent insight, as in the first save.
    ///   good_luck done  completed_tutorial_room (the first run is behind the save)
    ///   relic           ES3 "encounteredRelics" (what RegisterItem adds on a pickup: the compendium and the relic
    ///                   names shown); whether a relic can turn up or be used follows items already
    /// Floors and bosses need nothing: AP decides those from items.
    /// Only ever adds (never un-does anything), only on the save bound to this seed, after a backup once per
    /// launch. A server-side release marks every location checked, and then everything is written.
    /// Talks: the game counts a queued talk as "happening" (IsStoryEventHappening) from the moment it's queued, so
    /// the restore only waits while a speech bubble is open; afterwards the NPCs' queues are cleared and rebuilt
    /// from the flags (SetCurrentEvents only adds). Fourth test: the restore waited for both intro talks, and the
    /// insight board stayed hidden until the next home base load (ApplyEvents only hides it; the talk's Lua shows
    /// it, so the restore does too).
    /// </summary>
    public static class Restore
    {
        /// <summary>Something may need writing: the session opened, the server reported checks, the home base.</summary>
        public static bool Pending;

        static readonly bool[] _backedUp = new bool[8];

        const AchievementInterpreter.AchievementDiskRepresentation.CompletionStatusEnum Done =
            AchievementInterpreter.AchievementDiskRepresentation.CompletionStatusEnum.CompletedButNotClaimed;

        static readonly Dictionary<string, string> TalkFlags = new()
        {
            ["blacksmith:introduction"] = "story_introduction", // one flag for both intro talks
            ["acolyte:insightshop"] = "story_insightshop",
            ["blacksmith:weaponpart"] = "story_weaponpart_dialogue",
            ["blacksmith:crossbow"] = "story_crossbow_dialogue",
            ["blacksmith:tome"] = "story_tome_dialogue",
            ["blacksmith:flail"] = "story_flail_dialogue",
            ["blacksmith:augmentcrystals"] = "story_blacksmith_augment_crystal_introduction",
        };

        static readonly (string combo, string countKey, string storyKey, int need)[] Parts =
        {
            ("crossbowdagger", "story_crossbow_pickup_count", "story_crossbow", 3),
            ("magicwand", "story_tome_pickup_count", "story_tome", 4),
            ("flailbomb", "story_flail_pickup_count", "story_flail", 6),
        };

        /// <summary>Every half second while Pending: writes what's missing once the player stands in the home
        /// base, outside a run, with no talk going on. Stays Pending until then.</summary>
        public static void Tick(DUNGEON_FLOOR floor, bool inRun)
        {
            if (!Pending || !APClientMod.Active || Checks.InSideMode()) return;
            var gh = GameHandler.INSTANCE;
            if (gh == null || floor != DUNGEON_FLOOR.HOME_BASE || inRun || gh.playerLiving == null) return;
            try
            {
                foreach (var bubble in UnityEngine.Object.FindObjectsByType<SpeechbubbleNew>(FindObjectsSortMode.None))
                    if (bubble != null && bubble.IsOpen) return; // mid-talk: later
            }
            catch { }
            Pending = false;
            try { Run(gh); }
            catch (Exception e) { APClientMod.Log.Error("[AP] restore failed: " + e); }
        }

        static void Run(GameHandler gh)
        {
            var done = new HashSet<long>(Session.CheckedIds);
            if (done.Count == 0) return;
            bool Checked(string category, string key) => GameData.Location(category, key) is LocationEntry l && done.Contains(l.Id);
            var counts = new SortedDictionary<string, int>();
            void Count(string what) => counts[what] = counts.TryGetValue(what, out var n) ? n + 1 : 1;
            void BeforeWrite()
            {
                int slot = SaveGuard.SlotIndex;
                if (slot < 0 || slot >= _backedUp.Length || _backedUp[slot]) return;
                _backedUp[slot] = true;
                SaveGuard.Backup(slot, "restore");
            }

            // Talks and the anvil.
            bool boardShown = false;
            foreach (var (talk, flag) in TalkFlags)
                if (Checked("talk", talk) && !GameHandler.LoadBool(flag, false))
                {
                    BeforeWrite();
                    GameHandler.SaveBool(flag, true);
                    if (talk == "acolyte:insightshop") boardShown = true;
                    Count("talks");
                }
            var quests = gh.achievementInterpreter;
            var questsToFinish = new List<string>();
            bool anvilRepaired = false;
            if (Checked("talk", "blacksmith:anvilunlock"))
            {
                questsToFinish.Add("the_blacksmiths_anvil");
                if (!GameHandler.LoadBool("story_augmentshop", false))
                {
                    BeforeWrite();
                    GameHandler.SaveBool("story_augmentshop", true);
                    Count("talks");
                }
            }

            // Quests (predecessors first, so the board's chains open).
            foreach (var loc in GameData.Locations)
                if (loc.Category == "quest" && done.Contains(loc.Id)) questsToFinish.Add(loc.Key);
            if (quests != null)
            {
                var seen = new HashSet<string>();
                void Finish(AchievementInterpreter.AchievementDiskRepresentation a, int depth)
                {
                    if (a == null || depth > 20 || !seen.Add(a.id)) return;
                    try
                    {
                        var preds = a.GetPredecessors();
                        if (preds != null) foreach (var p in preds) Finish(p, depth + 1);
                    }
                    catch { }
                    if (a.CompletionStatus >= Done) return;
                    BeforeWrite();
                    a.CompletionStatus = Done;
                    if (a.id == "the_blacksmiths_anvil") anvilRepaired = true;
                    Count("quests");
                }
                foreach (var id in questsToFinish)
                    try { Finish(quests.GetAchievementById(id), 0); }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] restore: quest {id}: {e.Message}"); }
                if (counts.ContainsKey("quests") && quests.achievementsOnDisk != null)
                    foreach (var a in quests.achievementsOnDisk)
                        try { a?.Refresh(); } catch { }
            }
            if (Checked("quest", "good_luck") && !GameHandler.LoadBool("completed_tutorial_room", false))
            {
                BeforeWrite();
                GameHandler.SaveBool("completed_tutorial_room", true);
            }

            // Bestiary, points of interest, crystals.
            bool bestiary = false;
            var relics = new List<string>();
            var crystals = gh.specialEventsGraph?.FoundCrystals;
            bool crystalsChanged = false;
            foreach (var loc in GameData.Locations)
            {
                if (!done.Contains(loc.Id)) continue;
                try
                {
                    switch (loc.Category)
                    {
                        case "bestiary":
                            if (Bestiary.GetKillCount(loc.Key) > 0) break;
                            BeforeWrite();
                            Bestiary.SetKillCount(loc.Key, 1);
                            bestiary = true;
                            Count("bestiary entries");
                            break;
                        case "poi":
                            var poi = gh.poiInterpreter?.GetPOIById(loc.Key);
                            if (poi == null || poi.HasFound) break;
                            BeforeWrite();
                            GameHandler.SaveBool("poi_" + loc.Key, true);
                            Count("points of interest");
                            break;
                        case "relic":
                            relics.Add(loc.Key);
                            break;
                        case "crystal":
                            if (crystals == null || !Enum.TryParse<AugmentCrystalId>(loc.Key, out var cid) || crystals.Contains(cid)) break;
                            BeforeWrite();
                            crystals.Add(cid);
                            crystalsChanged = true;
                            Count("crystals found");
                            break;
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] restore: {loc.Name}: {e.Message}"); }
            }
            if (bestiary) Bestiary.SaveKillCounts();
            if (relics.Count > 0)
                try
                {
                    var settings = gh.e3Settings;
                    var seen = ES3.Load<Il2CppSystem.Collections.Generic.HashSet<string>>(
                        "encounteredRelics", new Il2CppSystem.Collections.Generic.HashSet<string>(), settings);
                    int added = 0;
                    foreach (var r in relics)
                        if (!seen.Contains(r)) { if (added == 0) BeforeWrite(); seen.Add(r); added++; }
                    if (added > 0)
                    {
                        ES3.Save<Il2CppSystem.Collections.Generic.HashSet<string>>("encounteredRelics", seen, settings);
                        counts["relics"] = added;
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] restore: relics: " + e.Message); }
            if (crystalsChanged) gh.specialEventsGraph.SaveFoundCrystals(gh);

            // Weapon part pickups.
            foreach (var (combo, countKey, storyKey, need) in Parts)
            {
                int highest = 0;
                for (int n = 1; n <= need; n++) if (Checked("weapon_part", $"{combo}:{n}")) highest = n;
                if (highest > GameHandler.LoadInt(countKey, 0))
                {
                    BeforeWrite();
                    GameHandler.SaveInt(countKey, highest);
                    Count("weapon parts");
                }
                if (highest >= need && !GameHandler.LoadBool(storyKey, false))
                {
                    BeforeWrite();
                    GameHandler.SaveBool(storyKey, true);
                }
            }

            // Augment slots.
            var combos = gh.weaponComboInterpreter?.weaponCombosOnDisk;
            if (combos != null)
                foreach (var combo in combos)
                {
                    if (combo?.augmentSlots == null) continue;
                    foreach (var slot in combo.augmentSlots)
                        try
                        {
                            if (slot == null || slot.IsSlotBought || !Checked("augment_slot", $"{combo.id}:{slot.index + 1}")) continue;
                            BeforeWrite();
                            slot.IsSlotBought = true;
                            Count("augment slots");
                        }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] restore: slot {combo.id}:{slot?.index + 1}: {e.Message}"); }
                }

            // Augments (one shop per check: Viscous Coating is one check for three shops).
            var progresses = gh.progressHandler?.progressesOnDisk;
            if (progresses != null)
            {
                var given = new HashSet<long>();
                foreach (var pr in progresses)
                    try
                    {
                        if (pr == null) continue;
                        if (pr.npcId == "acolyte")
                        {
                            var boardLoc = GameData.Location("insight_upgrade", pr.id);
                            if (boardLoc == null || !done.Contains(boardLoc.Id) || Insight.Purchased(pr)) continue;
                            BeforeWrite();
                            pr.OnBuy();
                            Count("insight board purchases");
                            continue;
                        }
                        if (pr.IsBought()) continue;
                        var loc = GameData.AugmentLocation(pr.npcId, pr.id);
                        if (loc == null || !done.Contains(loc.Id) || !given.Add(loc.Id)) continue;
                        BeforeWrite();
                        pr.OnBuy();
                        Count("augments");
                    }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] restore: augment {pr?.npcId}:{pr?.id}: {e.Message}"); }
            }

            if (counts.Count == 0) return;
            var story = gh.homeBaseStoryHandler;
            // Relics alone (written after every run) change no talk, so the talks are left alone. Friends test
            // 2027-01-01: refreshing after a relics-only write queued the talk the game had just queued a second
            // time (SetCurrentEvents only adds), so the Weapon Parts, Crossbow and Insight Shop talks each played
            // twice. Anything else may change which talk comes next: the queues are cleared, then rebuilt.
            bool storyMayChange = counts.Keys.Any(k => k != "relics");
            if (story != null && storyMayChange)
            {
                foreach (var npc in new[] { "acolyte", "blacksmith", "seer" })
                    try { story.GetStoryData(npc)?.Clear(); } catch { } // rebuilt below from the flags
                if (boardShown || GameHandler.LoadBool("story_insightshop", false))
                {
                    // What the insight shop talk's Lua does at its end.
                    try { if (story.insightShopUI != null) story.insightShopUI.transform.localScale = Vector3.one; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] restore: insight board: " + e.Message); }
                    try { if (gh.playerController != null) gh.playerController.networkHasUnlockedInsightShop = new Il2CppFusion.NetworkBool(true); }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] restore: insight shop network flag: " + e.Message); }
                }
                try { story.RefreshEvents(); } catch (Exception e) { APClientMod.Log.Warning("[AP] restore: RefreshEvents: " + e.Message); }
            }
            try { gh.RefreshHomeBaseUIs(); } catch (Exception e) { APClientMod.Log.Warning("[AP] restore: RefreshHomeBaseUIs: " + e.Message); }
            // The anvil draws itself broken or repaired once, in SetupShop (AnvilRepaired = the_blacksmiths_anvil
            // status 3 or 4); RefreshHomeBaseUIs doesn't redo it. Fifth test: the restored anvil still looked
            // broken and was repaired again for coins. The game's own "anvil repaired" console command also
            // sets the status and then calls SetupShop.
            if (anvilRepaired)
                try
                {
                    foreach (var shop in UnityEngine.Object.FindObjectsByType<ProgressShopBeastBlood>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (shop != null) { shop.SetupShop(); shop.RefreshRacks(); shop.UpdateCurrencyAmounts(); }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] restore: anvil: " + e.Message); }
            var summary = string.Join(", ", counts.Select(kv => $"{kv.Value} {kv.Key}"));
            APClientMod.Log.Msg($"[AP] restore: wrote {summary} into save slot {SaveGuard.SlotIndex} from the seed's {done.Count} checks");
            // Relics alone: quietly. The game doesn't add relics picked up in an AP run to encounteredRelics
            // (RegisterItem writes it only in a vanilla run), so after every run they are written here, for a
            // save that played them itself (two-slot test: "5 relics restored" on the only save of the seed).
            if (counts.Keys.Any(k => k != "relics")) Messages.Notice($"Archipelago progress restored into this save: {summary}.");
        }
    }
}
