# orders-api-dotnet

Order & payment API in .NET 11 — PostgreSQL, Redis, background processing, deployed on AWS with Terraform.

> Work in progress.

## Run locally

```bash
dotnet run --project src/OrdersApi.Api
```

- Health: `GET /health`
- OpenAPI spec (Development): `GET /openapi/v1.json`

## Tests

```bash
dotnet test
```
