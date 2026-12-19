import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { CopilotApi } from '../../core/api/copilot-api';
import { TriageReport } from '../../core/api/models';
import { errorText } from '../../core/http/error-text';
import { groupReports, parseFindings, splitFinding } from './parse-findings';

/** The hourly triage job's reports, plus a button to run it now over a longer window. */
@Component({
  selector: 'app-triage-panel',
  imports: [DatePipe],
  templateUrl: './triage-panel.html',
  styleUrl: './triage-panel.css',
})
export class TriagePanel implements OnInit {
  private readonly api = inject(CopilotApi);

  readonly reports = signal<TriageReport[]>([]);
  readonly hoursBack = signal(96);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly items = computed(() => groupReports(this.reports()));
  readonly findings = (r: TriageReport) => parseFindings(r.findings).map(splitFinding);

  async ngOnInit() {
    try { this.reports.set(await this.api.recentTriage()); }
    catch (e) { this.error.set(errorText(e)); }
  }

  async runNow() {
    this.busy.set(true);
    this.error.set('');
    try {
      const report = await this.api.runTriage(this.hoursBack());
      this.reports.update(list => [report, ...list].slice(0, 5));
    } catch (e) {
      this.error.set(errorText(e));
    } finally {
      this.busy.set(false);
    }
  }
}
