# ADR 0004 — Browser login through the gateway

- Status: Accepted
- Date: 2026-12-23
- Context: Login tokens in web storage (PRs #916 and following, US-000)

## Context

The web app ran the OIDC code flow itself and kept the access, refresh and ID token in `sessionStorage`, or in `localStorage` with "remember me". Any script running on the page could read them, and a stolen refresh token keeps working outside the browser. CLAUDE.md has always asked for an HttpOnly cookie instead, which needs a server side to hold the tokens. On Azure the gateway was a stock YARP container without code of our own.

## Decision

**The gateway signs users in and holds their tokens; the browser only gets an HttpOnly cookie** (backend for frontend).

- **One gateway everywhere**: Azure runs `Yumney.Gateway`, like local runs, instead of the stock container.
- **Login** is ASP.NET Core's OpenID Connect handler with code flow and PKCE. It uses the existing public client `yumney-web`, so there is no additional secret to manage.
- **Session**: `DistributedTicketStore` keeps the encrypted tokens in Redis. The cookie `__Host-yumney-session` (HttpOnly, Secure, SameSite=Lax) refers to them. "Remember me" makes the cookie persistent and asks Keycloak for an offline token (`offline_access`), which is valid until it has not been used for 30 days. Logout revokes it.
- **API calls**: `SessionTokenTransform` replaces the cookie with the bearer token the module hosts already validate, so the modules do not change. Requests that bring their own `Authorization` header (MCP clients, tests) pass through unchanged.
- **CSRF**: the cookie only counts together with the header `X-Yumney-Session`. Another site cannot send it without a CORS preflight, which a published gateway never grants.
- **Refresh** happens in the gateway one minute before the access token expires, once per session even when requests arrive together. If Keycloak refuses, the session ends. If Keycloak is unreachable, API calls answer 503 and the session stays.

| Endpoint | Purpose |
|---|---|
| `GET /session` | the signed-in user, or `null` |
| `GET /session/login?returnUrl=&remember=&changePassword=` | starts the login |
| `POST /session/logout` | ends the session, returns the Keycloak logout address |
| `POST /session/test-login` | E2E only (`E2ETests` in Development): session from an existing token |

## Consequences

- Scripts on the page can no longer read a token. They can still call the API while the page is open, so avoiding XSS remains as important as before.
- Redis is now part of the login. If it loses its data, users have to sign in again; Keycloak usually does that without asking for the password.
- All replicas need the same data protection keys. Container Apps provides them (`autoConfigureDataProtection`, set by Aspire).
- The app stores the name of the last user, without any credentials, so it still opens offline.
- If the session ends while the app is open, the next API call answers 401 and the app opens the login page.
- Locally the app (`:4200`) and the gateway (`:5100`) have different origins. `Session:AppUrl` tells the gateway where the app is; the AppHost sets it in run mode only.
- Without "remember me" a session ends after about two hours without use, and after 10 hours at the latest. The idle time (`ssoSessionIdleTimeout`) has to be longer than the access token is valid, because the gateway refreshes only shortly before that token expires.
- "Remember me" needs the realm role `offline_access`. Registered users get it from the default roles; users in the realm file have to list it.
