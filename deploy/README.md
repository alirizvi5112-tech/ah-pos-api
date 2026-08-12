# FastFood POS — Free cloud deployment (Netlify + Azure)

## Target architecture

| Layer | Service | Tier |
|-------|---------|------|
| Frontend (Blazor WASM) | Netlify | Free |
| API (.NET 9) | Azure App Service | F1 Free |
| Database | Azure SQL Database | Free offer |

## Prerequisites

1. Azure account (free): https://azure.microsoft.com/free/
2. Netlify account (free): https://app.netlify.com/signup
3. Tools: Azure CLI, Netlify CLI, .NET 9 SDK

```powershell
winget install -e --id Microsoft.AzureCLI
npm install -g netlify-cli
```

## One-command deploy (after login)

```powershell
cd FastFoodPOS
az login
netlify login
.\deploy\Deploy-All.ps1
```

The script will:

1. Create Azure resource group, SQL server/DB, App Service
2. Run schema + seed SQL
3. Publish & deploy the API
4. Publish Blazor WASM and deploy to Netlify
5. Wire CORS + `ApiBaseUrl`

## Manual checklist

- [ ] `az login` completed
- [ ] `netlify login` completed
- [ ] SQL admin password saved securely
- [ ] Netlify site URL allowed in API CORS
- [ ] Kiosk opens and START ORDER works against live API
