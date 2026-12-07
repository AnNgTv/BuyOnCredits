namespace BuyOnCredit;
internal sealed class CreditSaveData
{
    public List<DebtEntry> Debts { get; set; } = new();
    public int LastInterestDay { get; set; } = -1;
    public decimal TotalPaid { get; set; }
    public decimal TotalOwedEver { get; set; }
    public Dictionary<int, decimal> TotalOwedByCurrency { get; set; } = new();
    public List<int> ShownMilestones { get; set; } = new();
}
internal sealed class DebtEntry
{
    public string Seller { get; set; } = "Không rõ";
    public string ItemName { get; set; } = "Hàng hóa";
    public int CurrencyType { get; set; }
    public decimal Principal { get; set; }
    public decimal Interest { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal OriginalPrincipal { get; set; }
    public int CreatedDay { get; set; }
    public int DueDay { get; set; }
    public decimal Balance => Math.Max(0, Principal + Interest);
}
