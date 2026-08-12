using System.Net;
using System.Text;
using FastFoodPOS.API.Models;

namespace FastFoodPOS.API.Helpers;

public static class ReceiptGenerator
{
    public static string BuildHtml(
        Order order,
        IEnumerable<(string Name, int Quantity, decimal Price, decimal LineTotal)> items,
        string taxLabel = "GST (15%)")
    {
        var name = string.IsNullOrWhiteSpace(order.CustomerName) ? "Guest" : order.CustomerName.Trim();
        var date = order.CreatedDate.Kind == DateTimeKind.Utc
            ? order.CreatedDate.ToLocalTime()
            : order.CreatedDate;

        var sb = new StringBuilder();
        sb.Append("""
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Order Receipt</title>
</head>
<body style="margin:0;padding:0;background:#f4f4f4;font-family:Segoe UI,Helvetica Neue,Arial,sans-serif;color:#292929;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:#f4f4f4;padding:24px 12px;">
    <tr>
      <td align="center">
        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:560px;background:#ffffff;border:1px solid #e0e0e0;border-radius:8px;overflow:hidden;">
          <tr>
            <td style="background:#da291c;padding:20px 24px;text-align:center;">
              <div style="display:inline-block;background:#ffbc0d;color:#da291c;font-weight:900;font-size:22px;width:40px;height:40px;line-height:40px;border-radius:6px;">M</div>
              <div style="color:#ffffff;font-size:20px;font-weight:700;margin-top:10px;">FastFood POS System</div>
            </td>
          </tr>
          <tr>
            <td style="padding:28px 24px 8px;">
              <p style="margin:0 0 8px;font-size:16px;">Hi 
""");
        sb.Append(WebUtility.HtmlEncode(name));
        sb.Append("""
,</p>
              <p style="margin:0;font-size:15px;color:#6f6f6f;">Thank you for your order.</p>
            </td>
          </tr>
          <tr>
            <td style="padding:16px 24px;">
              <div style="background:#f7f7f7;border-radius:6px;padding:14px 16px;">
                <div style="font-size:13px;color:#6f6f6f;">Order Number</div>
                <div style="font-size:20px;font-weight:700;margin-top:2px;">
""");
        sb.Append(WebUtility.HtmlEncode(order.OrderNumber));
        sb.Append("""
</div>
                <div style="font-size:13px;color:#6f6f6f;margin-top:10px;">Date and Time</div>
                <div style="font-size:14px;margin-top:2px;">
""");
        sb.Append(WebUtility.HtmlEncode(date.ToString("dd MMM yyyy, hh:mm tt")));
        sb.Append("""
</div>
              </div>
            </td>
          </tr>
          <tr>
            <td style="padding:8px 24px 0;">
              <div style="font-size:14px;font-weight:700;margin-bottom:8px;">Order Items</div>
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0">
                <tr>
                  <th align="left" style="padding:0 0 8px;font-size:12px;color:#6f6f6f;font-weight:600;">Product</th>
                  <th align="center" style="padding:0 0 8px;font-size:12px;color:#6f6f6f;font-weight:600;">Qty</th>
                  <th align="right" style="padding:0 0 8px;font-size:12px;color:#6f6f6f;font-weight:600;">Price</th>
                </tr>
""");

        foreach (var item in items)
        {
            sb.Append("""
                <tr>
                  <td style="padding:10px 0;border-bottom:1px solid #eee;color:#292929;">
""");
            sb.Append(WebUtility.HtmlEncode(item.Name));
            sb.Append("""
</td>
                  <td style="padding:10px 0;border-bottom:1px solid #eee;text-align:center;color:#6f6f6f;">
""");
            sb.Append(item.Quantity);
            sb.Append("""
</td>
                  <td style="padding:10px 0;border-bottom:1px solid #eee;text-align:right;color:#292929;font-weight:600;">
                    Rs. 
""");
            sb.Append(item.LineTotal.ToString("N2"));
            sb.Append("""
                  </td>
                </tr>
""");
        }

        sb.Append("""
              </table>
            </td>
          </tr>
          <tr>
            <td style="padding:16px 24px 28px;">
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-top:1px solid #e0e0e0;padding-top:12px;">
                <tr>
                  <td style="padding:6px 0;color:#6f6f6f;">Subtotal</td>
                  <td align="right" style="padding:6px 0;">Rs. 
""");
        sb.Append(order.Subtotal.ToString("N2"));
        sb.Append("""
</td>
                </tr>
                <tr>
                  <td style="padding:6px 0;color:#6f6f6f;">
""");
        sb.Append(WebUtility.HtmlEncode(taxLabel));
        sb.Append("""
</td>
                  <td align="right" style="padding:6px 0;">Rs. 
""");
        sb.Append(order.GstAmount.ToString("N2"));
        sb.Append("""
</td>
                </tr>
                <tr>
                  <td style="padding:10px 0 0;font-size:18px;font-weight:700;">Total Amount</td>
                  <td align="right" style="padding:10px 0 0;font-size:18px;font-weight:700;">Rs. 
""");
        sb.Append(order.TotalAmount.ToString("N2"));
        sb.Append("""
</td>
                </tr>
              </table>
              <p style="margin:24px 0 0;font-size:14px;color:#6f6f6f;text-align:center;">
                Thank you for visiting us.
              </p>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""");
        return sb.ToString();
    }
}
