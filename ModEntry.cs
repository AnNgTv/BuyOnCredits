using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace BuyOnCredit;

internal sealed class ModEntry : Mod
{
    internal static ModEntry Instance { get; private set; } = null!;
    internal ModConfig Config { get; private set; } = new();
    internal CreditSaveData SaveData { get; private set; } = new();
    private const string SaveKey = "credit-data";
    private const string SupportUrl = "https://discord.gg/5KvDH4UJcZ";

    public override void Entry(IModHelper helper)
    {
        Instance = this;
        Config = helper.ReadConfig<ModConfig>();
        Config.DailyInterestPercent = Math.Clamp(Config.DailyInterestPercent, 0, 100);
        Config.DueDays = Math.Clamp(Config.DueDays, 1, 112);
        helper.Events.GameLoop.SaveLoaded += (_, _) =>
        {
            SaveData = helper.Data.ReadSaveData<CreditSaveData>(SaveKey) ?? new CreditSaveData();
            SaveData.Debts ??= new();
            SaveData.ShownMilestones ??= new();
            SaveData.TotalOwedByCurrency ??= new();
            if (SaveData.TotalOwedByCurrency.Count == 0 && SaveData.TotalOwedEver > 0)
                SaveData.TotalOwedByCurrency[0] = SaveData.TotalOwedEver;
            foreach (var group in SaveData.Debts.GroupBy(d => d.CurrencyType))
                if (!SaveData.TotalOwedByCurrency.ContainsKey(group.Key))
                    SaveData.TotalOwedByCurrency[group.Key] = group.Sum(d => d.Balance + d.PaidAmount);
        };
        helper.Events.GameLoop.Saving += (_, _) => { if (Context.IsMainPlayer) helper.Data.WriteSaveData(SaveKey, SaveData); };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => SaveData = new CreditSaveData();
        helper.Events.GameLoop.DayStarted += (_, _) => { ApplyDailyInterest(); ShowDueReminder(); };
        helper.Events.Input.ButtonPressed += (_, e) =>
        {
            if (Context.IsWorldReady && Config.OpenDebtKey.JustPressed())
            { helper.Input.Suppress(e.Button); Game1.drawObjectDialogue(BuildDebtSummary()); }
        };
        helper.ConsoleCommands.Add("no", "Mua Nợ: no xem | no tra <loại tiền> <số lượng> | no trahet <loại tiền> | no hotro", CommandCredit);
        var harmony = new Harmony(ModManifest.UniqueID);
        var target = AccessTools.Method(typeof(StardewValley.Menus.ShopMenu), "tryToPurchaseItem");
        if (target is null) Monitor.Log("Không tìm thấy ShopMenu.tryToPurchaseItem; tính năng mua nợ chưa hoạt động.", LogLevel.Error);
        else harmony.Patch(target, prefix: new HarmonyMethod(typeof(ShopPurchasePatch), nameof(ShopPurchasePatch.Prefix)),
            postfix: new HarmonyMethod(typeof(ShopPurchasePatch), nameof(ShopPurchasePatch.Postfix)));
        Monitor.Log("Mua Nợ đã nạp. Hỗ trợ vàng, điểm lễ hội, xu sòng bạc và Qi Gems trong cửa hàng tương thích.", LogLevel.Info);
    }

