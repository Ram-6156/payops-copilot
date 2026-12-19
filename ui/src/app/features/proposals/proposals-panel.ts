import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { CopilotApi } from '../../core/api/copilot-api';
import { Proposal } from '../../core/api/models';
import { errorText } from '../../core/http/error-text';
import { PayoutOutcome, payoutOutcome, payoutSummary, rejectionOutcome } from './payout-outcome';

/** Human-in-the-loop: AI suggestions wait here until a person approves or rejects them. */
@Component({
  selector: 'app-proposals-panel',
  imports: [DatePipe],
  templateUrl: './proposals-panel.html',
  styleUrl: './proposals-panel.css',
})
export class ProposalsPanel implements OnInit {
  private readonly api = inject(CopilotApi);

  readonly proposals = signal<Proposal[]>([]);
  readonly decisions = signal<Proposal[]>([]);
  /** Merchant, amount and failure per payout id, so nobody approves a bare id. */
  readonly summaries = signal<Record<string, ReturnType<typeof payoutSummary>>>({});
  readonly decidedBy = signal('ops-engineer');
  readonly busy = signal(false);
  readonly message = signal('');
  readonly outcome = signal<PayoutOutcome | null>(null);
  /** The proposal just decided, so only its stamp in Recent decisions presses in. */
  readonly lastDecided = signal('');
  readonly actionName = (type: string) => (type === 'RetryPayout' ? 'Retry payout' : type);
  readonly stampClass = (label: string) => label.split(' ')[0].toLowerCase();
  readonly error = signal('');

  ngOnInit() { this.load(); }

  async load() {
    await this.run(() => this.refreshLists());
  }

  async decide(p: Proposal, decision: 'approve' | 'reject') {
    this.outcome.set(null);
    let retried = false;
    let rejected: Proposal | null = null;
    await this.run(async () => {
      const result = await this.api.decide(p.id, decision, this.decidedBy());
      // The outcome slip covers sent and rejected; only "approved but nothing to retry" needs the API's own words.
      this.message.set(decision === 'approve' && !result.executed ? result.message : '');
      this.lastDecided.set(p.id);
      retried = result.executed && p.actionType === 'RetryPayout';
      if (decision === 'reject') rejected = result.proposal;
      await this.refreshLists();
    });
    if (retried) await this.watchPayout(p.targetId);
    if (rejected) await this.explainRejection(rejected);
  }

  private async refreshLists() {
    const [pending, decided] = await Promise.all([this.api.pendingProposals(), this.api.recentDecisions()]);
    this.summaries.set(await this.summarise(pending));
    this.proposals.set(pending);
    this.decisions.set(decided);
  }

  /** A payout that cannot be loaded is left out; its slip then says so. */
  private async summarise(pending: Proposal[]) {
    if (!pending.length) return {};
    const merchants = await this.api.merchants().catch(() => []);
    const entries = await Promise.all(pending.map(async p => {
      const payout = await this.api.payout(p.targetId).catch(() => null);
      return payout && [p.targetId, payoutSummary(payout, merchants.find(m => m.id === payout.merchantId))] as const;
    }));
    return Object.fromEntries(entries.filter(e => e !== null));
  }

  /** The retry runs in a background job a moment after approval, so check the payout until it settles. */
  private async watchPayout(payoutId: string) {
    this.outcome.set({ tone: 'info', stamp: 'Sending', title: 'Sending the payout to the gateway…', details: [`Payout ${payoutId}`] });
    try {
      for (let i = 0; i < 15; i++) {
        await new Promise(resolve => setTimeout(resolve, 1000));
        const payout = await this.api.payout(payoutId);
        if (payout.status !== 'Processed' && payout.status !== 'Failed') continue;
        const merchant = (await this.api.merchants()).find(m => m.id === payout.merchantId);
        this.outcome.set(payoutOutcome(payout, merchant));
        return;
      }
      this.outcome.set({ tone: 'info', stamp: 'Sending', title: 'Still processing after 15 s.', details: ['Check Background jobs for the result.'] });
    } catch (e) {
      this.outcome.set({ tone: 'fail', title: 'Could not check the payout.', details: [errorText(e)] });
    }
  }

  /** Shows that a rejection left the payout untouched. Falls back to the bare decision if the payout cannot be loaded. */
  private async explainRejection(proposal: Proposal) {
    try {
      const payout = await this.api.payout(proposal.targetId);
      const merchant = (await this.api.merchants()).find(m => m.id === payout.merchantId);
      this.outcome.set(rejectionOutcome(proposal, payout, merchant));
    } catch {
      this.outcome.set(rejectionOutcome(proposal));
    }
  }

  private async run(work: () => Promise<void>) {
    this.busy.set(true);
    this.error.set('');
    try { await work(); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
