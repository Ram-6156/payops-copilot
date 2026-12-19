import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CopilotAnswer, Merchant, Payout, Proposal, ProposalDecision, TriageReport } from './models';

/** The PayOps copilot endpoints. In development `/api` is proxied to the API (proxy.conf.json). */
@Injectable({ providedIn: 'root' })
export class CopilotApi {
  private readonly http = inject(HttpClient);

  ask(question: string) {
    return firstValueFrom(this.http.post<CopilotAnswer>('/api/copilot/ask', { question }));
  }

  pendingProposals() {
    return firstValueFrom(this.http.get<Proposal[]>('/api/copilot/proposals', { params: { status: 'PendingApproval' } }));
  }

  /** Approved and rejected proposals, newest first: the decision history. */
  async recentDecisions(take = 5) {
    const all = await firstValueFrom(this.http.get<Proposal[]>('/api/copilot/proposals'));
    return all.filter(p => p.status !== 'PendingApproval')
      .sort((a, b) => Date.parse(b.decidedAt ?? '') - Date.parse(a.decidedAt ?? ''))
      .slice(0, take);
  }

  decide(id: string, decision: 'approve' | 'reject', decidedBy: string) {
    return firstValueFrom(this.http.post<ProposalDecision>(`/api/copilot/proposals/${id}/${decision}`, { decidedBy }));
  }

  merchants() {
    return firstValueFrom(this.http.get<Merchant[]>('/api/merchants'));
  }

  payout(id: string) {
    return firstValueFrom(this.http.get<Payout>(`/api/payouts/${id}`));
  }

  recentTriage() {
    return firstValueFrom(this.http.get<TriageReport[]>('/api/copilot/triage', { params: { take: 5 } }));
  }

  runTriage(hoursBack: number) {
    return firstValueFrom(this.http.post<TriageReport>('/api/copilot/triage', null, { params: { hoursBack } }));
  }
}
