using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System.Collections;
using System.Reflection;

namespace BuyOnCredit;

internal static class ShopPurchasePatch
{
    internal sealed class PurchaseState
    {
        public Farmer? Farmer;
        public int OriginalMoney;
        public int InjectedMoney;
        public int Cost;
        public string Seller = "Cửa hàng";
        public string ItemName = "Hàng hóa";
        public bool Active;
    }

    public static void Prefix(ShopMenu __instance, object[] __args, out PurchaseState __state)
    {
        __state = new PurchaseState();
        try
        {
            var mod = ModEntry.Instance;
            if (!mod.Config.AllowCredit || !Context.IsWorldReady || !Context.IsMainPlayer) return;

            int currency = ReadIntField(__instance, "currency", 0);
            if (currency != 0) return;

            Farmer farmer = __args.OfType<Farmer>().FirstOrDefault() ?? Game1.player;
            ISalable? item = __args.OfType<ISalable>().FirstOrDefault();
            if (item is null) return;

            int[]? values = FindPriceStock(__instance, item);
            if (values is null || values.Length == 0) return;
            int price = Math.Max(0, values[0]);
            int quantity = __args.OfType<int>().FirstOrDefault(v => v > 0);
            if (quantity <= 0) quantity = 1;

            long costLong = (long)price * quantity;
            if (costLong <= farmer.Money || costLong <= 0 || costLong > int.MaxValue) return;

            int cost = (int)costLong;
            __state.Farmer = farmer;
            __state.OriginalMoney = farmer.Money;
            __state.InjectedMoney = cost;
            __state.Cost = cost;
            __state.Seller = ReadSellerName(__instance);
            __state.ItemName = item.DisplayName ?? item.Name ?? "Hàng hóa";
            __state.Active = true;
            farmer.Money = cost;
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi chuẩn bị mua nợ: {ex}", LogLevel.Warn);
            __state.Active = false;
        }
    }

    public static void Postfix(PurchaseState __state)
    {
        if (!__state.Active || __state.Farmer is null) return;
        try
        {
            Farmer farmer = __state.Farmer;
            if (farmer.Money == __state.InjectedMoney)
            {
                farmer.Money = __state.OriginalMoney;
                return;
            }

            int shortfall = Math.Max(0, __state.Cost - __state.OriginalMoney);
            farmer.Money = Math.Max(0, __state.OriginalMoney - __state.Cost);
            ModEntry.Instance.AddDebt(__state.Seller, __state.ItemName, shortfall);
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi hoàn tất mua nợ: {ex}", LogLevel.Error);
        }
    }

    private static string ReadSellerName(ShopMenu menu)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object? seller = typeof(ShopMenu).GetField("portraitPerson", flags)?.GetValue(menu)
            ?? typeof(ShopMenu).GetProperty("portraitPerson", flags)?.GetValue(menu);
        if (seller is null) return "Cửa hàng";

        var displayName = seller.GetType().GetProperty("DisplayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetProperty("displayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetField("displayName", flags)?.GetValue(seller);
        return displayName?.ToString() ?? "Cửa hàng";
    }

    private static int[]? FindPriceStock(ShopMenu menu, ISalable item)
    {
        FieldInfo? field = typeof(ShopMenu).GetField("itemPriceAndStock",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(menu) is not IDictionary dict) return null;
        foreach (DictionaryEntry entry in dict)
            if (ReferenceEquals(entry.Key, item) && entry.Value is int[] data) return data;
        return null;
    }

    private static int ReadIntField(object instance, string name, int fallback)
    {
        FieldInfo? field = instance.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return field?.GetValue(instance) is int value ? value : fallback;
    }
}