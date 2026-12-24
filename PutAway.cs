using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace StashManagementHelper;

/// <summary>
/// Moves loose stash items into the cases beside them. One item at a time, through the same calls as dragging it there.
/// Cases with one purpose take what they are made for; the ones that take nearly anything need a tag that says what goes in.
/// </summary>
internal static class PutAway
{
    /// <summary>What a tag may say, and the kinds of item it means. Longer ones are looked for first, so "gun mods" isn't read as guns.</summary>
    private static readonly (string Words, string[] Kinds)[] Tags = new (string, string[])[]
    {
        ("weapon mod", ["gunmods"]), ("gun mod", ["gunmods"]), ("weapon part", ["gunmods"]), ("gun part", ["gunmods"]),
        ("helmet mod", ["helmetmods"]), ("helmet part", ["helmetmods"]), ("night vision", ["helmetmods"]), ("nvg", ["helmetmods"]),
        ("armor plate", ["plates"]), ("armour plate", ["plates"]), ("plate", ["plates"]),
        ("weapon", ["guns", "melee"]), ("gun", ["guns"]), ("knife", ["melee"]), ("knive", ["melee"]), ("melee", ["melee"]),
        ("armor", ["armor", "helmets", "helmetmods", "plates"]), ("armour", ["armor", "helmets", "helmetmods", "plates"]),
        ("helmet", ["helmets", "helmetmods"]), ("rig", ["rigs"]), ("backpack", ["backpacks"]), ("bag", ["backpacks"]),
        // Wider than "armor", so an armor case is filled first and this one takes what no longer fits there.
        ("gear", ["rigs", "backpacks", "headsets", "clothes", "armor", "helmets", "helmetmods", "plates"]),
        ("headset", ["headsets"]), ("mask", ["clothes"]), ("hat", ["clothes"]), ("clothes", ["clothes"]),
        ("mod", ["gunmods", "helmetmods", "mags"]), ("attachment", ["gunmods", "helmetmods", "mags"]), ("part", ["gunmods"]), ("scope", ["gunmods"]),
        ("mag", ["mags"]), ("magazine", ["mags"]), ("ammo", ["ammo"]), ("grenade", ["grenades"]),
        ("med", ["meds"]), ("medicine", ["meds"]), ("medical", ["meds"]), ("food", ["food"]), ("drink", ["food"]),
        ("junk", ["loot", "docs", "special"]), ("loot", ["loot", "docs", "special"]), ("barter", ["loot"]),
        ("info", ["docs"]), ("document", ["docs"]), ("poster", ["docs"]), ("map", ["docs"]), ("key", ["keys"]), ("keycard", ["keys"]),
        ("dogtag", ["dogtags"]), ("repair", ["special"]), ("special", ["special"]), ("money", ["money"]),
    }.OrderByDescending(t => t.Item1.Length).ToArray();

    /// <summary>
    /// What an untagged case is for, in the order they are tried. Null means anything the case itself accepts, so odd items find their own place.
    /// 5.0 has two versions of some cases that look the same. Cases the task Collector wants, and wallets, are left out on purpose.
    /// </summary>
    private static readonly (string Id, string[] Types, int Rank)[] Made =
    [
        ("5c127c4486f7745625356c13", null, 1),         // Magazine case
        ("5aafbde786f774389d0cbc0f", null, 1),         // Ammunition case
        ("5e2af55f86f7746d4159f07c", null, 1),         // Grenade case
        ("67600929bd0a0549d70993f6", null, 1),         // Ballistic plate case
        ("619cbf7d23893217ec30b689", null, 1),         // Injector case
        ("5aafbcd986f7745e590fff23", null, 1),         // Medicine case
        ("6a997c025aec2a3abc08b152", null, 1),         // Medicine case, second version
        ("5c093db286f7740a1b2617e3", null, 1),         // Mr. Holodilnick
        ("59fafd4b86f7745ca07e1232", null, 1),         // Key tool
        ("619cbf9e0a7c3a1a2731940a", null, 1),         // Keycard holder
        ("67d3ed3271c17ff82e0a5b0b", null, 1),         // Key case
        ("5c093e3486f77430cb02e593", null, 1),         // Dogtag case
        (MoneyCase, null, 1),         // Money case
        ("567143bf4bdc2d1a0f8b4567", ["guns"], 3),  // Pistol case
        ("59fb023c86f7746d0d4b423c", ["guns"], 3),  // Weapon case
        ("6a997c6e21aaf68dc6045d88", ["guns"], 3),  // Weapon case, second version
        ("5b6d9ce188a4501afc1b2b25", ["guns"], 3),  // T H I C C Weapon case
        ("697883474afb9f7de10380ba", null, 3),         // Poster tube
        ("590c60fc86f77412b13fddcf", null, 4),         // Document case
        ("6a99780174a5ba1141063ea7", null, 4),         // Document case, second version
        ("5d235bb686f77443f4331278", null, 4),         // S I C C pouch
        ("5b7c710788a4506dec015957", null, 5),         // Lucky Scav Junk box: takes nearly all loot, so it comes last
        ("5c0a840b86f7742ffa4f2482", null, ExtrasRank), // T H I C C item case without a tag: whatever had no room or no case elsewhere
        ("59fb042886f7746c5005a7b2", null, ExtrasRank), // Item case without a tag
        ("6a997ccf7343f4360100abe6", null, ExtrasRank), // Item case, second version
    ];

