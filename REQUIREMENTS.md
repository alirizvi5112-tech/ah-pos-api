# FastFood POS — Requirements & Implemented Features

**Document type:** Current-state requirements (as built)  
**Stack:** ASP.NET Core Web API · Blazor WebAssembly · ADO.NET · SQL Server  
**Version:** 1.0 (.NET migration complete)

---

## 1. Purpose

Self-service fast-food POS for:

- Customer kiosk ordering  
- Kitchen order display  
- Admin catalog, orders, and analytics  

Legacy Python/FastAPI + HTML frontends were replaced by the .NET solution described below.

---

## 2. System overview

| Layer | Technology | Role |
|---|---|---|
| UI | Blazor WASM | Kiosk, Kitchen, Admin |
| API | ASP.NET Core Controllers | HTTP/JSON only |
| Business | C# Services | GST, orders, email, reports, AI |
| Data | ADO.NET DAL | SQL only (no EF) |
| DB | SQL Server | Categories, products, orders, items |

**Default local URLs**

| Surface | URL |
|---|---|
| Kiosk | `http://localhost:5247/` |
| Admin | `http://localhost:5247/admin` |
| Kitchen | `http://localhost:5247/kitchen` |
| API / Swagger | `http://localhost:5091` / `…/swagger` |

---

## 3. Functional requirements (implemented)

### 3.1 Customer kiosk

| ID | Requirement | Status |
|---|---|---|
| K-01 | Welcome / attract screen with **START ORDER** | Done |
| K-02 | Order type: **Dine In** / **Take Away** | Done |
| K-03 | Browse categories and products | Done |
| K-04 | Product detail and add to cart | Done |
| K-05 | Cart: qty +/−, remove, clear, subtotal | Done |
| K-06 | **GST 15%** on cart, checkout, and receipt | Done |
| K-07 | Checkout (cash) → customer details (optional name/email) | Done |
| K-08 | Place order → success / receipt with order number | Done |
| K-09 | Persist order type, payment, totals, line items | Done |
| K-10 | Email receipt when email provided (SMTP-configurable) | Done* |

\*Requires SMTP settings; without SMTP, order still succeeds (`email_sent` may be false).

### 3.2 Kitchen display

| ID | Requirement | Status |
|---|---|---|
| KIT-01 | Kanban: **New → Preparing → Ready → Completed** | Done |
| KIT-02 | Live refresh (poll ~5s) | Done |
| KIT-03 | White order cards: order #, time, qty badges, items | Done |
| KIT-04 | Actions: Start Preparing / Mark Ready / Complete | Done |
| KIT-05 | Status updates via API; completed has no action | Done |

### 3.3 Admin panel

| ID | Requirement | Status |
|---|---|---|
| A-01 | Dashboard with sales KPIs (total, net, GST, AOV, orders) | Done |
| A-02 | Order status KPIs (pending, preparing, completed, etc.) | Done |
| A-03 | Charts: daily/monthly sales, status, top products, categories, order type, payment, revenue vs GST, hourly | Done |
| A-04 | Reports panel (period presets) | Done |
| A-05 | **Categories** CRUD | Done |
| A-06 | **Products** CRUD (name, category, price, description, image paths) | Done |
| A-07 | **Orders** list, filters, status update | Done |
| A-08 | AI chat / forecast helpers (admin API) | Done |
| A-09 | Image upload API (`/api/v1/upload/image`) | Done |

**Gaps (known):** Admin product form uses image **URL fields** (no file-picker UI); **product availability** flag is not in schema/UI.

### 3.4 Cross-cutting

| ID | Requirement | Status |
|---|---|---|
| X-01 | Order numbers `ORD-YYYY-#####` | Done |
| X-02 | Order statuses: pending, confirmed, preparing, ready, completed, cancelled | Done |
| X-03 | CORS for Blazor origins | Done |
| X-04 | Seed catalog (categories/products) via SQL scripts | Done |

---

## 4. Non-functional / architecture

| Area | Requirement |
|---|---|
| Architecture | Controllers → Services → DAL → SQL Server; no EF; no repository abstraction beyond DAL |
| API style | REST JSON, snake_case field names |
| Tax | GST 15%; stored as `subtotal`, `gst_amount`, `total_amount` |
| UI clients | Single Blazor app; three surfaces by route |
| Config | Connection string + SMTP + CORS in `appsettings.json` |
| DB setup | `Database/01_CreateSchema.sql`, `02_SeedData.sql` |

---

## 5. Data model (summary)

- **categories** — id, name, image  
- **products** — id, category_id, name, description, large/small image, price  
- **orders** — order_number, amounts, status, payment_method, order_type, customer fields, created_date  
- **order_items** — order_id, product_id, quantity, price  

---

## 6. API surface (summary)

| Area | Endpoints |
|---|---|
| Categories | `GET/POST/PUT/DELETE /api/v1/categories` |
| Products | `GET/POST/PUT/DELETE /api/v1/products` (+ by category / by id) |
| Orders | `GET/POST /api/v1/orders`, status update, kitchen active |
| Upload | `POST /api/v1/upload/image` |
| Admin | stats, dashboard/sales/top-products reports, AI chat |

---

## 7. QA coverage (as of latest runs)

Automated Playwright (headed Chrome) covered:

- Full kiosk journey (Dine In / Take Away), GST, receipt, persistence  
- Kitchen status actions  
- Product management CRUD + persistence  
- Admin dashboard KPIs, navigation, data accuracy vs API  

Harness lives under `QA_Automation/` (separate from app runtime).

---

## 8. Out of scope / not implemented

- Product availability / out-of-stock toggle  
- Admin UI file picker for images (API upload exists)  
- Card/online payment gateways (cash path only)  
- User login / role-based auth for admin  
- Multi-store / multi-tenant  

---

## 9. Acceptance criteria (current release)

1. Customer can complete a kiosk order (Dine In or Take Away) and see a receipt with order number and GST.  
2. Kitchen can advance orders New → Preparing → Ready → Completed.  
3. Admin can view dashboard metrics, manage categories/products, and update order status.  
4. Orders and catalog persist in SQL Server via ADO.NET APIs.  
5. Solution runs locally with API (~5091) and Blazor (~5247).  

---

*This document describes the system as implemented after the .NET migration. For full AI/assistant context (architecture, APIs, workflows, conventions) see `PROJECT_CONTEXT.md`. For run instructions see `README.md`; for migration notes see `MIGRATION.md`.*
