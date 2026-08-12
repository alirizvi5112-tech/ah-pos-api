# FastFood POS — Complete Project Context

**Audience:** AI assistants (ChatGPT / Cursor) working on this codebase  
**Purpose:** Single source of truth for requirements, architecture, and current implementation  
**Last updated:** 2026-08-03 · .NET migration complete (v1.0)

---

## How to use this document

Before proposing features, bug fixes, or refactors:

1. Read this document and stay consistent with the architecture, naming, and business rules below.  
2. Prefer extending existing Services / DAL / Blazor pages — do **not** introduce Entity Framework, a second frontend, or parallel APIs.  
3. Preserve JSON **snake_case**, GST **15%**, order statuses, and Controllers → Services → DAL layering.  
4. Call out conflicts with “Known gaps / constraints” if a request would change them.  
5. Related short docs: `README.md` (run), `MIGRATION.md` (history), `REQUIREMENTS.md` (feature checklist).

---

## 1. Product purpose

Self-service fast-food POS with three UI surfaces in one Blazor WASM app:

| Surface | Route | Users |
|---|---|---|
| Customer kiosk | `/` … `/order-success` | Guests ordering food |
| Kitchen display | `/kitchen` | Kitchen staff |
| Admin panel | `/admin` | Managers (catalog, orders, analytics) |

**History:** Originally Python/FastAPI + HTML/JS + SQLite. Fully migrated to ASP.NET Core + Blazor WASM + ADO.NET + SQL Server. Legacy Python/HTML removed (`CLEANUP_REPORT.md`).

---

## 2. Technology stack

| Layer | Choice | Notes |
|---|---|---|
| Runtime | .NET 9 | `net9.0` projects |
| API | ASP.NET Core Web API | Controllers + Swagger (dev) |
| UI | Blazor WebAssembly (standalone) | Talks to API over HTTP/JSON |
| Data access | ADO.NET (`Microsoft.Data.SqlClient`) | **No Entity Framework** |
| Database | SQL Server (local: `.\SQLEXPRESS`) | DB name `FastFoodPOS` |
| JSON | `System.Text.Json` snake_case_lower | Case-insensitive deserialize |
| Charts / admin UI | Chart.js (via Admin Dashboard) | Client-side |
| Email | SMTP / PickupDirectory (`Smtp` config) | Dev defaults to pickup; Network SMTP for production |
| QA (optional) | Playwright headed Chrome | Repo folder `QA_Automation/` — does not modify app |

**Solution layout**

```
FastFood_POS_System/
├── FastFoodPOS/
│   ├── FastFoodPOS.API/          # REST API
│   ├── FastFoodPOS.Blazor/       # WASM UI
│   ├── Database/                 # 01_CreateSchema.sql, 02_SeedData.sql
│   ├── README.md, MIGRATION.md, REQUIREMENTS.md, PROJECT_CONTEXT.md
│   └── FastFoodPOS.sln
└── QA_Automation/                # Playwright E2E (separate)
```

---

## 3. System architecture

```
Browser (Blazor WASM)
    │  HTTP JSON (ApiBaseUrl → http://localhost:5091/)
    ▼
ASP.NET Controllers     ← thin: validate, map DTO ↔ response, HTTP codes
    ▼
C# Services             ← business logic (GST, email, reports, AI)
    ▼
DataAccess (DAL)        ← SqlCommand + SqlQueries constants
    ▼
SQL Server
```

**Hard rules**

- Controllers never open SQL connections.  
- Services own validation and domain rules.  
- DAL owns parameterized SQL only.  
- Static uploads served from `FastFoodPOS.API/Uploads` at `/uploads/...`.  
- CORS policy `BlazorCors` from `Cors:Origins` in `appsettings.json`.

**DI registration (API):** Singleton `DatabaseConnection`; Scoped DALs + Services (`Category*`, `Product*`, `Order*`, `Admin*`, `Email`, `AI`, `Forecast`, `Report`).

**Blazor DI:** `HttpClient` + `ApiClient`, `CartState`, `KioskSession`, `MediaUrl`.

---

## 4. Modules & file map

### 4.1 API (`FastFoodPOS.API`)

