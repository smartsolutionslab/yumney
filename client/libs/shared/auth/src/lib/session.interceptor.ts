import { inject } from '@angular/core';
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { ROUTES } from '@yumney/shared/models';
import { getAppConfigGatewayUrl } from './app-config.service';
import { AuthService } from './auth.service';
import { SESSION_HEADERS } from './session-request';

/** Sends API calls with the session, and opens the login page once the session has ended. */
export const sessionInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/') && !req.url.startsWith(`${getAppConfigGatewayUrl()}/api/`)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);

  return next(req.clone({ withCredentials: true, setHeaders: SESSION_HEADERS })).pipe(
    tap({
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401 && auth.isAuthenticated()) {
          void openLoginIfSessionEnded(auth, router);
        }
      },
    }),
  );
};

async function openLoginIfSessionEnded(auth: AuthService, router: Router): Promise<void> {
  await auth.checkSession();
  if (!auth.isAuthenticated()) await router.navigateByUrl(ROUTES.auth.login);
}
