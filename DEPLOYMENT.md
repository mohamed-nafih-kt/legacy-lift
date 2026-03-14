# 🚀 LegacyLift Deployment Guide

## Architecture

```
[Vercel] ──── Frontend (Next.js) ──── NEXT_PUBLIC_API_URL ────→ [Azure App Service] ──── Backend (.NET 8 API)
```

---

## Part 1: Deploy Backend to Azure App Service

### Step 1 — Create the App Service

1. Go to [Azure Portal](https://portal.azure.com)
2. Click **Create a resource** → **Web App**
3. Fill in:
   - **Resource Group**: `legacylift-rg` (create new)
   - **Name**: `legacylift-api` (this becomes `legacylift-api.azurewebsites.net`)
   - **Runtime stack**: `.NET 8 (LTS)`
   - **OS**: Linux (recommended) or Windows
   - **Region**: Pick one close to you (e.g., Central India)
   - **Pricing**: Free F1 tier works for testing
4. Click **Review + Create** → **Create**

### Step 2 — Configure App Settings

In Azure Portal → your App Service → **Configuration** → **Application settings**, add:

| Name | Value |
|------|-------|
| `AzureOpenAI__Endpoint` | `https://YOUR-RESOURCE.openai.azure.com/` |
| `AzureOpenAI__ApiKey` | `YOUR-KEY` |
| `AzureOpenAI__DeploymentName` | `gpt-5-mini` |
| `ClaudeFallback__ApiKey` | *(optional)* |
| `ClaudeFallback__Enabled` | `false` |

> **Note**: Azure uses `__` (double underscore) instead of `:` for nested config keys.

### Step 3 — Deploy from GitHub

**Option A: GitHub Actions (recommended)**

The repo already has `.github/workflows/ci-cd.yml`. In Azure Portal:

1. Go to App Service → **Deployment Center**
2. Source: **GitHub**
3. Authorize and select `<github-username>/legacylift`
4. Branch: `main`
5. Azure will auto-create a GitHub Actions workflow

**Option B: Direct CLI Deploy**

```bash
# From the backend directory
cd backend
dotnet publish -c Release -o ./publish

# Install Azure CLI if needed, then:
az login
az webapp deploy --resource-group legacylift-rg --name legacylift-api --src-path ./publish --type zip
```

**Option C: VS Code Deploy**

1. Install the **Azure App Service** extension
2. Right-click on `backend/LegacyLift.API` → **Deploy to Web App**
3. Select your App Service

### Step 4 — Enable CORS on Azure

In Azure Portal → App Service → **CORS**:
- Add: `https://your-vercel-app.vercel.app`
- Add: `https://your-custom-domain.com` (if applicable)

### Step 5 — Verify Backend

Visit: `https://legacylift-api.azurewebsites.net/swagger`

---

## Part 2: Deploy Frontend to Vercel

### Step 1 — Import Project

1. Go to [vercel.com](https://vercel.com) and sign in with GitHub
2. Click **Add New** → **Project**
3. Import `GokulKannur/legacylift`
4. **Important**: Set the **Root Directory** to `frontend`
5. Framework Preset: **Next.js** (auto-detected)

### Step 2 — Set Environment Variables

In Vercel → Project Settings → **Environment Variables**, add:

| Name | Value |
|------|-------|
| `NEXT_PUBLIC_API_URL` | `https://legacylift-api.azurewebsites.net/api` |

> Replace `legacylift-api` with your actual Azure App Service name.

### Step 3 — Deploy

Click **Deploy**. Vercel will:
1. Install dependencies (`npm install`)
2. Build (`next build`)
3. Deploy to a `.vercel.app` URL

### Step 4 — Update Azure CORS

Once you get your Vercel URL (e.g., `https://legacylift.vercel.app`):
1. Go back to Azure Portal → App Service → **CORS**
2. Add the exact Vercel URL

### Step 5 — Update Program.cs CORS (already done)

The CORS config in `Program.cs` already includes `https://*.vercel.app`:

```csharp
policy.WithOrigins(
    "http://localhost:3000",
    "http://localhost:3001",
    "https://*.vercel.app",               // ✅ Already added
    "https://your-custom-domain.com"
)
```

---

## Verification Checklist

- [ ] Backend Swagger loads at `https://YOUR-APP.azurewebsites.net/swagger`
- [ ] Frontend loads at `https://YOUR-APP.vercel.app`
- [ ] Upload a `.cs` file → modernization pipeline runs
- [ ] Results page shows all tabs
- [ ] SignalR real-time updates work on dashboard

---

## Custom Domain (Optional)

### Vercel
1. Project Settings → **Domains** → Add your domain
2. Update DNS records as instructed by Vercel

### Azure
1. App Service → **Custom domains** → Add domain
2. Add CNAME/A records as instructed
3. Enable **HTTPS** with managed certificate

---

## Troubleshooting

| Issue | Fix |
|-------|-----|
| CORS errors | Add exact frontend URL to Azure CORS settings |
| API returns 500 | Check Azure App Service → **Log stream** for errors |
| SignalR won't connect | Ensure WebSockets are enabled in Azure App Service → **Configuration** → **General settings** |
| Build fails on Vercel | Check that Root Directory is set to `frontend` |
| Environment variables not working | Redeploy after adding env vars (Vercel requires redeploy) |
