import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const workspaceRoot = import.meta.dirname;

// Resolves the @yumney/* path aliases from tsconfig.base.json for Vite and
// Vitest. Nx 24 removed nxViteTsPaths, and Vite's native
// resolve.tsconfigPaths only reads a tsconfig.json next to the importing
// file; the libs only have a tsconfig.spec.json, so imports made from lib
// code (lib -> lib) would not resolve. Plain JavaScript so both Vite's config
// loader and tsc (via vite.workspace-aliases.d.mts) can import it.
export function workspaceAliases() {
  const tsconfig = JSON.parse(readFileSync(resolve(workspaceRoot, 'tsconfig.base.json'), 'utf8'));
  const paths = tsconfig.compilerOptions.paths;

  return Object.entries(paths).map(([alias, [target]]) => ({
    find: new RegExp(`^${alias.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&')}$`),
    replacement: resolve(workspaceRoot, target),
  }));
}
