/// <reference types="vitest" />
import { defineConfig } from 'vite';
import angular from '@analogjs/vite-plugin-angular';
import { workspaceAliases } from '../../vite.workspace-aliases.mjs';
import { nxReadySignal } from '@nx/vite/plugins/nx-ready-signal.plugin';

export default defineConfig(() => ({
  resolve: {
    alias: workspaceAliases(),
  },
  root: import.meta.dirname,
  cacheDir: '../../node_modules/.vite/apps/account',
  plugins: [angular(), nxReadySignal()],
  test: {
    name: 'account',
    watch: false,
    globals: true,
    environment: 'jsdom',
    include: ['{src,tests}/**/*.{test,spec}.{js,mjs,cjs,ts,mts,cts,jsx,tsx}'],
    passWithNoTests: true,
    setupFiles: ['src/test-setup.ts'],
    reporters: ['default'],
    coverage: {
      reportsDirectory: '../../coverage/apps/account',
      provider: 'v8' as const,
      thresholds: {
        statements: 85,
        branches: 50,
        functions: 75,
        lines: 90,
      },
    },
  },
}));
