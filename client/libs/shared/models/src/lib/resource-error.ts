import { computed, type Signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { mapHttpError, type HttpErrorMap } from './http-error-utils';

/**
 * Maps a resource's error to the translation key of its error map, or `null`
 * while the resource has no error. `rxResource` keeps an `HttpErrorResponse`
 * as is, so its status picks the key.
 */
export function resourceError(resource: { error: Signal<unknown> }, errorMap: HttpErrorMap): Signal<string | null> {
  return computed(() => {
    const error = resource.error();
    if (!error) return null;
    return error instanceof HttpErrorResponse ? mapHttpError(error, errorMap) : errorMap.default;
  });
}
