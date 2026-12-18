# Missing webhooks (payments stuck in Pending)

## Symptoms
Many payments from one provider stay `Pending` for more than 30 minutes and there is no row for them in the callback logs.

## Likely cause
The gateway stopped sending webhooks (an outage on their side, or our webhook URL or secret changed). The customers may have paid successfully.

## What to do
1. Use the stuck pending payments tool to find the provider and time window.
2. Never mark these payments as failed: the money may have been captured.
3. Reconcile: poll the gateway's payment status API for each stuck payment and apply the real result.
4. Check the webhook configuration in the gateway dashboard (URL, secret, event subscriptions).
5. After recovery, confirm new webhooks arrive and the Pending count goes back to near zero.
