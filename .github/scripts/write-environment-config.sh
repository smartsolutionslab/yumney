#!/usr/bin/env bash
# Writes the environment URLs into the two artifacts that ship them:
# the frontend's app-config.json and the Keycloak realm import.
# Usage: write-environment-config.sh <gateway-url> <keycloak-url> <staging|production>
# Run from the repository root.
set -euo pipefail

gateway_url="$1"
keycloak_url="$2"
environment="$3"
realm=src/Yumney.AppHost/Realms/yumney-realm.json

# The app no longer reads these values: the gateway signs users in (ADR 0004).
# They keep versions alive that a service worker cached before that change.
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

# The realm file holds accounts whose passwords are in the repository. Production
# must never create them. Accounts of an existing realm stay as they are: Keycloak
# imports the file only into an empty database.
if [ "$environment" = "production" ]; then
  python3 - "$realm" <<'PYTHON'
import json, sys

path = sys.argv[1]
with open(path) as file:
    realm = json.load(file)
seeded = [user["username"] for user in realm["users"] if "credentials" in user]
realm["users"] = [user for user in realm["users"] if "credentials" not in user]
with open(path, "w") as file:
    json.dump(realm, file, indent=2)
print(f"Left out of the production realm: {', '.join(seeded)}")
PYTHON
fi
