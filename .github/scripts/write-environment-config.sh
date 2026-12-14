#!/usr/bin/env bash
# Writes the environment URLs into the two artifacts that ship them:
# the frontend's app-config.json and the Keycloak realm import.
# Usage: write-environment-config.sh <gateway-url> <keycloak-url>
# Run from the repository root.
set -euo pipefail

gateway_url="$1"
keycloak_url="$2"
realm=src/Yumney.AppHost/Realms/yumney-realm.json

cat > client/dist/apps/shell/browser/assets/config/app-config.json <<JSON
{
  "keycloakUrl": "${keycloak_url}",
  "keycloakRealm": "yumney",
  "keycloakClientId": "yumney-web"
}
JSON

# Start from the committed template so a second call replaces the first URL.
git checkout -- "$realm"
sed -i "s|__GATEWAY_URL__|${gateway_url}|g" "$realm"
