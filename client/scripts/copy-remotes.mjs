/**
 * Post-build script: copies remote MFE outputs into the shell dist
 * so YARP can serve everything from a single static-files root.
 * Also replaces the dev federation manifest with the production version.
 *
 * Shell dist layout after copy:
 *   dist/apps/shell/browser/
 *     ├── assets/federation.manifest.json  (prod URLs)
 *     ├── recipes/                          (recipes MFE)
 *     │   ├── remoteEntry.json
 *     │   └── ...
 *     ├── shopping/                         (shopping MFE)
 *     │   ├── remoteEntry.json
 *     │   └── ...
 *     └── account/                          (account MFE)
 *         ├── remoteEntry.json
 *         └── ...
 */
import { cpSync, copyFileSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { join, dirname, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { compressAssets } from './compress-assets.mjs';
import { contentSecurityPolicy } from './content-security-policy.mjs';
import { exposedFiles, librariesMissingInShell, startupScripts } from './federation-output.mjs';

const __dirname = dirname(fileURLToPath(import.meta.url));
const root = join(__dirname, '..');
const distRoot = join(root, 'dist', 'apps');
const shellBrowser = join(distRoot, 'shell', 'browser');

// Copy remote MFE outputs
const remotes = ['recipes', 'shopping', 'account'];

for (const remote of remotes) {
  const src = join(distRoot, remote, 'browser');
  const dest = join(shellBrowser, remote);

  if (!existsSync(src)) {
    console.warn(`⚠ Skipping ${remote}: ${src} does not exist`);
    continue;
  }

  mkdirSync(dest, { recursive: true });
  cpSync(src, dest, { recursive: true });
  console.log(`✓ Copied ${remote} → ${dest}`);
}

// Fail the build when a remote shares a library the shell does not provide. The
// remote would run on its own copy of it and of every library in the same scope,
// so state in root services (toasts, language, auth) would no longer be shared.
const copiedRemotes = remotes.filter((remote) => existsSync(join(shellBrowser, remote, 'remoteEntry.json')));
const missing = librariesMissingInShell(shellBrowser, copiedRemotes);
if (missing.length > 0) {
  console.error(`✗ The shell does not share every library its remotes need:\n  ${missing.join('\n  ')}`);
  console.error('  See sharedMappings in apps/shell/federation.config.js.');
  process.exit(1);
}
console.log('✓ The shell shares every library its remotes need');

// Replace dev manifest with production manifest
const prodManifest = join(root, 'apps', 'shell', 'src', 'assets', 'federation.manifest.prod.json');
const distManifest = join(shellBrowser, 'assets', 'federation.manifest.json');

if (existsSync(prodManifest) && existsSync(distManifest)) {
  copyFileSync(prodManifest, distManifest);
  console.log('✓ Replaced federation manifest with production version');
} else {
  console.warn('⚠ Could not replace federation manifest');
}

// Preload what the shell needs to start. The browser otherwise discovers these
// files one import at a time, a round trip each, before Angular even starts
// loading. es-module-shims loads modules with fetch(), hence as="fetch".
const indexFile = join(shellBrowser, 'index.html');
const startupData = [
  'remoteEntry.json',
  'assets/federation.manifest.json',
  'assets/config/app-config.json',
  ...copiedRemotes.map((remote) => `${remote}/remoteEntry.json`),
];
const preloads = [...startupData, ...(await startupScripts(shellBrowser))].map(
  (file) => `<link rel="preload" as="fetch" crossorigin href="${file}" data-startup>`,
);
const indexHtml = readFileSync(indexFile, 'utf8').replace(/<link [^>]*data-startup>/g, '');
writeFileSync(indexFile, indexHtml.replace('</head>', `${preloads.join('')}</head>`));
console.log(`✓ Preloading ${preloads.length} startup files`);

// nginx includes this file (docker/nginx.conf); it is not part of the public folder.
const policy = contentSecurityPolicy(readFileSync(indexFile, 'utf8'));
writeFileSync(join(distRoot, 'shell', 'content-security-policy.conf'), `add_header Content-Security-Policy "${policy}";\n`);
console.log('✓ Wrote the Content-Security-Policy');

// Regenerate ngsw.json against the final on-disk bytes.
//
// Background (#423): nx build shell runs Angular's service-worker plugin
// which hashes every prefetched asset and writes those hashes into
// ngsw.json. We then *overwrite* /assets/federation.manifest.json above
// (and copy in remote MFE files), so the hashes baked into ngsw.json no
// longer match what the static server actually returns. NGSW computes
// SHA-1 of each asset during install, sees the mismatch, fails the
// install, and falls into SAFE_MODE — every cache stays empty and the
// PWA tests think offline doesn't work. Regenerating ngsw.json from the
// post-copy dist directory makes the hashTable match reality.
const ngswCli = join(root, 'node_modules', '@angular', 'service-worker', 'ngsw-config.js');
const ngswConfig = join(root, 'apps', 'shell', 'ngsw-config.json');
if (existsSync(ngswCli) && existsSync(ngswConfig)) {
  // ngsw-config CLI resolves its args relative to process.cwd, so pass
  // paths relative to the client root (where we run yarn from).
  const distRel = relative(root, shellBrowser);
  // Prefetch only what the remotes contribute; ngsw-config.json caches the rest
  // of their output (shared library copies, standalone app) on first use.
  const config = JSON.parse(readFileSync(ngswConfig, 'utf8'));
  config.assetGroups[0].resources.files.push(
    ...copiedRemotes.flatMap((remote) => exposedFiles(join(shellBrowser, remote)).map((file) => `/${remote}/${file}`)),
  );
  const resolvedConfig = join(distRoot, 'ngsw-config.resolved.json');
  writeFileSync(resolvedConfig, JSON.stringify(config));
  execFileSync('node', [ngswCli, distRel, relative(root, resolvedConfig), '/'], { stdio: 'inherit', cwd: root });
  rmSync(resolvedConfig);
  console.log('✓ Regenerated ngsw.json against post-copy bytes');
} else {
  console.warn('⚠ Could not regenerate ngsw.json — CLI or config missing');
}

console.log(`✓ Compressed ${compressAssets(shellBrowser)} scripts and stylesheets`);
