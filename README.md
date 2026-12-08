# Bus Queue & Ticketing System

A Windsurf-ready starter repository with a Next.js frontend, NestJS API, Prisma ORM and PostgreSQL. The previous standalone HTML prototype is preserved at `frontend/public/legacy-local-prototype.html`.

## Main structure

```text
bus-queue-ticketing/
├── frontend/                 # Next.js + React + TypeScript
│   ├── public/legacy-local-prototype.html
│   └── src/app/               # pages, layout and styles
├── backend/                  # NestJS REST API
│   ├── prisma/schema.prisma   # PostgreSQL data model
│   └── src/                   # modules, controllers and services
├── docs/                     # project notes
├── .env.example
├── .windsurfrules
└── package.json
```

## Database models

The Prisma schema defines `User`, `Bus` and `Queue`, plus the `UserRole`, `UserStatus`, `QueueStatus` and `BusType` enums. `Queue` is the ticket/queue record. See [docs/SCHEMA_AUDIT.md](docs/SCHEMA_AUDIT.md) for the complete field and relationship audit.

## Requirements

- Node.js 20 LTS or newer
- npm 10 or newer
- PostgreSQL 15 or newer
- Windsurf IDE

## Run locally (Windows PowerShell)

1. Extract the ZIP and open the `bus-queue-ticketing` folder in Windsurf.
2. Create a PostgreSQL database named `bus_queue_db`.
3. Copy `.env.example` to `backend/.env` and update `DATABASE_URL` and `JWT_SECRET`.
4. Copy `.env.example` to `frontend/.env.local` and keep `NEXT_PUBLIC_API_URL=http://localhost:4000/api`.
5. Open a terminal at the project root and run:

```powershell
npm install
npm run prisma:generate --workspace backend
npm run prisma:migrate --workspace backend -- --name init
npm run prisma:seed --workspace backend
npm run dev
```

Frontend: http://localhost:3000  
Backend: http://localhost:4000/api  
Buses endpoint: http://localhost:4000/api/buses

The development seed creates one sample bus and passenger. It prints their UUIDs in the backend terminal; use those IDs in the temporary queue form. Demo passenger phone: `0911000000`; demo password: `ChangeMe123!`.

## Queue rules included in the API

- A passenger can create a queue only if they have not created another queue in the previous 11 hours (any bus).
- Each bus accepts up to 60 queue records per service date.
- Queue numbers are assigned sequentially in successful creation order, starting at 1 for each bus/date.
- Cancelled entries are not deleted and their numbers are not reused.
- Queue creation locks the selected PostgreSQL bus row inside a transaction, so simultaneous requests for the same bus are serialized.

## Important next steps before production

This is an editable development foundation, not a complete production deployment. The create-queue form currently accepts a passenger UUID as a temporary development input. Implement registration/login, JWT authentication and role guards, then take `passengerId` from the verified JWT instead of accepting it from the browser. Add password hashing (Argon2 or bcrypt), admin/supervisor bus management, user management, photo storage, audit logs, rate limiting, tests and production deployment settings. Do not expose the temporary passenger ID input to public users in production.

The current daily service date is based on the API server's local date. Configure the server timezone to the bus operating timezone or replace this with an explicit service-date policy before deployment.
