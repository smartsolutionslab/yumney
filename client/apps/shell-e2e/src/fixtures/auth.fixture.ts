import { test as base, type Page } from '@playwright/test';

/**
 * Test fixture that provides an authenticated page.
 * Storage state (the gateway's session cookie) is injected by the setup project
 * via Playwright's storageState config — no manual login needed.
 *
 * Tests using `authenticatedPage` get a page that is signed in and
 * shows the dashboard.
 */
export const test = base.extend<{ authenticatedPage: Page }>({
  authenticatedPage: async ({ page }, use) => {
    await page.goto('/dashboard');
    await page.waitForLoadState('load');
    await use(page);
  },
});

export { expect } from '@playwright/test';
