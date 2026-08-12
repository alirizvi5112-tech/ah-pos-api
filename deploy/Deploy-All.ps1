<#
.SYNOPSIS
  Deploys FastFood POS: Azure SQL + Azure App Service API + Netlify Blazor WASM.
#>
[CmdletBinding()]
param(
    [string]$ResourceGroup = "rg-fastfoodpos",
    [string]$Location = "eastus",
    [string]$SqlServerName = "",
    [string]$SqlAdminUser = "fastfoodadmin",
    [string]$SqlAdminPassword = "",
    [string]$SqlDbName = "FastFoodPOS",
    [string]$AppServicePlan = "asp-fastfoodpos-free",
    [string]$WebAppName = "",
    [string]$NetlifySiteName = ""
)

$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent
$ApiDir = Join-Path $Root "FastFoodPOS.API"
$BlazorDir = Join-Path $Root "FastFoodPOS.Blazor"
$DbDir = Join-Path $Root "Database"

function Require-Cmd($name) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
        throw "Missing required tool: $name"
    }
}

Require-Cmd az
Require-Cmd dotnet
Require-Cmd netlify
Require-Cmd sqlcmd

$account = az account show 2>$null | ConvertFrom-Json
if (-not $account) { throw "Run 'az login' first." }

$suffix = ([guid]::NewGuid().ToString("n").Substring(0, 8))
if (-not $SqlServerName) { $SqlServerName = "sql-fastfoodpos-$suffix" }
if (-not $WebAppName) { $WebAppName = "app-fastfoodpos-$suffix" }
if (-not $NetlifySiteName) { $NetlifySiteName = "fastfoodpos-$suffix" }

if (-not $SqlAdminPassword) {
    $SqlAdminPassword = "Ff!" + ([guid]::NewGuid().ToString("n").Substring(0, 12)) + "A1"
}

Write-Host "=== Creating resource group $ResourceGroup ($Location) ===" -ForegroundColor Cyan
az group create --name $ResourceGroup --location $Location | Out-Null

Write-Host "=== Creating Azure SQL server $SqlServerName ===" -ForegroundColor Cyan
az sql server create `
    --name $SqlServerName `
    --resource-group $ResourceGroup `
    --location $Location `
    --admin-user $SqlAdminUser `
    --admin-password $SqlAdminPassword | Out-Null

az sql server firewall-rule create `
    --resource-group $ResourceGroup `
    --server $SqlServerName `
    --name AllowAzureServices `
    --start-ip-address 0.0.0.0 `
    --end-ip-address 0.0.0.0 | Out-Null

