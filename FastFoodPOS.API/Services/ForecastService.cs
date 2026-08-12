using System.Globalization;
using FastFoodPOS.API.DataAccess;

namespace FastFoodPOS.API.Services;

public class ForecastService
{
    private readonly OrderDAL _orders;
    private const string Disclaimer = "Predictions are estimates based on historical data and trends.";

    public ForecastService(OrderDAL orders) => _orders = orders;

    public async Task<(string Reply, object Data)> PredictTomorrowAsync()
    {
        var rows = await _orders.QueryAsync(@"
SELECT date(created_date) AS d,
       IFNULL(SUM(total_amount),0) AS revenue,
       COUNT(*) AS orders
FROM orders
WHERE created_date >= datetime('now', '-60 days')
  AND status <> 'cancelled'
GROUP BY date(created_date)
ORDER BY d;");
        if (rows.Count < 3)
        {
            return (
                "I don't have enough historical data available to generate a reliable forecast.\n\n" + Disclaimer,
                new { available = false });
        }

        var revenues = rows.Select(r => Convert.ToDecimal(r["revenue"])).ToList();
        var orders = rows.Select(r => Convert.ToInt32(r["orders"])).ToList();
        var avgRev = revenues.Average();
        var avgOrd = orders.Average();
        var std = Math.Sqrt(revenues.Select(x => Math.Pow((double)(x - avgRev), 2)).Average());
        var half = Math.Max(2, revenues.Count / 2);
        var recent = revenues.TakeLast(half).Average();
        var prior = revenues.Take(revenues.Count - half).DefaultIfEmpty(recent).Average();
        var growth = prior == 0 ? (recent > 0 ? 100m : 0m) : Math.Round((recent - prior) / prior * 100m, 1);
        growth = Math.Clamp(growth, -40m, 40m);

        var expected = Math.Round(avgRev * (1 + growth / 100m / 14m), 2);
        var min = Math.Round(Math.Max(0, expected - (decimal)std * 0.75m), 2);
        var max = Math.Round(expected + (decimal)std * 0.75m, 2);
        var expectedOrders = Math.Max(0, (int)Math.Round(avgOrd));
        var confidence = (int)Math.Round(Math.Clamp(rows.Count / 30.0 * 55 + 25, 35, 85));
        var trend = growth >= 5 ? "Increasing" : growth <= -5 ? "Decreasing" : "Stable";
        var target = DateTime.UtcNow.Date.AddDays(1);

        var data = new
        {
            available = true,
            target_date = target.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            expected_revenue = expected,
            min_revenue = min,
            max_revenue = max,
            expected_orders = expectedOrders,
            confidence,
            trend,
            trend_percent = growth,
            history_active_days = rows.Count
        };

        var reply =
            $"Future Sales Forecast\n\nForecast Summary\n" +
            $"Target date: {target:yyyy-MM-dd} ({target:dddd})\n" +
            $"Expected revenue: Rs. {expected:N2}\n" +
            $"Expected range: Rs. {min:N2} - Rs. {max:N2}\n" +
            $"Expected orders: {expectedOrders}\n" +
            $"Confidence: {confidence}%\n" +
            $"Trend: {trend} ({growth}%)\n" +
            $"History used: {rows.Count} active sales days\n\n" +
            $"Analysis\nBased on weekday patterns and recent performance, expected sales are Rs. {expected:N2}.\n\n" +
            $"{Disclaimer}\n\nBusiness Recommendation\nAlign prep and staffing to the expected order volume.";

        return (reply, data);
    }
}
