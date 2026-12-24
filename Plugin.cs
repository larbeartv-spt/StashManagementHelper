//
// Stash Management Helper, unofficial port to SPT 5.0 (IL2CPP). MIT, see LICENSE.txt.
// Original: https://github.com/Markosz22/StashManagementHelper
//
// The 4.1 mod hooked ItemManipulator.Sort. This port hooks GridSortPanel.ChangeProgress instead: the
// sort button calls it with true just before sorting and with false once the server has answered.
// Left out: support for the Foldables add-on mod.
//

using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace StashManagementHelper;

public enum SortEnum { Default, Custom }

[Flags]
public enum SortOptions { None = 0, Enabled = 1, Descending = 2 }

[BepInPlugin("com.markosz.stashmanagementhelper", "StashManagementHelper", "0.5.0-spt5.3")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    internal static ConfigEntry<SortEnum> Strategy;
    internal static ConfigEntry<bool> SortTraders, SortOtherContainers, FoldItems, MergeItems, RotateItems, FlipSortDirection;
    internal static ConfigEntry<int> SkipRows;
    internal static ConfigEntry<bool> OpenBoxes;
    internal static ConfigEntry<string> LeaveForSelling;
    private static ConfigEntry<SortOptions> _containerSize, _cellSize, _itemType, _weight, _value;

    public override void Load()
    {
        Logger = Log;

        // Names and defaults match the 4.1 mod, so its settings file carries over.
        const string options = "(1) Options";
        Strategy = Config.Bind(options, "Sorting strategy", SortEnum.Custom, "Changes how items are ordered during sorting.");
        SortTraders = Config.Bind(options, "Sort traders", false, "Apply sorting strategy to trader window.");
        SortOtherContainers = Config.Bind(options, "Sort other containers", false,
            "Also apply fold, merge, and custom order to containers outside the stash (equipped gear, inventory, etc.). Containers inside the stash are always sorted.");
        FoldItems = Config.Bind(options, "Fold items", true, "Fold items to save space.");
        MergeItems = Config.Bind(options, "Merge items", true, "Merge stacking items to save space.");
        RotateItems = Config.Bind(options, "Rotate items", true, "Rotate items for best fit.");
        FlipSortDirection = Config.Bind(options, "Flip sort direction", false, "Start sorting from bottom up.");
        SkipRows = Config.Bind(options, "Skip rows", 0, new ConfigDescription("Skips the first # rows in stash.", new AcceptableValueRange<int>(0, 10)));

        const string strategy = "(2) Custom sorting strategy";
        const SortOptions on = SortOptions.Enabled | SortOptions.Descending;
        _containerSize = Config.Bind(strategy, "Sort by container size", on, "Sort by container size");
        _cellSize = Config.Bind(strategy, "Sort by item size", on, "Sort by item size");
        _itemType = Config.Bind(strategy, "Sort by item type", SortOptions.None, "Sort by item type");
        _weight = Config.Bind(strategy, "Sort by item weight", SortOptions.None, "Sort by item weight");
        _value = Config.Bind(strategy, "Sort by item trader value", SortOptions.None, "Sort by trader value");

        const string putAway = "(3) Put into cases";
        OpenBoxes = Config.Bind(putAway, "Open boxes first", true,
            "Opens loose ammo packs, gifts and sealed weapon cases in the stash before putting things away. Pin or lock one to keep it closed. Ammo packs an open task needs stay closed.");
        LeaveForSelling = Config.Bind(putAway, "Leave out for selling", "",
            "Items that stay loose in the stash so you can sell them. Item names as the game shows them, short or full, separated by commas.");

        TryEnable(new ChangeProgressPatch());
        TryEnable(new ItemSorterPatch());
        TryEnable(new FindFreeSpacePatch());
        TryEnable(new SortPanelShowPatch());
        TryEnable(new CaseMenuPatch());

        ClassInjector.RegisterTypeInIl2Cpp<StashMenuBehaviour>();
        AddComponent<StashMenuBehaviour>();
        Logger.LogInfo($"[diag] Loaded. Strategy {Strategy.Value}, merge {MergeItems.Value}, fold {FoldItems.Value}, rotate {RotateItems.Value}, flip {FlipSortDirection.Value}, skip rows {SkipRows.Value}");
    }

    internal static SortOptions GetSortOption(string name) => name switch
    {
        "ContainerSize" => _containerSize.Value,
        "CellSize" => _cellSize.Value,
        "ItemType" => _itemType.Value,
        "Weight" => _weight.Value,
        "Value" => _value.Value,
        _ => SortOptions.None,
    };

    private static void TryEnable(ModulePatch patch)
    {
        try
        {
            patch.Enable();
            Logger.LogInfo($"[diag] {patch.GetType().Name} enabled");
        }
        catch (Exception ex)
        {
            Logger.LogError($"[diag] {patch.GetType().Name} FAILED to enable: {ex}");
        }
    }

    private static readonly HashSet<string> LoggedErrors = new();

    internal static void LogErrorOnce(string where, Exception ex)
    {
        if (LoggedErrors.Add(where)) Logger.LogError($"[diag] ERROR in {where} (repeats are not logged): {ex}");
    }
}