| Area | Path |
|---|---|
| Controllers | `Controllers/*Controller.cs` |
| Services | `Services/*Service.cs` |
| DAL | `DataAccess/*DAL.cs`, `SqlQueries.cs`, `DatabaseConnection.cs` |
| DTOs | `Dtos/Dtos.cs` |
| Models | `Models/{Category,Product,Order,OrderItem}.cs` |
| Helpers | `Helpers/GSTCalculator.cs`, `ReceiptGenerator.cs` |
| Config | `appsettings.json` |
| Uploads | `Uploads/` → URL `/uploads/{folder}/{file}` |
| Email drafts | `Emails/ORD-*.html` (generated receipts) |

### 4.2 Blazor UI (`FastFoodPOS.Blazor`)

| Module | Pages / assets |
|---|---|
| Kiosk | `Pages/Kiosk/Welcome`, `Categories`, `Products`, `ProductDetail`, `Cart`, `Checkout`, `CustomerDetails`, `OrderSuccess` |
| Kitchen | `Pages/Kitchen.razor` + `wwwroot/css/kitchen.css` |
| Admin | `Pages/Admin/Dashboard.razor` + `wwwroot/css/admin/admin.css` (dashboard, reports, categories, products, orders, AI chat in one page) |
| Client API | `Services/ApiClient.cs` |
| Cart / session | `Services/CartState.cs`, `KioskSession` (sessionStorage) |
| Models | `Models/Dtos.cs` |
| Config | `wwwroot/appsettings.json` → `ApiBaseUrl` |

### 4.3 Database scripts

- `Database/01_CreateSchema.sql` — create DB + tables + indexes  
- `Database/02_SeedData.sql` — McDonald’s-style categories/products seed  

---

## 5. Implemented features

### 5.1 Customer kiosk

1. Welcome / attract → **START ORDER**  
2. Order type: **Dine In** (`dine-in`) or **Take Away** (`take-away`) — stored in sessionStorage  
3. Browse categories → products → product detail → add to cart  
4. Cart: quantity +/−, remove, clear; GST preview  
5. Checkout (payment path: **cash**) → optional customer name/email  
6. `POST /api/v1/orders` → success screen with order number + receipt totals  
7. Cart persisted in `sessionStorage` key `kiosk_cart`

### 5.2 Kitchen

