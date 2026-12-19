import { HttpErrorResponse } from '@angular/common/http';

/** The API's ProblemDetails `detail` when there is one, otherwise a readable fallback. */
export function errorText(e: unknown): string {
  if (!(e instanceof HttpErrorResponse)) return String(e);
  if (e.status === 0) return 'The API is not reachable. Is it running on http://localhost:5161?';
  return e.error?.detail ?? `${e.status} ${e.statusText}`;
}
