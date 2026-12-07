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
            ModEntry mod = ModEntry.Instance;
            if (!mod.Config.AllowCredit || !Context.IsWorldReady || !Context.IsMainPlayer)
                return;

            // Stardew 1.6.15 uses ItemStockInformation, not the old int[] stock data.
            if (ReadIntField(__instance, "currency", -1) != 0)
                return;

            ISalable? item = __args.OfType<ISalable>().FirstOrDefault();
            if (item is null)
                return;

            int[]? numericArgs = __args.OfType<int>().ToArray();
            int quantity = numericArgs.FirstOrDefault(v => v > 0);
            if (quantity <= 0)
                quantity = 1;

            int[]? priceData = null;
            int? unitPrice = FindItemPrice(__instance, item);
            if (!unitPrice.HasValue)
            {
                mod.Monitor.Log($"Không đọc được giá của {item.DisplayName} trong cửa hàng; bỏ qua giao dịch mua nợ.", LogLevel.Warn);
                return;
            }

            // Match vanilla ShopMenu's stack-size limit before calculating the cost.
            int maxStack = Math.Max(1, item.GetSalableInstance().maximumStackSize());
            quantity = Math.Min(quantity, maxStack);

            long costLong = (long)Math.Max(0, unitPrice.Value) * quantity;
            if (costLong <= 0 || costLong <= Game1.player.Money || costLong > int.MaxValue)
                return;

            int cost = (int)costLong;
            Farmer farmer = Game1.player;

            __state.Farmer = farmer;
            __state.OriginalMoney = farmer.Money;
            __state.InjectedMoney = cost;
            __state.Cost = cost;
            __state.Seller = ReadSellerName(__instance);
            __state.ItemName = item.DisplayName ?? item.Name ?? "Hàng hóa";
            __state.Active = true;

            // Let the vanilla purchase routine run normally; it will still validate stock,
            // CanBuyItem and any required trade items.
            farmer.Money = cost;
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi chuẩn bị mua nợ: {ex}", LogLevel.Error);
            __state.Active = false;
        }
    }

    public static void Postfix(PurchaseState __state)
    {
        if (!__state.Active || __state.Farmer is null)
            return;

        try
        {
            Farmer farmer = __state.Farmer;

            // If vanilla didn't charge the injected amount, the purchase didn't complete.
            if (farmer.Money == __state.InjectedMoney)
            {
                farmer.Money = __state.OriginalMoney;
                return;
            }

            int shortfall = Math.Max(0, __state.Cost - __state.OriginalMoney);
            farmer.Money = Math.Max(0, __state.OriginalMoney - __state.Cost);

            if (shortfall > 0)
                ModEntry.Instance.AddDebt(__state.Seller, __state.ItemName, shortfall);
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi hoàn tất mua nợ: {ex}", LogLevel.Error);
        }
    }

    private static int? FindItemPrice(ShopMenu menu, ISalable item)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo? field = typeof(ShopMenu).GetField("itemPriceAndStock", flags);
        if (field?.GetValue(menu) is not IDictionary dict)
            return null;

        foreach (DictionaryEntry entry in dict)
        {
            if (!ReferenceEquals(entry.Key, item) || entry.Value is null)
                continue;

            // Stardew Valley 1.6.15 stores ItemStockInformation values with a Price field.
            Type stockType = entry.Value.GetType();
            object? rawPrice = stockType.GetField("Price", flags)?.GetValue(entry.Value)
                ?? stockType.GetProperty("Price", flags)?.GetValue(entry.Value);

            if (rawPrice is not null)
                return Convert.ToInt32(rawPrice);
        }

        return null;
    }

    private static string ReadSellerName(ShopMenu menu)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object? seller = typeof(ShopMenu).GetField("portraitPerson", flags)?.GetValue(menu)
            ?? typeof(ShopMenu).GetProperty("portraitPerson", flags)?.GetValue(menu);

        if (seller is null)
            return "Cửa hàng";

        object? displayName = seller.GetType().GetProperty("DisplayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetProperty("displayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetField("displayName", flags)?.GetValue(seller);

        return displayName?.ToString() ?? "Cửa hàng";
    }

    private static int ReadIntField(object instance, string name, int fallback)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo? field = instance.GetType().GetField(name, flags);
        return field?.GetValue(instance) is int value ? value : fallback;
    }
}
