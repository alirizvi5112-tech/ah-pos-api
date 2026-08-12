# QA Automation Reports Application

Standalone dashboard for Playwright QA JSON reports. **Does not modify** the POS Admin Panel or business logic.

## URLs

| App | URL |
|---|---|
| QA Reports UI (Blazor WASM) | http://localhost:5250 |
| QA Reports API | http://localhost:5251 |
| Main POS (unchanged) | http://localhost:5247 |
| Main API (unchanged) | http://localhost:5091 |

## Start

```powershell
# Terminal 1 — API
cd FastFoodPOS\FastFoodPOS.QAReports.API
dotnet run --launch-profile http

# Terminal 2 — UI
cd FastFoodPOS\FastFoodPOS.QAReports.Blazor
dotnet run --launch-profile http
```

## Data source

Configured in `FastFoodPOS.QAReports.API/appsettings.json`:

```json
"QaReports": { "RootPath": "../../QA_Automation" }
```

The API auto-discovers `*.json` under `QA_Automation/reports/` (excluding `extra-telemetry.json`). Evidence, traces, and videos are served from the same QA_Automation tree.

## Features

- Dashboard KPIs + Chart.js (pass/fail, modules, timeline)
- Report list with filters/search
- Detail page: scenarios, test cases, bugs, fix history, steps, DB/API checks, telemetry, screenshots, videos
- Compare two reports (new / fixed / remaining / regression)
- Download JSON and Playwright trace

## Projects

- `FastFoodPOS.QAReports.API`
- `FastFoodPOS.QAReports.Blazor`