    private const string MoneyCase = "59fb016586f7746d0d4b423a";
    private const int TaggedRank = 2, ExtrasRank = 6;

    /// <summary>Whether this case, left alone, gets the extras.</summary>
    internal static bool TakesExtras(Item box)
        => string.IsNullOrWhiteSpace(TagOf(box)) && Made.Any(m => m.Id == box.StringTemplateId && m.Rank == ExtrasRank);

    /// <summary>A grenade case, medicine case and so on: always automatic, nothing to choose.</summary>
    internal static bool OnePurpose(Item box) => Made.Any(m => m.Id == box.StringTemplateId && m.Rank == 1);

    /// <summary>What a case takes without a choice of its own, to show as ticked in the menu.</summary>
    internal static HashSet<string> Automatic(Item box)
    {
        var types = FromTag(TagOf(box));
        if (types.Count > 0) return types;
        if (IsKappa(TagOf(box))) return [Choices.Collector];
        var made = Made.FirstOrDefault(m => m.Id == box.StringTemplateId);
        if (made.Id == null || made.Rank == ExtrasRank || !string.IsNullOrWhiteSpace(TagOf(box))) return types;
        return (made.Types ?? Kinds.For(made.Id).Select(k => k.Id)).ToHashSet();
    }

    private static bool IsKappa(string tag)
        => tag != null && (tag.Contains("kappa", StringComparison.OrdinalIgnoreCase) || tag.Contains("collector", StringComparison.OrdinalIgnoreCase));

    /// <summary>What the task Collector asks for: one of each, found in raid. A case tagged "kappa" or "collector" gathers these.</summary>
    private static readonly HashSet<string> Collector =
    [
        "5bc9c1e2d4351e00367fbcf0", "5bc9c049d4351e44f824d360", "5bc9b355d4351e6d1509862a", "5bc9bdb8d4351e003562b8a1",
        "5bc9b9ecd4351e3bac122519", "5bc9b720d4351e450201234b", "5bd073a586f7747e6f135799", "5e54f62086f774219b0f1937",
        "5e54f79686f7744022011103", "5e54f76986f7740366043752", "5e54f6af86f7742199090bf3", "5bc9be8fd4351e00334cae6e",
        "5f745ee30acaeb0d490d8c5b", "60b0f93284c20f0feb453da7", "60b0f7057897d47c5b04ab94", "5fd8d28367cb5e077335170f",
        "60b0f6c058e0b0481a09ad11", "60b0f561c4449e4cb624c1d7", "62a09ec84f842e1bd12da3f2", "62a09e974f842e1bd12da3f0",
        "62a09e73af34e73a266d932a", "62a09e410b9d3c46de5b6e78", "62a09dd4621468534a797ac7", "62a09d79de7ac81993580530",
        "62a09d3bcf4a99369e262447", "62a09cfe4f842e1bd12da3e4", "62a09cb7a04c0c5c6e0a84f8", "62a091170b9d3c46de5b6cf2",
        "62a08f4c4f842e1bd12d9d62", "62a09e08de7ac81993580532", "66b37f114410565a8f6789e2", "66b37eb4acff495a29492407",
        "66b37ea4c5d72b0277488439", "69398e94ca94fd2877039504", "6937edb912d456a817083e82", "6937ecf8628ee476240c07cb",
        "6937f02dfd6488bb27024839", "69f9d60b5de6674f08060f2a", "69f9d547b98cc4120608692a", "69f9d319c906cd16da03b374",
        "6a3532423ec9d7082a05d430", "6a4ce086b5644e9f0a08d08a", "6a35322b81d315afe1018ef3", "6a3557f841667bc4bb00fea4",
    ];

