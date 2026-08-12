using System.Globalization;
using System.Text;
using FastFoodPOS.API.DataAccess;
using FastFoodPOS.API.Dtos;

namespace FastFoodPOS.API.Services;

/// <summary>
/// Rule-based BI assistant (read-only SQLite queries).
/// </summary>
public class AIService
{
    private readonly OrderDAL _orders;
    private const string Disclaimer = "Predictions are estimates based on historical data and trends.";
    private const string Unavailable =
        "I don't have enough data available to answer this question. Please provide a valid date range or check available reports.";

    public AIService(OrderDAL orders) => _orders = orders;

    public async Task<AiChatResponseDto> ChatAsync(string message)
    {
        var text = (message ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(text))
            return new AiChatResponseDto { Reply = Unavailable };

        var lower = text.ToLowerInvariant();
        var tools = new List<string>();

        if (ContainsAny(lower, "predict", "forecast", "tomorrow", "next week", "next month", "expected revenue", "busiest"))
        {
            tools.Add("forecast_sales");
            var forecast = await new ForecastService(_orders).PredictTomorrowAsync();
            return new AiChatResponseDto
            {
                Reply = forecast.Reply,
                ToolsUsed = tools,
                Data = forecast.Data
            };
        }

        if (ContainsAny(lower, "today", "business today", "today's sales", "today sales", "how was today", "how is business"))
        {
            tools.Add("get_today_sales");
            var rows = await _orders.QueryAsync(@"
SELECT IFNULL(SUM(total_amount),0) AS revenue,
       COUNT(*) AS orders,
       IFNULL(SUM(gst_amount),0) AS gst,
       CASE WHEN COUNT(*)=0 THEN 0 ELSE SUM(total_amount)*1.0/COUNT(*) END AS aov
FROM orders
WHERE date(created_date) = date('now')
  AND status <> 'cancelled';");
            var r = rows.FirstOrDefault() ?? new Dictionary<string, object?>();
            var revenue = ToDec(r.GetValueOrDefault("revenue"));
            var orders = ToInt(r.GetValueOrDefault("orders"));
            var gst = ToDec(r.GetValueOrDefault("gst"));
            var aov = ToDec(r.GetValueOrDefault("aov"));

            var top = await _orders.QueryAsync(@"
SELECT p.name, SUM(oi.quantity) qty
FROM order_items oi
JOIN orders o ON o.id = oi.order_id
JOIN products p ON p.id = oi.product_id
WHERE date(o.created_date) = date('now')
  AND o.status <> 'cancelled'
GROUP BY p.name
ORDER BY SUM(oi.quantity * oi.price) DESC
LIMIT 1;");
            var best = top.FirstOrDefault()?["name"]?.ToString() ?? "—";

            var reply = Format(
                "Today's Restaurant Performance",
                new[]
                {
                    $"Revenue: Rs. {revenue:N2}",
                    $"Orders: {orders}",
                    $"Average order value: Rs. {aov:N2}",
                    $"GST collected: Rs. {gst:N2}",
                    $"Best seller: {best}"
                },
                orders > 0
                    ? $"Business generated Rs. {revenue:N2} across {orders} orders today."
                    : "No completed sales were found for today.",
                "Monitor peak hours and keep top sellers stocked.");
            return new AiChatResponseDto { Reply = reply, ToolsUsed = tools, Data = r };
        }

        if (ContainsAny(lower, "top product", "best seller", "most popular"))
        {
            tools.Add("get_top_selling_products");
            var rows = await _orders.QueryAsync(@"
SELECT p.name AS product_name, SUM(oi.quantity) AS quantity_sold, SUM(oi.quantity * oi.price) AS revenue
FROM order_items oi
JOIN orders o ON o.id = oi.order_id
JOIN products p ON p.id = oi.product_id
WHERE o.created_date >= datetime('now', '-30 days')
  AND o.status <> 'cancelled'
GROUP BY p.name
ORDER BY revenue DESC
LIMIT 10;");
            if (rows.Count == 0)
                return new AiChatResponseDto { Reply = Unavailable, ToolsUsed = tools };

            var metrics = rows.Select((row, i) =>
                $"{i + 1}. {row["product_name"]} — qty {row["quantity_sold"]}, revenue Rs. {ToDec(row["revenue"]):N2}").ToList();
            metrics.Insert(0, "Period: last 30 days");
            return new AiChatResponseDto
            {
                Reply = Format("Top Selling Products", metrics,
                    $"{rows[0]["product_name"]} is leading sales in this period.",
                    $"Ensure {rows[0]["product_name"]} stays well stocked during peak hours."),
                ToolsUsed = tools,
                Data = rows
            };
        }

        if (ContainsAny(lower, "gst", "tax"))
        {
            tools.Add("get_gst_summary");
            var rows = await _orders.QueryAsync(@"
SELECT IFNULL(SUM(gst_amount),0) gst, IFNULL(SUM(subtotal),0) net, IFNULL(SUM(total_amount),0) total, COUNT(*) orders
FROM orders
WHERE created_date >= date('now', 'start of month')
  AND status <> 'cancelled';");
            var r = rows.First();
            return new AiChatResponseDto
            {
                Reply = Format("GST Summary",
                    new[]
                    {
                        "Period: this_month",
                        $"GST collected: Rs. {ToDec(r["gst"]):N2}",
                        $"Net sales: Rs. {ToDec(r["net"]):N2}",
                        $"Total sales: Rs. {ToDec(r["total"]):N2}",
                        $"Orders: {ToInt(r["orders"])}"
                    },
                    "GST is calculated at 15% and stored on each order.",
                    "Export GST details from Admin Reports for filing."),
                ToolsUsed = tools,
                Data = r
            };
        }

        if (ContainsAny(lower, "peak", "busiest"))
        {
            tools.Add("get_peak_hours");
            var rows = await _orders.QueryAsync(@"
SELECT CAST(strftime('%H', created_date) AS INTEGER) AS h, COUNT(*) AS order_count, IFNULL(SUM(total_amount),0) AS revenue
FROM orders
WHERE created_date >= datetime('now', '-30 days')
  AND status <> 'cancelled'
GROUP BY CAST(strftime('%H', created_date) AS INTEGER)
ORDER BY order_count DESC;");
            if (rows.Count == 0)
                return new AiChatResponseDto { Reply = Unavailable, ToolsUsed = tools };
            var top = rows[0];
            var h = ToInt(top["h"]);
            return new AiChatResponseDto
            {
                Reply = Format("Peak Hours",
                    new[]
                    {
                        "Period: last_30_days",
                        $"Peak hour: {h:00}:00 - {h:00}:59",
                        $"Peak orders: {ToInt(top["order_count"])}",
                        $"Peak revenue: Rs. {ToDec(top["revenue"]):N2}"
                    },
                    $"The restaurant is busiest around {h:00}:00.",
                    "Schedule extra kitchen coverage for the top busy hours."),
                ToolsUsed = tools,
                Data = rows
            };
        }

        return new AiChatResponseDto
        {
            Reply = Unavailable + "\n\nTry: “How was today's business?”, “Top products”, “GST this month”, or “Predict tomorrow's sales”.",
            ToolsUsed = tools
        };
    }

    private static bool ContainsAny(string text, params string[] keys) => keys.Any(text.Contains);

    private static string Format(string title, IEnumerable<string> metrics, string analysis, string recommendation)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title).AppendLine().AppendLine("Key Metrics");
        foreach (var m in metrics) sb.AppendLine(m);
        sb.AppendLine().AppendLine("Analysis").AppendLine(analysis);
        sb.AppendLine().AppendLine("Recommendation").AppendLine(recommendation);
        return sb.ToString().TrimEnd();
    }

    private static decimal ToDec(object? v) =>
        v == null ? 0 : Convert.ToDecimal(v, CultureInfo.InvariantCulture);

    private static int ToInt(object? v) =>
        v == null ? 0 : Convert.ToInt32(v, CultureInfo.InvariantCulture);
}
