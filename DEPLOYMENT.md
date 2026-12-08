# Railway Deployment Guide

This app deploys to Railway as **two services** from the same GitHub repo.

## Architecture

| Service   | Root directory | Purpose                    |
|-----------|----------------|----------------------------|
| backend   | `backend/`     | NestJS API + Prisma        |
| frontend  | `frontend/`    | Next.js app                |
| postgres  | —              | Railway PostgreSQL plugin  |

## Step-by-step

### 1. Push the latest code to GitHub

```powershell
git add -A
git commit -m "Add Railway deployment config"
git push
```

### 2. Create the PostgreSQL database

In your Railway project (`59d5b1b9-6aa5-4157-8a69-d73a07b828e1`):

1. **+ New** → **Database** → **PostgreSQL**
2. Wait for it to deploy — it provides `DATABASE_URL` automatically.

### 3. Create the backend service

1. **+ New** → **GitHub Repo** → select `woldehawaria12-png/Public-Service-queueing-system`
2. In service **Settings → Source**, set **Root Directory** to `backend`
3. Railway reads `backend/railway.toml` automatically.
4. Add environment variables:

   | Variable        | Value                                  |
   |-----------------|----------------------------------------|
   | `DATABASE_URL`  | `${{Postgres.DATABASE_URL}}` (reference the Postgres service) |
   | `JWT_SECRET`    | a long random string (e.g. 64 chars)   |
   | `FRONTEND_ORIGIN` | `https://<your-frontend-domain>`     |
   | `PORT`          | leave unset — Railway provides it      |

5. Deploy. The start command runs `prisma migrate deploy` automatically.

### 4. Seed the admin account (one time)

Open the backend service → **Settings → Deploy → Railway CLI** or use the shell:

```bash
npx prisma db seed
```

This creates:
- Admin: phone `0911999999` / password `ChangeMe123!`
- Demo passenger: `0911000000` / `ChangeMe123!`
- Demo bus side number `1001`

> Change the admin password after first login.

### 5. Create the frontend service

1. **+ New** → **GitHub Repo** → same repo
2. **Settings → Source → Root Directory**: `frontend`
3. Railway reads `frontend/railway.toml`.
4. Add environment variable:

   | Variable              | Value                              |
   |-----------------------|------------------------------------|
   | `NEXT_PUBLIC_API_URL` | `https://<your-backend-domain>/api` |

   > `NEXT_PUBLIC_*` vars are baked in at **build** time — set this before the first build, or redeploy after setting it.

5. Deploy, then copy the frontend's public domain.

### 6. Wire CORS

Set the backend's `FRONTEND_ORIGIN` to the frontend's public URL
(e.g. `https://bus-queue-frontend.up.railway.app`) and redeploy the backend.

## Notes

- **Photo uploads** are stored on the container filesystem (`backend/uploads/`) — they are **ephemeral** on Railway and lost on redeploy. For production, add a volume or switch to S3/R2 storage.
- Each service gets its own logs in the Railway dashboard.
- Health check: `GET https://<backend-domain>/api/buses` should return JSON.
