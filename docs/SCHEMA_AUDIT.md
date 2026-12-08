# Prisma schema audit

## Models defined

| Model | Purpose | Relations |
|---|---|---|
| `User` | Admin, supervisor and passenger accounts | Passenger queues; optional queue creator |
| `Bus` | Registered buses and operating/driver details | Queues |
| `Queue` | Queue entry and ticket record | One passenger, one bus, optional creator |

## Enums defined

- `UserRole`: ADMIN, SUPERVISOR, PASSENGER
- `UserStatus`: ACTIVE, INACTIVE, SUSPENDED
- `QueueStatus`: WAITING, BOARDING, BOARDED, CANCELLED
- `BusType`: STANDARD, MINIBUS, COACH, OTHER

## Requirement coverage

- Passenger identity: name, unique phone, organization, optional photo URL.
- Authentication storage: `passwordHash` only; never store plaintext passwords.
- User lifecycle: role and account status.
- Bus registration: unique four-digit side number, unique plate number, type, route, capacity, driver name and phone, active flag.
- Queue/ticket: ordered queue number, service date, status, timestamps, passenger and bus relations.
- 11-hour cooldown: enforced by the queue service using `Queue.createdAt`; no separate cooldown table is needed.
- 60-place limit and sequential numbering: enforced by a transaction in the queue service; unique constraint protects duplicate numbers.
- Ticket: `Queue` is the ticket/queue record. A separate `Ticket` model is not required unless you later need multiple ticket versions, payments, QR-code issuance or ticket transfers.

## Important implementation notes

1. `photoUrl` stores a URL/path, not the image binary. Store uploaded images in object storage or a server upload directory.
2. The `createdBy` relation is optional for auditability; set it to the authenticated supervisor/admin when staff create a queue on behalf of a passenger.
3. `UserRole.ADMIN` and `SUPERVISOR` are supported by the same `User` model; do not create separate Admin or Supervisor models.
4. The queue service currently sets `passengerId` from the request body. Before production, use the authenticated JWT subject instead.
5. Apply the updated schema to a development database with a new migration. Back up any existing database before migrating.
