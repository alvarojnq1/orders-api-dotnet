# orders-api-dotnet

Order & payment API in .NET 11 — PostgreSQL, Redis, background processing, deployed on AWS with Terraform.

> Work in progress.

## Stack

- ASP.NET Core 11 (Minimal APIs, built-in validation, ProblemDetails)
- EF Core 11 + PostgreSQL 17
- JWT bearer auth, passwords hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2)
- xUnit + Testcontainers (integration tests against a real Postgres)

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
| `GET` | `/orders/{id}` | Bearer | Get one of your orders (others' return 404) |
| `GET` | `/orders?page=1&pageSize=20` | Bearer | List your orders, newest first |
| `GET` | `/health` | — | Health check |

The JWT signing key in `appsettings.Development.json` is for local dev only; in production it comes from the `Jwt__Key` environment variable.

OpenAPI spec (Development): `GET /openapi/v1.json`

## Tests

Requires Docker running.

```bash
dotnet test
```
