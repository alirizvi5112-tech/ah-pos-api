namespace FastFoodPOS.API.Helpers;

public static class GSTCalculator
{
    public const decimal TaxRate = 0.15m;

    public static (decimal Subtotal, decimal GstAmount, decimal Total) Calculate(decimal subtotalRaw)
    {
        var subtotal = Math.Round(subtotalRaw, 2, MidpointRounding.AwayFromZero);
        var gst = Math.Round(subtotal * TaxRate, 2, MidpointRounding.AwayFromZero);
        var total = Math.Round(subtotal + gst, 2, MidpointRounding.AwayFromZero);
        return (subtotal, gst, total);
    }
}