# Allow current public IP for sqlcmd from this machine
try {
    $myIp = (Invoke-RestMethod -Uri "https://api.ipify.org" -TimeoutSec 20).Trim()
    if ($myIp) {
        az sql server firewall-rule create `
            --resource-group $ResourceGroup `
            --server $SqlServerName `
            --name AllowCurrentIp `
            --start-ip-address $myIp `
            --end-ip-address $myIp | Out-Null
    }
} catch {
    Write-Warning "Could not detect public IP for SQL firewall. Schema apply may fail from this machine."
}

Write-Host "=== Creating Azure SQL database (Free edition) ===" -ForegroundColor Cyan
$dbCreated = $false
$freeRegions = @($Location, "westus2", "westcentralus", "eastus", "northeurope")
foreach ($region in ($freeRegions | Select-Object -Unique)) {
    Write-Host "Trying Free SQL in region: $region"
    if ($region -ne $Location) {
        # Recreate server in free-capable region if needed
        $altServer = "$SqlServerName$($region.Substring(0,[Math]::Min(4,$region.Length)))".ToLower() -replace "[^a-z0-9-]", ""
        # Keep same server; Free DB must be on a server in a supported region.
    }
    $out = az sql db create `
        --resource-group $ResourceGroup `
        --server $SqlServerName `
        --name $SqlDbName `
        --edition Free `
        --capacity 5 2>&1
    if ($LASTEXITCODE -eq 0) {
        $dbCreated = $true
        Write-Host "Created Free edition database."
        break
    }
    Write-Warning ($out | Out-String)
}

if (-not $dbCreated) {
    throw @"
Azure SQL Free edition is not available for this subscription/region.
Activate Azure Free at https://azure.microsoft.com/free/ then re-run.
Refusing to create a paid Basic database automatically.
"@
}

$sqlHost = "$SqlServerName.database.windows.net"
$conn = "Server=tcp:$sqlHost,1433;Initial Catalog=$SqlDbName;Persist Security Info=False;User ID=$SqlAdminUser;Password=$SqlAdminPassword;MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"

Write-Host "=== Applying schema + seed ===" -ForegroundColor Cyan
# Azure SQL cannot CREATE DATABASE from script the same way — strip DB create and USE
$schema = Get-Content (Join-Path $DbDir "01_CreateSchema.sql") -Raw
$schema = $schema -replace "(?s)IF DB_ID\(N'FastFoodPOS'\) IS NULL.*?GO", ""
$schema = $schema -replace "USE FastFoodPOS;\s*GO", ""
$schemaFile = Join-Path $env:TEMP "ffpos_schema_azure.sql"
Set-Content -Path $schemaFile -Value $schema -Encoding UTF8

$seed = Get-Content (Join-Path $DbDir "02_SeedData.sql") -Raw
$seed = $seed -replace "USE FastFoodPOS;\s*GO", ""
$seedFile = Join-Path $env:TEMP "ffpos_seed_azure.sql"
Set-Content -Path $seedFile -Value $seed -Encoding UTF8

sqlcmd -S $sqlHost -d $SqlDbName -U $SqlAdminUser -P $SqlAdminPassword -I -i $schemaFile
sqlcmd -S $sqlHost -d $SqlDbName -U $SqlAdminUser -P $SqlAdminPassword -I -i $seedFile

Write-Host "=== Creating App Service (F1 Free) ===" -ForegroundColor Cyan
az appservice plan create `
    --name $AppServicePlan `
    --resource-group $ResourceGroup `
    --sku F1 `
    --is-linux | Out-Null

az webapp create `
    --resource-group $ResourceGroup `
    --plan $AppServicePlan `
    --name $WebAppName `
    --runtime "DOTNETCORE:9.0" | Out-Null

$apiUrl = "https://$WebAppName.azurewebsites.net"
# Temporary CORS with localhost + wildcard-ish; updated after Netlify URL known
$corsBootstrap = "http://localhost:5247,https://localhost:7199"

az webapp config appsettings set `
    --resource-group $ResourceGroup `
    --name $WebAppName `
    --settings `
        ASPNETCORE_ENVIRONMENT=Production `
        ConnectionStrings__DefaultConnection=$conn `
        Cors__Origins=$corsBootstrap `
        WEBSITES_PORT=8080 | Out-Null

Write-Host "=== Publishing API ===" -ForegroundColor Cyan
$apiPublish = Join-Path $env:TEMP "ffpos-api-publish"
if (Test-Path $apiPublish) { Remove-Item $apiPublish -Recurse -Force }
dotnet publish $ApiDir -c Release -o $apiPublish
$zip = Join-Path $env:TEMP "ffpos-api.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $apiPublish "*") -DestinationPath $zip -Force
az webapp deploy --resource-group $ResourceGroup --name $WebAppName --src-path $zip --type zip | Out-Null

Write-Host "=== Publishing Blazor WASM ===" -ForegroundColor Cyan
$blazorPublish = Join-Path $env:TEMP "ffpos-blazor-publish"
if (Test-Path $blazorPublish) { Remove-Item $blazorPublish -Recurse -Force }
dotnet publish $BlazorDir -c Release -o $blazorPublish
$wwwroot = Join-Path $blazorPublish "wwwroot"
$appsettingsPath = Join-Path $wwwroot "appsettings.json"
@{ ApiBaseUrl = "$apiUrl/" } | ConvertTo-Json | Set-Content -Path $appsettingsPath -Encoding UTF8

Write-Host "=== Deploying frontend to Netlify ===" -ForegroundColor Cyan
Push-Location $wwwroot
try {
    # Create site if needed, then prod deploy
    $createOut = netlify sites:create --name $NetlifySiteName --json 2>$null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Site create by name failed (may already exist). Continuing with deploy."
    }
    $deployJson = netlify deploy --dir=. --prod --json
    $deploy = $deployJson | ConvertFrom-Json
    $siteUrl = $deploy.url
    if (-not $siteUrl) { $siteUrl = $deploy.deploy_url }
} finally {
    Pop-Location
}

if (-not $siteUrl) { throw "Netlify deploy did not return a URL. Are you logged in? Run: netlify login" }

$origin = $siteUrl.TrimEnd("/")
$corsFinal = "$origin,http://localhost:5247,https://localhost:7199"
az webapp config appsettings set `
    --resource-group $ResourceGroup `
    --name $WebAppName `
    --settings Cors__Origins=$corsFinal | Out-Null

$outFile = Join-Path $PSScriptRoot "last-deploy.json"
@{
    frontendUrl = $origin
    apiUrl = $apiUrl
    sqlServer = $sqlHost
    sqlDatabase = $SqlDbName
    sqlUser = $SqlAdminUser
    sqlPassword = $SqlAdminPassword
    resourceGroup = $ResourceGroup
    webAppName = $WebAppName
    deployedAt = (Get-Date).ToString("o")
} | ConvertTo-Json | Set-Content $outFile -Encoding UTF8

Write-Host ""
Write-Host "DEPLOY COMPLETE" -ForegroundColor Green
Write-Host "Frontend: $origin"
Write-Host "API:      $apiUrl"
Write-Host "Health:   $apiUrl/health"
Write-Host "Details:  $outFile"
Write-Host "IMPORTANT: Save SQL password from last-deploy.json securely, then delete that file."
