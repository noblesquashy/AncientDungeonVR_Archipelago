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
    ///                          save's own story_X / pickup counts stay vanilla, so parts keep spawning until
    ///                          picked up (those pickups are the checks). Nothing is written to the save.
    ///   Heart Container        every run starts with 1 heart plus one per container (user, 2026-12-26);
    ///                          one arriving mid-run adds a heart at once.
    ///   Augment Crystal        the crystal currency is kept at: received + 2 for the repaired anvil
    ///                          (vanilla gift) - prices of bought slots. Picking a crystal up is the check;
    ///                          its currency comes from the item.
    ///   one-shots              10 Coins, Heal, Damage Trap (half a heart, never lethal),
    ///                          Slow Trap (slower for 15 s): once each, inside a run, in arrival order.
    ///   insight, insight upgrades  Insight.cs (balance kept at the home base; upgrades active once received)
    /// First-pass relics are always in the relic pool (HasUnlockedItem), so every relic check can turn up.
    /// </summary>
    public static class Grants
    {
        const string SlowKey = "ap_slow_trap";
        const float SlowFactor = 0.6f;
        const float SlowSeconds = 15f;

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
                        Messages.Show("Trap! Slowed for 15 seconds.");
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
