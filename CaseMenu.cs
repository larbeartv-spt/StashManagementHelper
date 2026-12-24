using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace StashManagementHelper;

/// <summary>What you chose for each case with "Sort into here", kept in a file by the case's own id.</summary>
internal static class Choices
{
    internal const string Nothing = "nothing", Collector = "collector";
    private static readonly string FilePath = Path.Combine(BepInEx.Paths.ConfigPath, "com.markosz.stashmanagementhelper.cases.txt");
    private static Dictionary<string, HashSet<string>> _all;

    private static Dictionary<string, HashSet<string>> All
    {
        get
        {
            if (_all != null) return _all;
            var all = new Dictionary<string, HashSet<string>>();
            if (File.Exists(FilePath))
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('=', 2);
                    if (line.StartsWith('#') || parts.Length < 2) continue;
                    all[parts[0].Trim()] = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
                }
            return _all = all;
        }
    }

    /// <summary>Null if nothing was chosen, so the tag or the kind of case decides.</summary>
    internal static HashSet<string> For(Item box) => All.TryGetValue(box.Id, out var kinds) && kinds.Count > 0 ? kinds : null;

    internal static void Set(Item box, IEnumerable<string> kinds)
    {
        var chosen = kinds?.ToHashSet();
        if (chosen == null || chosen.Count == 0) All.Remove(box.Id);
        else All[box.Id] = chosen;
        File.WriteAllLines(FilePath, All.Select(c => $"{c.Key} = {string.Join(", ", c.Value)}")
            .Prepend("# What \"Sort into here\" was set to, by the id of each case. Delete a line to make that case automatic again."));
        Plugin.Logger.LogInfo($"[diag] {Boxes.Name(box)} ({box.Id}) set to: {(chosen == null || chosen.Count == 0 ? "automatic" : string.Join(", ", chosen))}");
    }
}

/// <summary>Adds "Sort into here" to the right-click menu of cases that can hold more than one kind of thing.</summary>
public class CaseMenuPatch : ModulePatch
{
    private static bool _logged;

    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(ItemUiContext), nameof(ItemUiContext.GetItemContextInteractions));

    [PatchPostfix]
    private static void Postfix(ItemContext itemContext, ContextInteractions<EItemInfoButton> __result)
    {
        try
        {
            if (__result == null || itemContext == null || itemContext.ViewType != EItemViewType.Inventory) return;
            var box = itemContext.Item?.TryCast<SimpleContainer>();
            if (box == null || PutAway.OnePurpose(box) || !StashMenu.InOpenStash(box)) return;
            __result.AddDynamicInteraction("SMH_SortIntoHere", "SORT INTO HERE", (Action)(() =>
            {
                try { StashMenu.OpenCase(box); }
                catch (Exception ex) { Plugin.Logger.LogError($"[diag] ERROR opening Sort into here: {ex}"); }
            }));
            if (!_logged) Plugin.Logger.LogInfo("[diag] Added \"Sort into here\" to a case's menu");
            _logged = true;
        }
        catch (Exception ex) { Plugin.LogErrorOnce("adding Sort into here", ex); }
    }
}
