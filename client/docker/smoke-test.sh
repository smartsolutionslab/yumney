#!/usr/bin/env bash
# Builds the frontend image from dist/ and checks how nginx serves it.
# Run from client/ after `yarn build:all`.
set -euo pipefail

image=yumney-frontend-smoke
docker build --quiet --file docker/Dockerfile --tag "$image" . >/dev/null
container=$(docker run --detach --rm --publish 127.0.0.1::80 "$image")
trap 'docker logs "$container" 2>&1 | tail -20; docker stop "$container" >/dev/null' EXIT

base="http://$(docker port "$container" 80/tcp | head -1)"
curl --silent --fail --output /dev/null --retry 20 --retry-delay 1 --retry-all-errors "$base/"

# expect <path> <accept-encoding> <status> [header pattern ...]
expect() {
  local path=$1 encoding=$2 status=$3 headers
  shift 3
  headers=$(curl --silent --output /dev/null --dump-header - --header "Accept-Encoding: $encoding" "$base$path" | tr -d '\r')
  for pattern in "^HTTP/[0-9.]+ $status" "$@"; do
    if ! grep --quiet --extended-regexp --ignore-case "$pattern" <<<"$headers"; then
      printf '✗ %s (%s): expected %s, got\n%s\n' "$path" "$encoding" "$pattern" "$headers"
      exit 1
    fi
  done
  echo "✓ $path ($encoding)"
}

first() { (cd dist/apps/shell/browser && ls $1 | head -1); }
script="/$(first '_angular_core.*.js')"
style="/$(first 'styles-*.css')"
immutable='^cache-control: public, max-age=31536000, immutable$'

expect "$script" 'gzip, deflate, br' 200 '^content-encoding: br$' '^content-type: application/javascript' '^vary: accept-encoding' "$immutable"
expect "$script" 'gzip' 200 '^content-encoding: gzip$' '^content-type: application/javascript' "$immutable"
expect "$script" 'identity' 200 '^content-type: application/javascript' "$immutable"
expect "$style" 'br' 200 '^content-encoding: br$' '^content-type: text/css' "$immutable"
expect '/recipes/remoteEntry.json' 'br' 200 '^cache-control: no-cache$'
expect '/ngsw-worker.js' 'br' 200 '^cache-control: no-cache$' '^content-type: application/javascript'
expect '/recipes/some-recipe' 'br' 200 '^content-type: text/html'
# These pages share their name with a folder; nginx must not redirect to it.
for page in / /recipes /recipes/ /shopping /account; do
  expect "$page" 'br' 200 '^content-type: text/html' '^cache-control: no-cache$' "^content-security-policy: default-src 'self'; script-src 'self' blob: 'sha256-"
done
expect '/chunk-DOESNOTX.js' 'br' 404

# The compressed copy must hold the same content as the original.
cmp <(curl --silent --fail --compressed --header 'Accept-Encoding: br' "$base$script") "dist/apps/shell/browser$script"
echo '✓ Brotli content matches'
