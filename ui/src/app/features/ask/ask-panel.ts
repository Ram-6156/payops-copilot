import { Component, inject, output, signal } from '@angular/core';
import { CopilotApi } from '../../core/api/copilot-api';
import { CopilotAnswer } from '../../core/api/models';
import { errorText } from '../../core/http/error-text';

/** Ask the copilot a question and show how it answered: tools called, runbooks used, cost. */
@Component({
  selector: 'app-ask-panel',
  templateUrl: './ask-panel.html',
  styleUrl: './ask-panel.css',
})
export class AskPanel {
  private readonly api = inject(CopilotApi);

  /** Fires after an answer that created proposals, so the proposals panel can refresh. */
  readonly proposed = output<void>();

  readonly examples = [
    'Why are payouts failing for Kirana Mart, and what should we do?',
    'Lots of Cashfree payments from yesterday are still pending. What happened?',
    'Refunds for Urban Threads keep failing. Why, and what should we do?',
    'Retry the failed payouts that timed out in the last 30 days.',
  ];
  readonly question = signal(this.examples[0]);
  readonly busy = signal(false);
  readonly answer = signal<CopilotAnswer | null>(null);
  readonly error = signal('');

  async ask() {
    if (this.busy() || this.question().trim().length < 3) return;
    this.busy.set(true);
    this.error.set('');
    this.answer.set(null);
    try {
      const a = await this.api.ask(this.question());
      this.answer.set(a);
      if (a.proposalIds.length) this.proposed.emit();
    } catch (e) {
      this.error.set(errorText(e));
    } finally {
      this.busy.set(false);
    }
  }
}
