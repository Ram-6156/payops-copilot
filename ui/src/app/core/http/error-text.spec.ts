import { HttpErrorResponse } from '@angular/common/http';
import { errorText } from './error-text';

describe('errorText', () => {
  it('shows the API ProblemDetails detail', () => {
    const e = new HttpErrorResponse({ status: 409, error: { detail: 'Proposal was already Approved.' } });
    expect(errorText(e)).toBe('Proposal was already Approved.');
  });

  it('explains when the API is not running', () => {
    expect(errorText(new HttpErrorResponse({ status: 0 }))).toContain('not reachable');
  });

  it('falls back to the status when there is no detail', () => {
    expect(errorText(new HttpErrorResponse({ status: 500, statusText: 'Internal Server Error' }))).toBe('500 Internal Server Error');
  });
});
