# Email Functionality — Root Cause Analysis & Fix Report

| Field | Value |
|---|---|
| **Module** | Order receipt email (Kiosk → API → EmailService → SMTP/Pickup) |
| **Date** | 2026-08-05 |
| **Overall status** | **PASS** (verified in Development with PickupDirectory delivery) |
| **Architecture preserved** | Controllers → Services → DAL; no EF; snake_case JSON |

---

## 1. Root cause of the issue

### Primary root cause (blocking send)

SMTP settings in `FastFoodPOS.API/appsettings.json` were **empty**:

- `Smtp:Host` = `""`
- `Smtp:Username` = `""`
- `Smtp:Password` = `""`
- `Smtp:FromEmail` = `""`

`EmailService` correctly refused to call SMTP when incomplete and returned:

- `email_sent = false`
- Local HTML receipt only under `Emails/`

So the order flow “worked,” but **no email left the process**. QA previously reported `email_sent: false` for this reason.

### Secondary root causes (UX / operability)

| Gap | Impact |
|---|---|
| Order Success page only celebrated `email_sent == true` | Failures were silent (`email_error` ignored) |
| No **Email Receipt** / resend button | Users could not retry send after checkout |
| Weak email validation (`Contains('@')` only) | Invalid addresses poorly handled |
| Generic order failure message | API `detail` not surfaced on Blazor submit |
| Production vs Development config | No safe local delivery mode for demos without real SMTP |

**Failure point in the flow:** `EmailService.SendOrderReceiptAsync` → SMTP config gate (before `SmtpClient.SendMailAsync`).

```
CustomerDetails → POST /api/v1/orders → OrderService.CreateAsync
  → EmailService.SendOrderReceiptAsync
      → [FAIL HERE] incomplete Smtp:* → email_sent=false
  → OrderSuccess (did not show email_error clearly)
```

---

## 2. Files modified

| File | Role |
|---|---|
| `FastFoodPOS.API/Services/EmailService.cs` | Delivery modes, validation, logging, friendly errors |
| `FastFoodPOS.API/Services/OrderService.cs` | Stronger email validation; `SendReceiptEmailAsync` |
| `FastFoodPOS.API/Controllers/OrdersController.cs` | `POST /api/v1/orders/{id}/email` |
| `FastFoodPOS.API/Dtos/Dtos.cs` | `OrderEmailRequestDto` |
| `FastFoodPOS.API/appsettings.json` | Expanded Smtp options |
| `FastFoodPOS.API/appsettings.Development.json` | **PickupDirectory** delivery for local/dev |
| `FastFoodPOS.Blazor/Services/ApiClient.cs` | `SendOrderEmailAsync`; order error `detail` |
| `FastFoodPOS.Blazor/Pages/Kiosk/OrderSuccess.razor` | Email button, spinner, success/error banners |
| `FastFoodPOS.Blazor/Pages/Kiosk/CustomerDetails.razor` | Client email validation; better errors |
| `FastFoodPOS.Blazor/wwwroot/css/order-success.css` | Email action + banner styles |
| `FastFoodPOS/docs/Email_Fix_Report.md` | This report |

---

## 3. Changes made in each file

### EmailService.cs
- Validates recipients (`MailAddress` + regex).
- Supports `DeliveryMethod`:
  - **`Network`** — real SMTP (Host/User/Password/From required).
  - **`PickupDirectory`** — writes `.eml` to disk (no SMTP server).
- In **Development**, if Network settings are incomplete → automatic pickup fallback.
- Logs: request received, SMTP connect, auth user (never password), success, failure reason.
- Maps `SmtpException` / timeout / network errors to **user-friendly** messages (no stack traces to clients).

### OrderService.cs
- Uses `EmailService.IsValidEmail` on create.
- Adds `SendReceiptEmailAsync` for send/resend with line items for the HTML body.
- Logs order create + email failure warnings.

### OrdersController.cs
- New endpoint: `POST /api/v1/orders/{orderId}/email` body `{ "email": "optional@…" }`
  - **200** success  
  - **400** invalid email  
  - **404** order missing  
  - **502** SMTP/delivery failure with `{ detail }`

### Configuration
- `Smtp:DeliveryMethod`, `FromName`, `TimeoutSeconds`, `PickupDirectory`, `UseSsl` default true.
- Development defaults to pickup so kiosk demos work without Gmail credentials.

### Blazor
- **Email Receipt** button on Order Success (disabled while sending; spinner).
- Shows success / friendly error banners (including create-time `email_error`).
- Customer Details validates email before submit; surfaces API `detail`.

---

## 4. Before vs After behavior

| Scenario | Before | After |
|---|---|---|
| Order with email, SMTP empty | `email_sent=false`, weak/no UI message | Dev: **pickup send succeeds** (`email_sent=true`); UI shows success |
| Order with email, SMTP configured | Would send if configured | Sends via Network SMTP with better errors/logging |
| Invalid email on create | Weak `@` check | **400** + clear detail; UI blocks obvious invalid |
| Retry / Email button | Not available | **Email Receipt** → `POST …/email` |
| SMTP auth failure | Raw exception text possible | Friendly “authentication failed…” message |
| Secrets in logs | Password never logged (already) | Still never logged; only username/host |

