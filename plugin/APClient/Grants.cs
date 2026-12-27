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
    ///   one-shots              10 Coins, Heal, Damage Trap (half a heart, never lethal),
    ///                          Slow Trap (slower for 30 s, user 2026-12-27): once each, inside a run, in arrival order.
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
                                                   ("ApplyWeaponInfos", null, nameof(WeaponInfosPost)),
                                                   ("RefreshWeaponInfos", null, nameof(WeaponInfosPost)) })
                foreach (var mi in AccessTools.GetDeclaredMethods(typeof(RunPreparationUI_ButtonSelectWeapon)))
                    if (mi.Name == m)
                        try { harmony.Patch(mi, prefix: pre == null ? null : Get(pre), postfix: post == null ? null : Get(post)); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] grants: can't patch weapon button {m}: {e.Message}"); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(Inventory)))
                if (mi.Name == "ApplyWeaponCombo")
                    try { harmony.Patch(mi, prefix: Get(nameof(ApplyComboPre))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] grants: can't patch Inventory.ApplyWeaponCombo: " + e.Message); }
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
        static bool WeaponLocked(WeaponComboInterpreter.WeaponComboDiskRepresentation combo, out int have, out int need)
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
                Messages.Show($"{combo.GetLocalizedComboName()} is locked until all its parts arrive ({have}/{need})");
                return false;
            }
            catch { return true; }
        }

        /// <summary>Prep screen: a locked weapon's button shows how many of its parts arrived.</summary>
        static void WeaponInfosPost(RunPreparationUI_ButtonSelectWeapon __instance)
        {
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
                Messages.Show($"{name} is locked until all its parts arrive ({have}/{need})");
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
            if (!DeathLinkOn) return;
            var floor = Floors.Label(Checks.PlayerFloor());
            APConnection.SendDeathLink($"{APConnection.SlotName} died in {floor}.");
            APClientMod.Log.Msg("[AP] DeathLink sent");
        }

        public static bool DeathLinkOn
        {
            get
            {
                try
                {
                    var sd = APConnection.SlotData;
                    return sd.ValueKind == JsonValueKind.Object && sd.TryGetProperty("death_link", out var d)
                           && (d.ValueKind == JsonValueKind.True || (d.ValueKind == JsonValueKind.Number && d.GetInt32() != 0));
                }
                catch { return false; }
            }
        }

        /// <summary>Another player died with DeathLink on: so do we, if inside a run.</summary>
        public static void OnDeathLink(JsonElement data)
        {
            if (!APClientMod.Active || !DeathLinkOn || Checks.InSideMode()) return;
            var player = GameHandler.INSTANCE?.playerLiving;
            if (player == null || !InRun()) return;
            string source = data.TryGetProperty("source", out var s) ? s.GetString() : "someone";
            if (source == APConnection.SlotName) return;
            string cause = data.TryGetProperty("cause", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
            Messages.Show(cause ?? $"DeathLink: {source} died.");
            APClientMod.Log.Msg($"[AP] DeathLink from {source}: {cause}");
            _dyingFromDeathLink = true;
            try { player.RemoveHealth((short)(player.Health + player.EtherealHealth + 2)); }
            catch (Exception e) { _dyingFromDeathLink = false; APClientMod.Log.Error("[AP] DeathLink kill failed: " + e.Message); }
        }

        // ---------- every half second ----------

        static bool InRun()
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
                CoinDonations(player);
                if (_slowUntil > 0) ClearSlow();
                return;
            }
            if (!InRun()) return;
            Hearts(player);
            if (_slowUntil > 0 && Time.unscaledTime > _slowUntil) ClearSlow();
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
        /// lost. Home base only, where the game isn't holding a run's count of its own.
        /// </summary>
        static void CoinDonations(PlayerLiving player)
        {
            try
            {
                var item = GameData.CoinDonation;
                if (item == null) return;
                int target = CoinsPerItem * Session.Count(item);
                int granted = GameHandler.LoadInt(DonationKey, 0);
                if (target <= granted) return;
                int add = target - granted, before = player.GrandLibraryCoins;
                player.GrandLibraryCoins = before + add;
                GameHandler.SaveInt("grand_library_coins", before + add);
                GameHandler.SaveInt(DonationKey, target);
                APClientMod.Log.Msg($"[AP] coin donations: {before} -> {before + add} (+{add} from items, {target} in all)");
                Messages.Show($"+{add} coins in the donation glasses");
                try { GameHandler.INSTANCE?.RefreshHomeBaseUIs(); } catch { }
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] coin donations: " + e.Message); }
        }

        /// <summary>crystals = received + 2 (repaired anvil, vanilla gift) - prices of bought slots.</summary>
        static void KeepCrystalBalance(PlayerLiving player)
        {
            try
            {
                var gh = GameHandler.INSTANCE;
                int received = Session.Count(GameData.AugmentCrystal);
                var anvil = gh.achievementInterpreter?.GetAchievementById("the_blacksmiths_anvil");
                int gift = anvil != null && anvil.Unlocked ? 2 : 0;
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
                        if (player.Health > 1) player.RemoveHealth(1);
                        Messages.Show("Trap! Half a heart lost.");
                        break;
                    case GameData.SlowTrap:
                        player.MoveSpeed.ChangeMultiplier(SlowKey, SlowFactor);
                        _slowUntil = Time.unscaledTime + SlowSeconds;
                        Messages.Show($"Trap! Slowed for {SlowSeconds:0} seconds.");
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
            _slowUntil = -1f;
            try { GameHandler.INSTANCE?.playerLiving?.MoveSpeed?.ClearMultiplier(SlowKey); } catch { }
        }
    }
}
