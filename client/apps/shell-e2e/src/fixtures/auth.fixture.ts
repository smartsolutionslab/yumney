import { expect, test as base, type Page } from '@playwright/test';

/**
 * Test fixture that provides an authenticated page.
 * Storage state (the gateway's session cookie) is injected by the setup project
 * via Playwright's storageState config — no manual login needed.
 *
 * Tests using `authenticatedPage` get a page that is signed in and
 * shows the dashboard. They fail when the app loads something its
 * Content-Security-Policy forbids: such a block is otherwise easy to miss.
 */
export const test = base.extend<{ authenticatedPage: Page }>({
  authenticatedPage: async ({ page }, use) => {
    const blocked: string[] = [];
    page.on('console', (message) => {
      if (message.type() === 'error' && message.text().includes('Content Security Policy')) blocked.push(message.text());
    });

    await page.goto('/dashboard');
    await page.waitForLoadState('load');
    await use(page);

    expect(blocked, 'blocked by the Content-Security-Policy').toEqual([]);
  },
});

export { expect } from '@playwright/test';
