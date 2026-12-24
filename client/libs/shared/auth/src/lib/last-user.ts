import type { AuthUser } from './auth-user';

const LAST_USER_KEY = 'yn_last_user';

// Written by angular-oauth2-oidc before the gateway took over the login (ADR 0004).
const FORMER_TOKEN_KEYS = [
  'access_token',
  'access_token_stored_at',
  'refresh_token',
  'id_token',
  'id_token_claims_obj',
  'id_token_expires_at',
  'id_token_stored_at',
  'expires_at',
  'granted_scopes',
  'nonce',
  'PKCE_verifier',
  'session_state',
  'yn_remember_me',
];

/** Who used the app last, so it still opens offline. Contains no credentials. */
export function readLastUser(): AuthUser | null {
  try {
    return JSON.parse(localStorage.getItem(LAST_USER_KEY) ?? 'null') as AuthUser | null;
  } catch {
    return null;
  }
}

export function rememberLastUser(user: AuthUser | null): void {
  if (user) {
    localStorage.setItem(LAST_USER_KEY, JSON.stringify(user));
  } else {
    localStorage.removeItem(LAST_USER_KEY);
  }
}

export function removeFormerTokens(): void {
  for (const key of FORMER_TOKEN_KEYS) {
    localStorage.removeItem(key);
    sessionStorage.removeItem(key);
  }
}
