/**
 * Writes a Brotli and a gzip copy next to every script and stylesheet, so nginx
 * serves the best compression without spending CPU on each request. Runs last in
 * the build: a copy must match the final bytes of its file.
 */
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { brotliCompressSync, constants, gzipSync } from 'node:zlib';

export function compressAssets(dir) {
  const files = readdirSync(dir, { recursive: true }).filter((file) => /\.(js|css)$/.test(file));
  for (const file of files) {
    const path = join(dir, file);
    const content = readFileSync(path);
    writeFileSync(`${path}.br`, brotliCompressSync(content, { params: { [constants.BROTLI_PARAM_SIZE_HINT]: content.length } }));
    writeFileSync(`${path}.gz`, gzipSync(content, { level: 9 }));
  }
  return files.length;
}
