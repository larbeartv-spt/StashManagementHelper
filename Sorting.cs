using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Patching;

namespace StashManagementHelper;

public class ItemSorterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(ItemSorter), nameof(ItemSorter.Sort));

    [PatchPostfix]
    private static void Postfix(Il2CppSystem.Collections.Generic.List<Item> __result)
    {
        try
        {
            if (__result == null || __result.Count < 2) return;
            if (Plugin.Strategy.Value != SortEnum.Custom && SortSession.OneOff == null) return;
            if (!SortSession.Active && (!Plugin.SortTraders.Value || __result[0]?.Owner?.OwnerType != EOwnerType.Trader)) return;

            // Work everything out first, so an error leaves the game's own order untouched.
            var items = new List<Item>(__result.Count);
            for (var i = 0; i < __result.Count; i++) items.Add(__result[i]);
            var sorted = Sorting.Sort(items);
            if (sorted.Count != items.Count) throw new InvalidOperationException("sorting changed the number of items");
            for (var i = 0; i < sorted.Count; i++) __result[i] = sorted[i];

            if (!SortSession.Active) return;
            SortSession.ListsSorted++;
            if (SortSession.ListsSorted == 1) Plugin.Logger.LogInfo($"[diag] Ordered {sorted.Count} items by {Sorting.Describe()}");
        }
        catch (Exception ex) { Plugin.LogErrorOnce("ordering items", ex); }
    }
}

internal static class Sorting
{
    private static List<string> _criteria = ["ContainerSize", "CellSize", "ItemType", "Weight", "Value"];

    /// <summary>The first match wins: special scopes are also mods, and so on. Same order as the 4.1 mod.</summary>
    private static readonly (string Type, Func<Item, bool> Matches)[] Matchers =
    [
        ("NightAndThermalVision", i => Is<SpecialScope>(i) || Is<SpecialWeapon>(i)),
        ("Armor", Is<Armor>), ("BallisticPlates", Is<ArmorPlate>), ("Eyewear", Is<Visors>), ("Headgear", Is<Headwear>),
        ("HeadgearArmor", Is<ArmoredEquipment>), ("Melee", Is<Knife>), ("Weapons", Is<Weapon>), ("Magazines", Is<Magazine>),
        ("Ammo", i => Is<Ammo>(i) || Is<AmmoBox>(i)), ("Meds", Is<Meds>), ("Food", Is<Food>), ("Drink", Is<Drink>),
        ("Mods", Is<Mod>), ("Grenades", Is<ThrowWeap>), ("Barter", Is<BarterItem>), ("Rigs", Is<Vest>),
        ("Facecovers", Is<FaceCover>), ("Headsets", Is<Headphones>), ("Keys", Is<Key>), ("Containers", Is<SimpleContainer>),
        ("Backpacks", Is<Backpack>), ("RepairKits", Is<RepairKit>), ("SpecialEquipment", Is<SpecItem>), ("Money", Is<Money>),
        ("Info", Is<Info>), ("Armband", Is<ArmBand>),
    ];

    private static List<string> _typeOrder =
    [
        "Ammo", "Grenades", "Magazines", "Weapons", "Headgear", "HeadgearArmor", "Facecovers", "Rigs", "NightAndThermalVision",
        "Eyewear", "Melee", "Meds", "Food", "Drink", "Mods", "RepairKits", "SpecialEquipment", "Barter", "Keys", "Money", "Armor",
        "Info", "Backpacks", "Headsets", "Containers", "BallisticPlates", "Armband",
    ];

    private static readonly Dictionary<IntPtr, int> TypeRanks = new();
    private static DateTime _configRead;

    private static bool Is<T>(Item item) where T : Item => item.TryCast<T>() != null;

    internal static string Describe()
        => string.Join(", then ", Criteria().Select(c => c.Name + (c.Descending ? " (descending)" : "")));

