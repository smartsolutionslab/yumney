import { getAppConfigGatewayUrl } from './app-config.service';

/**
 * The gateway only accepts the session cookie together with this header:
 * other sites cannot send it, so they cannot act for the user (ADR 0004).
 */
export const SESSION_HEADERS = { 'X-Yumney-Session': '1' };

/** Calls the gateway with the session cookie, for requests that cannot use HttpClient. */
export function fetchWithSession(path: string, init: RequestInit = {}): Promise<Response> {
  return fetch(`${getAppConfigGatewayUrl()}${path}`, {
    ...init,
    credentials: 'include',
    headers: { ...(init.headers as Record<string, string> | undefined), ...SESSION_HEADERS },
  });
}
