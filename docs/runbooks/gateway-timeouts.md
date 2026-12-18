# Gateway timeouts on pay-ins

## Symptoms
Payments fail with `GATEWAY_TIMEOUT`. Normal rate is about 1% per provider. A spike is many timeouts from one provider inside a short window (an hour or two) while other providers stay normal.

## Likely cause
The gateway itself is degraded or rate limiting us. If only one provider is affected, it is not our network or our code.

## What to do
1. Confirm the spike with the failure hotspots tool: same provider, same error code, same hour.
2. Check the provider's public status page.
3. Do not retry the customer charge automatically: the customer may have been charged. Reconcile first using the gateway's payment status API.
4. If the spike continues for more than 15 minutes, route new payments to another provider.
5. Tell affected merchants how many payments were hit and that customers may need to pay again.

## Not an incident
Occasional `CARD_DECLINED`, `INSUFFICIENT_FUNDS` and `BAD_REQUEST_ERROR` are customer-side failures and expected in normal traffic (about 5.5% together).
