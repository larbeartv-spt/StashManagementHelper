using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using EFT.Trading;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Utils;

namespace StashManagementHelper;

/// <summary>What traders would pay. Their price lists are fetched the first time they are needed.</summary>
internal static class TraderPrices
{
    private static readonly List<(Trader Trader, Il2CppSystem.Threading.Tasks.Task<Comfort.Common.Result<EFT.SupplyData>> Task)> Loading = new();

    private static List<Trader> Traders()
        => PatchConstants.BackEndSession.Traders.ToManagedList().Where(t => !t.Settings.AvailableInRaid).ToList();

    internal static void StartLoading()
    {
        Loading.Clear();
        foreach (var trader in Traders().Where(t => t._supplyData == null))
            Loading.Add((trader, PatchConstants.BackEndSession.GetSupplyData(trader.Id)));
        Plugin.Logger.LogInfo($"[diag] Asked the server for {Loading.Count} trader price list(s)");
    }

    /// <summary>True once every list has arrived.</summary>
    internal static bool FinishedLoading()
    {
        if (Loading.Any(l => !l.Task.IsCompleted)) return false;

        foreach (var (trader, task) in Loading)
        {
            if (task.IsFaulted || task.IsCanceled) continue;
            var prices = task.Result?.Value;
            if (prices != null && trader._supplyData == null) trader._supplyData = prices;
        }

        Loading.Clear();
        Plugin.Logger.LogInfo($"[diag] Trader price lists ready for {Traders().Count(t => t._supplyData != null)} trader(s)");
        return true;
    }

    /// <summary>The best offer, in roubles.</summary>
    internal static double Best(Item item)
    {
        var best = 0d;
        foreach (var trader in Traders())
        {
            if (trader._supplyData == null) continue;
            var price = Amount(trader.GetUserItemPrice(item));
            if (price <= 0) continue;

            var courses = trader._supplyData.CurrencyCourses;
            var currency = CurrencyId(trader.Settings.Currency);
            var course = courses != null && courses.ContainsKey(currency) ? courses[currency] : 1d;
            best = Math.Max(best, price * course);
        }

        return best;
    }

    private static string CurrencyId(ECurrencyType currency) => currency.ToString() switch
    {
        "USD" => "5696686a4bdc2da3298b456a",
        "EUR" => "569668774bdc2da2298b4568",
        "GP" => "5d235b4d86f7742e017bc88a",
        _ => "5449016a4bdc2d6f028b456f",
    };

    /// <summary>The runtime hands back a "maybe" value as the bare value inside it, or as nothing at all.</summary>
    private static int Amount(Il2CppSystem.Nullable<Trader.ItemPrice> price)
    {
        if (price == null || price.Pointer == IntPtr.Zero) return 0;
        if (IL2CPP.il2cpp_object_get_class(price.Pointer) == Il2CppClassPointerStore<Trader.ItemPrice>.NativeClassPtr)
            return new Trader.ItemPrice(price.Pointer).Amount;
        return price.HasValue ? price.Value.Amount : 0;
    }
}
