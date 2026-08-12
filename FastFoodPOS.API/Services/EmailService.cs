using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FastFoodPOS.API.Helpers;
using FastFoodPOS.API.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FastFoodPOS.API.Services;

public class EmailService
{
    private static readonly Regex SimpleEmail = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly object FallbackInboxLock = new();
    private static string? _fallbackFromEmail;
    private static DateTimeOffset _fallbackExpiresUtc = DateTimeOffset.MinValue;

    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _emailDir;

    public EmailService(
        IConfiguration config,
        ILogger<EmailService> logger,
        IWebHostEnvironment env,
        IHttpClientFactory httpClientFactory)
    {
        _config = config;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _emailDir = Path.Combine(env.ContentRootPath, "Emails");
        Directory.CreateDirectory(_emailDir);
    }

    /// <summary>True when Network SMTP credentials are fully configured.</summary>
    public bool IsSmtpConfigured() => IsNetworkReady(ReadSmtpOptions());

    /// <summary>True when SMTP is ready, or free HTTP fallback is enabled (default).</summary>
    public bool IsDeliveryAvailable() =>
        IsSmtpConfigured() || IsFallbackEnabled();

    public bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        email = email.Trim();
        if (email.Length > 254 || !SimpleEmail.IsMatch(email)) return false;
        try
        {
            _ = MailboxAddress.Parse(email);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<(bool Sent, string? Error)> SendOrderReceiptAsync(
        string toEmail,
        Order order,
        IEnumerable<(string Name, int Quantity, decimal Price, decimal LineTotal)> items)
    {
        _logger.LogInformation(
            "Email request received for order {OrderNumber} to {Domain}",
            order.OrderNumber,
            MaskEmailDomain(toEmail));

        if (!IsValidEmail(toEmail))
        {
            _logger.LogWarning("Invalid recipient email for order {OrderNumber}", order.OrderNumber);
            return (false, "Please enter a valid recipient email address.");
        }

        toEmail = toEmail.Trim();
        var html = ReceiptGenerator.BuildHtml(order, items);

        // Always archive a local HTML copy (not a substitute for inbox delivery).
        var localHtml = Path.Combine(_emailDir, $"{order.OrderNumber}.html");
        await File.WriteAllTextAsync(localHtml, html);
        _logger.LogInformation("Receipt HTML archived at {Path}", localHtml);

        var opts = ReadSmtpOptions();
        if (IsNetworkReady(opts))
        {
            try
            {
                return await SendViaMailKitAsync(toEmail, order, html, opts);
            }
            catch (Exception ex)
            {
                var friendly = MapException(ex);
                _logger.LogError(ex, "SMTP failed for order {OrderNumber}: {Reason}", order.OrderNumber, friendly);

                if (!IsFallbackEnabled())
                    return (false, friendly);

                _logger.LogWarning("Falling back to HTTP email delivery for order {OrderNumber}", order.OrderNumber);
            }
        }
        else if (!IsFallbackEnabled())
        {
            const string msg =
                "Email server is not configured. Receipt was not delivered to the customer inbox. " +
                "Set Smtp Host, Username, Password, and FromEmail (see appsettings.Local.json.example or User Secrets).";
            _logger.LogError(
                "SMTP not configured and fallback disabled — cannot deliver order {OrderNumber}. Archive only: {Path}",
                order.OrderNumber,
                localHtml);
            return (false, msg);
        }

        try
        {
            return await SendViaNenzMailAsync(toEmail, order, html);
        }
        catch (Exception ex)
        {
            var friendly = "Unable to send the email right now. Please ask staff for a printed receipt.";
            _logger.LogError(ex, "HTTP email fallback failed for order {OrderNumber}", order.OrderNumber);
            return (false, friendly);
        }
    }

    private async Task<(bool Sent, string? Error)> SendViaMailKitAsync(
        string toEmail, Order order, string html, SmtpOptions opts)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(
            string.IsNullOrWhiteSpace(opts.FromName) ? "FastFood POS" : opts.FromName!,
            opts.FromEmail!));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = $"Your FastFood POS Receipt — {order.OrderNumber}";
        message.Body = new TextPart("html") { Text = html };

        using var client = new SmtpClient();
        client.Timeout = opts.TimeoutMs;

        var secure = opts.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        _logger.LogInformation(
            "Connecting SMTP {Host}:{Port} ({Secure}) for order {OrderNumber}",
            opts.Host, opts.Port, secure, order.OrderNumber);

        await client.ConnectAsync(opts.Host!, opts.Port, secure);
        await client.AuthenticateAsync(opts.Username!, opts.Password!);
        await client.SendAsync(message);
        await client.DisconnectAsync(true);

        _logger.LogInformation(
            "Email delivered via SMTP for order {OrderNumber} to {Domain}",
            order.OrderNumber,
            MaskEmailDomain(toEmail));

