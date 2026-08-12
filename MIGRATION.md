# FastFoodPOS — .NET Migration Notes

## Architecture

```
Blazor WASM (UI)
      ↓ HTTP JSON
ASP.NET Core Controllers
      ↓
C# Services (business logic)
      ↓
ADO.NET Data Access Layer
      ↓
SQL Server
```

**Blazor choice:** Blazor WebAssembly (standalone) — matches a separated kiosk UI talking to a REST API.

## Feature map

| Feature | Implementation |
|---|---|
| Kiosk order flow | Blazor pages under `Pages/Kiosk/` |
| GST 15% | `Helpers/GSTCalculator.cs` + `OrderService` |
| Email receipt | `EmailService` + `ReceiptGenerator` |
| Kitchen display | `Pages/Kitchen.razor` |
| Admin CRUD / reports | `Pages/Admin/Dashboard.razor` + report/AI APIs |
| AI / forecast | `AIService`, `ForecastService` |

## Connection string

`FastFoodPOS.API/appsettings.json` → `ConnectionStrings:DefaultConnection`  
Used only via `DataAccess/DatabaseConnection.cs`.

Legacy Python/FastAPI and HTML/JS frontends were removed after migration (see `CLEANUP_REPORT.md`).
