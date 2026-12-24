using System.Linq;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Il2Cpp;

namespace StashManagementHelper;

/// <summary>Merges stacks and folds items, through the same calls the game's own menus use.</summary>
internal static class ItemActions
{
    private const int MaxMergesPerGroup = 4096;

    internal static void MergeAndFold(CompoundItem container, InventoryController controller)
    {
        int merged = 0, folded = 0;
        foreach (var grid in container.Grids)
        {
            if (Plugin.MergeItems.Value) merged += Merge(grid, controller);
            if (Plugin.FoldItems.Value) folded += Fold(grid, controller);
        }

        Plugin.Logger.LogInfo($"[diag] Merged {merged} stack(s), folded {folded} item(s)");
    }

    private static int Merge(Grid grid, InventoryController controller)
    {
        var done = 0;
        var groups = grid.Items.ToManagedList()
            .Where(i => i.StackObjectsCount < i.StackMaxSize && IsFree(i) && i.Owner != null)
            .GroupBy(i => (i.StringTemplateId, i.SpawnedInSession))
            .Where(g => g.Count() > 1)
            .ToList();

        foreach (var group in groups)
        {
            for (var n = 0; n < MaxMergesPerGroup; n++)
            {
                var stacks = group.Where(i => i.StackObjectsCount > 0 && i.StackObjectsCount < i.StackMaxSize && IsFree(i))
                    .OrderByDescending(i => i.StackObjectsCount)
                    .ToList();
                if (stacks.Count < 2) break;

                Item target = stacks[0], source = stacks[^1];
                int sourceCount = source.StackObjectsCount, targetCount = target.StackObjectsCount;
                var result = ItemManipulator.TransferOrMerge(source, target, controller, true);
                if (result.Failed)
                {
                    Plugin.Logger.LogInfo($"[diag] The game refused a merge: {result.Error?.ToString()}");
                    break;
                }

                if (!Run(controller, result)) break;
                if (source.StackObjectsCount == sourceCount && target.StackObjectsCount == targetCount) break;
                done++;
            }
        }

        return done;
    }

    private static int Fold(Grid grid, InventoryController controller)
    {
        var done = 0;
        foreach (var item in grid.Items.ToManagedList())
        {
            if (!IsFree(item) || !ItemManipulator.CanFold(item, out var foldable) || foldable == null || foldable.Folded) continue;

            var result = ItemManipulator.Fold(foldable, true, true);
            if (!result.Failed && Run(controller, result)) done++;
        }

        return done;
    }

    /// <summary>The game's sort leaves pinned and locked items alone, so this does too.</summary>
    private static bool IsFree(Item item)
        => item.PinLockState == EItemPinLockState.Free && !ItemManipulator.HasLockedContent(item, out _);

    /// <summary>Never waits: blocking here would freeze the game.</summary>
    private static bool Run(InventoryController controller, OperationResult operation)
    {
        var task = controller.TryRunNetworkTransaction(operation, null);
        if (task == null || !task.IsCompleted)
        {
            Plugin.Logger.LogWarning("[diag] An inventory change did not finish at once; stopping that group");
            return false;
        }

        if (task.IsFaulted || task.Result == null || task.Result.Failed)
        {
            Plugin.Logger.LogWarning($"[diag] An inventory change failed: {(task.IsFaulted ? "exception" : task.Result?.Error)}");
            return false;
        }

        return true;
    }
}
