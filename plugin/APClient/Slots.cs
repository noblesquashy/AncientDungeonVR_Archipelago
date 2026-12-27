using System;
using HarmonyLib;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// Augment slots (user, 2026-12-27): only the Sword and Crossbow slots can hold important items. The apworld
    /// puts them in logic once 10 Augment Crystals arrived (their 8 slots cost 12, the repaired anvil gives 2;
    /// rules.py CRYSTALS_FOR_IMPORTANT_SLOTS). Crystals are shared by all weapons, so a Tome or Flail slot is
    /// refused while buying it would leave fewer crystals than the unbought Sword and Crossbow slots cost. That
    /// way no buying order can put a slot that is in logic out of reach (the insight board does the same).
    /// </summary>
    [HarmonyPatch(typeof(ProgressShopBeastBlood), nameof(ProgressShopBeastBlood.OpenSlotBuyForCrystals))]
    static class SlotReserveHook
    {
        static readonly string[] Important = { "swordknife", "crossbowdagger" };
        static readonly int[] DefaultPrices = { 1, 1, 2, 2 }; // the game's slot prices, if a slot isn't defined yet

        static bool Prefix(WeaponComboInterpreter.WeaponComboDiskRepresentation combo, int slotIndex)
        {
            try
            {
                if (!APClientMod.Active || Checks.InSideMode() || combo == null) return true;
                if (Array.IndexOf(Important, combo.id) >= 0) return true;
                var player = GameHandler.INSTANCE?.playerLiving;
                if (player == null) return true;
                int price = Price(combo, slotIndex, out bool bought);
                if (bought) return true;
                int reserve = Reserve(), crystals = player.AugmentCrystals;
                if (crystals - price >= reserve) return true;
                APClientMod.Log.Msg($"[AP] slot refused: {combo.id} {slotIndex + 1} ({price}), crystals {crystals}, " +
                                    $"Sword and Crossbow slots still need {reserve}");
                Messages.Show($"Keep {reserve} crystals for the Sword and Crossbow slots, or buy those first");
                return false;
            }
            catch (Exception e)
            {
                APClientMod.Log.Warning("[AP] slot reserve: " + e.Message);
                return true;
            }
        }

        /// <summary>Crystals the Sword and Crossbow slots not bought yet still cost.</summary>
        static int Reserve()
        {
            var combos = GameHandler.INSTANCE?.weaponComboInterpreter?.weaponCombosOnDisk;
            int reserve = 0;
            foreach (var id in Important)
            {
                WeaponComboInterpreter.WeaponComboDiskRepresentation found = null;
                if (combos != null)
                    foreach (var c in combos)
                        if (c?.id == id) { found = c; break; }
                for (int i = 0; i < DefaultPrices.Length; i++)
                {
                    int price = Price(found, i, out bool bought);
                    if (!bought) reserve += price;
                }
            }
            return reserve;
        }

        static int Price(WeaponComboInterpreter.WeaponComboDiskRepresentation combo, int index, out bool bought)
        {
            bought = false;
            if (combo?.augmentSlots != null)
                foreach (var s in combo.augmentSlots)
                    if (s != null && s.index == index)
                    {
                        bought = s.IsSlotBought;
                        return s.crystalPrice;
                    }
            return index >= 0 && index < DefaultPrices.Length ? DefaultPrices[index] : 0;
        }
    }
}
