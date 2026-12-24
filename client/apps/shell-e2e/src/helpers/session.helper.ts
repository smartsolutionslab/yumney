import { readFileSync } from 'node:fs';
import { expect, type BrowserContext } from '@playwright/test';

export const GATEWAY_URL = process.env['GATEWAY_URL'] ?? 'http://localhost:5100';

/** The gateway only accepts its session cookie together with this header (ADR 0004). */
export const SESSION_HEADERS = { 'X-Yumney-Session': '1' };

/**
 * Signs the browser context in with the tokens the workflow fetched, through the
 * gateway's E2E-only endpoint. The Keycloak login page is covered by login.spec.ts.
 *
 * Tests that log out must call this first: ending the session of auth.setup
 * would sign out every other test that runs at the same time.
 */
export async function startOwnSession(context: BrowserContext): Promise<void> {
  const file = process.env['E2E_TOKENS_FILE'];
  if (!file) throw new Error('E2E_TOKENS_FILE env var must point at a JSON token dump');
  const tokens = JSON.parse(readFileSync(file, 'utf8')) as { access_token: string; expires_in: number };

  // With the old cookie the gateway would renew that session instead of starting a new one.
  await context.clearCookies();
  const response = await context.request.post(`${GATEWAY_URL}/session/test-login`, {
    data: { accessToken: tokens.access_token, expiresIn: tokens.expires_in },
  });
  expect(response.ok(), `test login answered ${response.status()}`).toBe(true);
}
