import { signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { resourceError } from './resource-error';

const errorMap = { 404: 'errors.notFound', default: 'errors.generic' };

describe('resourceError', () => {
  it('should be null when the resource has no error', () => {
    expect(resourceError({ error: signal(undefined) }, errorMap)()).toBeNull();
  });

  it('should map the status when the error is an HTTP error', () => {
    const error = signal<unknown>(new HttpErrorResponse({ status: 404 }));
    expect(resourceError({ error }, errorMap)()).toBe('errors.notFound');
  });

  it('should fall back to the default key when the error is not an HTTP error', () => {
    const error = signal<unknown>(new Error('boom'));
    expect(resourceError({ error }, errorMap)()).toBe('errors.generic');
  });

  it('should follow the resource when its error changes', () => {
    const error = signal<unknown>(new HttpErrorResponse({ status: 500 }));
    const mapped = resourceError({ error }, errorMap);
    expect(mapped()).toBe('errors.generic');
    error.set(undefined);
    expect(mapped()).toBeNull();
  });
});
