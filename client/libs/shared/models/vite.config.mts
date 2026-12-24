/// <reference types='vitest' />
import { defineConfig } from 'vite';
import angular from '@analogjs/vite-plugin-angular';
import { workspaceAliases } from '../../../vite.workspace-aliases.mjs';

export default defineConfig(() => ({
  resolve: {
    alias: workspaceAliases(),
  },
  root: import.meta.dirname,
  cacheDir: '../../../node_modules/.vite/libs/shared/models',
  plugins: [angular()],
  test: {
    name: 'shared-models',
    watch: false,
    globals: true,
    environment: 'jsdom',
    include: ['src/**/*.{test,spec}.{js,mjs,cjs,ts,mts,cts,jsx,tsx}'],
    passWithNoTests: true,
    setupFiles: ['src/test-setup.ts'],
    reporters: ['default'],
    coverage: {
      reportsDirectory: '../../../coverage/libs/shared/models',
      provider: 'v8' as const,
      thresholds: {
        statements: 78,
        branches: 65,
        functions: 75,
        lines: 78,
      },
    },
  },
}));
