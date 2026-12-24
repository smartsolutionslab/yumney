import {
  ApplicationConfig,
  isDevMode,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
  APP_INITIALIZER,
} from '@angular/core';
import { provideRouter, RouteReuseStrategy, withInMemoryScrolling } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideServiceWorker } from '@angular/service-worker';
import { provideTransloco } from '@jsverse/transloco';
import { apiBaseInterceptor, sessionInterceptor, provideAuth } from '@yumney/shared/auth';
import { provideYumneyIcons } from '@yumney/ui';
import { appRoutes } from './app.routes';
import {
  TranslocoHttpLoader,
  LanguageService,
  ThemeService,
  UI,
  SUPPORTED_LANGUAGES,
  DEFAULT_LANGUAGE,
  globalErrorInterceptor,
  ParamRouteReuseStrategy,
} from '@yumney/shared/models';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    // Opens pages at the top and returns to the old position when going back.
    provideRouter(appRoutes, withInMemoryScrolling({ scrollPositionRestoration: 'enabled' })),
    { provide: RouteReuseStrategy, useClass: ParamRouteReuseStrategy },
    provideYumneyIcons(),
    provideHttpClient(withFetch(), withInterceptors([apiBaseInterceptor, sessionInterceptor, globalErrorInterceptor])),
    provideAuth(),
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: `registerWhenStable:${UI.SERVICE_WORKER_REGISTRATION_MS}`,
    }),
    provideTransloco({
      config: {
        availableLangs: [...SUPPORTED_LANGUAGES],
        defaultLang: DEFAULT_LANGUAGE,
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      loader: TranslocoHttpLoader,
    }),
    {
      provide: APP_INITIALIZER,
      useFactory: (lang: LanguageService, theme: ThemeService) => () => Promise.all([lang.initialize(), theme.initialize()]),
      deps: [LanguageService, ThemeService],
      multi: true,
    },
  ],
};
