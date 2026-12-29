using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Keeps saves safe (user, 2026-12-26: "Nothing ever gets deleted progress wise").
    ///
    /// - AP only acts on a save that belongs to the seed: the game's own save value "ap_binding" holds
    ///   "&lt;seed&gt;|&lt;slot&gt;" (or "offline"). The player decides on the main menu (SlotGate, ApMenu): a
    ///   fresh save becomes an Archipelago save only when they answer yes and connect; a bound save is only
    ///   active once they connected to its room again this time. Until then (and for any other save: vanilla
    ///   progress, another seed's, or a "no") the save stays fully vanilla: no barriers, no locks, no checks,
    ///   no writes. The game writes its own file as usual; the plugin never calls a save-writing or
    ///   save-deleting method itself.
    /// - Backups: the save slot's folder (all versions, with the game's .bac files) plus
    ///   save_metadata.json are copied to UserData\ADVRArchipelago\save_backups\ when a save is bound,
    ///   the first time each launch that a bound save loads, and before the game deletes a slot
    ///   (the main menu's delete button, any ResetSaveSlot). Copies only; nothing is ever pruned.
    /// </summary>
    public static class SaveGuard
    {
        public const string BindingKey = "ap_binding";

        public enum Verdict { NoSave, Bound, WaitingForSeed, VanillaSave, OtherSeed, NotChosen, Declined }
        public static Verdict Current { get; private set; } = Verdict.NoSave;

        /// <summary>What the player chose for a save slot on the main menu, this launch.</summary>
        public enum Choice { Undecided, Vanilla, Archipelago }
        static int _choiceSlot = -1;
        static Choice _choice = Choice.Undecided;

        public static void Choose(int slot, Choice choice)
        {
            _choiceSlot = slot;
            _choice = choice;
            APClientMod.Log.Msg($"[AP] save slot {slot}: {choice}");
        }

        public static Choice ChoiceFor(int slot) => slot == _choiceSlot ? _choice : Choice.Undecided;

        /// <summary>The game made a new GameHandler: it reloaded, maybe into another save slot (picking or deleting a
        /// slot on the main menu reloads into it). An active save is checked again at once, before this tick's
        /// handlers run. Fourth live test: slot 3 deleted while slot 2 was active; the reload went into the fresh
        /// slot 3, nothing re-checked until Start, and for 6 s coins, crystals and the tutorial flag were written
        /// into it.</summary>
        public static void OnGameReloaded()
        {
            if (Current != Verdict.Bound) return; // nothing active: nothing can be written
            APClientMod.Log.Msg($"[AP] save guard: the game reloaded (was slot {SlotIndex}, \"{SaveBinding}\")");
            Evaluate("game reloaded");
        }

        /// <summary>The loaded save's "ap_binding" ("" for none).</summary>
        public static string LoadedBinding()
        {
            try { return GameHandler.LoadString(BindingKey, ""); } catch { return ""; }
        }

        public static int LoadedSlot()
        {
            try { return SaveGameHandler.GetLastUsedSlotIndex(); } catch { return -1; }
        }
        public static int SlotIndex { get; private set; } = -1;
        public static string SaveBinding { get; private set; }

        static readonly bool[] _backedUpThisLaunch = new bool[8];
        static float _lastDeleteBackup = -100f;
        static int _lastDeleteSlot = -1;

        public static void Init(HarmonyLib.Harmony harmony)
        {
            var pre = new HarmonyMethod(typeof(SaveGuard).GetMethod(nameof(BeforeReset), BindingFlags.Static | BindingFlags.NonPublic));
            var preNoArg = new HarmonyMethod(typeof(SaveGuard).GetMethod(nameof(BeforeResetFixed), BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var t in new[] { typeof(GameHandler), typeof(SaveGameHandler) })
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                {
                    try
                    {
                        if (mi.Name == "ResetSaveSlot" && mi.GetParameters().Length == 1) { harmony.Patch(mi, prefix: pre); ok++; }
                        else if (mi.Name is "ResetSaveSlot0" or "ResetSaveSlot1" or "ResetSaveSlot2") { harmony.Patch(mi, prefix: preNoArg); ok++; }
                    }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] save guard: can't patch {t.Name}.{mi.Name}: {e.Message}"); }
                }
            APClientMod.Log.Msg($"[AP] save guard: backup-before-delete on {ok} methods");
        }

        // ---------- deciding which save AP may touch ----------

        /// <summary>Looks at the loaded save and decides. Called when a save loads, at the home base,
        /// and when the connection learns the seed. Cheap; safe to call often.</summary>
        public static void Evaluate(string why)
        {
            var gh = GameHandler.INSTANCE;
            if (gh == null || gh.achievementInterpreter == null) { SetVerdict(Verdict.NoSave, why); return; }

            int slot;
            try { slot = SaveGameHandler.GetLastUsedSlotIndex(); } catch { slot = -1; }
            SlotIndex = slot;
            string bound;
            try { bound = GameHandler.LoadString(BindingKey, ""); } catch { bound = ""; }
            SaveBinding = bound;

            var wanted = APClientMod.WantedBinding; // null while the seed is unknown (not connected yet)

            switch (ChoiceFor(slot))
            {
                case Choice.Undecided:
                    // Main menu: nothing is active until the player answered and connected (SlotGate).
                    SetVerdict(string.IsNullOrEmpty(bound) && !IsFreshSave() ? Verdict.VanillaSave : Verdict.NotChosen, why);
                    return;
                case Choice.Vanilla:
                    SetVerdict(string.IsNullOrEmpty(bound) ? Verdict.Declined : Verdict.NotChosen, why);
                    return;
            }

            if (!string.IsNullOrEmpty(bound))
            {
                if (wanted != null && wanted != bound)
                {
                    // Bound to another seed. Its own state folder stays intact; it can be played again
                    // by connecting to that room.
                    SetVerdict(Verdict.OtherSeed, why);
                    return;
                }
                if (wanted == null && !Session.Exists(bound))
                {
                    SetVerdict(Verdict.WaitingForSeed, why);
                    return;
                }
                BackupOncePerLaunch(slot, "load");
                Session.OpenFor(bound, APClientMod.OfflineMode ? null : APClientMod.SlotNamePref, APClientMod.OfflineMode ? null : APClientMod.ServerPref);
                SetVerdict(Verdict.Bound, why);
                return;
            }

            if (!IsFreshSave())
            {
                SetVerdict(Verdict.VanillaSave, why);
                return;
            }
            if (wanted == null)
            {
                SetVerdict(Verdict.WaitingForSeed, why);
                return;
            }

            // A fresh save and a known seed: bind. Back up first (the fresh slot may hold older files).
            Backup(slot, "bind");
            GameHandler.SaveString(BindingKey, wanted);
            SaveBinding = wanted;
            Session.OpenFor(wanted, APClientMod.OfflineMode ? null : APClientMod.SlotNamePref, APClientMod.OfflineMode ? null : APClientMod.ServerPref);
            _backedUpThisLaunch[Math.Clamp(slot, 0, 7)] = true;
            APClientMod.Log.Msg($"[AP] save slot {slot} bound to {wanted}");
            Messages.Notice("This save now belongs to this Archipelago seed.");
            SetVerdict(Verdict.Bound, why);
        }

        static void SetVerdict(Verdict v, string why)
        {
            if (v != Verdict.Bound && Session.Open) Session.Close();
            if (v == Current) return;
            Current = v;
            APClientMod.Log.Msg($"[AP] save check ({why}): slot {SlotIndex}, binding \"{SaveBinding}\" -> {v}");
            var text = Explain();
            if (text != null) Messages.Notice(text);
        }

        /// <summary>What to tell the player while AP is off for this save, or null when it's on.</summary>
        public static string Explain() => Current switch
        {
            Verdict.WaitingForSeed => "Archipelago: waiting for the server before using this save.",
            Verdict.Declined => "Playing this save without Archipelago.",
            Verdict.VanillaSave => "Archipelago is off for this save: it has progress from normal play. Use an empty save slot.",
            Verdict.OtherSeed => "Archipelago is off for this save: it belongs to another seed.",
            _ => null,
        };

        /// <summary>No run started yet: "Good Luck!" completes on entering the dungeon the first time.</summary>
        public static bool IsFreshSave()
        {
            try
            {
                if (GameHandler.INSTANCE.achievementInterpreter == null) throw new Exception("quests not loaded");
                if (Checks.QuestDone("good_luck")) return false; // completed, claimed or not
                if (GameHandler.LoadInt("story_crossbow_pickup_count", 0) > 0) return false;
                return true;
            }
            catch (Exception e)
            {
                APClientMod.Log.Warning("[AP] save guard: can't tell if the save is fresh, treating it as not fresh: " + e.Message);
                return false;
            }
        }

        // ---------- backups ----------

        static void BackupOncePerLaunch(int slot, string reason)
        {
            if (slot < 0 || slot >= _backedUpThisLaunch.Length || _backedUpThisLaunch[slot]) return;
            _backedUpThisLaunch[slot] = true;
            Backup(slot, reason);
        }

        /// <summary>Copies Slot_N (every file, every version) and save_metadata.json. Never deletes.</summary>
        public static string Backup(int slot, string reason)
        {
            try
            {
                var root = Application.persistentDataPath;
                var src = Path.Combine(root, $"Slot_{slot}");
                var first = Path.Combine(Session.Dir, "save_backups", $"Slot_{slot}_{DateTime.Now:yyyyMMdd_HHmmss}_{reason}");
                var dest = first;
                for (int n = 2; Directory.Exists(dest); n++) dest = first + "-" + n;
                Directory.CreateDirectory(dest);
                int files = 0;
                if (Directory.Exists(src))
                    foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                    {
                        var rel = Path.GetRelativePath(src, f);
                        var target = Path.Combine(dest, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(f, target, overwrite: false);
                        files++;
                    }
                var meta = Path.Combine(root, "save_metadata.json");
                if (File.Exists(meta)) File.Copy(meta, Path.Combine(dest, "save_metadata.json"), overwrite: false);
                APClientMod.Log.Msg($"[AP] backup of save slot {slot} ({reason}): {files} files -> {dest}");
                return dest;
            }
            catch (Exception e)
            {
                APClientMod.Log.Error($"[AP] backup of save slot {slot} failed: {e}");
                return null;
            }
        }

        /// <summary>Prefix: the game is about to delete a slot; copy it first. Never blocks the delete
        /// (the player asked for it), but the copy means nothing is lost.</summary>
        static void BeforeReset(int pSlotIndex)
        {
            try
            {
                // GameHandler.ResetSaveSlot calls SaveGameHandler.ResetSaveSlot: one copy is enough.
                if (pSlotIndex == _lastDeleteSlot && Time.unscaledTime - _lastDeleteBackup < 5f) return;
                _lastDeleteSlot = pSlotIndex;
                _lastDeleteBackup = Time.unscaledTime;
                if (pSlotIndex == _choiceSlot && _choice != Choice.Undecided)
                {
                    // An emptied slot is asked about again, never bound on an old "yes".
                    APClientMod.Log.Msg($"[AP] save slot {pSlotIndex}: choice {_choice} forgotten (slot deleted)");
                    _choice = Choice.Undecided;
                }
                var dest = Backup(pSlotIndex, "before-delete");
                if (dest != null) Messages.Notice($"Save slot {pSlotIndex + 1} backed up before deleting.");
            }
            catch { }
        }

        static void BeforeResetFixed(MethodBase __originalMethod)
        {
            var name = __originalMethod.Name;
            if (int.TryParse(name.Substring(name.Length - 1), out var slot)) BeforeReset(slot);
        }
    }
}
