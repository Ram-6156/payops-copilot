# Eval results: llama3.1:8b

Run 2026-12-18 05:21 UTC against http://localhost:5161, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 8/10 (80%) |
| Answer correct | 8/10 (80%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 10,595 ms |
| Slowest | 217,154 ms |
| Avg tokens per question (in / out) | 2,108 / 120 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 217,154 ms |  |
| any-spikes | ✅ | FailureHotspots | 11,651 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 17,212 ms |  |
| stuck-what-to-do | ❌ | StuckPendingPayments | 10,165 ms | missing: cashfree |
| stripe-duplicates | ❌ | DuplicateWebhooks | 6,865 ms | missing: idempot | ignored | only once | applied twice: 0 | 0 payments | no payment |
| kirana-payouts | ✅ | PayoutRefundFailures | 9,781 ms |  |
| kirana-retry | ✅ | MerchantOverview | 8,905 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 11,806 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures | 10,595 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 7,730 ms |  |
