using FastFoodPOS.API.DataAccess;

namespace FastFoodPOS.API.Services;

/// <summary>
/// Reporting module — SQLite analytics for Admin Dashboard &amp; Reports.
/// </summary>
public class ReportService
{
    private static readonly string[] AllStatuses =
        ["pending", "confirmed", "preparing", "ready", "completed", "cancelled"];

    private readonly OrderDAL _orders;

    public ReportService(OrderDAL orders) => _orders = orders;

    public async Task<object> GetDashboardAsync(string? preset = "last_30_days")
    {
        var (start, end) = ResolveRange(preset);

        var sales = await _orders.QueryAsync(@"
SELECT IFNULL(SUM(CASE WHEN status <> 'cancelled' THEN total_amount ELSE 0 END),0) total_sales,
       IFNULL(SUM(CASE WHEN status <> 'cancelled' THEN subtotal ELSE 0 END),0) net_sales,
       IFNULL(SUM(CASE WHEN status <> 'cancelled' THEN gst_amount ELSE 0 END),0) gst_collected,
       SUM(CASE WHEN status <> 'cancelled' THEN 1 ELSE 0 END) order_count,
       SUM(CASE WHEN status = 'pending' THEN 1 ELSE 0 END) pending_orders,
       SUM(CASE WHEN status = 'confirmed' THEN 1 ELSE 0 END) confirmed_orders,
       SUM(CASE WHEN status = 'preparing' THEN 1 ELSE 0 END) preparing_orders,
       SUM(CASE WHEN status = 'ready' THEN 1 ELSE 0 END) ready_orders,
       SUM(CASE WHEN status = 'completed' THEN 1 ELSE 0 END) completed_orders,
       SUM(CASE WHEN status = 'cancelled' THEN 1 ELSE 0 END) cancelled_orders
FROM orders
WHERE created_date >= @start AND created_date <= @end;",
            ("@start", start), ("@end", end));

        var top = await _orders.QueryAsync(@"
SELECT p.name AS label, SUM(oi.quantity * oi.price) AS value
FROM order_items oi
JOIN orders o ON o.id = oi.order_id
JOIN products p ON p.id = oi.product_id
WHERE o.created_date >= @start AND o.created_date <= @end AND o.status <> 'cancelled'
GROUP BY p.name ORDER BY value DESC
LIMIT 8;",
            ("@start", start), ("@end", end));

        var statusRows = await _orders.QueryAsync(@"
SELECT LOWER(status) AS label, COUNT(*) AS value
FROM orders
WHERE created_date >= @start AND created_date <= @end
GROUP BY LOWER(status);",
            ("@start", start), ("@end", end));

        var statusMap = statusRows.ToDictionary(
            r => Convert.ToString(r["label"])?.ToLowerInvariant() ?? "",
            r => Convert.ToDecimal(r["value"]),
            StringComparer.OrdinalIgnoreCase);

        var ordersByStatus = AllStatuses.Select(s => new Dictionary<string, object?>
        {
            ["label"] = char.ToUpper(s[0]) + s[1..],
            ["value"] = statusMap.GetValueOrDefault(s, 0)
        }).ToList();

        var daily = await _orders.QueryAsync(@"
SELECT strftime('%Y-%m-%d', created_date) AS label,
       IFNULL(SUM(total_amount),0) AS value
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled'
GROUP BY date(created_date)
ORDER BY date(created_date);",
            ("@start", start), ("@end", end));

        var monthly = await _orders.QueryAsync(@"
SELECT strftime('%Y-%m', created_date) AS label,
       IFNULL(SUM(total_amount),0) AS value
FROM orders
WHERE created_date >= datetime(@start, '-11 months') AND created_date <= @end AND status <> 'cancelled'
GROUP BY strftime('%Y-%m', created_date)
ORDER BY label;",
            ("@start", start), ("@end", end));

        var categorySales = await _orders.QueryAsync(@"
SELECT c.name AS label, SUM(oi.quantity * oi.price) AS value
FROM order_items oi
JOIN orders o ON o.id = oi.order_id
JOIN products p ON p.id = oi.product_id
JOIN categories c ON c.id = p.category_id
WHERE o.created_date >= @start AND o.created_date <= @end AND o.status <> 'cancelled'
GROUP BY c.name ORDER BY value DESC;",
            ("@start", start), ("@end", end));

        var orderTypes = await _orders.QueryAsync(@"
SELECT CASE
         WHEN LOWER(IFNULL(order_type, 'dine-in')) IN ('takeaway', 'take-away', 'take_away') THEN 'Take Away'
         ELSE 'Dine In'
       END AS label,
       IFNULL(SUM(total_amount),0) AS value
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled'
GROUP BY CASE
         WHEN LOWER(IFNULL(order_type, 'dine-in')) IN ('takeaway', 'take-away', 'take_away') THEN 'Take Away'
         ELSE 'Dine In'
       END;",
            ("@start", start), ("@end", end));

        var payments = await _orders.QueryAsync(@"
SELECT UPPER(IFNULL(payment_method, 'cash')) AS label,
       IFNULL(SUM(total_amount),0) AS value
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled'
GROUP BY UPPER(IFNULL(payment_method, 'cash'));",
            ("@start", start), ("@end", end));

        var hourly = await _orders.QueryAsync(@"
SELECT printf('%02d:00', CAST(strftime('%H', created_date) AS INTEGER)) AS label,
       COUNT(*) AS value
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled'
GROUP BY CAST(strftime('%H', created_date) AS INTEGER)
ORDER BY CAST(strftime('%H', created_date) AS INTEGER);",
            ("@start", start), ("@end", end));

        var revenueGst = await _orders.QueryAsync(@"
SELECT strftime('%Y-%m-%d', created_date) AS label,
       IFNULL(SUM(subtotal),0) AS net,
       IFNULL(SUM(gst_amount),0) AS gst
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled'
GROUP BY date(created_date)
ORDER BY date(created_date);",
            ("@start", start), ("@end", end));

        var recent = await _orders.QueryAsync(@"
SELECT id, order_number, total_amount, status, payment_method, order_type, created_date,
       customer_name, customer_email
FROM orders
WHERE created_date >= @start AND created_date <= @end
ORDER BY created_date DESC
LIMIT 15;",
            ("@start", start), ("@end", end));

        var s = sales.First();
        var count = Convert.ToInt32(s["order_count"]);
        var total = Convert.ToDecimal(s["total_sales"]);

        return new
        {
            total_sales = total,
            net_sales = Convert.ToDecimal(s["net_sales"]),
            gst_collected = Convert.ToDecimal(s["gst_collected"]),
            order_count = count,
            average_order_value = count == 0 ? 0 : Math.Round(total / count, 2),
            pending_orders = Convert.ToInt32(s["pending_orders"]),
            confirmed_orders = Convert.ToInt32(s["confirmed_orders"]),
            preparing_orders = Convert.ToInt32(s["preparing_orders"]),
            ready_orders = Convert.ToInt32(s["ready_orders"]),
            completed_orders = Convert.ToInt32(s["completed_orders"]),
            cancelled_orders = Convert.ToInt32(s["cancelled_orders"]),
            top_products = top,
            orders_by_status = ordersByStatus,
            daily_sales = daily,
            monthly_sales = monthly,
            category_sales = categorySales,
            order_type_sales = orderTypes,
            payment_sales = payments,
            hourly_orders = hourly,
            revenue_vs_gst = revenueGst,
            recent_orders = recent,
            preset,
            start_date = start,
            end_date = end
        };
    }

