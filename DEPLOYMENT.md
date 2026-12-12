# Railway Deployment Guide

This app deploys to Railway as **two services** from the same GitHub repo.

## Architecture

| Service   | Root directory      | Purpose                          |
|-----------|---------------------|----------------------------------|
| backend   | `backend-dotnet/`   | ASP.NET Core 8 Web API           |
| frontend  | `frontend-blazor/`  | Blazor WebAssembly PWA (hosted)  |
| postgres  | —                   | Railway PostgreSQL plugin        |

## Step-by-step

### 1. Push the latest code to GitHub

```powershell
git add -A
git commit -m "Update deployment config"
git push
```

### 2. Create the PostgreSQL database

In your Railway project:

1. **+ New** → **Database** → **PostgreSQL**
2. Wait for it to deploy — it provides `DATABASE_URL` automatically.

### 3. Create the backend service

1. **+ New** → **GitHub Repo** → select `woldehawaria12-png/Public-Service-queueing-system`
2. In service **Settings → Source**, set **Root Directory** to `backend-dotnet`
3. Railway reads `backend-dotnet/railway.json` (Dockerfile builder) automatically.
4. Add environment variables:

   | Variable          | Value                                                    |
   |-------------------|----------------------------------------------------------|
   | `DATABASE_URL`    | `${{Postgres.DATABASE_URL}}` (reference the Postgres service) |
   | `JWT_SECRET`      | a long random string (e.g. 64 chars)                     |
   | `FRONTEND_ORIGIN` | `https://<your-frontend-domain>`                         |
   | `ASPNETCORE_URLS` | leave unset — Dockerfile sets `http://+:8080`            |

5. Deploy. Health check: `GET https://<backend-domain>/api/buses` should return JSON.

### 4. Create the frontend service

1. **+ New** → **GitHub Repo** → same repo
2. **Settings → Source → Root Directory**: `frontend-blazor`
3. Railway reads `frontend-blazor/railway.json` (Dockerfile builder) automatically.
4. Deploy, then copy the frontend's public domain.

### 5. Point the frontend at the API

The Blazor app reads `ApiBaseUrl` from `frontend-blazor/wwwroot/appsettings.json` **at runtime** (it's a static file served by the app).

After the backend deploys, edit `frontend-blazor/wwwroot/appsettings.json`:

```json
{
  "ApiBaseUrl": "https://<your-backend-domain>/api"
}
```

Commit and redeploy the frontend service.

### 6. Wire CORS

Set the backend's `FRONTEND_ORIGIN` to the frontend's public URL
(e.g. `https://bus-queue-frontend.up.railway.app`) and redeploy the backend.

## Notes

- **Photo/attachment uploads** are stored on the container filesystem (`uploads/`) — they are **ephemeral** on Railway and lost on redeploy. For production, configure S3-compatible storage via `S3_*` env vars.
- Each service gets its own logs in the Railway dashboard.
- The Blazor WASM app is served by `BusQueue.Server` (ASP.NET Core static host) — no separate static host needed.
