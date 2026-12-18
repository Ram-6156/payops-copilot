# Refunds failing with INSUFFICIENT_BALANCE

## Symptoms
Refunds for one merchant fail with `INSUFFICIENT_BALANCE`.

## Likely cause
The merchant's settlement balance is lower than the refund amount, usually because recent payouts emptied the balance.

## What to do
1. Check the merchant overview tool for the current balance and the failed refunds.
2. Ask the merchant to top up their balance, or hold their next payouts until refunds are covered.
3. Retry the failed refunds after the balance is sufficient.
4. Customers are waiting for their money: refunds take priority over payouts.
