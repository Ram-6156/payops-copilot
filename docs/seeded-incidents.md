# Seeded incidents (ground truth)

`dotnet run --project src/PayOps.Api -- seed` creates 30 days of traffic (~50,600 payments, ~50,800 webhook logs,
600 payouts, ~960 refunds) and plants the incidents below. Times are relative to the seed day's midnight UTC (**D**).

These are the known answers the AI assistant (Part 2) gets scored against.

| # | Incident | Where it shows | Root cause | Correct action |
|---|----------|----------------|------------|----------------|
| 1 | Razorpay timeout spike | `Transactions`: Razorpay, D-3 14:00–15:00, ~45% `GATEWAY_TIMEOUT` (normal is ~1%) | Upstream gateway degradation, not our code | Retry later, then reconcile with the gateway's status API; tell merchants affected |
| 2 | Cashfree webhook outage | `Transactions`: every Cashfree payment D-1 10:00–12:00 stuck `Pending`, no row in `CallbackLogs` | Gateway stopped sending webhooks | Reconcile Pending payments by polling the gateway. Do not mark them failed |
| 3 | Stripe duplicate webhooks | `CallbackLogs`: Stripe, day D-5, 2–3 copies per event, `IsDuplicate = true` | Gateway retried delivery | None: idempotent handling ignored them. Confirm no double credits |
| 4 | Kirana Mart payouts failing | `Payouts`: merchant "Kirana Mart", every payout since D-7 failed `INVALID_ACCOUNT` | Merchant's IFSC (`PAYB12345`) is malformed after a bank-details change | Not retryable. Ask the merchant to correct bank details, then re-initiate |
| 5 | Urban Threads refunds failing | `Refunds`: merchant "Urban Threads", since D-4, `INSUFFICIENT_BALANCE` | Settlement balance (₹350) is below refund amounts | Top up the merchant balance or hold payouts, then retry the refunds |

Background noise that is **not** an incident: ~6.5% of payments fail with ordinary codes
(`CARD_DECLINED`, `INSUFFICIENT_FUNDS`, `BAD_REQUEST_ERROR`, `GATEWAY_TIMEOUT`), ~0.3% stay Pending,
and ~0.5% of payouts end `GATEWAY_TIMEOUT` after 3 attempts.
