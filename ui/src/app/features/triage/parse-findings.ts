import { TriageReport } from '../../core/api/models';

/** Triage findings are stored as a JSON array of strings. */
export function parseFindings(json: string): string[] {
  try {
    const value = JSON.parse(json);
    return Array.isArray(value) ? value.map(String) : [];
  } catch {
    return [];
  }
}

/** "Razorpay GATEWAY_TIMEOUT: 193 of 425…" becomes a bold subject and its detail. */
export function splitFinding(text: string): { subject: string; detail: string } {
  const at = text.indexOf(': ');
  return at > 0 ? { subject: text.slice(0, at), detail: text.slice(at + 2) } : { subject: text, detail: '' };
}

export type TriageItem =
  | { kind: 'findings'; report: TriageReport }
  | { kind: 'clear'; count: number; from: string; to: string };

/** Newest-first reports, with each run of back-to-back all-clear reports folded into one line. */
export function groupReports(reports: TriageReport[]): TriageItem[] {
  const items: TriageItem[] = [];
  for (const r of reports) {
    const last = items.at(-1);
    if (r.findingCount) items.push({ kind: 'findings', report: r });
    else if (last?.kind === 'clear') { last.count++; last.from = r.windowStart; }
    else items.push({ kind: 'clear', count: 1, from: r.windowStart, to: r.windowEnd });
  }
  return items;
}
