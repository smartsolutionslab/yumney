import { test, expect } from '@playwright/test';
import { DashboardPage } from '../pages/dashboard.page';
import { KeycloakLoginPage } from '../pages/keycloak-login.page';
import { LoginPage } from '../pages/login.page';
import { TEST_USER } from '../helpers/test-data.helper';

// Pre-authentication flow — override the default storageState (set by
// auth.setup) so the auth guard doesn't redirect this test away from
// /auth/login.
test.use({ storageState: { cookies: [], origins: [] } });

test.describe('Login Page (US-002)', () => {
  let loginPage: LoginPage;

  test.beforeEach(async ({ page }) => {
    loginPage = new LoginPage(page);
    await loginPage.goto();
  });

  test('should display login heading and subtitle', async () => {
    await expect(loginPage.heading).toHaveText('Welcome back');
    await expect(loginPage.subtitle).toHaveText('Sign in to your Yumney account');
  });

  test('should display sign in button', async () => {
    await expect(loginPage.signInButton).toBeVisible();
    await expect(loginPage.signInButton).toHaveText(/Sign in with Keycloak/i);
  });

  test('should display remember me checkbox unchecked by default', async () => {
    await expect(loginPage.rememberMeCheckbox).toBeVisible();
    await expect(loginPage.rememberMeCheckbox).not.toBeChecked();
  });

  test('should toggle remember me checkbox', async () => {
    await loginPage.rememberMeCheckbox.check();
    await expect(loginPage.rememberMeCheckbox).toBeChecked();

    await loginPage.rememberMeCheckbox.uncheck();
    await expect(loginPage.rememberMeCheckbox).not.toBeChecked();
  });

  test('should navigate to register page via link', async ({ page }) => {
    await loginPage.registerLink.click();
    await expect(page).toHaveURL(/\/auth\/register/);
  });

  test('should display forgot password link', async () => {
    await expect(loginPage.forgotPasswordLink).toBeVisible();
  });

  test('should have correct page title', async ({ page }) => {
    await expect(page).toHaveTitle(/Sign In/);
  });

  test('should redirect to Keycloak on sign in click', async ({ page }) => {
    await loginPage.signInButton.click();
    await expect(page).toHaveURL(KeycloakLoginPage.url);
    await expect(new KeycloakLoginPage(page).usernameInput).toBeVisible();
  });

  test('should complete full login flow and reach dashboard', async ({ page }) => {
    await loginPage.signInButton.click();

    // Keycloak login page
    const keycloak = new KeycloakLoginPage(page);
    await keycloak.signIn(TEST_USER.username, TEST_USER.password);

    // Should arrive at dashboard
    const dashboard = new DashboardPage(page);
    await expect(page).toHaveURL(/\/dashboard/, { timeout: 15_000 });
    await expect(dashboard.heading).toBeVisible();
  });
});
