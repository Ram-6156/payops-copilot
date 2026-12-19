import { Merchant, Payout, Proposal } from '../../core/api/models';
import { payoutOutcome, payoutSummary, rejectionOutcome } from './payout-outcome';

const payout = (over: Partial<Payout>): Payout => ({
  id: 'p1', merchantId: 7, amount: 44960, status: 'Queued', attempts: 4,
  createdAt: '2026-12-13T10:00:00Z', updatedAt: '2026-12-18T13:00:09Z', ...over,
});
const merchant: Merchant = { id: 7, name: 'Green Basket Organics', balance: 100000 };

describe('payoutSummary', () => {
  it('tells the approver who gets how much and why it failed', () => {
    expect(payoutSummary(payout({ status: 'Failed', errorCode: 'GATEWAY_TIMEOUT', attempts: 3 }), merchant)).toEqual({
      title: expect.stringMatching(/44,960.*Green Basket Organics/),
      detail: 'Failed after 3 attempts: GATEWAY_TIMEOUT',
    });
  });
});

describe('payoutOutcome', () => {
  it('is null while the background job is still working', () => {
    expect(payoutOutcome(payout({ status: 'Queued' }), merchant)).toBeNull();
    expect(payoutOutcome(payout({ status: 'Processing' }), merchant)).toBeNull();
  });

  it('says who was paid, how much, which attempt and the balance left', () => {
    const o = payoutOutcome(payout({ status: 'Processed' }), merchant)!;
    expect(o.tone).toBe('ok');
    expect(o.stamp).toBe('Paid');
    expect(o.title).toContain('Green Basket Organics');
    expect(o.title).toContain('44,960');
    expect(o.details.join(' ')).toContain('Attempt 4 (the first 3 failed)');
    expect(o.details.join(' ')).toContain('1,00,000'); // Indian digit grouping
  });

  it('reports a new failure with its error code and that the money came back', () => {
    const o = payoutOutcome(payout({ status: 'Failed', errorCode: 'GATEWAY_TIMEOUT' }), merchant)!;
    expect(o.tone).toBe('fail');
    expect(o.title).toContain('GATEWAY_TIMEOUT');
    expect(o.details.join(' ')).toContain('returned');
  });

  it('still works without the merchant', () => {
    expect(payoutOutcome(payout({ status: 'Processed' }))!.title).toContain('merchant 7');
  });
});

describe('rejectionOutcome', () => {
  const proposal: Proposal = {
    id: 'a1', actionType: 'RetryPayout', targetId: 'p1', reason: 'r', status: 'Rejected',
    createdAt: '2026-12-18T13:00:00Z', decidedAt: '2026-12-18T13:05:00Z', decidedBy: 'ops-engineer',
  };

  it('says who rejected it and that the payout was left untouched', () => {
    const o = rejectionOutcome(proposal, payout({ status: 'Failed', errorCode: 'GATEWAY_TIMEOUT', attempts: 3 }), merchant);
    expect(o.tone).toBe('fail'); // shown in red
    expect(o.stamp).toBe('Rejected');
    expect(o.title).toContain('will not be sent');
    expect(o.title).toContain('Green Basket Organics');
    const text = o.details.join(' ');
    expect(text).toContain('Rejected by ops-engineer');
    expect(text).toContain('stays Failed (GATEWAY_TIMEOUT)');
    expect(text).toContain('balance did not change');
  });

  it('still explains the rejection when the payout could not be loaded', () => {
    expect(rejectionOutcome(proposal).details).toContain('Payout p1');
  });
});
