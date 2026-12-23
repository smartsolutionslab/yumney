/**
 * The Content-Security-Policy of the app's page: which sources the browser may
 * load. Injected markup cannot run scripts, even if it gets past Angular.
 *
 * Only the page itself carries it. On ngsw-worker.js it would also apply to the
 * service worker, whose fetches of recipe images count as connections.
 */
import { createHash } from 'node:crypto';

export function contentSecurityPolicy(indexHtml, { gatewayUrl } = {}) {
  const directives = {
    'default-src': ["'self'"],
    // es-module-shims links modules as blob: URLs.
    'script-src': ["'self'", 'blob:', ...inlineScriptHashes(indexHtml)],
    // Angular adds the styles of each component as <style> elements.
    'style-src': ["'self'", "'unsafe-inline'"],
    // Recipe images stay on the site they were imported from; camera previews are blob: URLs.
    'img-src': ["'self'", 'https:', 'data:', 'blob:'],
    'connect-src': ["'self'", ...(gatewayUrl ? [gatewayUrl] : [])],
    'object-src': ["'none'"],
    'base-uri': ["'self'"],
    'form-action': ["'self'"],
    'frame-ancestors': ["'none'"],
  };
  return Object.entries(directives)
    .map(([name, sources]) => [name, ...sources].join(' '))
    .join('; ');
}

function inlineScriptHashes(html) {
  return [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map(
    ([, script]) => `'sha256-${createHash('sha256').update(script).digest('base64')}'`,
  );
}
