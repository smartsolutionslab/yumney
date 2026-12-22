export type QueryParamValue = string | number | boolean | readonly string[] | null | undefined;

/**
 * Builds HTTP query params from a filter object, leaving out what the API
 * treats as "not set": null, undefined, empty strings, empty lists and false
 * flags. Lists are sent comma-separated.
 */
export function toQueryParams(values: Record<string, QueryParamValue>): Record<string, string | number | boolean> {
  const params: Record<string, string | number | boolean> = {};
  for (const [key, value] of Object.entries(values)) {
    const param = toQueryParam(value);
    if (param !== null) params[key] = param;
  }
  return params;
}

function toQueryParam(value: QueryParamValue): string | number | boolean | null {
  if (value === null || value === undefined || value === false || value === '') return null;
  if (typeof value === 'object') return value.length > 0 ? value.join(',') : null;
  return value;
}