    private static List<(string Name, bool Descending)> Criteria()
    {
        if (SortSession.OneOff != null) return [(SortSession.OneOff, true)];
        return _criteria.Select(name => (Name: name, Option: Plugin.GetSortOption(name)))
            .Where(c => c.Option.HasFlag(SortOptions.Enabled))
            .Select(c => (c.Name, c.Option.HasFlag(SortOptions.Descending)))
            .ToList();
    }

    internal static List<Item> Sort(List<Item> items)
    {
        ReadConfig();

        // These sorts are stable, so going from the least to the most important rule gives the combined order.
        var criteria = Criteria();
        var order = Enumerable.Range(0, items.Count).ToList();
        for (var i = criteria.Count - 1; i >= 0; i--)
        {
            var keys = items.Select(Key(criteria[i].Name)).ToArray();
            order = (criteria[i].Descending ? order.OrderByDescending(n => keys[n]) : order.OrderBy(n => keys[n])).ToList();
        }

        return order.Select(n => items[n]).ToList();
    }

    private static Func<Item, double> Key(string name) => name switch
    {
        "ContainerSize" => ContainerSize,
        "CellSize" => item => { var size = item.CalculateCellSize(); return size.X * size.Y; },
        "ItemType" => item => TypeRank(item),
        "Weight" => item => item.TotalWeight,
        "Value" => TraderPrices.Best,
        _ => _ => 0d,
    };

    /// <summary>The kind of item, in the words customSortConfig.json uses; null if it has none.</summary>
    internal static string TypeName(Item item) => Matchers.FirstOrDefault(m => m.Matches(item)).Type;

    private static int TypeRank(Item item)
    {
        var type = IL2CPP.il2cpp_object_get_class(item.Pointer);
        if (TypeRanks.TryGetValue(type, out var rank)) return rank;

        var name = TypeName(item);
        rank = name == null ? -1 : _typeOrder.IndexOf(name);
        if (rank < 0) rank = _typeOrder.Count + 100;
        return TypeRanks[type] = rank;
    }

    private static double ContainerSize(Item item)
    {
        var attributes = item.Attributes;
        if (attributes == null) return -1;

        var wanted = Il2CppClassPointerStore<EItemAttributeId>.NativeClassPtr;
        for (var i = 0; i < attributes.Count; i++)
        {
            // Id can be any enum type, so check the type before comparing the number.
            var id = attributes[i]?.Id;
            if (id == null || IL2CPP.il2cpp_object_get_class(id.Pointer) != wanted) continue;
            if (Marshal.ReadInt32(IL2CPP.il2cpp_object_unbox(id.Pointer)) != (int)EItemAttributeId.ContainerSize) continue;

            var size = attributes[i].Base;
            return size == null ? -1 : size.Invoke();
        }

        return -1;
    }

    private static void ReadConfig()
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "", "customSortConfig.json");
            if (!File.Exists(path))
            {
                var defaults = new Dictionary<string, List<string>> { ["sortOrder"] = _criteria, ["itemTypeOrder"] = _typeOrder };
                File.WriteAllText(path, JsonSerializer.Serialize(defaults, new JsonSerializerOptions { WriteIndented = true }));
            }

            var written = File.GetLastWriteTimeUtc(path);
            if (written == _configRead) return;
            _configRead = written;

            var config = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(path));
            if (config.TryGetValue("sortOrder", out var sortOrder) && sortOrder != null) _criteria = sortOrder;
            if (config.TryGetValue("itemTypeOrder", out var typeOrder) && typeOrder != null)
            {
                var known = Matchers.Select(m => m.Type).ToHashSet();
                foreach (var bad in typeOrder.Where(t => !known.Contains(t)))
                    Plugin.Logger.LogWarning($"Unknown item type in customSortConfig.json: {bad}");
                _typeOrder = typeOrder.Where(known.Contains).Concat(known.Except(typeOrder)).ToList();
            }

            TypeRanks.Clear();
            Plugin.Logger.LogInfo("[diag] Read customSortConfig.json");
        }
        catch (Exception ex) { Plugin.LogErrorOnce("reading customSortConfig.json", ex); }
    }
}
