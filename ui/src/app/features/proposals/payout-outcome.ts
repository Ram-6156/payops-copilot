import { Merchant, Payout, Proposal } from '../../core/api/models';

/** ok (green): money moved. fail (red): failed again or rejected. info (amber): still running. */
export interface PayoutOutcome {
  tone: 'ok' | 'fail' | 'info';
  stamp?: 'Paid' | 'Failed again' | 'Rejected' | 'Sending';
  title: string;
  details: string[];
}

const rupees = (n: number) => n.toLocaleString('en-IN', { style: 'currency', currency: 'INR' });
const time = (iso: string) => new Date(iso).toLocaleTimeString();
const merchantName = (p: Payout, m?: Merchant) => m?.name ?? `merchant ${p.merchantId}`;

/** What the approver is deciding on: who gets how much, and why it has not arrived yet. */
export function payoutSummary(p: Payout, merchant?: Merchant): { title: string; detail: string } {
  return {
    title: `Retry ${rupees(p.amount)} to ${merchantName(p, merchant)}`,
    detail: `${p.status} after ${p.attempts} ${p.attempts === 1 ? 'attempt' : 'attempts'}${p.errorCode ? `: ${p.errorCode}` : ''}`,
  };
}

/** The retried payout's final result in plain words, or null while the background job is still working on it. */
export function payoutOutcome(p: Payout, merchant?: Merchant): PayoutOutcome | null {
  if (p.status !== 'Processed' && p.status !== 'Failed') return null;

  const who = merchantName(p, merchant);
  const details = [
    `Payout ${p.id}`,
    `Attempt ${p.attempts} (the first ${p.attempts - 1} failed), finished at ${time(p.updatedAt)}`,
  ];
  if (p.status === 'Processed') {
    if (merchant) details.push(`${who}'s balance is now ${rupees(merchant.balance)}`);
    return { tone: 'ok', stamp: 'Paid', title: `${rupees(p.amount)} paid to ${who}`, details };
  }
  details.push(`The ${rupees(p.amount)} was returned to the merchant's balance; nothing was paid out`);
  return { tone: 'fail', stamp: 'Failed again', title: `Payout to ${who} failed again: ${p.errorCode ?? 'unknown error'}`, details };
}

/** What a rejection means: who decided, and that the payout was left exactly as it was. */
export function rejectionOutcome(proposal: Proposal, payout?: Payout, merchant?: Merchant): PayoutOutcome {
  const decided = `Rejected by ${proposal.decidedBy ?? 'unknown'}${proposal.decidedAt ? ` at ${time(proposal.decidedAt)}` : ''}`;
  if (!payout) {
    return { tone: 'fail', stamp: 'Rejected', title: 'Proposal rejected. Nothing was run.', details: [`Payout ${proposal.targetId}`, decided] };
  }

  return {
    tone: 'fail',
    stamp: 'Rejected',
    title: `The retry of ${rupees(payout.amount)} to ${merchantName(payout, merchant)} will not be sent`,
    details: [
      `Payout ${payout.id}`,
      decided,
      `The payout stays ${payout.status}${payout.errorCode ? ` (${payout.errorCode})` : ''}; nothing was sent and the balance did not change`,
      'To retry it later, ask the copilot again for a new proposal.',
    ],
  };
}
