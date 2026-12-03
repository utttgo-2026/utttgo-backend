#!/usr/bin/env bash
set -euo pipefail

# Local/demo only. This starts the application with idempotent category and
# configured admin seeds; it never creates credentials or writes secrets.
: "${DEMO_ADMIN_SUPABASE_USER_ID:?Set DEMO_ADMIN_SUPABASE_USER_ID to a non-production demo subject}"
: "${DEMO_ADMIN_EMAIL:?Set DEMO_ADMIN_EMAIL to the demo email}"
: "${DEMO_ADMIN_DISPLAY_NAME:?Set DEMO_ADMIN_DISPLAY_NAME to the demo display name}"

export CATALOG_SEED_ENABLED=true
export DEMO_ADMIN_SEED_ENABLED=true

docker compose --profile local up -d --force-recreate mongo redis api
echo "Demo seed requested. Check: docker compose logs --since=30s api"
