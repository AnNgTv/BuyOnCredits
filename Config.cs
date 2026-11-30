using StardewModdingAPI.Utilities;
namespace BuyOnCredit;
internal sealed class ModConfig
{
    public double DailyInterestPercent { get; set; } = 1.0;
    public int DueDays { get; set; } = 7;
    public bool AllowCredit { get; set; } = true;
    public bool ApplyInterestBeforeDueDate { get; set; } = false;
    public bool ApplyInterestAfterDueDate { get; set; } = true;
    public bool ShowDueReminders { get; set; } = true;
    public KeybindList OpenDebtKey { get; set; } = KeybindList.Parse("O");
}