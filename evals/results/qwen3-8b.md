# Eval results: qwen3:8b

Run 2026-12-19 06:30 UTC against http://localhost:5199, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 10/10 (100%) |
| Answer correct | 10/10 (100%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 81,828 ms |
| Slowest | 100,087 ms |
| Avg tokens per question (in / out) | 3,700 / 685 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 72,019 ms |  |
| any-spikes | ✅ | FailureHotspots | 66,621 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 69,688 ms |  |
| stuck-what-to-do | ✅ | StuckPendingPayments | 81,828 ms |  |
| stripe-duplicates | ✅ | DuplicateWebhooks | 60,509 ms |  |
| kirana-payouts | ✅ | PayoutRefundFailures, MerchantOverview | 96,405 ms |  |
| kirana-retry | ✅ | PayoutRefundFailures | 82,986 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 100,087 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures | 98,969 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 64,561 ms |  |
