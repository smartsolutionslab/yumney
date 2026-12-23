import { test, expect } from '@playwright/test';

test.describe('Content-Security-Policy', () => {
  test('does not run scripts that get into the page', async ({ page }) => {
    await page.goto('/dashboard');

    const blocked = await page.evaluate(async () => {
      const violations: string[] = [];
      document.addEventListener('securitypolicyviolation', (event) => violations.push(event.effectiveDirective));

      const markup = document.createElement('div');
      markup.innerHTML = '<img src="data:," onerror="window.name = \'injected\'">';
      const script = document.createElement('script');
      script.textContent = "window.name = 'injected'";
      document.body.append(markup, script);

      await new Promise((resolve) => setTimeout(resolve, 500));
      return { violations: violations.sort(), windowName: window.name };
    });

    expect(blocked).toEqual({ violations: ['script-src-attr', 'script-src-elem'], windowName: '' });
  });
});
