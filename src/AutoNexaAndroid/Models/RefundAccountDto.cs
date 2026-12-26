namespace AutoNexaAndroid.Models;

// Full refund bank account. Admin-only endpoint; buyer lists stay masked.
public class RefundAccountDto : DtoBase
{
    public int RefundId { get; set; }
    public string BankName { get; set; }
    public string AccountTitle { get; set; }
    public string AccountNumber { get; set; }
    public string DetailText =>
        (string.IsNullOrWhiteSpace(BankName) ? "Bank details missing" : BankName) +
        "\nTitle: " + (AccountTitle ?? "-") +
        "\nAccount: " + (AccountNumber ?? "-");
}