    private class Case
    {
        internal CompoundItem Item;
        internal string Name;
        internal HashSet<string> Types;
        internal bool Tagged, Kappa, Any, Repacked;
        internal int Rank;
        internal int Order, Added;
        internal IntPtr Id => Item.Pointer;
    }

    private const int LooksPerFrame = 20;
    private const float AnswerTimeout = 10f, OpenTimeout = 30f;
    private static readonly List<(Item Item, IntPtr From)> Waiting = new();
    private static readonly HashSet<string> Collected = new();  // Collector items the Kappa case has
    private static List<Case> _cases;
    private static GridSortPanel _panel;
    private static CompoundItem _stash;
    private static InventoryController _controller;
    private static readonly Dictionary<string, List<string>> Left = new();  // why something stayed -> what
    private static int _index, _full, _failed;
    private static Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult> _move;  // the move under way
    private static Case _into;
    private static string _tidying;  // set while the step under way makes room instead of moving something in
    private static readonly HashSet<(IntPtr, IntPtr)> Tried = new();  // folds and stacks tried, so none repeats forever
    private static int _folded, _stacked, _repacked;
    private static string _movedId;
    private static float _movedAt;

    private static readonly Queue<Item> Closed = new();  // boxes to open first
    private static readonly HashSet<string> ForSale = new(StringComparer.OrdinalIgnoreCase);
    private static Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult> _opening;
    private static Item _box;
    private static bool _gathered;
    private static IntPtr _only;  // the one case to fill, or zero for all
    private static int _opened, _left;

    internal static bool Busy => _cases != null;

    /// <summary>Puts the whole stash away, or only what belongs in one case.</summary>
    internal static void Start(GridSortPanel panel, Item only = null)
    {
        if (Busy || panel == null || !panel.isActiveAndEnabled || panel._inProgress) return;
        var stash = panel._item;
        if (stash?.TryCast<Stash>() == null)  // never what you wear or carry
        {
            Plugin.Logger.LogInfo("[diag] Put away: that isn't the stash, nothing done");
            return;
        }
        var items = stash.Grids.SelectMany(g => g.Items.ToManagedList()).ToList();
        (_cases, _panel, _stash, _controller, _index, _full, _failed, _opened, _left) = (new List<Case>(), panel, stash, panel._controller, 0, 0, 0, 0, 0);
        _only = only?.Pointer ?? IntPtr.Zero;
        Waiting.Clear();
        Closed.Clear();
        if (Plugin.OpenBoxes.Value && only == null) foreach (var box in Boxes.Find(items)) Closed.Enqueue(box);
        if (Closed.Count > 0) Plugin.Logger.LogInfo($"[diag] Put away: opening {Closed.Count} boxes first: {string.Join(", ", Closed.Select(Boxes.Name))}");
        else Gather();
    }

