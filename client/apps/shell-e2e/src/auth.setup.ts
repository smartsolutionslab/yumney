import { test as setup } from '@playwright/test';
import { startOwnSession } from './helpers/session.helper';

const AUTH_STATE_PATH = 'src/.auth/user.json';

// The session cookie lands in the storage state, which every other spec starts from.
setup('authenticate via pre-fetched Keycloak tokens', async ({ context }) => {
  await startOwnSession(context);
  await context.storageState({ path: AUTH_STATE_PATH });
});
