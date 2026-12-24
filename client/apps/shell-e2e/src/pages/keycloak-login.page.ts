import { type Page, type Locator } from '@playwright/test';

export class KeycloakLoginPage {
  /** Any address of the realm: Keycloak redirects once before it shows the form. */
  static readonly url = /\/realms\/yumney\//;

  readonly usernameInput: Locator;
  readonly passwordInput: Locator;
  readonly submitButton: Locator;

  constructor(private page: Page) {
    this.usernameInput = page.locator('#username');
    this.passwordInput = page.locator('#password');
    this.submitButton = page.locator('#kc-login');
  }

  async signIn(username: string, password: string): Promise<void> {
    await this.usernameInput.fill(username);
    await this.passwordInput.fill(password);
    await this.submitButton.click();
  }
}
