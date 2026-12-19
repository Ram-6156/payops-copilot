import { TriageReport } from '../../core/api/models';
import { groupReports, parseFindings, splitFinding } from './parse-findings';

describe('parseFindings', () => {
  it('reads the stored JSON array and ignores anything else', () => {
    expect(parseFindings('["Razorpay timeouts", "Cashfree stuck"]')).toEqual(['Razorpay timeouts', 'Cashfree stuck']);
    expect(parseFindings('not json')).toEqual([]);
    expect(parseFindings('{"a":1}')).toEqual([]);
  });
});

describe('splitFinding', () => {
  it('splits at the first colon, and keeps text without one whole', () => {
    expect(splitFinding('Cashfree: 123 payments stuck: hour 11:00')).toEqual({ subject: 'Cashfree', detail: '123 payments stuck: hour 11:00' });
    expect(splitFinding('Something odd')).toEqual({ subject: 'Something odd', detail: '' });
  });
});

describe('groupReports', () => {
  const report = (id: number, findingCount: number, start: string, end: string) =>
    ({ id, findingCount, windowStart: start, windowEnd: end, findings: '[]', summary: '', createdAt: end }) as TriageReport;

  it('folds back-to-back all-clear reports into one line and keeps reports with findings', () => {
    const items = groupReports([
      report(1, 0, '12:00', '13:00'),
      report(2, 0, '11:00', '12:00'),
      report(3, 5, '08:00', '11:45'),
      report(4, 0, '07:00', '08:00'),
    ]);
    expect(items.map(i => i.kind)).toEqual(['clear', 'findings', 'clear']);
    expect(items[0]).toEqual({ kind: 'clear', count: 2, from: '11:00', to: '13:00' });
  });
});
