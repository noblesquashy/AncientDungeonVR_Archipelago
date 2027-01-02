using System;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// What received items do in the game.
    ///   floors, connectors     Gates.cs (barriers open while the unlock is owned)
    ///   relics, food           ItemLocks.cs (normal instead of logo/ghost)
    ///   weapon parts           WeaponComboDiskRepresentation.IsUnlocked is true once all parts arrived. The
    ///                          prep screen doesn't ask it (live test 2026-12-26: Crossbow & Dagger playable with
    ///                          0/3 part items after the vanilla third pickup), so a locked weapon is also swapped
    ///                          for Sword & Knife where a run applies and looks up the selected combo. The
    ///                          save's own story_X / pickup counts stay vanilla, so parts keep spawning until
    ///                          picked up (those pickups are the checks). Nothing is written to the save.
    ///   Heart Container        every run starts with 1 heart plus one per container (user, 2026-12-26);
    ///                          one arriving mid-run adds a heart at once.
    ///   Augment Crystal        the crystal currency is kept at: received + 2 for the repaired anvil
    ///                          (vanilla gift) - prices of bought slots. Picking a crystal up is the check;
    ///                          its currency comes from the item.
    ///   Augment Unlock         Anvil.cs (a bought coin augment can be attached once its item arrived)
    ///   20 Coin Donation       +20 coins in the donation glasses, at home base or inside a run
    ///   one-shots              10 Coins, Heal, Damage Trap (half a heart, never lethal),
    ///                          Slow Trap (slower for 30 s, also through a floor change; ends at home base; user
    ///                          2026-12-27): once each, inside a run, in arrival order.
    ///   insight, insight upgrades  Insight.cs (balance kept at the home base; upgrades active once received)
    /// First-pass relics are always in the relic pool (HasUnlockedItem), so every relic check can turn up.
    /// </summary>
    public static class Grants
    {
        const string SlowKey = "ap_slow_trap";
        const float SlowFactor = 0.6f;
        const float SlowSeconds = 30f;

        static bool _runStartPending, _runLoaded;
        static float _runStartTime, _heartsRecheckAt = -1f, _slowUntil = -1f, _nextOneShot;
        static short _maxBeforeOurs;
        static bool _dyingFromDeathLink;

        public static void Init(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Get(string n) => new(typeof(Grants).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(WeaponComboInterpreter.WeaponComboDiskRepresentation)))
                if (mi.Name == "IsUnlocked" && mi.ReturnType == typeof(bool))
                    try { harmony.Patch(mi, postfix: Get(nameof(WeaponUnlockedPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] grants: can't patch IsUnlocked: " + e.Message); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(ItemInterpreter.PickupDiskRepresentation)))
                if (mi.Name == "HasUnlockedItem" && mi.ReturnType == typeof(bool))
                    try { harmony.Patch(mi, postfix: Get(nameof(RelicPoolPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] grants: can't patch HasUnlockedItem: " + e.Message); }
            var comboPost = Get(nameof(WeaponComboPost));
            foreach (var (t, m) in new[] { (typeof(PlayerLiving), "GetSelectedWeaponCombo"), (typeof(GameHandler), "GetPlayerWeaponCombo") })
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                    if (mi.Name == m)
                        try { harmony.Patch(mi, postfix: comboPost); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] grants: can't patch {t.Name}.{m}: {e.Message}"); }
            foreach (var (m, pre, post) in new (string, string, string)[] { ("OnButtonPress", nameof(SelectWeaponPre), null),
                                                   ("ApplyWeaponInfos", nameof(WeaponInfosPre), nameof(WeaponInfosPost)),
                                                   ("RefreshWeaponInfos", null, nameof(WeaponInfosPost)) })
                foreach (var mi in AccessTools.GetDeclaredMethods(typeof(RunPreparationUI_ButtonSelectWeapon)))
                    if (mi.Name == m)
                        try { harmony.Patch(mi, prefix: pre == null ? null : Get(pre), postfix: post == null ? null : Get(post)); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] grants: can't patch weapon button {m}: {e.Message}"); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(GameHandler)))
                if (mi.Name == "LoadBool" && mi.ReturnType == typeof(bool) && mi.GetParameters().Length == 2)
                    try { harmony.Patch(mi, postfix: Get(nameof(LoadBoolPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] grants: can't patch GameHandler.LoadBool: " + e.Message); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(Inventory)))
                if (mi.Name == "ApplyWeaponCombo")
                    try { harmony.Patch(mi, prefix: Get(nameof(ApplyComboPre))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] grants: can't patch Inventory.ApplyWeaponCombo: " + e.Message); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(Inventory)))
                if (mi.Name is "EndRun" or "ConfirmEndRun" or "CancelEndRun" && mi.GetParameters().Length == 0)
                    try { harmony.Patch(mi, prefix: Get(nameof(GiveUpPre))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] grants: can't patch Inventory.{mi.Name}: " + e.Message); }
            APClientMod.Log.Msg($"[AP] grant hooks installed on {ok} methods");
        }

        // ---------- hooks ----------

        static void WeaponUnlockedPost(WeaponComboInterpreter.WeaponComboDiskRepresentation __instance, ref bool __result)
        {
            try
            {
                if (!APClientMod.Active || __instance == null) return;
                var part = GameData.WeaponPartItem(__instance.id);
                if (part == null) return; // sword, accessories, unarmed: as the game says
                __result = Session.Count(part) >= part.Count;
            }
            catch { }
        }

        /// <summary>An AP weapon whose part items haven't all arrived (in the dungeon; arena and Soul Delves vanilla).</summary>
        public static bool WeaponLocked(WeaponComboInterpreter.WeaponComboDiskRepresentation combo, out int have, out int need)
        {
            have = need = 0;
            if (!APClientMod.Active || Checks.InSideMode() || combo == null) return false;
            var part = GameData.WeaponPartItem(combo.id);
            if (part == null) return false;
            have = Session.Count(part);
            need = part.Count;
            return have < need;
        }

        static WeaponComboInterpreter.WeaponComboDiskRepresentation StarterWeapon()
            => GameHandler.INSTANCE?.weaponComboInterpreter?.GetWeaponComboById("swordknife");

        static void WeaponComboPost(ref WeaponComboInterpreter.WeaponComboDiskRepresentation __result)
        {
            try
            {
                if (!WeaponLocked(__result, out _, out _)) return;
                var starter = StarterWeapon();
                if (starter != null) __result = starter;
            }
            catch { }
        }

        /// <summary>Prep screen: a locked weapon's button doesn't select it.</summary>
        static bool SelectWeaponPre(RunPreparationUI_ButtonSelectWeapon __instance)
        {
            try
            {
                var combo = __instance.weaponCombo;
                if (!WeaponLocked(combo, out int have, out int need)) return true;
                Messages.Notice($"{combo.GetLocalizedComboName()} is locked until all its parts arrive ({have}/{need})");
                return false;
            }
            catch { return true; }
        }

        // The prep screen's weapon button runs the weapon's Lua isUnlocked itself (ApplyWeaponInfos), not
        // WeaponComboDiskRepresentation.IsUnlocked, and the Lua reads the save's story_crossbow / story_tome /
        // story_flail, set by the dungeon pickups. Fourth live test: all 3 part items received, 2 parts picked up,
        // the anvil took the crossbow but the prep screen said "Locked". So while ApplyWeaponInfos runs, those
        // flags answer what the part items say. Only there: the "collect all parts" quests read the same flags
        // and stay with the pickups (rules.py).
        static bool _inWeaponInfos;
        static int _weaponInfosFrame = -1;

        static void WeaponInfosPre()
        {
            _inWeaponInfos = true;
            _weaponInfosFrame = Time.frameCount;
        }

        static void LoadBoolPost(string name, ref bool __result)
        {
            try
            {
                if (!_inWeaponInfos || Time.frameCount != _weaponInfosFrame || !APClientMod.Active) return;
                var combo = name switch
                {
                    "story_crossbow" => "crossbowdagger",
                    "story_tome" => "magicwand",
                    "story_flail" => "flailbomb",
                    _ => null,
                };
                if (combo == null || GameData.WeaponPartItem(combo) is not ItemEntry part) return;
                __result = Session.Count(part) >= part.Count;
            }
            catch { }
        }

        /// <summary>Prep screen: a locked weapon's button shows how many of its parts arrived.</summary>
        static void WeaponInfosPost(RunPreparationUI_ButtonSelectWeapon __instance)
        {
            _inWeaponInfos = false;
            try
            {
                var combo = __instance.weaponCombo;
                if (__instance.weaponComboName == null || !WeaponLocked(combo, out int have, out int need)) return;
                __instance.weaponComboName.text = $"{combo.GetLocalizedComboName()} <size=70%>(locked: {have}/{need} parts)</size>";
            }
            catch { }
        }

        static void ApplyComboPre(Inventory __instance, ref WeaponComboInterpreter.WeaponComboDiskRepresentation repre)
        {
            try
            {
                var own = GameHandler.INSTANCE?.inventory;
                if (own == null || __instance.Pointer != own.Pointer) return; // another player's, in co-op
                if (!WeaponLocked(repre, out int have, out int need)) return;
                var starter = StarterWeapon();
                if (starter == null) return;
                var name = repre.GetLocalizedComboName();
                APClientMod.Log.Msg($"[AP] weapon {repre.id} locked ({have}/{need} parts): {starter.id} instead");
                Messages.Notice($"{name} is locked until all its parts arrive ({have}/{need})");
                repre = starter;
            }
            catch { }
        }

        static void RelicPoolPost(ItemInterpreter.PickupDiskRepresentation __instance, ref bool __result)
        {
            try
            {
                if (__result || !APClientMod.Active || __instance == null) return;
                if (GameData.RelicItem(__instance.id) != null) __result = true;
            }
            catch { }
        }

        // ---------- events (from APClientMod's game event listeners) ----------

        public static void OnRunStart(bool loadedRun)
        {
            _runStartPending = true;
            _runLoaded = loadedRun;
            _runStartTime = Time.unscaledTime;
            ClearSlow();
        }

        public static void OnPlayerDeath(PlayerLiving p)
        {
            var local = GameHandler.INSTANCE?.playerLiving;
            if (!APClientMod.Active || p == null || local == null || p.Pointer != local.Pointer || Checks.InSideMode()) return;
            if (_dyingFromDeathLink) { _dyingFromDeathLink = false; return; }
            if (!DeathLinkOn || Quitting) return;
            if (Time.unscaledTime - _gaveUpAt < GiveUpWindow && !SlotFlag("death_link_give_up", true))
            {
                APClientMod.Log.Msg("[AP] DeathLink not sent: the run was given up (Give Up Counts is off)");
                return;
            }
            var floor = Floors.Label(Checks.PlayerFloor());
            if (APConnection.SendDeathLink($"{APConnection.SlotName} died in {floor}."))
            {
                APClientMod.Log.Msg("[AP] DeathLink sent");
                Messages.Notice("DeathLink: your death was sent to the other players.");
            }
            else
            {
                APClientMod.Log.Msg($"[AP] DeathLink not sent: not connected ({APConnection.State})");
                Messages.Notice("DeathLink: not sent, not connected to Archipelago.");
            }
        }

        /// <summary>Set when the game closes: a death then is never a DeathLink.</summary>
        public static bool Quitting;
        static float _gaveUpAt = -100f;
        const float GiveUpWindow = 15f; // the death that follows End Run comes within this many seconds

        /// <summary>Prefix on Inventory.EndRun and ConfirmEndRun (End Run, "give up"): the death that follows is a
        /// give-up. Test 2026-12-27: a hook on ConfirmEndRun alone never fired (no confirmation panel that time?),
        /// so EndRun marks it too and CancelEndRun clears the mark.</summary>
        static void GiveUpPre(MethodBase __originalMethod)
        {
            if (__originalMethod.Name == "CancelEndRun")
            {
                _gaveUpAt = -100f;
                APClientMod.Log.Msg("[AP] End Run cancelled");
                return;
            }
            _gaveUpAt = Time.unscaledTime;
            APClientMod.Log.Msg($"[AP] run given up (Inventory.{__originalMethod.Name})");
        }

        /// <summary>A yes/no slot_data option; missing (older seeds) means fallback.</summary>
        static bool SlotFlag(string key, bool fallback)
        {
            try
            {
                var sd = APConnection.SlotData;
                if (sd.ValueKind != JsonValueKind.Object || !sd.TryGetProperty(key, out var v)) return fallback;
                return v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.Number && v.GetInt32() != 0);
            }
            catch { return fallback; }
        }

        public static bool DeathLinkOn => SlotFlag("death_link", false);

        /// <summary>Another player died with DeathLink on: so do we, if inside a run. Outside a run (home base,
        /// Horde, Soul Delve) only the message shows (user, 2026-12-27).</summary>
        public static void OnDeathLink(JsonElement data)
        {
            if (!APClientMod.Active || !DeathLinkOn) return;
            string source = data.TryGetProperty("source", out var s) ? s.GetString() : "someone";
            if (source == APConnection.SlotName) return;
            string cause = data.TryGetProperty("cause", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
            string text = cause ?? $"DeathLink: {source} died.";
            var player = GameHandler.INSTANCE?.playerLiving;
            if (player == null || !InRun() || Checks.InSideMode())
            {
                Messages.Notice(text + " (Not in a run: you live.)");
                APClientMod.Log.Msg($"[AP] DeathLink from {source} outside a run (message only): {cause}");
                return;
            }
            Messages.Notice(text);
            APClientMod.Log.Msg($"[AP] DeathLink from {source}: {cause}");
            _dyingFromDeathLink = true;
            try { player.RemoveHealth((short)(player.Health + player.EtherealHealth + 2)); }
            catch (Exception e) { _dyingFromDeathLink = false; APClientMod.Log.Error("[AP] DeathLink kill failed: " + e.Message); }
        }

        // ---------- every half second ----------

        internal static bool InRun()
        {
            var game = GameHandler.INSTANCE;
            var gen = game?.currentWorldGenerator;
            return game?.playerLiving != null && Floors.Get(game.currentFloor) != null && gen != null && gen.hasFinishedGeneration;
        }

        public static void Tick(DUNGEON_FLOOR floor)
        {
            if (!APClientMod.Active || Checks.InSideMode()) return;
            var game = GameHandler.INSTANCE;
            var player = game?.playerLiving;
            if (player == null) return;

            if (floor == DUNGEON_FLOOR.HOME_BASE)
            {
                KeepCrystalBalance(player);
                CoinDonations(player, true);
                SkipTutorialRoom();
                if (_slowUntil > 0) ClearSlow();
                return;
            }
            if (!InRun()) return;
            CoinDonations(player, false);
            Hearts(player);
            if (_slowUntil > 0)
            {
                if (Time.unscaledTime > _slowUntil) ClearSlow();
                else try { player.MoveSpeed.ChangeMultiplier(SlowKey, SlowFactor); } catch { } // keeps it through a floor change
            }
            if (Time.unscaledTime >= _nextOneShot) ApplyOneShot(player);
        }

        static void Hearts(PlayerLiving player)
        {
            int owned = Session.Count(GameData.HeartContainer);
            if (_runStartPending)
            {
                if (Time.unscaledTime - _runStartTime < 1f) return; // let the game finish setting the player up
                _runStartPending = false;
                if (_runLoaded)
                {
                    // A continued run keeps its own max health (relics may have changed it); only add what arrived since.
                    AddHearts(player, owned - Session.RunHearts);
                }
                else
                {
                    _maxBeforeOurs = player.MaxHealth;
                    SetStartHearts(player, owned);
                    _heartsRecheckAt = Time.unscaledTime + 2f;
                }
                Session.RunHearts = owned;
                return;
            }
            if (_heartsRecheckAt > 0 && Time.unscaledTime > _heartsRecheckAt)
            {
                // If the game set the vanilla start health after us, set ours again (once).
                _heartsRecheckAt = -1f;
                if (player.MaxHealth == _maxBeforeOurs && _maxBeforeOurs != (short)(2 * (1 + owned)))
                {
                    APClientMod.Log.Warning($"[AP] start hearts were reset by the game ({player.MaxHealth}); applying again");
                    SetStartHearts(player, owned);
                }
            }
            if (owned > Session.RunHearts)
            {
                AddHearts(player, owned - Session.RunHearts);
                Session.RunHearts = owned;
            }
        }

        static void SetStartHearts(PlayerLiving player, int containers)
        {
            short max = (short)(2 * (1 + containers)); // health counts half hearts
            APClientMod.Log.Msg($"[AP] run start: max health {player.MaxHealth} -> {max} (1 heart + {containers} Heart Containers)");
            player.MaxHealth = max;
            player.Health = max;
        }

        static void AddHearts(PlayerLiving player, int count)
        {
            if (count <= 0) return;
            player.MaxHealth = (short)(player.MaxHealth + 2 * count);
            player.Health = (short)Math.Min(player.Health + 2 * count, player.MaxHealth);
            APClientMod.Log.Msg($"[AP] +{count} heart(s) mid-run: max health {player.MaxHealth}");
            Messages.Show(count == 1 ? "Heart Container: +1 heart" : $"Heart Containers: +{count} hearts");
        }

        const string DonationKey = "ap_donation_coins_granted";
        const int CoinsPerItem = 20;

        /// <summary>
        /// "20 Coin Donation": each adds 20 to the home base coins (PlayerLiving.GrandLibraryCoins, save
        /// "grand_library_coins"), which the player also fills by donating run coins, so the amount can't be
        /// recomputed like crystals. How many coins items added so far lives in the same save
        /// ("ap_donation_coins_granted", like "ap_binding"): both are written together, so no item is added twice or
        /// lost. Also inside a run (user, 2026-12-27: the in-run glass showed the old amount): the property reads
        /// and writes the save itself (ES3, same settings as SaveInt; the glass adds each donated coin the same
        /// way), so the game holds no run copy that could overwrite it.
        /// </summary>
        static void CoinDonations(PlayerLiving player, bool homeBase)
        {
            try
            {
                var item = GameData.CoinDonation;
                // Starting Coin Donation (YAML, apworld 0.5.0): 0, 45 or 90 coins in the glasses from the start,
                // counted in the same total, so it is added once per save like the items.
                int start = Math.Max(0, Session.SlotInt("starting_coin_donation", 0));
                int target = start + (item == null ? 0 : CoinsPerItem * Session.Count(item));
                int granted = GameHandler.LoadInt(DonationKey, 0);
                if (target <= granted) return;
                int add = target - granted, before = player.GrandLibraryCoins;
                player.GrandLibraryCoins = before + add;
                GameHandler.SaveInt("grand_library_coins", before + add);
                GameHandler.SaveInt(DonationKey, target);
                APClientMod.Log.Msg($"[AP] coin donations: {before} -> {before + add} (+{add}; {target} in all, {start} of it the starting donation)");
                Messages.Show($"+{add} coins in the donation glasses");
                if (homeBase) RefreshHomeBaseDisplays();
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] coin donations: " + e.Message); }
        }

        /// <summary>
        /// Skip Tutorial Rooms (YAML, apworld 0.4.0): a run starts in the tutorial room until the save says
        /// "completed_tutorial_room", which the game sets on leaving that room (PlayerLiving.CheckCompletedTutorialRoom,
        /// then PlayerController.RefreshNetworkHelperVariables). Done the same way before the first run.
        /// </summary>
        static void SkipTutorialRoom()
        {
            try
            {
                if (Session.SlotInt("skip_tutorial_rooms", 0) == 0 || GameHandler.LoadBool("completed_tutorial_room", false)) return;
                GameHandler.SaveBool("completed_tutorial_room", true);
                GameHandler.INSTANCE?.playerController?.RefreshNetworkHelperVariables();
                APClientMod.Log.Msg("[AP] tutorial rooms skipped (Skip Tutorial Rooms is on)");
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] tutorial skip: " + e.Message); }
        }

        /// <summary>Home base numbers drawn once by the game: RefreshHomeBaseUIs alone left the anvil's coin count
        /// at the old amount (test 2026-12-27: 28 shown after +80), so the anvil's own UpdateCurrencyAmounts too.</summary>
        static void RefreshHomeBaseDisplays()
        {
            try { GameHandler.INSTANCE?.RefreshHomeBaseUIs(); } catch { }
            try
            {
                foreach (var shop in UnityEngine.Object.FindObjectsByType<ProgressShopBeastBlood>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (shop != null) shop.UpdateCurrencyAmounts();
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] anvil display refresh: " + e.Message); }
        }

        /// <summary>crystals = received + 2 (repaired anvil, vanilla gift) - prices of bought slots.</summary>
        static void KeepCrystalBalance(PlayerLiving player)
        {
            try
            {
                var gh = GameHandler.INSTANCE;
                int received = Session.Count(GameData.AugmentCrystal);
                int gift = Checks.QuestDone("the_blacksmiths_anvil") ? 2 : 0;
                int spent = 0;
                var combos = gh.weaponComboInterpreter?.weaponCombosOnDisk;
                if (combos != null)
                    foreach (var combo in combos)
                        if (combo?.augmentSlots != null)
                            foreach (var slot in combo.augmentSlots)
                                if (slot != null && slot.IsSlotBought) spent += slot.crystalPrice;
                int target = Math.Max(0, received + gift - spent);
                int saved = GameHandler.LoadInt("augment_crystals", 0);
                if (saved != target || player.AugmentCrystals != target)
                {
                    APClientMod.Log.Msg($"[AP] crystals: save {saved}, player {player.AugmentCrystals} -> {target} (received {received} + anvil {gift} - spent {spent})");
                    GameHandler.SaveInt("augment_crystals", target);
                    player.AugmentCrystals = target;
                    RefreshHomeBaseDisplays();
                }
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] crystal balance: " + e.Message); }
        }

        static void ApplyOneShot(PlayerLiving player)
        {
            var item = Session.NextOneShot();
            if (item == null) return;
            _nextOneShot = Time.unscaledTime + 1.5f; // one every 1.5 s so the popups stay readable
            try
            {
                switch (item.Name)
                {
                    case GameData.Coins:
                        player.CurrentCash += 10;
                        Messages.Show("Received: 10 coins");
                        break;
                    case GameData.Heal:
                        player.Health = (short)Math.Min(player.Health + 2, player.MaxHealth);
                        Messages.Show("Received: a heart of healing");
                        break;
                    case GameData.DamageTrap:
                        if (player.Health > 1)
                        {
                            player.RemoveHealth(1);
                            Messages.ShowTrap("Trap! Half a heart lost.");
                        }
                        else Messages.ShowTrap("Trap! It would take your last half heart, so it spares you.");
                        break;
                    case GameData.SlowTrap:
                        player.MoveSpeed.ChangeMultiplier(SlowKey, SlowFactor);
                        _slowUntil = Time.unscaledTime + SlowSeconds;
                        Messages.ShowTrap($"Trap! Slowed for {SlowSeconds:0} seconds.");
                        break;
                    default:
                        APClientMod.Log.Warning($"[AP] no effect for one-shot item \"{item.Name}\"");
                        break;
                }
                APClientMod.Log.Msg($"[AP] applied \"{item.Name}\"");
            }
            catch (Exception e)
            {
                APClientMod.Log.Error($"[AP] applying \"{item.Name}\" failed: {e}");
            }
            Session.MarkOneShotApplied(); // also after a failure (logged), so one bad item can't block the queue
        }

        static void ClearSlow()
        {
            if (_slowUntil > 0) APClientMod.Log.Msg("[AP] slow trap ended");
            _slowUntil = -1f;
            try { GameHandler.INSTANCE?.playerLiving?.MoveSpeed?.ClearMultiplier(SlowKey); } catch { }
        }
    }
}