    public async Task<object> GetSalesAsync(string? preset = "today")
    {
        var (start, end) = ResolveRange(preset);
        var rows = await _orders.QueryAsync(@"
SELECT IFNULL(SUM(total_amount),0) total_sales,
       IFNULL(SUM(subtotal),0) net_sales,
       IFNULL(SUM(gst_amount),0) gst_collected,
       COUNT(*) order_count,
       (SELECT COUNT(*) FROM orders o2 WHERE o2.created_date >= @start AND o2.created_date <= @end AND o2.status = 'cancelled') cancelled_orders
FROM orders
WHERE created_date >= @start AND created_date <= @end AND status <> 'cancelled';",
            ("@start", start), ("@end", end));
        var s = rows.First();
        var count = Convert.ToInt32(s["order_count"]);
        var total = Convert.ToDecimal(s["total_sales"]);
        return new
        {
            total_sales = total,
            net_sales = Convert.ToDecimal(s["net_sales"]),
            gst_collected = Convert.ToDecimal(s["gst_collected"]),
            order_count = count,
            average_order_value = count == 0 ? 0 : Math.Round(total / count, 2),
            cancelled_orders = Convert.ToInt32(s["cancelled_orders"])
        };
    }

    public async Task<object> GetTopProductsAsync(string? preset = "last_30_days", int limit = 10)
    {
        var (start, end) = ResolveRange(preset);
        limit = Math.Clamp(limit, 1, 50);
        var rows = await _orders.QueryAsync($@"
SELECT p.id product_id, p.name product_name, SUM(oi.quantity) quantity_sold,
       SUM(oi.quantity * oi.price) revenue
FROM order_items oi
JOIN orders o ON o.id = oi.order_id
JOIN products p ON p.id = oi.product_id
WHERE o.created_date >= @start AND o.created_date <= @end AND o.status <> 'cancelled'
GROUP BY p.id, p.name
ORDER BY revenue DESC
LIMIT {limit};",
            ("@start", start), ("@end", end));
        return rows;
    }

    private static (DateTime start, DateTime end) ResolveRange(string? preset)
    {
        var now = DateTime.Now;
        var today = now.Date;
        preset = (preset ?? "last_30_days").Trim().ToLowerInvariant();
        return preset switch
        {
            "today" => (today, now),
            "yesterday" => (today.AddDays(-1), today.AddTicks(-1)),
            "last_7_days" => (today.AddDays(-6), now),
            "this_month" => (new DateTime(today.Year, today.Month, 1), now),
            _ => (today.AddDays(-29), now)
        };
    }
}
