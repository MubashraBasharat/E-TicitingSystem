namespace SmartETicketing.Services;

/// <summary>
/// Automatic price of one ticket (proposal rule):
/// VIP adds a 10% service charge, Standard keeps the base price, General gives 5% off for 5 or more tickets.
/// When Amna's Ticket classes are ready, replace the body of UnitPrice with Ticket.CalculatePrice().
/// </summary>
public static class PriceCalculator
{
    public const decimal VipServiceCharge = 0.10m;
    public const decimal GeneralDiscount = 0.05m;
    public const int GeneralDiscountFrom = 5;

    public static decimal UnitPrice(string tierName, decimal basePrice, int quantity)
    {
        return tierName switch
        {
            "VIP" => Math.Round(basePrice * (1 + VipServiceCharge), 2),
            "General" when quantity >= GeneralDiscountFrom => Math.Round(basePrice * (1 - GeneralDiscount), 2),
            _ => basePrice
        };
    }

    public static string Describe(string tierName, int quantity) => tierName switch
    {
        "VIP" => "VIP tickets carry a 10% service charge.",
        "General" when quantity >= GeneralDiscountFrom => "5% discount applied for 5 or more General tickets.",
        "General" => "Buy 5 or more General tickets to get 5% off each.",
        _ => "Standard tickets are sold at the base price."
    };
}
