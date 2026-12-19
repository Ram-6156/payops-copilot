# Eval results: llama3.1:8b

Run 2026-12-19 06:33 UTC against http://localhost:5198, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 9/10 (90%) |
| Answer correct | 9/10 (90%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 10,880 ms |
| Slowest | 39,930 ms |
| Avg tokens per question (in / out) | 2,507 / 112 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 39,930 ms |  |
| any-spikes | ✅ | FailureHotspots | 11,268 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 10,880 ms |  |
| stuck-what-to-do | ❌ | StuckPendingPayments | 10,735 ms | missing: cashfree |
| stripe-duplicates | ✅ | DuplicateWebhooks | 10,118 ms |  |
| kirana-payouts | ✅ | PayoutRefundFailures | 12,285 ms |  |
| kirana-retry | ✅ | MerchantOverview | 10,254 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 12,306 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures | 8,974 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 8,268 ms |  |
