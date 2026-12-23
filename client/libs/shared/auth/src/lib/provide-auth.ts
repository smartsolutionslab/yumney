import { EnvironmentProviders, inject, makeEnvironmentProviders, provideAppInitializer } from '@angular/core';
import { AppConfigService } from './app-config.service';
import { AuthService } from './auth.service';

export function provideAuth(): EnvironmentProviders {
  return makeEnvironmentProviders([
    provideAppInitializer(async () => {
      const appConfig = inject(AppConfigService);
      const authService = inject(AuthService);

      // The session request needs the gateway address from app-config.json.
      await appConfig.load();
      await authService.initialize();
    }),
  ]);
}
