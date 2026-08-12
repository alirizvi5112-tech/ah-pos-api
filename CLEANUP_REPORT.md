# Legacy Cleanup Report

**Status: completed** — legacy `backend/`, `frontend/`, and `database/` removed after reference analysis.

The running app is **FastFoodPOS** (ASP.NET Core + Blazor + SQL Server). Nothing under the old trees was referenced by the .NET solution at runtime.

Assets already copied into Blazor/API:
- `FastFoodPOS.Blazor/wwwroot/images` (72 files)
- `FastFoodPOS.Blazor/wwwroot/css` (kiosk/admin styles)
- `FastFoodPOS.API/Uploads` (88 files)

---

## Safe to remove — Yes

| File / Folder | Purpose | Used By | Safe To Remove |
|---|---|---|---|
| `backend/` (entire tree) | FastAPI app, routes, SQLAlchemy, Pydantic, Python services, venv, SQLite DB, seed scripts, `.env`, `requirements.txt`, emails | No active .NET references | **Yes** |
| `frontend/` (entire tree) | Legacy HTML/JS/jQuery kiosk, admin, kitchen pages | No active .NET references (CSS/images already in Blazor `wwwroot`) | **Yes** |
| `database/database.sql` | Old SQLite schema script | Superseded by `FastFoodPOS/Database/*.sql` | **Yes** |
| `database/` | Empty after script removal | — | **Yes** |
| `FastFoodPOS.API/Models/Customer.cs` | Unused C# model (orders use name/email fields) | No references | **Yes** |

### backend/ detail (examples)

| File Name | Purpose | Used By | Safe To Remove |
|---|---|---|---|
| `backend/app/main.py` | FastAPI entrypoint | Legacy only | Yes |
| `backend/app/routes/*.py` | FastAPI routes | Legacy only | Yes |
| `backend/app/models/*.py` | SQLAlchemy models | Legacy only | Yes |
| `backend/app/schemas/*.py` | Pydantic schemas | Legacy only | Yes |
| `backend/app/services/*.py` | Python business logic | Legacy only | Yes |
| `backend/app/database/session.py` | SQLite/SQLAlchemy session | Legacy only | Yes |
| `backend/requirements.txt` | Python deps | Legacy only | Yes |
| `backend/venv/` | Python virtualenv | Legacy only | Yes |
| `backend/fastfood_pos.db` | SQLite database | Legacy only | Yes |
| `backend/seed_*.py` | SQLite seed utilities | Legacy only | Yes |

### frontend/ detail (examples)

| File Name | Purpose | Used By | Safe To Remove |
|---|---|---|---|
| `frontend/pages/*.html` | Kiosk HTML screens | Legacy only | Yes |
| `frontend/js/*.js` | jQuery/API handlers | Legacy only | Yes |
| `frontend/admin/**` | Admin HTML/JS | Legacy only | Yes |
| `frontend/css/**` | Legacy stylesheets | Copied into Blazor `wwwroot/css` | Yes |
| `frontend/images/**` | Product/category images | Copied into Blazor `wwwroot/images` | Yes |

---

## Keep — No

| File / Folder | Purpose | Used By | Safe To Remove |
|---|---|---|---|
| `FastFoodPOS/` | Full .NET solution | Active application | **No** |
| `FastFoodPOS/Database/*.sql` | SQL Server schema + seed | DB setup | **No** |
| `FastFoodPOS.Blazor/wwwroot/**` | Live Blazor CSS/images | Blazor UI | **No** |
| `FastFoodPOS.API/Uploads/**` | Product/category uploads | API static files | **No** |
| `documentation/` | Presentation / project docs | Human reference (not runtime) | **No** |
| Root `.gitignore` | Ignore rules (will be updated) | Git | **No** |

---

## .NET dead-code cleanup

| Item | Action |
|---|---|
| `Models/Customer.cs` | Remove (unused) |
| Unused `using` in `Program.cs` | Remove `Helpers` if unused |
| Root `README.md` | Rewrite for .NET-only project |
| `.gitignore` | Replace Python ignores with .NET ignores |
| `MIGRATION.md` / `README.md` under FastFoodPOS | Drop “keep old project” notes |
