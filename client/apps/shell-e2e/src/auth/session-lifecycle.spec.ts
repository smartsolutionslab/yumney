import { test, expect } from '../fixtures/auth.fixture';
import { HeaderPage } from '../pages/header.page';
import { startOwnSession } from '../helpers/session.helper';
import { TIMEOUTS } from '../helpers/timeouts';

/**
 * Coverage for #407 — auth session lifecycle. The session lives in the gateway
 * (ADR 0004); renewing tokens is covered by Yumney.Gateway.Tests.
 */
test.describe('Auth Session Lifecycle (#407)', () => {
  test.beforeEach(({ context }) => startOwnSession(context));

  test('keeps no token where scripts can read it', async ({ authenticatedPage }) => {
    const readable = await authenticatedPage.evaluate(() => JSON.stringify([{ ...localStorage }, { ...sessionStorage }, document.cookie]));

    // Every JWT starts with the encoded '{"'.
    expect(readable).not.toContain('eyJ');
    expect(readable).not.toContain('yumney-session');
  });

  test('opens the login page when the session ends while the app is open', async ({ authenticatedPage, context }) => {
    await context.clearCookies();

    // Any API call notices it. The dashboard may still be loading and get there before the click.
    const recipesLink = new HeaderPage(authenticatedPage).navLink(/recipes/i).first();
    await recipesLink.click({ timeout: 5_000 }).catch(() => undefined);

    await expect(authenticatedPage).toHaveURL(/\/auth\/login/, { timeout: TIMEOUTS.default });
  });

  test('explicit logout clears session and bounces protected nav', async ({ authenticatedPage, context }) => {
    // Keycloak's logout page is not part of this test.
    await context.route('**/realms/yumney/protocol/openid-connect/logout*', (route) => route.fulfill({ status: 200, body: '' }));

    await new HeaderPage(authenticatedPage).logout();
    await authenticatedPage.waitForURL('**/openid-connect/logout*', { timeout: TIMEOUTS.default });

    await authenticatedPage.goto('/recipes');
    await expect(authenticatedPage).toHaveURL(/\/auth\/login/, { timeout: TIMEOUTS.default });
  });

  test('redirects to login when the session cookie is corrupted', async ({ authenticatedPage, context }) => {
    const cookies = await context.cookies();
    await context.addCookies(cookies.map((cookie) => ({ ...cookie, value: 'not-a-real-session' })));

    await authenticatedPage.goto('/recipes');

    await expect(authenticatedPage).toHaveURL(/\/auth\/login/, { timeout: TIMEOUTS.default });
  });
});
