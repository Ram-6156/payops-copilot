# Eval results: qwen3:8b

Run 2026-12-19 05:25 UTC against http://localhost:5199, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 10/10 (100%) |
| Answer correct | 10/10 (100%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 69,285 ms |
| Slowest | 113,906 ms |
| Avg tokens per question (in / out) | 3,973 / 755 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 73,743 ms |  |
| any-spikes | ✅ | FailureHotspots | 56,875 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 64,419 ms |  |
| stuck-what-to-do | ✅ | StuckPendingPayments | 59,904 ms |  |
| stripe-duplicates | ✅ | DuplicateWebhooks | 62,386 ms |  |
| kirana-payouts | ✅ | PayoutRefundFailures, MerchantOverview | 86,101 ms |  |
| kirana-retry | ✅ | PayoutRefundFailures, MerchantOverview | 82,635 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 69,285 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures, MerchantOverview | 113,906 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 43,777 ms |  |
