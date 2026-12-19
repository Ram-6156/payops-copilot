# PayOps Copilot

An AI assistant for payment operations, built in .NET 10. It answers questions like *"why are Kirana Mart's payouts failing and what should we do?"*
from real transaction data, webhook logs and runbooks. It can propose fixes, but a person has to approve them.

[![CI](https://github.com/Ram-6156/payops-copilot/actions/workflows/ci.yml/badge.svg)](https://github.com/Ram-6156/payops-copilot/actions/workflows/ci.yml)

![Asking the copilot to retry timed-out payouts, then approving one and rejecting another](docs/demo.gif)

*A real run on a local qwen3:8b. The wait for the model (about a minute and a half here) is cut.*

| Part | What |
|------|------|
| 1 | Payment backend: pay-ins, signed webhooks, payouts, refunds, mock gateway, 30 days of seeded traffic with 5 planted incidents |
| 2 | AI layer: tool-calling agent, RAG over runbooks (pgvector), human-approved actions, hourly triage, MCP server, evals |
| 3 | Web app (Angular): ask, see the tools the AI used, approve or reject its proposals, read the triage |

```
Engineer ──▶ POST /api/copilot/ask
              │
              ├─ 1. search runbooks (pgvector) ──▶ top sections go into the prompt
              ├─ 2. agent (Microsoft Agent Framework + IChatClient, Ollama locally)
              │       calls read-only tools ──▶ SQL over payments, payouts, refunds, webhook logs
              │       may propose payout retries ──▶ writes a proposal, changes nothing
              └─ 3. answer + tool trace + cited runbooks + tokens + latency (logged per query)

Person ──▶ POST /api/copilot/proposals/{id}/approve ──▶ payout requeued ──▶ idempotent Hangfire job
Hangfire (hourly) ──▶ triage: same tools + thresholds ──▶ model writes the on-call summary
Claude Desktop / Cursor ──▶ PayOps.McpServer (stdio) ──▶ the same read-only tools
```

## Part 2: the AI layer

- **Tools, not guesses.** The model gets 7 read-only tools: `FailureHotspots`, `StuckPendingPayments`, `DuplicateWebhooks`, `PayoutRefundFailures`, `MerchantOverview`, `GetPayment` and `SearchRunbooks`. Each returns a short summary rather than raw rows, and every error code comes with a plain-English `Meaning`, so a small model can't misread it.
- **RAG over runbooks.** Six runbooks in [`docs/runbooks`](docs/runbooks) are split by section, embedded with `nomic-embed-text` and stored in Postgres with **pgvector**. The best-matching sections go into the prompt before the model runs; why that is done up front is explained under [Evals](#evals). Answers cite the file they came from.
- **Human in the loop.** `ProposePayoutRetry` (one payout) and `ProposeRetriesForFailedPayouts` (every retryable one in a time window) only write an `ActionProposal`. They refuse `INVALID_ACCOUNT` and `INSUFFICIENT_BALANCE`, because a retry can't fix those. Approving is an atomic status change, so a double click can't run it twice. The retry then goes through the same idempotent payout job as Part 1.
- **Scheduled triage.** Every hour the job runs the same tools, keeps only results that cross fixed thresholds, and only then asks the model for a summary. Detection is plain code, so it can be tested; the model just writes the note.
- **MCP server.** `PayOps.McpServer` exposes the read-only tools to Claude Desktop, Claude Code, Cursor and VS Code. See [docs/mcp.md](docs/mcp.md).
- **Measured.** Every question is logged in `CopilotQueryLogs` with tools called, input/output tokens, latency and errors. `PayOps.Evals` scores the copilot against the seeded incidents.
- **Model-agnostic.** Everything uses `IChatClient` and `IEmbeddingGenerator` from Microsoft.Extensions.AI. Ollama runs locally for free; switching to OpenAI, Azure OpenAI or Claude means changing two registrations in `PayOps.Copilot/DependencyInjection.cs`.

## Evals

[`evals/cases.json`](evals/cases.json) has 10 questions, one or more per seeded incident, plus one about a healthy merchant
to catch invented problems. Scoring is deterministic, with no LLM judge. An answer passes only if:
- it mentions every expected fact,
- it contains no forbidden advice (a warning against it, like "do not mark as failed", is fine),
- it called the right tool,
- it created no proposals when none were expected.

Both models ran locally through Ollama on a laptop RTX 4050 (6 GB), on the same seeded data, at temperature 0:

| Model | Passed | Right tool | Median latency | Tokens per question (in / out) | Report |
|---|---|---|---|---|---|
| **qwen3:8b** | 10/10 | 10/10 | 82 s | 3,700 / 685 | [qwen3-8b.md](evals/results/qwen3-8b.md) |
| llama3.1:8b | 9/10 | 10/10 | 11 s | 2,507 / 112 | [llama3.1-8b.md](evals/results/llama3.1-8b.md) |

qwen3 is about 7× slower because it reasons step by step before answering, which shows in its output tokens. It stays the
default because its evidence is more detailed and it is the model the propose-and-approve flow was tested with. llama3.1 is the better pick for a quick demo.

**The one llama3.1 missed.** Asked which payments are stuck, it gave the right cause and fix but never named Cashfree, which an on-call engineer needs.
It named it in 5 of 5 repeats of the same question, so this is an occasional miss. The score shown is from the full run, not the best of several.

**What 10/10 does not mean.** The score checks key facts, forbidden advice and tool choice, not every sentence. Reading the answers
by hand still finds mistakes in both models: each suggested *payout* retries for failed *pay-ins*, and each sometimes cites the wrong runbook, or one that doesn't exist.
That is why the safety rules live in code: whatever the model writes, a non-retryable payout can't be proposed, and nothing runs without approval.

**What the evals changed along the way.** The first runs of llama3.1 scored 3–4/10, and it invented runbook file names.
Each fix was kept because it raised the score or made runs easier to compare:
- retrieving runbook sections up front instead of waiting for the model to search;
- a plain-English `Meaning` next to every error code in tool results;
- per-provider totals, because the model counted rows instead of adding up payments;
- temperature 0, so runs vary less (they still vary a little).

**The scorer needed fixing too.** After a prompt change qwen3 dropped to 8/10. Both failures were correct answers marked wrong:
"Do not mark as failed" matched the forbidden phrase "mark as failed", and "`paymentsAppliedTwice` = 0" was not an accepted wording.
The scorer now ignores a forbidden phrase straight after a negation (with tests that plain bad advice still fails), that one case
accepts two more wordings, and both models were re-run from scratch.

**The score missed a wrong total.** While recording the demo, qwen3 added up 8 payouts itself and was ₹128,948 too high. The tool now returns the total and the
prompt forbids adding up amounts. No eval case covers this yet.

With small local models and only 10 cases, treat the numbers as a regression check, not a benchmark.

## Part 1: the payment backend

- **Pay-ins** across three simulated providers (Razorpay, Stripe, Cashfree). The gateway answers by webhook a few seconds later, like the real thing.
- **Webhooks** verified with HMAC-SHA256. Every call is logged. Duplicates are detected, and a conditional update means a payment can only leave `Pending` once.
- **Payouts** processed by Hangfire. The money is reserved before calling the gateway and returned on failure. `GATEWAY_TIMEOUT` is retried up to 3 times, and running a job twice does nothing the second time.
- **Refunds** checked against the refundable amount and the merchant's balance, in one DB transaction.
- **Idempotency keys** on every write. Reusing a key with a different body returns `409`.
- **A seeder** that writes 30 days of traffic (~50k payments) with [5 planted incidents](docs/seeded-incidents.md). These are the ground truth for the evals.

## Project layout

```
src/
  PayOps.Domain          entities, enums, error codes (no dependencies)
  PayOps.Infrastructure  EF Core, mock gateway, payment/payout/refund/webhook services, seeder, migrations
  PayOps.Copilot         tools, RAG (pgvector), agent, approvals, triage
  PayOps.Api             minimal API: Endpoints/, Contracts/, ErrorHandling/, Startup/
  PayOps.McpServer       MCP server over stdio (read-only tools)
evals/
  cases.json             10 questions with expected facts and tools
  PayOps.Evals           runs the cases against the API, writes evals/results/<model>.md
tests/
  PayOps.Tests           32 xUnit tests on SQLite: idempotency, signatures, payouts, refunds, seeder,
                         every tool against seeded incidents, approvals, agent loop with a scripted fake model
ui/                      Angular 22 ops console: ask the copilot, approve proposals, triage reports
docs/                    seeded incidents (ground truth), runbooks, MCP setup, demo GIF
```

Stack: .NET 10, ASP.NET Core minimal APIs, EF Core 10, PostgreSQL 17 + pgvector, Hangfire, Microsoft Agent Framework,
Microsoft.Extensions.AI, Ollama, Model Context Protocol C# SDK, xUnit, Angular 22 (signals, zoneless), Vitest,
Scalar, GitHub Actions.

Expected failures (bad input, not found, key reused) are returned as `Result<T>` with a `ServiceError`, never thrown;
the endpoints turn them into ProblemDetails. Only truly unexpected exceptions reach the global handler (logged 500).

## Run it

Needs the .NET 10 SDK, Docker and [Ollama](https://ollama.com).

```bash
ollama pull qwen3:8b && ollama pull nomic-embed-text
docker compose up -d                                   # Postgres + pgvector on localhost:5433
dotnet run --project src/PayOps.Api -- seed ingest     # migrate, seed demo data, embed runbooks
dotnet run --project src/PayOps.Api                    # API on http://localhost:5161
dotnet run --project evals/PayOps.Evals                # score the copilot (API must be running)
dotnet test
```

**UI** (Node 22.22+, 24.15+ or 26+), with the API running:

```bash
cd ui && npm install && npm start                      # http://localhost:4200, /api, /scalar, /hangfire proxied to :5161
```

- Example requests: [`src/PayOps.Api/PayOps.Api.http`](src/PayOps.Api/PayOps.Api.http)
- API reference (try requests in the browser): http://localhost:5161/scalar · OpenAPI: http://localhost:5161/openapi/v1.json
- Hangfire dashboard: http://localhost:5161/hangfire
- Choose the model with `Copilot__ChatModel` (for example `llama3.1:8b`). qwen3:8b needs about 6 GB of GPU memory;
  if `ollama ps` shows part of it on the CPU, answers slow down a lot. Close GPU-heavy apps or use `llama3.1:8b`.

## API

| Method | Path | Notes |
|--------|------|-------|
| POST | `/api/copilot/ask` | `{ "question": "..." }` returns answer, tool calls, sources, proposals, tokens, latency |
| GET | `/api/copilot/proposals?status=PendingApproval` | |
| POST | `/api/copilot/proposals/{id}/approve` · `/reject` | `{ "decidedBy": "name" }`; `409` if already decided |
| POST | `/api/copilot/triage?hoursBack=1` | Run triage now (hourly job uses 1 hour) |
| GET | `/api/copilot/triage` | Recent triage reports |
| GET | `/api/merchants` | |
| POST | `/api/payments` | `Idempotency-Key` header required. `202`, payment starts `Pending` |
| GET | `/api/payments/{id}` · `/api/payments?status=&provider=&merchantId=&from=&to=&take=` | |
| POST | `/api/payouts` · GET `/api/payouts/{id}` | `Idempotency-Key` required |
| POST | `/api/refunds` | `Idempotency-Key` required |
| POST | `/api/callbacks/{provider}` | Gateway webhook. `X-Signature` = hex HMAC-SHA256 of the raw body |

## Configuration

`appsettings.Development.json` holds local-only values matching `docker-compose.yml`. Elsewhere set
`ConnectionStrings__PayOps`, `Gateway__CallbackSecret` and `Copilot__*` as environment variables.
The API refuses to start without a webhook secret.

## Known limits

- No authentication yet: `decidedBy` on approvals is taken from the request body. Local use only.
- Tool aggregation runs in memory over the time window (fine for ~50k rows; would move to SQL `GROUP BY` at scale).
- The mock gateway calls the webhook handler in-process rather than over HTTP.
- Two refunds on the same payment at the same instant could both pass the refundable-amount check.
