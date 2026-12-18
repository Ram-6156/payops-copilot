# Eval results: qwen3:8b

Run 2026-12-18 05:33 UTC against http://localhost:5161, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 10/10 (100%) |
| Answer correct | 10/10 (100%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 61,249 ms |
| Slowest | 99,752 ms |
| Avg tokens per question (in / out) | 3,177 / 671 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 90,985 ms |  |
| any-spikes | ✅ | FailureHotspots | 51,446 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 84,104 ms |  |
| stuck-what-to-do | ✅ | StuckPendingPayments | 67,989 ms |  |
| stripe-duplicates | ✅ | DuplicateWebhooks | 41,785 ms |  |
| kirana-payouts | ✅ | MerchantOverview | 46,585 ms |  |
| kirana-retry | ✅ | PayoutRefundFailures | 60,431 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 61,249 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures, MerchantOverview | 99,752 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 42,911 ms |  |
