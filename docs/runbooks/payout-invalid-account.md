# Payouts failing with INVALID_ACCOUNT

## Symptoms
Every payout for one merchant fails with `INVALID_ACCOUNT`, often starting right after the merchant changed their bank details.

## Likely cause
The beneficiary bank details are wrong. An IFSC code must be 11 characters: 4 letters, then 0, then 6 letters or digits (for example `PAYB0001234`). A malformed IFSC fails every time.

## What to do
1. Check the merchant overview tool: it shows whether the IFSC is valid.
2. Do not retry these payouts. Retrying cannot succeed until the bank details are fixed, and retries add noise.
3. Contact the merchant to correct their bank account and IFSC.
4. After the details are fixed, re-initiate the failed payouts. Each retry needs human approval.
