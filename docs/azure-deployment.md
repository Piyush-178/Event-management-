# Azure Deployment Guide - Event Management System

Target: **Azure App Service** (API + SPA in one app) with **Azure SQL Database**.
Deployment is automated by `.github/workflows/deploy-azure.yml` (GitHub Actions).

## 1. Create the Azure resources

In the Azure Portal (or Azure CLI):

```bash
az group create --name rg-eventmanagement --location centralindia

# Azure SQL
az sql server create --name sql-eventmanagement-<yourname> --resource-group rg-eventmanagement \
  --admin-user sqladmin --admin-password <strong-password>
az sql db create --name EventManagementDb --server sql-eventmanagement-<yourname> \
  --resource-group rg-eventmanagement --service-objective Basic
az sql server firewall-rule create --server sql-eventmanagement-<yourname> \
  --resource-group rg-eventmanagement --name AllowAzure --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

# App Service (Linux, .NET 8)
az appservice plan create --name plan-eventmanagement --resource-group rg-eventmanagement \
  --sku B1 --is-linux
az webapp create --name app-eventmanagement-<yourname> --resource-group rg-eventmanagement \
  --plan plan-eventmanagement --runtime "DOTNETCORE:8.0"
```

## 2. Configure the Web App (Portal > Web App > Configuration)

Application settings (these override `appsettings.json` - no secrets in source control):

| Setting | Value |
|---|---|
| `DatabaseProvider` | `SqlServer` |
| `Jwt__Key` | a long random secret (32+ characters) |
| Connection string `DefaultConnection` (type: SQLAzure) | `Server=tcp:sql-eventmanagement-<yourname>.database.windows.net,1433;Initial Catalog=EventManagementDb;User ID=sqladmin;Password=<password>;Encrypt=True;` |

The app creates the schema and seeds demo data on first start (`EnsureCreated` + SeedData).

> Production hardening: store the JWT key and connection string in **Azure Key Vault** and
> reference them from App Settings; enable the Web App's **Managed Identity** for Key Vault access.

## 3. Connect GitHub Actions

1. In the Azure Portal, open the Web App > **Deployment Center** > select **GitHub Actions**,
   or download the **Publish Profile** (Web App > Overview > Get publish profile).
2. In your GitHub repo: **Settings > Secrets and variables > Actions** - add:
   - `AZURE_WEBAPP_NAME` = your Web App name
   - `AZURE_WEBAPP_PUBLISH_PROFILE` = contents of the publish profile file
3. Push to `main` (CI runs first) or run **CD - Deploy to Azure App Service** manually
   from the Actions tab.

## 4. Verify

- `https://app-eventmanagement-<yourname>.azurewebsites.net/health` -> `{ "status": "healthy" }`
- Open the root URL, log in with the seeded Super Admin, and run the demo flow:
  register -> login -> browse -> book -> waitlist -> cancel/promote.

## 5. Optional: deployment slots

On Standard tier and above, add a **staging** slot (Web App > Deployment slots), deploy there
first from a separate workflow step, smoke-test, then **swap** slots for a zero-downtime release.

## 6. Monitoring basics

- Enable **Application Insights** on the Web App for request/failure telemetry.
- Use **Log stream** (Web App > Monitoring) for live application logs.
- The `/health` endpoint can be wired into App Service **Health check** (Settings > Health check).
