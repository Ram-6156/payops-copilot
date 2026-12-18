# Payout retry policy

## Automatic retries
A payout that fails with `GATEWAY_TIMEOUT` is retried automatically every 5 minutes, up to 3 attempts in total. Payouts that still fail after 3 attempts need a person to look at them.

## Never retried automatically
`INVALID_ACCOUNT` (fix the bank details first) and `INSUFFICIENT_BALANCE` (fund the balance first).

## Manual retry
The copilot can propose a payout retry. A person must approve it. Approval moves the payout back to Queued and a background job processes it. The job is idempotent: approving twice or running the job twice never pays out twice, and money is reserved before the gateway is called and returned if it fails.
