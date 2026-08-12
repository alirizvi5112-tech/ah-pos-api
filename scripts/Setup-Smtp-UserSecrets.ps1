# Configures SMTP User Secrets for FastFoodPOS.API (does not commit credentials).
# Usage (Gmail example):
#   .\Setup-Smtp-UserSecrets.ps1 -HostName smtp.gmail.com -Username you@gmail.com -Password "xxxx xxxx xxxx xxxx" -FromEmail you@gmail.com

param(
    [Parameter(Mandatory = $true)][string]$HostName,
    [Parameter(Mandatory = $true)][string]$Username,
    [Parameter(Mandatory = $true)][string]$Password,
    [Parameter(Mandatory = $true)][string]$FromEmail,
    [string]$FromName = "FastFood POS",
    [int]$Port = 587
)

$ErrorActionPreference = "Stop"
$apiProject = Join-Path $PSScriptRoot "..\FastFoodPOS.API\FastFoodPOS.API.csproj"
$apiProject = (Resolve-Path $apiProject).Path

dotnet user-secrets set "Smtp:Host" $HostName --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:Port" "$Port" --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:Username" $Username --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:Password" $Password --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:FromEmail" $FromEmail --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:FromName" $FromName --project $apiProject | Out-Null
dotnet user-secrets set "Smtp:UseSsl" "true" --project $apiProject | Out-Null

Write-Host "SMTP user secrets saved for FastFoodPOS.API."
Write-Host "Restart the API, then place a kiosk order with a customer email."
Write-Host "Gmail: use an App Password from https://myaccount.google.com/apppasswords (not your normal password)."
