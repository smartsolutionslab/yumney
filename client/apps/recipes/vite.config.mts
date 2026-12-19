/// <reference types='vitest' />
import { defineConfig } from 'vite';
import angular from '@analogjs/vite-plugin-angular';
import { workspaceAliases } from '../../vite.workspace-aliases.mjs';
import { nxReadySignal } from '@nx/vite/plugins/nx-ready-signal.plugin';

export default defineConfig(() => ({
  resolve: {
    alias: workspaceAliases(),
  },
  root: import.meta.dirname,
  cacheDir: '../../node_modules/.vite/apps/recipes',
  plugins: [angular(), nxReadySignal()],
  test: {
    name: 'recipes',
    watch: false,
    globals: true,
    environment: 'jsdom',
    include: ['{src,tests}/**/*.{test,spec}.{js,mjs,cjs,ts,mts,cts,jsx,tsx}'],
    passWithNoTests: true,
    setupFiles: ['src/test-setup.ts'],
    reporters: ['default'],
    coverage: {
      reportsDirectory: '../../coverage/apps/recipes',
      provider: 'v8' as const,
      thresholds: {
        statements: 75,
        branches: 55,
        functions: 65,
        lines: 75,
      },
    },
  },
}));
