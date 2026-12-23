import { Injectable, computed, inject, signal } from '@angular/core';
import { ToastService } from '@yumney/shared/models';
import { getAppConfigGatewayUrl } from './app-config.service';
import type { AuthUser } from './auth-user';
import { BrowserLocation } from './browser-location';
import { readLastUser, rememberLastUser, removeFormerTokens } from './last-user';
import { fetchWithSession } from './session-request';

const SESSION_TIMEOUT_MS = 10_000;

/** The login lives in the gateway; the app only knows who is signed in (ADR 0004). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  isLoading = signal(true);
  currentUser = signal<AuthUser | null>(null);
  isAuthenticated = computed(() => this.currentUser() !== null);
  displayName = computed(() => this.currentUser()?.preferredUsername ?? this.currentUser()?.email ?? null);
  shortName = computed(() => {
    const name = this.displayName();
    if (!name) return null;
    const atIndex = name.indexOf('@');
    const [first] = name.split(' ');
    return atIndex > 0 ? name.substring(0, atIndex) : first;
  });
  userInitial = computed(() => {
    const name = this.shortName();
    return name ? name[0].toUpperCase() : null;
  });

  private location = inject(BrowserLocation);
  private toasts = inject(ToastService);
  private pendingCheck: Promise<void> | null = null;

  async initialize(): Promise<void> {
    removeFormerTokens();
    this.currentUser.set(readLastUser());
    await this.checkSession();
    this.isLoading.set(false);
  }

  /** Asks the gateway who is signed in. Keeps the known user when it cannot be reached, so the app works offline. */
  checkSession(): Promise<void> {
    this.pendingCheck ??= this.loadUser().finally(() => (this.pendingCheck = null));
    return this.pendingCheck;
  }

  login(rememberMe = false): void {
    this.openLogin({ remember: String(rememberMe) });
  }

  forgotPassword(): void {
    this.openLogin({ changePassword: 'true' });
  }

  async logout(): Promise<void> {
    try {
      const response = await fetchWithSession('/session/logout', { method: 'POST' });
      if (!response.ok) throw new Error(`Logout answered ${response.status}`);
      const { logoutUrl } = (await response.json()) as { logoutUrl: string };
      this.setUser(null);
      this.location.open(logoutUrl);
    } catch {
      // The session still exists, so the app must not look signed out.
      this.toasts.error('common.errors.serviceUnavailable');
    }
  }

  private async loadUser(): Promise<void> {
    try {
      const response = await fetchWithSession('/session', { signal: AbortSignal.timeout(SESSION_TIMEOUT_MS) });
      if (!response.ok) return;
      const { user } = (await response.json()) as { user: AuthUser | null };
      this.setUser(user);
    } catch {
      // Offline or gateway unreachable.
    }
  }

  private setUser(user: AuthUser | null): void {
    this.currentUser.set(user);
    rememberLastUser(user);
  }

  private openLogin(parameters: Record<string, string>): void {
    const query = new URLSearchParams({ returnUrl: '/', ...parameters });
    this.location.open(`${getAppConfigGatewayUrl()}/session/login?${query}`);
  }
}
