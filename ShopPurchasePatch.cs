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
        public int Currency;
        public int OriginalBalance;
        public int InjectedBalance;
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

            int currency = ReadIntField(__instance, "currency", -1);
            // Supported vanilla numeric currencies: 0 gold, 1 festival tokens, 4 Qi Gems.
            // Casino currency (2) and barter/trade-item currency (3) are intentionally excluded.
            if (currency is not (0 or 1 or 4))
                return;

            ISalable? item = __args.OfType<ISalable>().FirstOrDefault();
            if (item is null) return;

            ISalable? heldItem = __args.OfType<ISalable>().Skip(1).FirstOrDefault();

            int quantity = __args.OfType<int>().FirstOrDefault(v => v > 0);
            if (quantity <= 0) quantity = 1;

            quantity = Math.Min(quantity, Math.Max(1, item.GetSalableInstance().maximumStackSize()));

            // Vanilla reduces stockToBuy when the player is holding a compatible stack.
            // Match that calculation before estimating the credit amount, otherwise debt
            // could be recorded for items which don't actually fit in the held stack.
            if (heldItem is not null)
            {
                if (!heldItem.canStackWith(item))
                    return;

                int itemStack = Math.Max(1, item.Stack);
                int remainingCapacity = Math.Max(0, heldItem.maximumStackSize() - heldItem.Stack);
                quantity = Math.Min(quantity, remainingCapacity / itemStack);
                if (quantity <= 0)
                    return;
            }

            int? unitPrice = FindItemPrice(__instance, item);
            if (!unitPrice.HasValue)
            {
                mod.Monitor.Log($"Không đọc được giá của {item.DisplayName} trong cửa hàng; bỏ qua giao dịch mua nợ.", LogLevel.Warn);
                return;
            }

            long costLong = (long)Math.Max(0, unitPrice.Value) * quantity;
            if (costLong <= 0 || costLong > int.MaxValue) return;

            Farmer farmer = Game1.player;
            int balance = GetCurrencyBalance(farmer, currency);
            if (costLong <= balance) return;

            int cost = (int)costLong;
            __state.Farmer = farmer;
            __state.Currency = currency;
            __state.OriginalBalance = balance;
            __state.InjectedBalance = cost;
            __state.Cost = cost;
            __state.Seller = ReadSellerName(__instance);
            __state.ItemName = item.DisplayName ?? item.Name ?? "Hàng hóa";
            __state.Active = true;

            // Temporarily top up the exact currency so vanilla validates and charges normally.
            AdjustCurrency(farmer, currency, cost - balance);
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi chuẩn bị mua nợ: {ex}", LogLevel.Error);
            __state.Active = false;
        }
    }

    public static void Postfix(PurchaseState __state)
    {
        if (!__state.Active || __state.Farmer is null) return;
        try
        {
            Farmer farmer = __state.Farmer;
            int current = GetCurrencyBalance(farmer, __state.Currency);

            // If vanilla didn't charge, restore the original balance and don't create debt.
            if (current == __state.InjectedBalance)
            {
                AdjustCurrency(farmer, __state.Currency, __state.OriginalBalance - current);
                return;
            }

            // Vanilla charged successfully. Keep any original balance left, never a negative balance.
            int desired = Math.Max(0, __state.OriginalBalance - __state.Cost);
            AdjustCurrency(farmer, __state.Currency, desired - current);

            int shortfall = Math.Max(0, __state.Cost - __state.OriginalBalance);
            if (shortfall > 0)
                ModEntry.Instance.AddDebt(__state.Seller, __state.ItemName, shortfall, __state.Currency);
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Lỗi hoàn tất mua nợ: {ex}", LogLevel.Error);
        }
    }

    private static int GetCurrencyBalance(Farmer farmer, int currency)
    {
        MethodInfo? method = typeof(ShopMenu).GetMethod("getPlayerCurrencyAmount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (method is null) throw new MissingMethodException("ShopMenu.getPlayerCurrencyAmount");
        return Convert.ToInt32(method.Invoke(null, new object[] { farmer, currency }));
    }

    private static void AdjustCurrency(Farmer farmer, int currency, int amount)
    {
        MethodInfo? method = typeof(ShopMenu).GetMethod("chargePlayer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (method is null) throw new MissingMethodException("ShopMenu.chargePlayer");
        method.Invoke(null, new object[] { farmer, currency, -amount });
    }

    private static int? FindItemPrice(ShopMenu menu, ISalable item)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo? field = typeof(ShopMenu).GetField("itemPriceAndStock", flags);
        if (field?.GetValue(menu) is not IDictionary dict) return null;
        foreach (DictionaryEntry entry in dict)
        {
            if (!ReferenceEquals(entry.Key, item) || entry.Value is null) continue;
            Type type = entry.Value.GetType();
            object? value = type.GetField("Price", flags)?.GetValue(entry.Value)
                ?? type.GetProperty("Price", flags)?.GetValue(entry.Value);
            if (value is not null) return Convert.ToInt32(value);
        }
        return null;
    }

    private static string ReadSellerName(ShopMenu menu)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object? seller = typeof(ShopMenu).GetField("portraitPerson", flags)?.GetValue(menu)
            ?? typeof(ShopMenu).GetProperty("portraitPerson", flags)?.GetValue(menu);
        if (seller is null) return "Cửa hàng";
        object? name = seller.GetType().GetProperty("DisplayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetProperty("displayName", flags)?.GetValue(seller)
            ?? seller.GetType().GetField("displayName", flags)?.GetValue(seller);
        return name?.ToString() ?? "Cửa hàng";
    }

    private static int ReadIntField(object instance, string name, int fallback)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo? field = instance.GetType().GetField(name, flags);
        return field?.GetValue(instance) is int value ? value : fallback;
    }
}