# orders-api-dotnet

[![CI](https://github.com/alvarojnq1/orders-api-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/alvarojnq1/orders-api-dotnet/actions/workflows/ci.yml)

Order & payment API in .NET 11 — PostgreSQL, Redis, background processing, deployed on AWS with Terraform.

> Work in progress.

## Stack

- ASP.NET Core 11 (Minimal APIs, built-in validation, ProblemDetails)
- EF Core 11 + PostgreSQL 17
- Redis Streams (consumer groups) as the payment queue, consumed by a `BackgroundService`
- `HybridCache` (in-memory L1 + Redis L2) on `GET /orders/{id}`, invalidated on every status change
- Built-in rate limiting on `/auth/*` (fixed window per IP, 429 on excess)
- JWT bearer auth, passwords hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2)
- OpenTelemetry (traces, metrics, logs) with the Aspire Dashboard locally; JSON console logs in production
- xUnit + Testcontainers (integration tests against real Postgres and Redis)

## Run locally

Configuration lives in a `.env` file at the repo root (git-ignored). Nothing environment-specific is hardcoded:
the API refuses to start if a connection string or the JWT key is missing.

```bash
cp .env.example .env   # then set real passwords and a random Jwt__Key
```

**Full stack in Docker** (API + Postgres + Redis, migrations run first as a one-off job):

```bash
docker compose --profile app up --build
# API on http://localhost:8080
```

**API from source** (only infra in Docker, migrations applied on startup in Development):

```bash
docker compose up -d
dotnet run --project src/OrdersApi.Api
```

## Docker image

Multi-stage [Dockerfile](Dockerfile) with two targets:

- `api` — `aspnet:11.0-resolute-chiseled`: no shell, no package manager, runs as non-root (UID 1654).
- `migrate` — an EF Core [migration bundle](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying#bundles).
  Migrations run as a separate step before deploy instead of on app startup, so several API instances
  never race to migrate the same database.

Configuration is always environment variables: `ConnectionStrings__Orders`, `ConnectionStrings__Redis`, `Jwt__Key`.
Locally they come from `.env` (read by Docker Compose and by a small loader on `dotnet run`, which never overrides
variables already set); on AWS they're injected from Secrets Manager.

## Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/auth/register` | — | Create an account |
| `POST` | `/auth/login` | — | Get a JWT access token |
| `POST` | `/orders` | Bearer | Create an order (total computed server-side) |
| `POST` | `/orders/{id}/pay` | Bearer | Request payment (202 Accepted, processed in background) |
| `GET` | `/orders/{id}` | Bearer | Get one of your orders (others' return 404) |
| `GET` | `/orders?page=1&pageSize=20` | Bearer | List your orders, newest first |
| `GET` | `/health` | — | Liveness (process up; used by the ALB) |
| `GET` | `/health/ready` | — | Readiness (Postgres + Redis reachable) |

The JWT signing key in `appsettings.Development.json` is for local dev only; in production it comes from the `Jwt__Key` environment variable.

**Interactive docs (Swagger UI):** http://localhost:8080/swagger (compose) or `/swagger` on `dotnet run`.
Call `POST /auth/register` and `POST /auth/login`, click **Authorize**, paste the `accessToken`, and the protected
`/orders` endpoints work from the browser. Every endpoint documents its error responses (400/401/404/409/429).
Raw spec: `/openapi/v1.json`. Docs are off in production unless `OpenApi__Enabled=true`.

## Observability

```bash
docker compose --profile app up --build
# Aspire Dashboard (traces, metrics, structured logs): http://localhost:18888
```

- **One trace across the queue**: `POST /orders/{id}/pay` stores the W3C `traceparent` in the Redis Stream message;
  the worker continues it, so request → SQL → background payment show up as a single trace. A test asserts this.
- **Business metrics**: `orders.created`, `payments.processed{status}`, `payments.duration` (histogram),
  plus ASP.NET Core, Npgsql and .NET runtime metrics.
- **Health**: `/health` is liveness only, so a database outage doesn't make the ALB kill every task;
  `/health/ready` checks Postgres and Redis.
- **Logs**: JSON to stdout in production (CloudWatch parses the fields); OTLP export only when
  `OTEL_EXPORTER_OTLP_ENDPOINT` is set. On AWS that would point to an ADOT collector sidecar (X-Ray / CloudWatch).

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

## AWS infrastructure (Terraform)

Everything in [`infra/`](infra) — validated and security-scanned in CI, ready to `apply`.

```
Internet ──► ALB (public subnets, :80)
               │  only the ALB can reach the API
               ▼
        ECS Fargate: api task ──► Secrets Manager (connection strings, JWT key)
               │                └► CloudWatch Logs (7-day retention)
               ▼
   private subnets, no internet route
   ├─ RDS PostgreSQL 17 (db.t4g.micro, encrypted)
   └─ ElastiCache Valkey 8 (cache.t4g.micro, TLS + at-rest encryption)

ECR: api + migrate images (immutable tags, scan on push)
AWS Budgets: e-mail alert at 80% forecast / 100% actual
```

Cost-driven decisions:

- **No NAT Gateway** (~US$ 32/month): tasks run in public subnets with a public IP to reach ECR, but their
  security group only accepts traffic from the ALB. Database and cache stay in private subnets with no route out.
- Smallest instance sizes, single-AZ database, one cache node, 7-day log retention.
- Estimated **~US$ 60/month (~US$ 2/day)** while running — meant to be applied, demoed and destroyed.

Production would add: HTTPS (ACM certificate, needs a domain), Multi-AZ RDS with backups and deletion protection,
2+ cache nodes with failover, remote state in S3, autoscaling.

```bash
cd infra
cp terraform.tfvars.example terraform.tfvars   # set budget_email
terraform init
terraform apply
terraform output github_deploy_role_arn        # → GitHub repo variable AWS_DEPLOY_ROLE_ARN
# run the Deploy workflow, test, then:
terraform destroy
```

## Continuous deployment

[Deploy workflow](.github/workflows/deploy.yml) (manual trigger for now; one line turns it on for every merge to `main`):

1. **OIDC login** — GitHub exchanges its job token for temporary AWS credentials. No access keys stored anywhere;
   the IAM role trusts only this repo's `main` branch and has least-privilege permissions.
2. **Build & push** `api` and `migrate` images to ECR, tagged with the commit SHA (immutable tags).
3. **Run migrations** as a one-off Fargate task. If it fails, the job stops and the current version keeps serving.
4. **Rolling deploy** of the API service; the ECS circuit breaker rolls back automatically if new tasks
   don't pass the ALB health check.

Deploys never overlap (`concurrency` group). After the first `terraform apply`, image versions are owned by the
workflow, so Terraform ignores task definition changes on the service.

## CI

[GitHub Actions](.github/workflows/ci.yml) on every PR and push to `main`:

1. Build with warnings as errors
2. Full test suite (Testcontainers spins up Postgres and Redis on the runner)
3. Fail if the EF model changed without a migration
4. Build both Docker images (`api`, `migrate`) with layer caching
5. Terraform `fmt` + `validate` and a Trivy security scan of `infra/`
6. `actionlint` on the workflows themselves

## Tests

**30 xUnit tests**, run on every PR. Requires Docker running.

```bash
dotnet test
```

| Kind | What | Examples |
|---|---|---|
| Unit (`tests/.../Unit`) | Pure logic, no I/O | order total with `decimal`, time-ordered Guid v7 ids, `.env` parsing |
| Integration | Real HTTP pipeline + real Postgres and Redis via Testcontainers | auth, IDOR (404 on others' orders), validation, payment worker end to end, double-pay → 409, cache invalidation, rate limit → 429, readiness, trace propagation across the queue, OpenAPI contract |

Integration tests use real dependencies instead of mocks or the EF in-memory provider, so they catch what mocks
can't: SQL translation, unique indexes, Redis Streams semantics. Critical tests were checked by breaking the code
on purpose (cache invalidation, trace propagation) and confirming they fail.
