using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Utils;

namespace StashManagementHelper;

/// <summary>Which boxes may be opened before putting things away, and how. Opening can't be undone, so anything a task may want closed stays closed.</summary>
internal static class Boxes
{
    /// <summary>Tasks that want an unopened ammo pack, and the packs they take. These stay closed while the task is open.</summary>
    private static readonly Dictionary<string, HashSet<string>> TaskPacks = new()
    {
        ["675c085d59b0575973005f52"] =  // Break the Deal
        [
            "648984e3f09d032aa9399d53", "6570254fcfc010a0f5006a22", "65702554bfc87b3a34093247", "65702558cfc010a0f5006a25",
            "6570255dbfc87b3a3409324a", "65702561cfc010a0f5006a28", "65702566bfc87b3a3409324d", "6769b8e3c1a1466c850658a8",
        ],
        ["674602307e3818d5bb069489"] =  // Hindsight 20/20
        [
            "5737292724597765e5728562", "57372a7f24597766fe0de0c1", "57372ac324597767001bc261", "57372b832459776701014e41",
            "57372bad245977670b7cd242", "57372bd3245977670b7cd243", "57372c21245977670937c6c2", "57372c56245977685e584582",
            "57372c89245977685d4159b1", "57372d1b2459776862260581", "57372d4c245977685a3da2a1", "57372db0245977685d4159b2",
            "5c1260dc86f7746b106e8748", "5c1262a286f7743f8a69aab2", "648983d6b5a2df1c815a04ec", "648984b8d5b4df6140000a1a",
            "6489854673c462723909a14e", "64898602f09d032aa9399d56", "6489875745f9ca4ba51c4808", "648987d673c462723909a151",
            "64ace9f9c4eda9354b0226aa", "64acea16c4eda9354b0226b0", "65702572c5d7d4cb4d078576", "657025cfbfc87b3a34093253",
            "657025dabfc87b3a34093256", "657025ebc5d7d4cb4d078588", "6570900858b315e8b70a8a98", "6579846c1ec1943afb14c15a",
            "6579847c5a0e5879d12f2873",
        ],
    };

    /// <summary>The story's armored case and the two TerraGroup ones a task asks for: never opened here.</summary>
    private static readonly HashSet<string> Never = ["68dfc07da7cfeed3e60204e7", "6ac4e0e576842fabb501d5d0", "6ac4eccad8aa0d51df019974"];

    internal static List<Item> Find(List<Item> items)
    {
        var found = new List<Item>();
        var boxes = items.Where(i => i.PinLockState == EItemPinLockState.Free && !i.QuestItem && (i.TryCast<AmmoBox>() != null || i.TryCast<SingleUseContainer>() != null)).ToList();
        if (boxes.Count == 0) return found;
        var wanted = WantedClosed();
        if (wanted == null)
        {
            Plugin.Logger.LogWarning("[diag] Boxes: couldn't read your tasks, so none are opened");
            return found;
        }
        foreach (var box in boxes)
            if (wanted.Contains(box.StringTemplateId)) Plugin.Logger.LogInfo($"[diag] Boxes: {Name(box)} stays closed, a task wants it");
            else found.Add(box);
        return found;
    }

    /// <summary>Null if the tasks can't be read.</summary>
    private static HashSet<string> WantedClosed()
    {
        var tasks = PatchConstants.BackEndSession?.Profile?.QuestsData;
        if (tasks == null) return null;
        var wanted = new HashSet<string>(Never);
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            if (task == null || task.Status is not (EQuestStatus.AvailableForStart or EQuestStatus.Started)) continue;
            if (TaskPacks.TryGetValue(task.Id.ToString(), out var packs)) wanted.UnionWith(packs);
        }
        return wanted;
    }

    /// <summary>The same calls as "Unload ammo" and "Unpack" in the right-click menu.</summary>
    internal static Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult> Open(Item box, InventoryController controller)
    {
        var ammo = box.TryCast<AmmoBox>();
        return ammo != null ? controller.UnloadAmmoInstantly(ammo, false) : ItemUiContext.Instance.UnpackItem(box);
    }

    internal static string Name(Item item) => LocalizationExtensions.Localized(item.StringTemplateId + " ShortName", EStringCase.None);
}
