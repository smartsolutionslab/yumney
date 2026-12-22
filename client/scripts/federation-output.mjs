/**
 * Reads the Native Federation build output: which libraries are shared, which
 * files a remote really runs on, and which files the shell needs to start.
 */
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { build } from 'esbuild';

const readRemoteEntry = (dir) => JSON.parse(readFileSync(join(dir, 'remoteEntry.json'), 'utf8'));

const sharedLibraries = (dir) =>
  readRemoteEntry(dir)
    .shared.filter(({ singleton }) => singleton)
    .map(({ packageName }) => packageName);

/** Libraries a remote shares but the shell does not provide, as readable messages. */
export function librariesMissingInShell(shellDir, remotes) {
  const provided = new Set(sharedLibraries(shellDir));
  return remotes.flatMap((remote) =>
    sharedLibraries(join(shellDir, remote))
      .filter((library) => !provided.has(library))
      .map((library) => `${remote} needs ${library}`),
  );
}

/**
 * The scripts a remote contributes when it runs inside the shell. Its output also
 * holds a standalone app and a copy of every shared library; the shell never loads those.
 */
export function exposedFiles(remoteDir) {
  return readRemoteEntry(remoteDir).exposes.flatMap(({ outFileName, chunks }) => [
    outFileName,
    ...Object.values(chunks ?? {}).map(({ file }) => file),
  ]);
}

/**
 * Every script the shell loads before it can render a route: the entry point, the
 * bootstrap module it imports dynamically, and all their static imports.
 */
export async function startupScripts(shellDir) {
  const entry = readFileSync(join(shellDir, 'index.html'), 'utf8').match(/src="(main-[^"]+\.js)"/)?.[1];
  if (!entry) throw new Error('No main script found in index.html');

  const imports = await readImportGraph(shellDir, entry);
  const found = new Set();
  const visit = (file) => {
    if (found.has(file)) return;
    found.add(file);
    imports[file].filter(({ kind }) => kind === 'import-statement').forEach(({ path }) => visit(path));
  };

  visit(entry);
  imports[entry].forEach(({ path }) => visit(path));
  return [...found];
}

async function readImportGraph(shellDir, entry) {
  const sharedFiles = new Map(readRemoteEntry(shellDir).shared.map(({ packageName, outFileName }) => [packageName, outFileName]));
  const { metafile } = await build({
    entryPoints: [join(shellDir, entry)],
    absWorkingDir: shellDir,
    bundle: true,
    splitting: true,
    format: 'esm',
    outdir: 'unused',
    write: false,
    metafile: true,
    logLevel: 'error',
    plugins: [
      {
        name: 'shared-libraries',
        setup: ({ onResolve }) =>
          onResolve({ filter: /^@|^[a-z]/ }, ({ path }) => {
            const file = sharedFiles.get(path);
            return file && existsSync(join(shellDir, file)) ? { path: join(shellDir, file) } : undefined;
          }),
      },
    ],
  });
  return Object.fromEntries(Object.entries(metafile.inputs).map(([file, { imports }]) => [file, imports]));
}
