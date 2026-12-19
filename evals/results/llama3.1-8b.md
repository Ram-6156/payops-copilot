# Eval results: llama3.1:8b

Run 2026-12-19 05:13 UTC against http://localhost:5199, 10 cases from `evals/cases.json`.

| Metric | Value |
|---|---|
| Passed (answer and tools correct) | 10/10 (100%) |
| Answer correct | 10/10 (100%) |
| Called the right tool | 10/10 (100%) |
| Median latency | 7,761 ms |
| Slowest | 11,419 ms |
| Avg tokens per question (in / out) | 2,455 / 115 |

| Case | Result | Tools called | Latency | Problems |
|---|---|---|---|---|
| razorpay-spike | ✅ | FailureHotspots | 11,419 ms |  |
| any-spikes | ✅ | FailureHotspots | 6,846 ms |  |
| cashfree-pending | ✅ | StuckPendingPayments | 7,761 ms |  |
| stuck-what-to-do | ✅ | StuckPendingPayments | 9,180 ms |  |
| stripe-duplicates | ✅ | DuplicateWebhooks | 7,441 ms |  |
| kirana-payouts | ✅ | PayoutRefundFailures | 7,695 ms |  |
| kirana-retry | ✅ | MerchantOverview | 7,155 ms |  |
| money-out-overview | ✅ | PayoutRefundFailures | 9,874 ms |  |
| urban-refunds | ✅ | PayoutRefundFailures | 9,307 ms |  |
| healthy-merchant | ✅ | MerchantOverview | 5,448 ms |  |
