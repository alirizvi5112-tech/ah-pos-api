# FastFoodPOS (.NET)

ASP.NET Core Web API + Blazor WebAssembly + ADO.NET + SQL Server.

## Architecture

```
Blazor WASM
  → Controllers (HTTP only)
    → Services (business logic, GST, email, AI, reports)
      → DataAccess (ADO.NET)
        → SQL Server
```

No Entity Framework. Controllers never access the database directly.

## Database

```powershell
sqlcmd -S ".\SQLEXPRESS" -i Database\01_CreateSchema.sql
sqlcmd -S ".\SQLEXPRESS" -i Database\02_SeedData.sql
```

Connection string: `FastFoodPOS.API/appsettings.json` → `ConnectionStrings:DefaultConnection`

## Run

```powershell
# Terminal 1 — API
cd FastFoodPOS.API
dotnet run --launch-profile http

# Terminal 2 — Blazor
cd FastFoodPOS.Blazor
dotnet run --launch-profile http
```

| Surface | URL |
|---|---|
| Kiosk | http://localhost:5247/ |
| Admin | http://localhost:5247/admin |
| Kitchen | http://localhost:5247/kitchen |
| Swagger | http://localhost:5091/swagger |

## Docs

- `PROJECT_CONTEXT.md` — full project context for AI assistants / handoff
- `REQUIREMENTS.md` — implemented features checklist
- `docs/Issue_Fix_Report_Categories.md` — Category Management issue/fix history
- `docs/Email_Fix_Report.md` — Receipt email RCA, fix, and SMTP setup
- `MIGRATION.md` — migration notes
- `CLEANUP_REPORT.md` — legacy removal analysis