    /// <summary>Lists what to move, once the boxes are open.</summary>
    private static void Gather()
    {
        var stash = _stash;
        var items = stash.Grids.SelectMany(g => g.Items.ToManagedList()).ToList();
        _gathered = true;
        var all = WithInner(items);
        _cases = FindCases(all);
        if (_only != IntPtr.Zero) _cases.RemoveAll(c => c.Id != _only);
        Left.Clear();
        if (_cases.Count == 0)
        {
            Plugin.Logger.LogInfo("[diag] Put away: no case here takes anything by itself, and none has a tag this mod knows");
            Finish("done");
            return;
        }

        foreach (var c in _cases) Plugin.Logger.LogInfo($"[diag] Put away: {c.Name}{(c.Tagged ? " (chosen or tagged)" : "")} takes {(c.Kappa ? "Collector items" : c.Rank == ExtrasRank ? "extras" : c.Any ? "anything it accepts" : string.Join(", ", c.Types))}");
        ForSale.Clear();
        ForSale.UnionWith(Plugin.LeaveForSelling.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Collected.Clear();
        var kappa = _cases.Where(c => c.Kappa).ToList();
        foreach (var c in kappa)
            foreach (var item in Contents(c.Item))
                if (Wanted(item)) Collected.Add(item.StringTemplateId);
        foreach (var item in items)
            if (CanMove(item)) Waiting.Add((item, stash.Pointer));
        // The Kappa case also takes what is already in the other cases. Nothing else is ever moved out of a case.
        if (kappa.Count > 0)
            foreach (var (other, _) in all)
            {
                var box = other.TryCast<SimpleContainer>();
                if (box == null || kappa.Any(c => c.Id == other.Pointer)) continue;
                foreach (var item in Contents(box))
                    if (Wanted(item) && CanMove(item)) Waiting.Add((item, other.Pointer));
            }
        // The biggest first, while there is still room for them.
        var bySize = Waiting.OrderByDescending(w => Area(w.Item)).ToList();
        Waiting.Clear();
        Waiting.AddRange(bySize);
        Tried.Clear();
        (_folded, _stacked, _repacked) = (0, 0, 0);
        Plugin.Logger.LogInfo($"[diag] Put away: looking at {Waiting.Count} items, {items.Count} are loose here{(kappa.Count > 0 ? $"; Kappa case has {Collected.Count} of {Collector.Count}" : "")}");
    }

    /// <summary>One move at a time: the next starts once the game has confirmed the last. The first problem stops it all.</summary>
    internal static void Tick()
    {
        if (!Busy) return;
        if (!_gathered)
        {
            try { OpenNext(); }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"[diag] ERROR opening a box, stopping: {ex}");
                Finish("stopped by an error");
            }
            return;
        }
        if (_move != null)
        {
            if (!_move.IsCompleted)
            {
                if (Time.realtimeSinceStartup - _movedAt > (_tidying == null ? AnswerTimeout : OpenTimeout)) Finish("stopped, a move got no answer");
                return;
            }
            var bad = _move.IsFaulted || _move.IsCanceled || _move.Result == null || _move.Result.Failed;
            if (bad) Plugin.Logger.LogWarning($"[diag] Put away: {_tidying ?? "a move into"} {_into.Name} failed: {(_move.IsFaulted ? _move.Exception?.Message : _move.Result?.Error)}");
            _move = null;
            if (bad)
            {
                _failed++;
                Finish("stopped, the game refused a move");
                return;
            }
            if (_tidying == null)
            {
                _into.Added++;
                if (_into.Kappa) Collected.Add(_movedId);
            }
            _tidying = null;
        }
        if (_panel == null || !_panel.isActiveAndEnabled || _panel._inProgress)
        {
            Finish("stopped, the stash was closed or sorted");
            return;
        }

