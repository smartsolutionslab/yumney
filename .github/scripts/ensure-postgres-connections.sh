#!/usr/bin/env bash
# Raises max_connections of every PostgreSQL server in the resource group to the
# given value. All modules and Keycloak share one server, and during a deploy the
# old and the new instances are connected at the same time; the default of the
# small server sizes (50, of which 10 are reserved) is not enough for that.
#
# The setting needs a restart, which happens only when the value has changed.
# On a first deploy there is no server yet; the next deploy sets the value.
#
# Usage: ensure-postgres-connections.sh <resource-group> <max-connections>
set -euo pipefail

resource_group="$1"
wanted="$2"

if [ "$(az group exists -n "$resource_group")" != "true" ]; then
  echo "Resource group $resource_group does not exist yet, nothing to do."
  exit 0
fi

servers=$(az postgres flexible-server list -g "$resource_group" --query "[].name" -o tsv)
for server in $servers; do
  current=$(az postgres flexible-server parameter show -g "$resource_group" -s "$server" -n max_connections --query value -o tsv)
  if [ "$current" -lt "$wanted" ]; then
    echo "$server: raising max_connections from $current to $wanted"
    az postgres flexible-server parameter set -g "$resource_group" -s "$server" -n max_connections --value "$wanted" -o none
  fi

  pending=$(az postgres flexible-server parameter show -g "$resource_group" -s "$server" -n max_connections --query isConfigPendingRestart -o tsv)
  if [ "$pending" = "true" ]; then
    echo "$server: restarting to apply max_connections"
    az postgres flexible-server restart -g "$resource_group" -n "$server" -o none
  else
    echo "$server: max_connections is active"
  fi
done
