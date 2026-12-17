# PayOps Copilot

An AI assistant for payment operations: it helps an on-call engineer answer *"why did this payout fail and what do I do?"*
from real transaction data, webhook logs and runbooks.

**Status: Part 1 of 2 is done.** This repo currently contains the payment backend the assistant runs against.

| Part | What | Status |
|------|------|--------|
| 1 | Payment backend: pay-ins, webhooks, payouts, refunds, mock gateway, seeded incidents | ✅ Done |
| 2 | AI layer: tool calling over the data, RAG over runbooks (pgvector), human-approved actions, MCP server, evals | 🚧 Next |

## What Part 1 does

- **Pay-ins** across three providers (Razorpay, Stripe, Cashfree, all simulated). The gateway answers by webhook a few seconds later, like the real thing.
- **Webhooks** verified with HMAC-SHA256. Every call is logged, valid or not. Duplicates are detected, and a conditional update means a payment can only leave `Pending` once.
- **Payouts** processed by Hangfire jobs. The money is reserved before calling the gateway and returned on failure. A recurring job retries `GATEWAY_TIMEOUT` failures up to 3 times. Running a job twice is a no-op.
- **Refunds** checked against the refundable amount and the merchant's balance, inside one DB transaction.
- **Idempotency keys** on every write. The same key returns the same result; reusing it with a different body returns `409`.
- **A seeder** that writes 30 days of realistic traffic (~50k payments) with [5 planted incidents](docs/seeded-incidents.md). These are the ground truth for evaluating the AI in Part 2.

## Architecture

```
src/
  PayOps.Domain          entities, enums, error codes (no dependencies)
  PayOps.Infrastructure  EF Core DbContext, mock gateway, payment/payout/refund/webhook services, seeder
  PayOps.Api             minimal API endpoints, Hangfire server + dashboard
tests/
  PayOps.Tests           xUnit on SQLite in-memory: idempotency, signatures, payouts, refunds, seeder
```

Stack: .NET 10, ASP.NET Core minimal APIs, EF Core 10, PostgreSQL 17 (pgvector image), Hangfire, xUnit, GitHub Actions.

## Run it

Needs the .NET 10 SDK and Docker.

```bash
docker compose up -d                              # Postgres on localhost:5433
dotnet run --project src/PayOps.Api -- seed       # migrate + seed (~25 s)
dotnet run --project src/PayOps.Api               # API on http://localhost:5161
dotnet test
```

- Example requests: [`src/PayOps.Api/PayOps.Api.http`](src/PayOps.Api/PayOps.Api.http)
- OpenAPI document: http://localhost:5161/openapi/v1.json
- Hangfire dashboard: http://localhost:5161/hangfire

## API

| Method | Path | Notes |
|--------|------|-------|
| GET | `/api/merchants` | |
| POST | `/api/payments` | `Idempotency-Key` header required. Returns `202` with the payment in `Pending` |
| GET | `/api/payments/{id}` | |
| GET | `/api/payments?status=&provider=&merchantId=&from=&to=&take=` | |
| POST | `/api/payouts` | `Idempotency-Key` required. Processed by a background job |
| GET | `/api/payouts/{id}` | |
| POST | `/api/refunds` | `Idempotency-Key` required |
| POST | `/api/callbacks/{provider}` | Gateway webhook. `X-Signature` = hex HMAC-SHA256 of the raw body |

## Configuration

`appsettings.Development.json` holds local-only values matching `docker-compose.yml`.
Anywhere else, set `ConnectionStrings__PayOps` and `Gateway__CallbackSecret` as environment variables.
The API refuses to start without a webhook secret.

## Known limits

- The mock gateway calls the webhook handler in-process rather than over HTTP.
- Two refunds on the same payment at the same instant could both pass the refundable-amount check.
- The API has no authentication yet. Everything is local-only.
