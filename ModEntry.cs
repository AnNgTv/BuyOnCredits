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
    private const string SupportUrl = "https://discord.gg/wxCjBBtPYX";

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
            // Migrate old save data: reconstruct the lifetime obligation counter.
            if (SaveData.TotalOwedEver <= 0)
                SaveData.TotalOwedEver = SaveData.Debts.Sum(d => d.Balance + d.PaidAmount);
        };
        helper.Events.GameLoop.Saving += (_, _) => { if (Context.IsMainPlayer) helper.Data.WriteSaveData(SaveKey, SaveData); };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => SaveData = new CreditSaveData();
        helper.Events.GameLoop.DayStarted += (_, _) => { ApplyDailyInterest(); ShowDueReminder(); };
        helper.Events.Input.ButtonPressed += (_, e) =>
        {
            if (Context.IsWorldReady && Config.OpenDebtKey.JustPressed(e.Button))
            { helper.Input.Suppress(e.Button); Game1.drawObjectDialogue(BuildDebtSummary()); }
        };
        helper.ConsoleCommands.Add("no", "Mua Nợ: no xem | no tra <số vàng> | no trahet | no hotro", CommandCredit);
        var harmony = new Harmony(ModManifest.UniqueID);
        var target = AccessTools.Method(typeof(StardewValley.Menus.ShopMenu), "tryToPurchaseItem");
        if (target is null) Monitor.Log("Không tìm thấy ShopMenu.tryToPurchaseItem; tính năng mua nợ chưa hoạt động.", LogLevel.Error);
        else harmony.Patch(target, prefix: new HarmonyMethod(typeof(ShopPurchasePatch), nameof(ShopPurchasePatch.Prefix)),
            postfix: new HarmonyMethod(typeof(ShopPurchasePatch), nameof(ShopPurchasePatch.Postfix)));
        Monitor.Log("Mua Nợ đã nạp. Nhấn O để xem sổ nợ. Dùng /no hotro để xem nhóm hỗ trợ.", LogLevel.Info);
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
                decimal addedInterest = Math.Ceiling(debt.Balance * (decimal)(Config.DailyInterestPercent / 100d));
                debt.Interest += addedInterest;
                SaveData.TotalOwedEver += addedInterest;
            }
        }
        SaveData.LastInterestDay = today;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
    }

    private void ShowDueReminder()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer || !Config.ShowDueReminders) return;
        int today = Game1.Date.TotalDays;
        int dueToday = SaveData.Debts.Count(d => d.Balance > 0 && d.DueDay == today);
        int overdue = SaveData.Debts.Count(d => d.Balance > 0 && d.DueDay < today);
        if (dueToday > 0) Game1.addHUDMessage(new HUDMessage($"Mua Nợ: {dueToday} khoản đến hạn hôm nay!", HUDMessage.newQuest_type));
        else if (overdue > 0) Game1.addHUDMessage(new HUDMessage($"Mua Nợ: {overdue} khoản đang quá hạn.", HUDMessage.error_type));
    }

    private void CommandCredit(string command, string[] args)
    {
        if (!Context.IsWorldReady) return;
        if (args.Length == 0 || args[0].Equals("xem", StringComparison.OrdinalIgnoreCase))
        { Game1.drawObjectDialogue(BuildDebtSummary()); return; }
        if (args[0].Equals("trahet", StringComparison.OrdinalIgnoreCase)) { PayDebt(int.MaxValue); return; }
        if (args[0].Equals("hotro", StringComparison.OrdinalIgnoreCase))
        { Game1.drawObjectDialogue($"Hỗ trợ BuyOnCredits / NIGHTMARE TCYT:\n{SupportUrl}"); return; }
        if (args[0].Equals("tra", StringComparison.OrdinalIgnoreCase) && args.Length > 1
            && int.TryParse(args[1], out int amount) && amount > 0) { PayDebt(amount); return; }
        Monitor.Log("Cú pháp: /no xem | /no tra <số vàng> | /no trahet | /no hotro", LogLevel.Info);
    }

    private void PayDebt(int requested)
    {
        int payment = Math.Min(Math.Min(requested, Game1.player.Money), (int)Math.Min(int.MaxValue, Math.Ceiling(TotalDebt)));
        if (payment <= 0) { Game1.drawObjectDialogue("Không có nợ cần trả hoặc bạn không đủ vàng."); return; }
        decimal remaining = payment;
        foreach (DebtEntry debt in SaveData.Debts.Where(d => d.Balance > 0).OrderBy(p => p.DueDay).ThenBy(p => p.CreatedDay).ToList())
        {
            decimal paidInterest = Math.Min(debt.Interest, remaining);
            debt.Interest -= paidInterest; debt.PaidAmount += paidInterest; remaining -= paidInterest;
            decimal paidPrincipal = Math.Min(debt.Principal, remaining);
            debt.Principal -= paidPrincipal; debt.PaidAmount += paidPrincipal; remaining -= paidPrincipal;
            if (remaining <= 0) break;
        }
        Game1.player.Money -= payment;
        SaveData.TotalPaid += payment;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
        CheckMilestones();
        Game1.drawObjectDialogue($"Đã thanh toán {payment:N0}g.\nDư nợ: {TotalDebt:N0}g.\nTiến trình: {ProgressPercent}%");
    }

    private void CheckMilestones()
    {
        foreach (int milestone in new[] { 25, 50, 75, 100 })
            if (ProgressPercent >= milestone && !SaveData.ShownMilestones.Contains(milestone))
            {
                SaveData.ShownMilestones.Add(milestone);
                Game1.addHUDMessage(new HUDMessage($"Mua Nợ: đạt {milestone}% tiến trình!", HUDMessage.newQuest_type));
            }
    }

    internal decimal TotalDebt => SaveData.Debts.Sum(p => p.Balance);
    internal int ProgressPercent
    {
        get
        {
            decimal baseAmount = SaveData.TotalOwedEver;
            if (baseAmount <= 0) return 0;
            decimal paid = SaveData.Debts.Sum(d => d.PaidAmount);
            return (int)Math.Clamp(Math.Floor(paid / baseAmount * 100m), 0m, 100m);
        }
    }

    internal void AddDebt(string seller, string item, int amount)
    {
        if (amount <= 0 || !Context.IsMainPlayer) return;
        int day = Game1.Date.TotalDays;
        SaveData.Debts.Add(new DebtEntry { Seller = seller, ItemName = item, Principal = amount, OriginalPrincipal = amount, CreatedDay = day, DueDay = day + Config.DueDays });
        SaveData.TotalOwedEver += amount;
        Helper.Data.WriteSaveData(SaveKey, SaveData);
        Monitor.Log($"Ghi nợ {amount:N0}g tại {seller}; hạn trả sau {Config.DueDays} ngày.", LogLevel.Info);
    }

    private string BuildDebtSummary()
    {
        var active = SaveData.Debts.Where(p => p.Balance > 0).OrderBy(p => p.DueDay).ToList();
        if (active.Count == 0)
            return $"SỔ NỢ\n\nĐã thanh toán hết!\n{ProgressBar(100)} 100%\nTổng đã trả: {SaveData.TotalPaid:N0}g\n\nHỗ trợ: /no hotro";
        var rows = active.Take(8).Select(p =>
        {
            string status = p.DueDay < Game1.Date.TotalDays ? "QUÁ HẠN" : p.DueDay == Game1.Date.TotalDays ? "ĐẾN HẠN" : $"còn {p.DueDay - Game1.Date.TotalDays} ngày";
            return $"- {p.Seller}: {p.Balance:N0}g ({status})";
        });
        return $"NHIỆM VỤ: TRẢ NỢ\n{ProgressBar(ProgressPercent)} {ProgressPercent}%\nĐã trả: {SaveData.TotalPaid:N0}g\nDư nợ: {TotalDebt:N0}g\n\n{string.Join("\n", rows)}\n\nLệnh: /no tra <số vàng> | /no trahet | /no hotro";
    }

    private string ProgressBar(int percent)
    {
        int filled = Math.Clamp(percent / 10, 0, 10);
        return "[" + new string('■', filled) + new string('□', 10 - filled) + "]";
    }
}