    private void ApplyDailyInterest()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer) return;
        int today = Game1.Date.TotalDays;
        if (SaveData.LastInterestDay == today) return;
        foreach (DebtEntry debt in SaveData.Debts.Where(d => d.Balance > 0))
        {
            bool overdue = today > debt.DueDay;
            bool charge = (overdue && Config.ApplyInterestAfterDueDate) || (!overdue && Config.ApplyInterestBeforeDueDate);
            if (charge && Config.DailyInterestPercent > 0)
            {
                decimal added = Math.Ceiling(debt.Balance * (decimal)(Config.DailyInterestPercent / 100d));
                debt.Interest += added;
                SaveData.TotalOwedByCurrency[debt.CurrencyType] = SaveData.TotalOwedByCurrency.GetValueOrDefault(debt.CurrencyType) + added;
            }
        }
        SaveData.LastInterestDay = today;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
    }

    private void ShowDueReminder()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer || !Config.ShowDueReminders) return;
        int today = Game1.Date.TotalDays;
        int due = SaveData.Debts.Count(d => d.Balance > 0 && d.DueDay == today);
        int overdue = SaveData.Debts.Count(d => d.Balance > 0 && d.DueDay < today);
        if (due > 0) Game1.addHUDMessage(new HUDMessage($"Mua Nợ: {due} khoản đến hạn hôm nay!", HUDMessage.newQuest_type));
        else if (overdue > 0) Game1.addHUDMessage(new HUDMessage($"Mua Nợ: {overdue} khoản đang quá hạn.", HUDMessage.error_type));
    }

    private void CommandCredit(string command, string[] args)
    {
        if (!Context.IsWorldReady) return;
        if (args.Length == 0 || args[0].Equals("xem", StringComparison.OrdinalIgnoreCase))
        { Game1.drawObjectDialogue(BuildDebtSummary()); return; }
        if (args[0].Equals("hotro", StringComparison.OrdinalIgnoreCase))
        { Game1.drawObjectDialogue($"Hỗ trợ BuyOnCredits:\n{SupportUrl}"); return; }

        if (args[0].Equals("trahet", StringComparison.OrdinalIgnoreCase) && args.Length >= 2 && TryParseCurrency(args[1], out int allCurrency))
        { PayDebt(int.MaxValue, allCurrency); return; }

        if (args[0].Equals("tra", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Length == 2 && int.TryParse(args[1], out int goldAmount) && goldAmount > 0)
            { PayDebt(goldAmount, 0); return; }
            if (args.Length >= 3 && TryParseCurrency(args[1], out int currency) && int.TryParse(args[2], out int amount) && amount > 0)
            { PayDebt(amount, currency); return; }
        }
        Monitor.Log("Cú pháp: /no xem | /no tra <loại tiền> <số lượng> | /no trahet <loại tiền> | /no hotro. Loại: vang, lehoi, casino, qi.", LogLevel.Info);
    }

    private static bool TryParseCurrency(string value, out int currency)
    {
        switch (value.ToLowerInvariant())
        {
            case "vang": case "gold": case "0": currency = 0; return true;
            case "lehoi": case "festival": case "1": currency = 1; return true;
            case "casino": case "xu": case "clubcoins": case "2": currency = 2; return true;
            case "qi": case "qigem": case "qigems": case "4": currency = 4; return true;
            default: currency = -1; return false;
        }
    }

    internal static string CurrencyName(int currency) => currency switch
    {
        0 => "vàng", 1 => "điểm lễ hội", 2 => "xu sòng bạc", 4 => "Qi Gems", _ => $"tiền tệ #{currency}"
    };

    private void PayDebt(int requested, int currency)
    {
        int available = StardewValley.Menus.ShopMenu.getPlayerCurrencyAmount(Game1.player, currency);
        decimal debtTotal = TotalDebt(currency);
        int payment = (int)Math.Min(Math.Min((long)requested, available), Math.Min(int.MaxValue, Math.Ceiling(debtTotal)));
        if (payment <= 0) { Game1.drawObjectDialogue($"Không có nợ {CurrencyName(currency)} cần trả hoặc bạn không đủ số dư."); return; }

        decimal remaining = payment;
        foreach (DebtEntry debt in SaveData.Debts.Where(d => d.CurrencyType == currency && d.Balance > 0).OrderBy(d => d.DueDay).ThenBy(d => d.CreatedDay).ToList())
        {
            decimal interestPaid = Math.Min(debt.Interest, remaining);
            debt.Interest -= interestPaid; debt.PaidAmount += interestPaid; remaining -= interestPaid;
            decimal principalPaid = Math.Min(debt.Principal, remaining);
            debt.Principal -= principalPaid; debt.PaidAmount += principalPaid; remaining -= principalPaid;
            if (remaining <= 0) break;
        }
        StardewValley.Menus.ShopMenu.chargePlayer(Game1.player, currency, payment);
        SaveData.TotalPaid += payment;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
        CheckMilestones(currency);
        Game1.drawObjectDialogue($"Đã thanh toán {payment:N0} {CurrencyName(currency)}.\nDư nợ: {TotalDebt(currency):N0} {CurrencyName(currency)}.\nTiến trình: {ProgressPercent(currency)}%");
    }

    private void CheckMilestones(int currency)
    {
        int progress = ProgressPercent(currency);
        foreach (int milestone in new[] { 25, 50, 75, 100 })
        {
            int key = currency * 1000 + milestone;
            if (progress >= milestone && !SaveData.ShownMilestones.Contains(key))
            {
                SaveData.ShownMilestones.Add(key);
                Game1.addHUDMessage(new HUDMessage($"Mua Nợ ({CurrencyName(currency)}): đạt {milestone}% tiến trình!", HUDMessage.newQuest_type));
            }
        }
    }

    internal decimal TotalDebt(int currency) => SaveData.Debts.Where(d => d.CurrencyType == currency).Sum(d => d.Balance);
    internal int ProgressPercent(int currency)
    {
        decimal total = SaveData.TotalOwedByCurrency.GetValueOrDefault(currency);
        if (total <= 0) return 0;
        decimal paid = SaveData.Debts.Where(d => d.CurrencyType == currency).Sum(d => d.PaidAmount);
        return (int)Math.Clamp(Math.Floor(paid / total * 100m), 0m, 100m);
    }

    internal void AddDebt(string seller, string item, int amount, int currency)
    {
        if (amount <= 0 || !Context.IsMainPlayer) return;
        int day = Game1.Date.TotalDays;
        SaveData.Debts.Add(new DebtEntry { Seller = seller, ItemName = item, CurrencyType = currency, Principal = amount, OriginalPrincipal = amount, CreatedDay = day, DueDay = day + Config.DueDays });
        SaveData.TotalOwedByCurrency[currency] = SaveData.TotalOwedByCurrency.GetValueOrDefault(currency) + amount;
        SaveData.TotalOwedEver += amount;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
        Monitor.Log($"Ghi nợ {amount:N0} {CurrencyName(currency)} tại {seller}; hạn trả sau {Config.DueDays} ngày.", LogLevel.Info);
    }

    private string BuildDebtSummary()
    {
        var active = SaveData.Debts.Where(d => d.Balance > 0).OrderBy(d => d.CurrencyType).ThenBy(d => d.DueDay).ToList();
        if (active.Count == 0) return "SỔ NỢ\n\nĐã thanh toán hết!\n\nHỗ trợ: /no hotro";
        var rows = active.Take(12).Select(d =>
        {
            string status = d.DueDay < Game1.Date.TotalDays ? "QUÁ HẠN" : d.DueDay == Game1.Date.TotalDays ? "ĐẾN HẠN" : $"còn {d.DueDay - Game1.Date.TotalDays} ngày";
            return $"- {d.Seller}: {d.Balance:N0} {CurrencyName(d.CurrencyType)} ({status})";
        });
        var totals = active.GroupBy(d => d.CurrencyType).Select(g => $"{CurrencyName(g.Key)}: {g.Sum(d => d.Balance):N0}");
        var progress = active.Select(d => d.CurrencyType).Distinct().Select(c => $"{CurrencyName(c)}: {ProgressPercent(c)}%");
        return $"SỔ NỢ / NHIỆM VỤ TRẢ NỢ\n\nDư nợ:\n{string.Join("\n", totals)}\n\nTiến trình:\n{string.Join("\n", progress)}\n\n{string.Join("\n", rows)}\n\nLệnh: /no tra <loại> <số lượng> | /no trahet <loại>";
    }
}
