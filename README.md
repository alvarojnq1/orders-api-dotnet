# orders-api-dotnet

Order & payment API in .NET 11 — PostgreSQL, Redis, background processing, deployed on AWS with Terraform.

> Work in progress.

## Stack

- ASP.NET Core 11 (Minimal APIs, built-in validation, ProblemDetails)
- EF Core 11 + PostgreSQL 17
- xUnit + Testcontainers (integration tests against a real Postgres)

## Run locally

```bash
docker compose up -d
dotnet run --project src/OrdersApi.Api
```

Migrations are applied automatically on startup in Development.

## Endpoints

| Method | Route | Description |
|---|---|---|
| `POST` | `/orders` | Create an order (total computed server-side) |
| `GET` | `/orders/{id}` | Get an order |
| `GET` | `/orders?page=1&pageSize=20` | List orders, newest first |
| `GET` | `/health` | Health check |

OpenAPI spec (Development): `GET /openapi/v1.json`

## Tests

Requires Docker running.

```bash
dotnet test
```
