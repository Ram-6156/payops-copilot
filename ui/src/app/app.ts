import { Component } from '@angular/core';
import { AskPanel } from './features/ask/ask-panel';
import { ProposalsPanel } from './features/proposals/proposals-panel';
import { TriagePanel } from './features/triage/triage-panel';

/** Page shell: header links and the three feature panels. */
@Component({
  selector: 'app-root',
  imports: [AskPanel, ProposalsPanel, TriagePanel],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {}