        return (true, null);
    }

    private async Task<(bool Sent, string? Error)> SendViaNenzMailAsync(string toEmail, Order order, string html)
    {
        var client = _httpClientFactory.CreateClient("NenzMail");
        var from = await EnsureFallbackInboxAsync(client);
        var subject = $"Your FastFood POS Receipt — {order.OrderNumber}";
        var text = $"Thank you for your order {order.OrderNumber}. Total: Rs. {order.TotalAmount:N2}";

        _logger.LogInformation(
            "Sending receipt via HTTP email API for order {OrderNumber} from {FromDomain} to {ToDomain}",
            order.OrderNumber,
            MaskEmailDomain(from),
            MaskEmailDomain(toEmail));

        using var response = await client.PostAsJsonAsync("/api/send", new
        {
            from,
            to = toEmail,
            subject,
            text,
            html
        });

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "HTTP email API rejected order {OrderNumber}: {Status} {Body}",
                order.OrderNumber,
                (int)response.StatusCode,
                Truncate(body, 300));
            return (false, "Unable to send the email right now. Please ask staff for a printed receipt.");
        }

        NenzSendResponse? parsed = null;
        try
        {
            parsed = System.Text.Json.JsonSerializer.Deserialize<NenzSendResponse>(body);
        }
        catch
        {
            // Some responses may not include success flag; HTTP 2xx is enough.
        }

        if (parsed?.Success == false)
        {
            _logger.LogError("HTTP email API returned success=false for order {OrderNumber}: {Body}", order.OrderNumber, Truncate(body, 300));
            return (false, "Unable to send the email right now. Please ask staff for a printed receipt.");
        }

        _logger.LogInformation(
            "Email delivered via HTTP fallback for order {OrderNumber} to {Domain}",
            order.OrderNumber,
            MaskEmailDomain(toEmail));

        return (true, null);
    }

    private async Task<string> EnsureFallbackInboxAsync(HttpClient client)
    {
        lock (FallbackInboxLock)
        {
            if (!string.IsNullOrWhiteSpace(_fallbackFromEmail) &&
                _fallbackExpiresUtc > DateTimeOffset.UtcNow.AddMinutes(5))
            {
                return _fallbackFromEmail!;
            }
        }

        using var response = await client.PostAsync("/api/inbox/create", content: null);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<NenzInboxResponse>()
            ?? throw new InvalidOperationException("HTTP email API returned an empty inbox response.");

        if (string.IsNullOrWhiteSpace(created.Email))
            throw new InvalidOperationException("HTTP email API did not return an inbox address.");

        var expires = created.ExpiresAt ?? DateTimeOffset.UtcNow.AddMinutes(55);
        lock (FallbackInboxLock)
        {
            _fallbackFromEmail = created.Email.Trim();
            _fallbackExpiresUtc = expires;
        }

        _logger.LogInformation("Created HTTP email fallback inbox {Domain}", MaskEmailDomain(created.Email));
        return created.Email.Trim();
    }

    private bool IsFallbackEnabled()
    {
        var raw = _config["Smtp:UseHttpFallback"];
        if (string.IsNullOrWhiteSpace(raw)) return true; // default on so kiosk receipts can deliver without SMTP
        return !string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase);
    }

    private SmtpOptions ReadSmtpOptions()
    {
        var port = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
        var useSslConfig = !string.Equals(_config["Smtp:UseSsl"], "false", StringComparison.OrdinalIgnoreCase);
        var timeoutSec = int.TryParse(_config["Smtp:TimeoutSeconds"], out var t) ? t : 30;

        return new SmtpOptions
        {
            Host = NullIfWhite(_config["Smtp:Host"]),
            Port = port,
            Username = NullIfWhite(_config["Smtp:Username"]),
            Password = NullIfWhite(_config["Smtp:Password"]),
            FromEmail = NullIfWhite(_config["Smtp:FromEmail"]),
            FromName = NullIfWhite(_config["Smtp:FromName"]) ?? "FastFood POS",
            UseSsl = useSslConfig,
            TimeoutMs = Math.Clamp(timeoutSec, 5, 120) * 1000
        };
    }

    private static bool IsNetworkReady(SmtpOptions o) =>
        !string.IsNullOrWhiteSpace(o.Host)
        && !string.IsNullOrWhiteSpace(o.Username)
        && !string.IsNullOrWhiteSpace(o.Password)
        && !string.IsNullOrWhiteSpace(o.FromEmail);

    private static string MapException(Exception ex) => ex switch
    {
        AuthenticationException =>
            "Email authentication failed. Check SMTP username and app password.",
        SmtpCommandException smtp when smtp.ErrorCode == SmtpErrorCode.RecipientNotAccepted =>
            "The recipient email address was rejected by the mail server.",
        SmtpCommandException =>
            "The email server rejected the message. Please try again later.",
        SslHandshakeException =>
            "Could not establish a secure connection to the email server.",
        TimeoutException => "The email server timed out. Please try again.",
        OperationCanceledException => "The email request timed out. Please try again.",
        SocketException => "A network error occurred while contacting the email server.",
        IOException => "A network error occurred while contacting the email server.",
        ParseException => "Please enter a valid recipient email address.",
        _ when ex.InnerException != null => MapException(ex.InnerException),
        _ => "Unable to send the email right now. Please ask staff for a printed receipt."
    };

    private static string MaskEmailDomain(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "(invalid)";
        return "***@" + email[(email.IndexOf('@') + 1)..];
    }

    private static string Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? "" : value.Length <= max ? value : value[..max] + "...";

    private static string? NullIfWhite(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class SmtpOptions
    {
        public string? Host { get; init; }
        public int Port { get; init; }
        public string? Username { get; init; }
        public string? Password { get; init; }
        public string? FromEmail { get; init; }
        public string? FromName { get; init; }
        public bool UseSsl { get; init; }
        public int TimeoutMs { get; init; } = 30_000;
    }

    private sealed class NenzInboxResponse
    {
        [JsonPropertyName("email")]
        public string? Email { get; set; }

        [JsonPropertyName("expiresAt")]
        public DateTimeOffset? ExpiresAt { get; set; }
    }

    private sealed class NenzSendResponse
    {
        [JsonPropertyName("success")]
        public bool? Success { get; set; }
    }
}