        try
        {
            for (var n = 0; n < LooksPerFrame && _move == null && _index < Waiting.Count; n++) Place(Waiting[_index++]);
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogError($"[diag] ERROR putting an item away, stopping: {ex}");
            Finish("stopped by an error");
            return;
        }
        if (_move == null && _index >= Waiting.Count) Finish("done");
    }

    /// <summary>One box at a time. If the game refuses one, the rest stay closed and the sorting goes on.</summary>
    private static void OpenNext()
    {
        if (_opening != null)
        {
            if (!_opening.IsCompleted)
            {
                if (Time.realtimeSinceStartup - _movedAt > OpenTimeout) Finish("stopped, opening a box got no answer");
                return;
            }
            var bad = _opening.IsFaulted || _opening.IsCanceled || _opening.Result == null || _opening.Result.Failed;
            if (bad)
            {
                Plugin.Logger.LogWarning($"[diag] Put away: {Boxes.Name(_box)} would not open, leaving the rest closed: {(_opening.IsFaulted ? _opening.Exception?.Message : _opening.Result?.Error)}");
                Closed.Clear();
            }
            else
            {
                _opened++;
                Plugin.Logger.LogInfo($"[diag] Put away: opened {Boxes.Name(_box)}");
            }
            (_opening, _box) = (null, null);
        }
        if (_panel == null || !_panel.isActiveAndEnabled || _panel._inProgress)
        {
            Finish("stopped, the stash was closed or sorted");
            return;
        }
        while (Closed.Count > 0)
        {
            _box = Closed.Dequeue();
            if (_box.Parent?.Container?.ParentItem?.Pointer != _stash.Pointer) continue;  // moved by hand since the start
            (_opening, _movedAt) = (Boxes.Open(_box, _controller), Time.realtimeSinceStartup);
            return;
        }
        Gather();
    }

    private static bool IsForSale(Item item)
        => ForSale.Count > 0 && (ForSale.Contains(item.StringTemplateId) || ForSale.Contains(Boxes.Name(item))
           || ForSale.Contains(LocalizationExtensions.Localized(item.StringTemplateId + " Name", EStringCase.None)));

    private static void Finish(string how)
    {
        Plugin.Logger.LogInfo($"[diag] Put away {how}: {_cases.Sum(c => c.Added)} moved ({string.Join(", ", _cases.Where(c => c.Added > 0).Select(c => $"{c.Name} {c.Added}"))}), {_full} had no room, {_left} left for selling, {_failed} refused, {_opened} boxes opened, {_folded} folded, {_stacked} stacked, {_repacked} cases repacked");
        foreach (var (why, what) in Left) Plugin.Logger.LogInfo($"[diag] Put away: {why}: {string.Join(", ", what)}");
        try
        {
            var moved = _cases.Sum(c => c.Added);
            var other = Left.Values.Sum(l => l.Count) - _full;
            NotificationManager.DisplayMessageNotification($"{(_only == IntPtr.Zero ? "Put into cases" : "Sort into here")} {how}: {moved} put away" + (_full > 0 ? $", {_full} had no room" : "") + (other > 0 ? $", {other} have no case" : ""));
        }
        catch (Exception ex) { Plugin.LogErrorOnce("showing the result", ex); }
        Left.Clear();
        Waiting.Clear();
        Closed.Clear();
        (_opening, _box, _gathered) = (null, null, false);
        (_cases, _panel, _stash, _controller) = (null, null, null, null);
        (_move, _into, _tidying) = (null, null, null);
    }

    /// <summary>The stash's items and every case inside its cases, with the name of the case each is in. Nothing in a locked case.</summary>
    private static List<(Item Item, string In)> WithInner(List<Item> items)
    {
        var all = items.Select(i => (Item: i, In: (string)null)).ToList();
        for (var i = 0; i < all.Count; i++)
        {
            var box = all[i].Item.TryCast<SimpleContainer>();
            if (box == null || all[i].Item.PinLockState == EItemPinLockState.Locked) continue;
            var tag = TagOf(box);
            if (Choices.For(box) is { } chosen && !OnePurpose(box) ? chosen.Contains(Choices.Collector) : IsKappa(tag)) continue;  // cases in there are Collector items themselves
            var name = Boxes.Name(box) + (string.IsNullOrWhiteSpace(tag) ? "" : $" \"{tag}\"");
            foreach (var item in Contents(box))
                if (item.TryCast<SimpleContainer>() != null) all.Add((item, name));
        }
        return all;
    }

    private static List<Case> FindCases(List<(Item Item, string In)> found)
    {
        var cases = new List<Case>();
        var items = found.Select(f => f.Item).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            var box = items[i].TryCast<SimpleContainer>();
            if (box == null || items[i].PinLockState == EItemPinLockState.Locked) continue;
            var tag = TagOf(items[i]);
            var chosen = OnePurpose(box) ? null : Choices.For(box);
            if (chosen != null && chosen.Contains(Choices.Nothing)) continue;
            var types = chosen ?? FromTag(tag);
            var kappa = chosen != null ? chosen.Contains(Choices.Collector) : IsKappa(tag);
            if (kappa) types = new HashSet<string>();
            var tagged = kappa || types.Count > 0;
            // A tag this mod doesn't know, like "keep", means the case is for something of your own.
            var known = Array.FindIndex(Made, m => m.Id == items[i].StringTemplateId);
            var any = false;
            var rank = TaggedRank;
            if (!tagged && string.IsNullOrWhiteSpace(tag) && known >= 0)
            {
                any = Made[known].Types == null;
                types = (Made[known].Types ?? []).ToHashSet();
                rank = Made[known].Rank;
            }
            if (types.Count == 0 && !kappa && !any) continue;
            var name = LocalizationExtensions.Localized(items[i].StringTemplateId + " ShortName", EStringCase.None);
            cases.Add(new Case { Item = box, Name = (string.IsNullOrWhiteSpace(tag) ? name : $"{name} \"{tag}\"") + (found[i].In == null ? "" : $" in {found[i].In}"), Types = types, Tagged = tagged, Kappa = kappa, Any = any, Rank = rank, Order = (rank == TaggedRank ? 0 : known * 1000) + i });
        }
        // Cases with one purpose first, then tagged ones (a "helmets" case before an "armor" one), then the broad ones.
        return cases.OrderByDescending(c => c.Kappa).ThenBy(c => c.Rank).ThenBy(c => c.Rank == TaggedRank ? c.Types.Count : 0).ThenBy(c => c.Order).ToList();
    }

    private static IEnumerable<Item> Contents(CompoundItem box) => box.Grids.SelectMany(g => g.Items.ToManagedList());

    private static bool Wanted(Item item) => item.SpawnedInSession && Collector.Contains(item.StringTemplateId);

    private static string TagOf(Item item)
    {
        var tag = item.GetItemComponent<TagComponent>();
        return tag == null ? null : tag.Name;
    }

    private static HashSet<string> FromTag(string tag)
    {
        var types = new HashSet<string>();
        if (string.IsNullOrWhiteSpace(tag)) return types;
        // " gun mods helmet ": whole words only, and a found one is taken out so it can't match again.
        var text = " " + string.Join(' ', new string(tag.ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
        foreach (var (words, kinds) in Tags)
            foreach (var form in new[] { $" {words}s ", $" {words} " })
                while (text.Contains(form))
                {
                    text = text.Replace(form, "  ");
                    types.UnionWith(kinds);
                }
        return types;
    }

    /// <summary>Pinned and locked items stay, and so do cases themselves, money and task items.</summary>
    private static bool CanMove(Item item)
        => item.PinLockState == EItemPinLockState.Free && !item.QuestItem && (item.TryCast<SimpleContainer>() == null || Wanted(item))
           && !ItemManipulator.HasLockedContent(item, out _);

    private static void Place((Item Item, IntPtr From) next)
    {
        // It may have been moved by hand since the start, or gone into another stack.
        var (item, from) = next;
        if (item == null || item.StackObjectsCount <= 0 || item.CurrentAddress == null || item.Parent.Container?.ParentItem?.Pointer != from) return;
        var forKappa = Wanted(item) && !Collected.Contains(item.StringTemplateId);
        var loose = from == _stash.Pointer && item.TryCast<SimpleContainer>() == null;
        if (!forKappa && loose && IsForSale(item))
        {
            _left++;
            return;
        }
        var type = Kinds.Of(item);
        var fits = _cases.Where(c => (c.Kappa ? forKappa : loose && Takes(c, type)) && StashMenu.IsIn(c.Item, _stash) && c.Item.Grids.Any(g => g.CheckCompatibility(item))).ToList();
        if (type == "money" && fits.Count == 0) return;  // money stays loose unless a case is for it or already holds some

        if (fits.Count > 0 && Fold(item, fits[0])) return;
        // All cases of one sort before the next: there, first a free place, then making room.
        foreach (var same in fits.GroupBy(c => (c.Kappa, c.Rank)))
        {
            foreach (var c in same)
                if (Stack(item, c) || Put(item, c)) return;
            foreach (var c in same)
                if (MakeRoom(c, item)) return;
        }

        if (from != _stash.Pointer || fits.Count == 0 && _only != IntPtr.Zero) return;
        if (fits.Count > 0) _full++;
        var why = fits.Count > 0 ? $"no room in {string.Join(" or ", fits.Select(c => c.Name))}" : $"no case takes {type ?? "this kind"}";
        if (!Left.TryGetValue(why, out var list)) Left[why] = list = new List<string>();
        list.Add(Boxes.Name(item));
    }

    private static bool Takes(Case c, string type) => type switch
    {
        null => c.Any && c.Rank != ExtrasRank,
        "money" => c.Types.Contains(type) || c.Item.StringTemplateId == MoneyCase || c.Any && c.Rank != ExtrasRank && Contents(c.Item).Any(i => i.TryCast<Money>() != null),
        _ => c.Any || c.Types.Contains(type),
    };

    private static bool Put(Item item, Case c)
    {
        foreach (var grid in c.Item.Grids)
        {
            if (!grid.CheckCompatibility(item)) continue;
            var to = grid.FindLocationForItem(item);
            if (to == null) continue;
            var move = ItemManipulator.Move(item, to, _controller, true);
            if (move.Failed)
            {
                Plugin.Logger.LogInfo($"[diag] Put away: the game won't put {item.StringTemplateId} in {c.Name}: {move.Error?.ToString()}");
                continue;
            }
            _movedId = item.StringTemplateId;
            Do(_controller.TryRunNetworkTransaction(move, null), c, null);
            return true;
        }
        return false;
    }

    private static void Do(Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult> step, Case c, string tidying)
    {
        (_move, _into, _tidying, _movedAt) = (step, c, tidying, Time.realtimeSinceStartup);
        if (tidying != null) _index--;  // look at the same item again afterwards
    }

    private static bool Fold(Item item, Case c)
    {
        if (!Plugin.FoldItems.Value || item.PinLockState != EItemPinLockState.Free || !ItemManipulator.CanFold(item, out var part) || part == null || part.Folded) return false;
        if (!Tried.Add((item.Pointer, IntPtr.Zero))) return false;
        var fold = ItemManipulator.Fold(part, true, true);
        if (fold.Failed) return false;
        _folded++;
        Do(_controller.TryRunNetworkTransaction(fold, null), c, "folding for");
        return true;
    }

    /// <summary>Tops up a stack of the same thing already in the case. Found in raid and bought ones are kept apart.</summary>
    private static bool Stack(Item item, Case c)
    {
        if (!Plugin.MergeItems.Value || item.StackMaxSize <= 1) return false;
        foreach (var other in Contents(c.Item))
        {
            if (other.Pointer == item.Pointer || other.StringTemplateId != item.StringTemplateId || other.SpawnedInSession != item.SpawnedInSession && item.TryCast<Money>() == null) continue;
            if (other.StackObjectsCount >= other.StackMaxSize || other.PinLockState != EItemPinLockState.Free || !Tried.Add((item.Pointer, other.Pointer))) continue;
            var merge = ItemManipulator.TransferOrMerge(item, other, _controller, true);
            if (merge.Failed) continue;
            _stacked++;
            Do(_controller.TryRunNetworkTransaction(merge, null), c, "stacking in");
            return true;
        }
        return false;
    }

    /// <summary>One step towards room for this item: fold what is inside, then combine stacks, then repack the case once with the game's own sort.</summary>
    private static bool MakeRoom(Case c, Item item)
    {
        if (c.Repacked) return false;
        var inside = Contents(c.Item).ToList();
        foreach (var other in inside)
            if (Fold(other, c)) return true;
        foreach (var other in inside)
            if (other.PinLockState == EItemPinLockState.Free && other.StackObjectsCount < other.StackMaxSize && Stack(other, c)) return true;

        var free = c.Item.Grids.Where(g => g.CheckCompatibility(item)).Select(FreeCells).DefaultIfEmpty(0).Max();
        if (free < Area(item)) return false;
        c.Repacked = true;
        var sort = ItemManipulator.Sort(c.Item, _controller, false);
        if (sort.Failed)
        {
            Plugin.Logger.LogInfo($"[diag] Put away: {c.Name} can't be repacked: {sort.Error?.ToString()}");
            return false;
        }
        _repacked++;
        Plugin.Logger.LogInfo($"[diag] Put away: repacking {c.Name}, {free} free cells, for {Boxes.Name(item)}");
        Do(_controller.TryRunNetworkTransaction(sort, null), c, "repacking");
        return true;
    }

    private static int FreeCells(EFT.InventoryLogic.Grid grid)
    {
        // Each number is how many free cells there are from there to the right; 0 means taken.
        int free = 0, cells = grid.GridWidth * grid.GridHeight;
        for (var i = 0; i < cells; i++) if (grid.Horizontal[i] != 0) free++;
        return free;
    }

    private static int Area(Item item)
    {
        var size = item.CalculateCellSize();
        return size.X * size.Y;
    }
}
