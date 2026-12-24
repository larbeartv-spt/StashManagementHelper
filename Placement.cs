using System;
using System.Reflection;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace StashManagementHelper;

/// <summary>Picks a better spot for each item while the stash is being sorted.</summary>
public class FindFreeSpacePatch : ModulePatch
{
    private const string StashGridId = "hideout";

    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Grid), nameof(Grid.FindFreeSpace));

    /// <summary>The game has already found a spot, so the item is allowed here and does fit.</summary>
    [PatchPostfix]
    private static void Postfix(Grid __instance, Item item, ref LocationInGrid __result)
    {
        if (!SortSession.Active) return;
        try
        {
            if (__result is null || __instance.ID != StashGridId || __instance.Contains(item)) return;

            var skipRows = Math.Clamp(Plugin.SkipRows.Value, 0, __instance.GridHeight / 2);
            var flip = Plugin.FlipSortDirection.Value;
            var rotate = Plugin.RotateItems.Value;
            if (!flip && !rotate && skipRows == 0) return;

            var size = item.CalculateCellSize();
            var better = flip
                ? Best(size, rotate, (w, h, r) => FromBottom(__instance, w, h, r, skipRows))
                : FromTop(__instance, size, rotate, skipRows);

            if (better is null || (better.x == __result.x && better.y == __result.y && better.r == __result.r)) return;
            __result = better;
            SortSession.ItemsRearranged++;
        }
        catch (Exception ex) { Plugin.LogErrorOnce("placing items", ex); }
    }

    /// <summary>Tries the item both ways round and takes whichever sits higher.</summary>
    private static LocationInGrid Best(IntVec2 size, bool rotate, Func<int, int, ItemRotation, LocationInGrid> find)
    {
        var upright = find(size.X, size.Y, ItemRotation.Horizontal);
        if (size.X == size.Y || (upright is not null && !rotate)) return upright;

        var turned = find(size.Y, size.X, ItemRotation.Vertical);
        if (upright is null || turned is null) return upright ?? turned;
        return upright.y <= turned.y ? upright : turned;
    }

    private static LocationInGrid FromTop(Grid grid, IntVec2 size, bool rotate, int skipRows)
    {
        LocationInGrid Find(int w, int h, ItemRotation r)
        {
            var spot = grid.FindFreeSpaceInGrid(w, h, r);
            return spot is null || spot.y < skipRows ? null : spot;
        }

        if (skipRows == 0) return Best(size, rotate, Find);

        // Mark the skipped rows as full, then have the game recalculate its free space.
        for (var i = 0; i < skipRows * grid.GridWidth; i++)
        {
            grid.Horizontal[i] = 0;
            grid.Vertical[i] = 0;
        }

        try { return Best(size, rotate, Find); }
        finally { grid.FillSpaceBuffer(); }
    }

    private static LocationInGrid FromBottom(Grid grid, int w, int h, ItemRotation rotation, int skipRows)
    {
        int width = grid.GridWidth, height = grid.GridHeight;

        // Each cell holds how many free cells there are from it rightwards / downwards; -1 means no limit.
        var right = grid.Horizontal;
        var down = grid.Vertical;
        static bool Enough(int free, int needed) => free >= needed || free == -1;

        for (var y = height - h - skipRows; y >= 0; y--)
        {
            for (var x = width - w; x >= 0; x--)
            {
                if (!Enough(right[y * width + x], w)) continue;
                var fits = true;
                for (var i = x; fits && i < x + w; i++) fits = Enough(down[y * width + i], h);
                if (fits) return new LocationInGrid(x, y, rotation);
            }
        }

        return null;
    }
}
