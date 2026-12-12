# Bus Queue API (.NET 8)

ASP.NET Core rewrite of the NestJS backend. **Uses the same PostgreSQL database** — no migration needed; EF Core maps onto the existing Prisma tables.

## Endpoints (all under `/api`)

| Route | Auth | Description |
|---|---|---|
| `POST /api/auth/register` | public | Register passenger (multipart, optional `photo`) |
| `POST /api/auth/login` | public | Login → `{ user, token }` (JWT, 7d) |
| `GET /api/auth/me` | JWT | Current user id + role |
| `POST /api/queues` | public | Create queue entry (11h cooldown, 60/day cap, row lock) |
| `GET /api/queues?busId=` | public | Today's visible queue |
| `GET /api/queues/mine?passengerId=` | public | Passenger's queue history |
| `GET /api/buses` | public | Active buses |
| `GET/POST /api/admin/*` | ADMIN | Users, buses management |
| `GET/POST /api/complaints*` | role-based | Full complaints workflow |
| `GET /api/complaints/track/{ref}?pin=` | public | Complaint tracking |
| `GET/POST /api/notifications*` | JWT | In-app notifications |
| `GET/PATCH /api/supervisor/*` | SUPERVISOR/ADMIN | Queue board + reports |

## Environment variables

```
DATABASE_URL=postgresql://user:pass@host:5432/db        # or ConnectionStrings__Default
JWT_SECRET=long-random-secret
FRONTEND_ORIGIN=https://your-frontend.up.railway.app
PORT=8080                                              # Railway sets this

# Optional — persistent uploads (S3/R2/MinIO); otherwise local ./uploads
S3_BUCKET=  S3_ACCESS_KEY_ID=  S3_SECRET_ACCESS_KEY=
S3_ENDPOINT=  S3_REGION=  S3_PUBLIC_URL=

# Optional — email/SMS notifications
SMTP_HOST= SMTP_PORT= SMTP_USER= SMTP_PASS= SMTP_FROM=
SMS_WEBHOOK_URL=
```

## Run locally

```powershell
dotnet restore
dotnet run --project BusQueue.Api
```

Requires .NET 8 SDK. Point `DATABASE_URL` at the same Postgres the NestJS backend uses.

## Railway deploy

Railway detects .NET via Railpack/Nixpacks. Set the env vars above on the service, set `PORT` (Railway injects it; ASP.NET reads `PORT`? — use `ASPNETCORE_URLS=http://+:$PORT` or rely on `PORT` env which .NET 8 does **not** read automatically — set `ASPNETCORE_URLS=http://0.0.0.0:8080` and map the Railway port, or use the `PORT` variable in launch settings). Recommended: set `ASPNETCORE_URLS=http://+:${PORT}` via Railway's variable reference.

## Notes

- Queue creation uses `SELECT ... FOR UPDATE` inside a ReadCommitted transaction — same concurrency guarantees as the NestJS version.
- Investigation `submit` accepts both `true` (boolean) and `"SUBMITTED"` — the NestJS version only accepted the string, which silently broke submission.
- Enums serialize as strings (same as NestJS/Prisma).
