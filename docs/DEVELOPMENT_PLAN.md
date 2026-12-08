# Development Plan

## Phase 1 — Foundation
- [x] Next.js frontend scaffold
- [x] NestJS backend scaffold
- [x] PostgreSQL Prisma schema
- [x] Queue creation API with 11-hour cooldown and 60-per-bus/day cap
- [x] Queue list API ordered by queue number
- [x] Preserve standalone HTML prototype for reference

## Phase 2 — Complete business features
- [ ] Passenger registration and secure login
- [ ] JWT authentication and role guards (ADMIN, SUPERVISOR, PASSENGER)
- [ ] Admin bus CRUD and supervisor user management
- [ ] Passenger profile photo upload using object storage
- [ ] Ticket view, print and 40-minute ticket-to-list display rule
- [ ] Supervisor queue board and status updates
- [ ] Admin reports and audit history

## Phase 3 — Quality and release
- [ ] Unit/integration tests for cooldown and concurrent 60-seat limit
- [ ] Accessibility and mobile UI review
- [ ] Backups, logging, rate limits and monitoring
- [ ] Production environment variables and deployment
