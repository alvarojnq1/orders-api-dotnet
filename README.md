# orders-api-dotnet

Order & payment API in .NET 11 — PostgreSQL, Redis, background processing, deployed on AWS with Terraform.

> Work in progress.

## Stack

- ASP.NET Core 11 (Minimal APIs, built-in validation, ProblemDetails)
- EF Core 11 + PostgreSQL 17
- Redis Streams (consumer groups) as the payment queue, consumed by a `BackgroundService`
- `HybridCache` (in-memory L1 + Redis L2) on `GET /orders/{id}`, invalidated on every status change
- Built-in rate limiting on `/auth/*` (fixed window per IP, 429 on excess)
- JWT bearer auth, passwords hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2)
- xUnit + Testcontainers (integration tests against real Postgres and Redis)

## Run locally

```bash
docker compose up -d
dotnet run --project src/OrdersApi.Api
```

Migrations are applied automatically on startup in Development.

## Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/auth/register` | — | Create an account |
| `POST` | `/auth/login` | — | Get a JWT access token |
| `POST` | `/orders` | Bearer | Create an order (total computed server-side) |
| `POST` | `/orders/{id}/pay` | Bearer | Request payment (202 Accepted, processed in background) |
| `GET` | `/orders/{id}` | Bearer | Get one of your orders (others' return 404) |
| `GET` | `/orders?page=1&pageSize=20` | Bearer | List your orders, newest first |
| `GET` | `/health` | — | Health check |

The JWT signing key in `appsettings.Development.json` is for local dev only; in production it comes from the `Jwt__Key` environment variable.

OpenAPI spec (Development): `GET /openapi/v1.json`

## Payment flow

```
POST /orders/{id}/pay
  └─ UPDATE status Pending|PaymentFailed → PaymentProcessing (atomic: a double click can't charge twice)
  └─ XADD payments            → 202 Accepted
PaymentWorker (BackgroundService)
  └─ XREADGROUP payment-workers
  └─ charge gateway, up to 3 attempts with backoff
  └─ status → Paid | PaymentFailed, then XACK
```

Delivery is at-least-once: a message is only acknowledged after the order is updated, and on startup the worker
re-reads its unacknowledged messages. Processing is idempotent because the worker only acts on orders still in
`PaymentProcessing`. The gateway is simulated (`Payments:FailureRate`, default 0.3).

## Tests

Requires Docker running.

```bash
dotnet test
```
