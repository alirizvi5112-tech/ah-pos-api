namespace FastFoodPOS.API.DataAccess;

/// <summary>
/// Central SQL text used by ADO.NET DAL classes (SQLite dialect).
/// </summary>
public static class SqlQueries
{
    public const string Categories_GetAll = @"SELECT id, name, image FROM categories ORDER BY name;";

    public const string Categories_GetById = @"SELECT id, name, image FROM categories WHERE id = @id;";

    public const string Categories_Insert = @"
INSERT INTO categories (name, image)
VALUES (@name, @image)
RETURNING id, name, image;";

    public const string Categories_Update = @"
UPDATE categories SET name = @name, image = @image WHERE id = @id;
SELECT id, name, image FROM categories WHERE id = @id;";

    public const string Categories_Delete = @"DELETE FROM categories WHERE id = @id;";

    public const string Products_CountByCategory = @"
SELECT COUNT(*) FROM products WHERE category_id = @category_id;";

    public const string Products_GetAll = @"
SELECT id, category_id, name, description, large_image, small_image, price
FROM products ORDER BY name;";

    public const string Products_GetByCategory = @"
SELECT id, category_id, name, description, large_image, small_image, price
FROM products WHERE category_id = @category_id ORDER BY name;";

    public const string Products_GetById = @"
SELECT id, category_id, name, description, large_image, small_image, price
FROM products WHERE id = @id;";

    public const string Products_Insert = @"
INSERT INTO products (category_id, name, description, large_image, small_image, price)
VALUES (@category_id, @name, @description, @large_image, @small_image, @price)
RETURNING id, category_id, name, description, large_image, small_image, price;";

    public const string Products_Update = @"
UPDATE products
SET category_id = @category_id, name = @name, description = @description,
    large_image = @large_image, small_image = @small_image, price = @price
WHERE id = @id;
SELECT id, category_id, name, description, large_image, small_image, price
FROM products WHERE id = @id;";

    public const string Products_Delete = @"DELETE FROM products WHERE id = @id;";

    public const string Orders_GetAll = @"
SELECT id, order_number, subtotal, gst_amount, total_amount, status,
       payment_method, order_type, customer_name, customer_email, created_date
FROM orders ORDER BY created_date DESC;";

    public const string Orders_GetById = @"
SELECT id, order_number, subtotal, gst_amount, total_amount, status,
       payment_method, order_type, customer_name, customer_email, created_date
FROM orders WHERE id = @id;";

    public const string Orders_GetItems = @"
SELECT oi.id, oi.order_id, oi.product_id, oi.quantity, oi.price, p.name AS product_name
FROM order_items oi
LEFT JOIN products p ON p.id = oi.product_id
WHERE oi.order_id = @order_id;";

    public const string Orders_GetKitchenActive = @"
SELECT id, order_number, subtotal, gst_amount, total_amount, status,
       payment_method, order_type, customer_name, customer_email, created_date
FROM orders
WHERE status <> 'cancelled'
ORDER BY created_date DESC;";

    public const string Orders_Insert = @"
INSERT INTO orders (order_number, subtotal, gst_amount, total_amount, status,
                    payment_method, order_type, customer_name, customer_email, created_date)
VALUES (@order_number, @subtotal, @gst_amount, @total_amount, @status,
        @payment_method, @order_type, @customer_name, @customer_email, @created_date)
RETURNING id;";

    public const string OrderItems_Insert = @"
INSERT INTO order_items (order_id, product_id, quantity, price)
VALUES (@order_id, @product_id, @quantity, @price);";

    public const string Orders_UpdateStatus = @"
UPDATE orders SET status = @status WHERE id = @id;
SELECT id, order_number, subtotal, gst_amount, total_amount, status,
       payment_method, order_type, customer_name, customer_email, created_date
FROM orders WHERE id = @id;";

    public const string Orders_NextNumber = @"
SELECT MAX(order_number) FROM orders WHERE order_number LIKE (@prefix || '%');";

    public const string Admin_Stats = @"
SELECT
    (SELECT COUNT(*) FROM orders WHERE date(created_date) = date('now') AND status <> 'cancelled') AS orders_today,
    (SELECT IFNULL(SUM(total_amount),0) FROM orders WHERE date(created_date) = date('now') AND status <> 'cancelled') AS revenue_today,
    (SELECT COUNT(*) FROM products) AS product_count,
    (SELECT COUNT(*) FROM categories) AS category_count;";
}
