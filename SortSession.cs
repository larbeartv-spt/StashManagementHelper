using System;
using System.Linq;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace StashManagementHelper;

/// <summary>One press of the sort button, from the click to the server's answer.</summary>
internal static class SortSession
{
    // If the game's sort fails part way it never reports that it finished.
    private const float MaxSeconds = 30f;
    private static float _startedAt = -1f;

    /// <summary>Set by the right-click menu: sort by this alone, once.</summary>
    internal static string OneOff;

    internal static int ListsSorted, ItemsRearranged;

    internal static bool Active => _startedAt >= 0f && Time.realtimeSinceStartup - _startedAt < MaxSeconds;

    /// <summary>The stash and everything in it always qualify; other containers are optional.</summary>
    internal static bool Applies(CompoundItem container)
        => container != null && (Plugin.SortOtherContainers.Value || IsInStash(container));

    internal static void Begin(GridSortPanel panel)
    {
        End();
        var container = panel._item;
        if (!Applies(container))
        {
            Plugin.Logger.LogInfo("[diag] Sort pressed on a container outside the stash: left to the game");
            return;
        }

        ListsSorted = ItemsRearranged = 0;
        Plugin.Logger.LogInfo($"[diag] Sort started ({OneOff ?? Plugin.Strategy.Value.ToString()})");

        try { ItemActions.MergeAndFold(container, panel._controller); }
        catch (Exception ex) { Plugin.Logger.LogError($"[diag] Merging or folding failed, sorting anyway: {ex}"); }

        _startedAt = Time.realtimeSinceStartup;
    }

    internal static void End()
    {
        if (_startedAt >= 0f)
            Plugin.Logger.LogInfo($"[diag] Sort finished: ordered {ListsSorted} list(s), rearranged {ItemsRearranged} placement(s)");
        _startedAt = -1f;
    }

    private static bool IsInStash(Item item)
        => item.TryCast<Stash>() != null
           || item.GetAllParentItems(false).ToManagedList().Any(parent => parent.TryCast<Stash>() != null);
}

public class ChangeProgressPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(GridSortPanel), nameof(GridSortPanel.ChangeProgress));

    [PatchPrefix]
    private static void Prefix(GridSortPanel __instance, bool inProgress)
    {
        try
        {
            if (inProgress)
            {
                StashMenu.AddPanel(__instance);
                SortSession.Begin(__instance);
            }
            else
            {
                SortSession.End();
                SortSession.OneOff = null;
            }
        }
        catch (Exception ex) { Plugin.Logger.LogError($"[diag] ERROR starting or ending a sort: {ex}"); }
    }
}
