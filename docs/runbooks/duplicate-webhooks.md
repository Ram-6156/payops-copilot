# Duplicate webhooks

## Symptoms
The callback logs show two or three copies of the same event for the same payment reference, marked `IsDuplicate`.

## Likely cause
The gateway retried delivery, usually because our endpoint answered slowly. Gateways deliver webhooks at least once, so duplicates are expected.

## What to do
1. Usually nothing. Our webhook handler is idempotent: a payment can only move out of Pending once, so duplicates are logged and ignored.
2. Confirm no payment was credited twice: the duplicate webhooks tool reports this.
3. If duplicates are frequent, check the webhook endpoint latency. It should answer in under 2 seconds.