- Kanban columns: **New | Preparing | Ready | Completed**  
- Poll every **5 seconds** via `GET /api/v1/orders/kitchen/active`  
- Actions: Start Preparing → Mark Ready → Complete  
- White order cards (order #, time, qty badges, line items)

### 5.3 Admin

- Dashboard KPIs: total sales, net sales, GST, AOV, order counts by status  
- Charts: daily/monthly sales, status, top products, category sales, order type, payment method, revenue vs GST, hourly  
- Reports with date presets  
- Categories CRUD, Products CRUD, Orders list + status update  
- Rule-based AI chat (`POST /api/v1/admin/ai/chat`) for sales Q&A / forecast  
- Image upload API exists; admin form currently uses **image URL text fields**

---

## 6. Workflows

### 6.1 Place order (happy path)

```
Welcome → Order type → Categories → Products → Detail → Cart
  → Checkout (cash) → Customer details (optional)
  → POST /api/v1/orders
  → OrderSuccess (order_number, GST, totals)
  → Kitchen sees order as New (status pending)
```

### 6.2 Kitchen status progression

| UI column | DB statuses included | Next action sets |
|---|---|---|
| New | `pending`, `confirmed` | `preparing` |
| Preparing | `preparing` | `ready` |
| Ready | `ready` | `completed` |
| Completed | `completed` | (none) |

Cancelled orders are excluded from kitchen active query.  
Allowed statuses everywhere: `pending`, `confirmed`, `preparing`, `ready`, `completed`, `cancelled`.

### 6.3 Admin catalog change

```
Admin → Categories/Products form → POST/PUT/DELETE API → SQL Server
Kiosk reads same catalog on next load
```

---

## 7. Business logic (must preserve)

### 7.1 GST (15%)

- Constant: `GSTCalculator.TaxRate = 0.15m` (API) and `CartState.TaxRate = 0.15m` (UI)  
- Formula: `subtotal = round(raw, 2)`; `gst = round(subtotal * 0.15, 2)`; `total = round(subtotal + gst, 2)`  
- MidpointRounding: AwayFromZero on API  
- Server recalculates from **live product prices** on order create (client totals are display-only)

### 7.2 Order create (`OrderService.CreateAsync`)

- At least one item; each `product_id` must exist  
- Subtotal from `product.Price * quantity` (not client-sent prices)  
- Defaults: `payment_method = cash`, `order_type = dine-in`, `status = pending`  
- Order number: `ORD-{YYYY}-{#####}` (year + sequential)  
- Email optional; if present must contain `@`; trim + lowercase  
- On email: `EmailService` + `ReceiptGenerator`; response fields `email_sent`, `email_error`  
- `created_date` stored as UTC (`SYSUTCDATETIME` / `DateTime.UtcNow`)

### 7.3 Currency / copy

- UI often shows **Rs.** (rupees-style labeling)  
- Seed prices mix ranges (e.g. Soft Drink `2.49` is a known data anomaly)

### 7.4 Images

- Paths may be relative (`../images/...`) or `/uploads/...`  
- Blazor `MediaUrl` resolves against API base for display  
- Upload: `POST /api/v1/upload/image?folder=products|categories` → `{ url, path }`

---

## 8. Database structure

### 8.1 Tables

**categories**  
`id` IDENTITY PK · `name` NVARCHAR(100) · `image` NVARCHAR(500) NULL

**products**  
`id` IDENTITY PK · `category_id` FK → categories · `name` · `description` · `large_image` · `small_image` · `price` DECIMAL(10,2) ≥ 0  
**No availability / active flag.**

**orders**  
`id` · `order_number` UNIQUE · `subtotal` · `gst_amount` · `total_amount` · `status` (CHECK list) · `payment_method` · `order_type` · `customer_name` · `customer_email` · `created_date` DATETIME2 UTC

**order_items**  
`id` · `order_id` FK CASCADE · `product_id` FK · `quantity` > 0 · `price` (unit price snapshot)

**users**  
`id` · `name` · `email` UNIQUE · `password` · `role` ∈ admin|manager|cashier|kitchen  
**Schema exists; login/auth not implemented in UI/API.**

### 8.2 Setup

```powershell
sqlcmd -S ".\SQLEXPRESS" -i Database\01_CreateSchema.sql
sqlcmd -S ".\SQLEXPRESS" -i Database\02_SeedData.sql
```

Connection string: `FastFoodPOS.API/appsettings.json` → `ConnectionStrings:DefaultConnection`

---

## 9. REST API reference

Base: `http://localhost:5091` · Prefix: `/api/v1` · JSON snake_case

### Categories — `/api/v1/categories`

| Method | Path | Body / notes |
|---|---|---|
| GET | `/` | List |
| POST | `/` | `{ name, image? }` |
| PUT | `/{categoryId}` | `{ name, image? }` |
| DELETE | `/{categoryId}` | |

### Products — `/api/v1/products`

| Method | Path | Body / notes |
|---|---|---|
| GET | `/` | List all |
| GET | `/category/{categoryId}` | By category |
| GET | `/{productId}` | One |
| POST | `/` | `{ category_id, name, description?, large_image?, small_image?, price }` |
| PUT | `/{productId}` | same fields |
| DELETE | `/{productId}` | |

### Orders — `/api/v1/orders`

| Method | Path | Body / notes |
|---|---|---|
| GET | `/` | All (items omitted) |
| GET | `/kitchen/active` | Non-cancelled, with items |
| GET | `/{orderId}` | With items |
| POST | `/` | `{ items:[{product_id,quantity}], payment_method?, order_type?, customer_name?, customer_email? }` → **201** |
| PUT | `/{orderId}/status` | `{ status }` |

Errors: `{ detail: "..." }` with 400/404.

Also: `GET /api/v1/kitchen/active` (KitchenController — parallel kitchen list).

### Upload — `/api/v1/upload`

| Method | Path | Notes |
|---|---|---|
| POST | `/image?folder=products` | multipart `file` → `{ url, path }` |

### Admin

| Method | Path | Notes |
|---|---|---|
| GET | `/api/v1/admin/stats` | Quick stats |
| GET | `/api/v1/admin/reports/dashboard?preset=` | Full dashboard payload |
| GET | `/api/v1/admin/reports/sales?preset=` | Sales series |
| GET | `/api/v1/admin/reports/top-products?preset=&limit=` | Top products |
| POST | `/api/v1/admin/ai/chat` | `{ message }` → `{ reply, tools_used, data }` |

**Report presets:** `today`, `yesterday`, `last_7_days`, `this_month`; anything else (incl. `last_30_days`) → last 30 days (`ReportService.ResolveRange`).

### Health

`GET /health` → `{ status, app, environment }`

---

## 10. UI routes (Blazor)

| Route | Page |
|---|---|
| `/` | Welcome |
| `/categories` | Categories |
| `/products/{categoryId}` | Products |
| `/product/{productId}` | Product detail |
| `/cart` | Cart |
| `/checkout` | Checkout |
| `/customer-details` | Customer details |
| `/order-success` | Order success / receipt |
| `/kitchen` | Kitchen board |
| `/admin` | Admin dashboard (all admin tabs) |

Local defaults: Blazor `http://localhost:5247`, API `http://localhost:5091`.

---

## 11. Configuration

**API `appsettings.json`**

- `ConnectionStrings:DefaultConnection` — SQL Server  
- `Smtp:*` — Host, Port, Username, Password, FromEmail, UseSsl (empty = email skipped/fails softly)  
- `Cors:Origins` — comma-separated Blazor origins  

**Blazor `wwwroot/appsettings.json`**

- `ApiBaseUrl`: `http://localhost:5091/`

---

## 12. Known gaps & constraints (current state)

Treat as intentional until explicitly requested:

| Gap | Detail |
|---|---|
| No auth | `users` table unused; Admin/Kitchen open |
| No product availability | Cannot mark out-of-stock |
| Admin image UI | URL fields only; upload API unused by form |
| Payments | Cash path only |
| Multi-tenant | Single store |
| Soft Drink price | Seed `2.49` vs typical Rs. scale |
| Email | Dev: PickupDirectory → `Emails/Pickup/*.eml`; Production: configure Network SMTP (see `docs/Email_Fix_Report.md`) |
| Favicon | `/favicon.ico` may 404 |
| Invalid email UX | API returns clear 400; UI may show generic failure |
| Kitchen timestamps | Order time UTC→local; “Last updated” is local clock |

---

## 13. Conventions for future changes

1. **New endpoint** → Controller method + Service method + DAL/SQL if needed; keep snake_case JSON.  
2. **New kiosk step** → Blazor page under `Pages/Kiosk/`, wire `ApiClient` / `CartState` / `KioskSession`.  
3. **Schema change** → Update `01_CreateSchema.sql` (+ migration script if DB already deployed); update Models, DAL, DTOs, Blazor models together.  
4. **Tax/status/order number** → Change only in one place each (`GSTCalculator`, status HashSet + DB CHECK, `GenerateOrderNumberAsync`) and keep UI in sync.  
5. **Do not** add EF Core, switch to SignalR unless asked, or resurrect Python/HTML clients.  
6. **QA** → Prefer extending `QA_Automation/` without changing app unless fixing a product bug.  
7. **Currency/branding** — McDonald’s-inspired demo UI; keep existing CSS structure when possible.

---

## 14. Acceptance criteria (current release)

1. Full kiosk order (Dine In / Take Away) produces persisted order + receipt with GST.  
2. Kitchen can move New → Preparing → Ready → Completed.  
3. Admin can manage categories/products, view dashboard/reports, update order status.  
4. All persistence via SQL Server + ADO.NET.  
5. API + Blazor run locally on ports above.

---

## 15. Quick run book

```powershell
# DB (once)
sqlcmd -S ".\SQLEXPRESS" -i FastFoodPOS\Database\01_CreateSchema.sql
sqlcmd -S ".\SQLEXPRESS" -i FastFoodPOS\Database\02_SeedData.sql

# API
cd FastFoodPOS\FastFoodPOS.API
dotnet run --launch-profile http

# Blazor (second terminal)
cd FastFoodPOS\FastFoodPOS.Blazor
dotnet run --launch-profile http
```

---

*End of project context. Prefer this file over scattered notes when answering implementation questions.*