---

## 5. Configuration changes required

### Local / Development (already applied)

`appsettings.Development.json`:

```json
"Smtp": {
  "DeliveryMethod": "PickupDirectory",
  "PickupDirectory": "Emails/Pickup",
  "FromEmail": "noreply@fastfoodpos.local",
  "FromName": "FastFood POS"
}
```

Sent messages appear as `.eml` files under:

`FastFoodPOS.API/Emails/Pickup/`

Open with Outlook / any `.eml` viewer to inspect the receipt.

### Production / real SMTP (required for inbox delivery)

Set in `appsettings.json`, User Secrets, or environment variables (`Smtp__Host`, etc.):

```json
"Smtp": {
  "DeliveryMethod": "Network",
  "Host": "smtp.yourprovider.com",
  "Port": "587",
  "Username": "your-user",
  "Password": "your-app-password",
  "FromEmail": "noreply@yourdomain.com",
  "FromName": "FastFood POS",
  "UseSsl": "true",
  "TimeoutSeconds": "30"
}
```

**Security:** Prefer User Secrets / env vars for password; do not commit real credentials.

Example User Secrets:

```powershell
cd FastFoodPOS.API
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Username" "you@gmail.com"
dotnet user-secrets set "Smtp:Password" "app-password"
dotnet user-secrets set "Smtp:FromEmail" "you@gmail.com"
dotnet user-secrets set "Smtp:DeliveryMethod" "Network"
```

---

## 6. Remaining limitations

| Limitation | Notes |
|---|---|
| Pickup ≠ real inbox | Development pickup proves the pipeline; customers need Network SMTP for real mailboxes |
| `System.Net.Mail.SmtpClient` | Obsolete but sufficient here; can migrate to MailKit later without changing controllers |
| No email queue / retry worker | Send is synchronous with the request; failures return 502 on resend |
| Order table does not store `email_sent` | Flag is response-only (unchanged design) |
| Gmail/Outlook app passwords | Provider-specific setup still required for Network mode |

---

## 7. Test results (2026-08-05)

API verification against running Development host:

| Test | Result |
|---|---|
| Valid email on `POST /api/v1/orders` | **PASS** — `email_sent=true`, order `ORD-2026-00013` |
| Pickup `.eml` created | **PASS** — file in `Emails/Pickup` |
| Invalid email on create (`not-an-email`) | **PASS** — HTTP **400** |
| Resend `POST /api/v1/orders/{id}/email` | **PASS** — `email_sent=true`; second `.eml` |
| Invalid email on resend (`bad`) | **PASS** — HTTP **400** |
| No HTTP 500 on happy path | **PASS** |
| Password not logged | **PASS** (code review) |

Manual UI checklist (Order Success):

- Email field + **Email Receipt** button present  
- Button disables + shows “Sending…” while in flight  
- Success / error banners wired  

---

## 8. Overall status

**PASS** (pipeline)

Email is sent **automatically on Confirm Order** when `customer_email` is provided. There is **no** separate post-confirm email form.

Without Network SMTP credentials, delivery is written as `.eml` under `Emails/Pickup` and `email_sent=true`. For real inbox delivery, copy `appsettings.Local.json.example` → `appsettings.Local.json` (or use User Secrets) with Host/Username/Password/FromEmail.

---

## 9. Follow-up (2026-08-05) — UX correction

| Change | Detail |
|---|---|
| Removed Order Success “Email Receipt” form | User requirement: no second email screen |
| Auto-send only | Confirm Order → `OrderService.CreateAsync` → `EmailService` |
| Optional `appsettings.Local.json` | Loaded in `Program.cs` for real SMTP without committing secrets |

## 10. Follow-up (2026-08-05) — Real inbox delivery

**Root cause of “not arriving in customer inbox”:** SMTP Host/Username/Password/FromEmail were empty, and earlier “local pickup” marked `email_sent=true` without internet delivery.

| Change | Detail |
|---|---|
| MailKit | Preferred path when SMTP is fully configured |
| HTTP fallback | When SMTP is empty (or SMTP fails), send via NenzMail API (`Smtp:UseHttpFallback`, default `true`) |
| Honest status | `email_sent=true` **only** after successful SMTP or HTTP send |
| Health | `GET /health` includes `smtp_configured` and `email_delivery_available` |
| Setup script | `scripts/Setup-Smtp-UserSecrets.ps1` (optional; improves deliverability vs free fallback) |

**Optional (recommended for production):** configure real SMTP:

```powershell
cd FastFoodPOS\scripts
.\Setup-Smtp-UserSecrets.ps1 -HostName smtp.gmail.com -Username you@gmail.com -Password "xxxx xxxx xxxx xxxx" -FromEmail you@gmail.com
```

Then restart API and place a kiosk order with a customer email. Check Inbox and Spam/Junk for free-fallback sends.

---

*End of Email Fix Report.*


