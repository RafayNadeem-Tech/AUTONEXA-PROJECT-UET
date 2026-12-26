namespace AutoNexaAndroid.Services;

// EMI estimate: reducing-balance bank formula.
// monthly = loan * r / (1 - (1+r)^-months), r = annual% / 1200.
// Estimate only: bank decides real markup, fees and approval.
// No silent clamping: caller validates and shows the message.
public static class InstallmentCalculator
{
    public static string Validate(decimal price, decimal downPercent, int months,
        decimal annualMarkupPercent)
    {
        if (price <= 0) return "Enter a car price greater than zero.";
        if (downPercent < 0 || downPercent > 90)
            return "Down payment must be between 0% and 90%.";
        if (months < 12 || months > 84) return "Tenure must be 12 to 84 months.";
        if (annualMarkupPercent < 0 || annualMarkupPercent > 40)
            return "Markup must be between 0% and 40% per year.";
        return "";
    }

    public static (decimal DownPayment, decimal Loan, decimal Monthly, decimal TotalPayable)
        Calculate(decimal price, decimal downPercent, int months, decimal annualMarkupPercent)
    {
        decimal down = Math.Round(price * downPercent / 100m);
        decimal loan = price - down;
        decimal monthly;
        if (annualMarkupPercent == 0 || loan == 0)
        {
            monthly = months == 0 ? 0 : Math.Round(loan / months);
        }
        else
        {
            double r = (double)annualMarkupPercent / 1200.0;
            double m = (double)loan * r / (1 - Math.Pow(1 + r, -months));
            monthly = Math.Round((decimal)m);
        }
        return (down, loan, monthly, down + monthly * months);
    }
}
