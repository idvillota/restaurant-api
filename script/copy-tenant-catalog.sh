#!/usr/bin/env bash
# =============================================================================
# Restaurant — Copy one tenant's setup + catalog from production to development
# =============================================================================
# Copies:
#   tenant, settings, roles/permissions, memberships, users (login rows),
#   employees, dining tables, kitchen printer stations, product types, products,
#   combos/bundles, ingredient categories, ingredients, recipes,
#   ingredient/product movement TYPES (not movements).
#
# Does NOT copy:
#   orders, bills, invoices, payments, cashier shifts, closures, cash movements,
#   purchases, inventory movements, productions, reservations, customers,
#   lunch-ticket booklets, print jobs, AI caches, password-reset tokens.
#
# Usage (from a machine that can reach both PostgreSQL servers):
#   export PROD_DATABASE_URL='postgres://...'
#   export DEV_DATABASE_URL='postgres://...'
#   ./script/copy-tenant-catalog.sh --tenant-slug mi-restaurante
#   ./script/copy-tenant-catalog.sh --tenant-id <uuid> --apply
#
# Default is dry-run (export + validation only). Pass --apply to write into dev.
# Both databases must share the same EF migration set.
# Images/logos live outside Postgres; copy those files separately if needed.
# =============================================================================

set -euo pipefail

APPLY=0
TENANT_ID=""
TENANT_SLUG=""
WORKDIR=""

usage() {
  cat <<'EOF'
Usage:
  PROD_DATABASE_URL=... DEV_DATABASE_URL=... ./script/copy-tenant-catalog.sh \
      (--tenant-id UUID | --tenant-slug SLUG) [--apply] [--workdir DIR]

  Default mode is dry-run. --apply writes into the development database.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --apply) APPLY=1; shift ;;
    --tenant-id) TENANT_ID="${2:-}"; shift 2 ;;
    --tenant-slug) TENANT_SLUG="${2:-}"; shift 2 ;;
    --workdir) WORKDIR="${2:-}"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown argument: $1" >&2; usage; exit 1 ;;
  esac
done

if [[ -z "${PROD_DATABASE_URL:-}" || -z "${DEV_DATABASE_URL:-}" ]]; then
  echo "Set PROD_DATABASE_URL and DEV_DATABASE_URL." >&2
  exit 1
fi

if [[ "$PROD_DATABASE_URL" == "$DEV_DATABASE_URL" ]]; then
  echo "PROD_DATABASE_URL and DEV_DATABASE_URL must be different." >&2
  exit 1
fi

if [[ -z "$TENANT_ID" && -z "$TENANT_SLUG" ]]; then
  echo "Pass --tenant-id or --tenant-slug." >&2
  exit 1
fi

if [[ -n "$TENANT_ID" && -n "$TENANT_SLUG" ]]; then
  echo "Pass only one of --tenant-id or --tenant-slug." >&2
  exit 1
fi

command -v psql >/dev/null || { echo "psql is required." >&2; exit 1; }

if [[ -z "$WORKDIR" ]]; then
  WORKDIR="$(mktemp -d /tmp/host-tenant-catalog.XXXXXX)"
else
  mkdir -p "$WORKDIR"
fi

cleanup() {
  if [[ "${KEEP_WORKDIR:-0}" != "1" && "$WORKDIR" == /tmp/host-tenant-catalog.* ]]; then
    rm -rf "$WORKDIR"
  fi
}
trap cleanup EXIT

psql_prod() { psql "$PROD_DATABASE_URL" -v ON_ERROR_STOP=1 -X "$@"; }
psql_dev()  { psql "$DEV_DATABASE_URL"  -v ON_ERROR_STOP=1 -X "$@"; }

sql_literal() {
  # Single-quote a value for SQL.
  local s=${1//\'/\'\'}
  printf "'%s'" "$s"
}

echo "==> Checking schema versions"
prod_migrations="$(psql_prod -Atc 'SELECT string_agg("MigrationId", E'\''\n'\'' ORDER BY "MigrationId") FROM "__EFMigrationsHistory";')"
dev_migrations="$(psql_dev  -Atc 'SELECT string_agg("MigrationId", E'\''\n'\'' ORDER BY "MigrationId") FROM "__EFMigrationsHistory";')"
if [[ "$prod_migrations" != "$dev_migrations" ]]; then
  echo "EF migrations differ between production and development. Apply the same schema first." >&2
  exit 1
fi

echo "==> Resolving tenant on production"
if [[ -n "$TENANT_SLUG" ]]; then
  TENANT_ID="$(psql_prod -Atc "SELECT \"Id\" FROM \"Tenants\" WHERE \"Slug\" = $(sql_literal "$TENANT_SLUG");")"
  if [[ -z "$TENANT_ID" ]]; then
    echo "No production tenant with slug '$TENANT_SLUG'." >&2
    exit 1
  fi
fi

tenant_row="$(psql_prod -Atc "SELECT \"Id\" || '|' || \"Slug\" || '|' || \"Name\" FROM \"Tenants\" WHERE \"Id\" = $(sql_literal "$TENANT_ID")::uuid;")"
if [[ -z "$tenant_row" ]]; then
  echo "No production tenant with id $TENANT_ID." >&2
  exit 1
fi
TENANT_SLUG="${tenant_row#*|}"; TENANT_SLUG="${TENANT_SLUG%%|*}"
TENANT_NAME="${tenant_row##*|}"
echo "    Tenant: $TENANT_NAME  slug=$TENANT_SLUG  id=$TENANT_ID"
echo "    Dump dir: $WORKDIR"

export_csv() {
  local file="$1"
  local query="$2"
  psql_prod -c "\\copy ($query) TO '$WORKDIR/$file' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')"
}

tid_sql="$(sql_literal "$TENANT_ID")::uuid"

echo "==> Exporting catalog from production (read-only)"

export_csv tenants.csv \
  "SELECT * FROM \"Tenants\" WHERE \"Id\" = $tid_sql"

export_csv tenant_settings.csv \
  "SELECT * FROM \"TenantSettings\" WHERE \"TenantId\" = $tid_sql"

export_csv users.csv \
  "SELECT u.* FROM \"Users\" u
   WHERE u.\"Id\" IN (SELECT tu.\"UserId\" FROM \"TenantUsers\" tu WHERE tu.\"TenantId\" = $tid_sql)"

export_csv roles.csv \
  "SELECT * FROM \"Roles\" WHERE \"TenantId\" = $tid_sql"

export_csv role_features.csv \
  "SELECT rf.\"Id\", rf.\"TenantId\", rf.\"RoleId\", f.\"Code\" AS \"FeatureCode\",
          rf.\"CreatedAtUtc\", rf.\"UpdatedAtUtc\"
   FROM \"RoleFeatures\" rf
   JOIN \"Features\" f ON f.\"Id\" = rf.\"FeatureId\"
   WHERE rf.\"TenantId\" = $tid_sql"

export_csv tenant_users.csv \
  "SELECT * FROM \"TenantUsers\" WHERE \"TenantId\" = $tid_sql"

export_csv tenant_user_roles.csv \
  "SELECT * FROM \"TenantUserRoles\" WHERE \"TenantId\" = $tid_sql"

export_csv employees.csv \
  "SELECT * FROM \"Employees\" WHERE \"TenantId\" = $tid_sql"

export_csv dining_tables.csv \
  "SELECT * FROM \"DiningTables\" WHERE \"TenantId\" = $tid_sql"

export_csv printer_stations.csv \
  "SELECT * FROM \"PrinterStations\" WHERE \"TenantId\" = $tid_sql"

export_csv product_types.csv \
  "SELECT * FROM \"ProductTypes\" WHERE \"TenantId\" = $tid_sql"

export_csv product_type_printer_mappings.csv \
  "SELECT * FROM \"ProductTypePrinterMappings\" WHERE \"TenantId\" = $tid_sql"

export_csv ingredient_categories.csv \
  "SELECT * FROM \"IngredientCategories\" WHERE \"TenantId\" = $tid_sql"

export_csv ingredients.csv \
  "SELECT * FROM \"Ingredients\" WHERE \"TenantId\" = $tid_sql"

export_csv products.csv \
  "SELECT * FROM \"Products\" WHERE \"TenantId\" = $tid_sql"

export_csv product_ingredients.csv \
  "SELECT * FROM \"ProductIngredients\" WHERE \"TenantId\" = $tid_sql"

export_csv product_bundle_lines.csv \
  "SELECT * FROM \"ProductBundleLines\" WHERE \"TenantId\" = $tid_sql"

export_csv combo_groups.csv \
  "SELECT * FROM \"ComboGroups\" WHERE \"TenantId\" = $tid_sql"

export_csv combo_group_options.csv \
  "SELECT * FROM \"ComboGroupOptions\" WHERE \"TenantId\" = $tid_sql"

export_csv ingredient_movement_types.csv \
  "SELECT * FROM \"IngredientMovementTypes\" WHERE \"TenantId\" = $tid_sql"

export_csv product_movement_types.csv \
  "SELECT * FROM \"ProductMovementTypes\" WHERE \"TenantId\" = $tid_sql"

count_csv() {
  local f="$WORKDIR/$1"
  local n
  n=$(($(wc -l < "$f") - 1))
  printf '    %-36s %s\n' "$1" "$n"
}

echo "==> Export counts"
for f in tenants.csv tenant_settings.csv users.csv roles.csv role_features.csv \
         tenant_users.csv tenant_user_roles.csv employees.csv dining_tables.csv \
         printer_stations.csv product_types.csv product_type_printer_mappings.csv \
         ingredient_categories.csv ingredients.csv products.csv product_ingredients.csv \
         product_bundle_lines.csv combo_groups.csv combo_group_options.csv \
         ingredient_movement_types.csv product_movement_types.csv; do
  count_csv "$f"
done

IMPORT_SQL="$(cd "$(dirname "$0")" && pwd)/copy-tenant-catalog-import.sql"
if [[ ! -f "$IMPORT_SQL" ]]; then
  echo "Missing $IMPORT_SQL" >&2
  exit 1
fi

echo "==> Validating destination (and applying if --apply)"
# dump_dir is interpolated unquoted into \copy paths; keep it free of spaces.
psql_dev \
  -v tenant_id="$TENANT_ID" \
  -v tenant_slug="$TENANT_SLUG" \
  -v dump_dir="$WORKDIR" \
  -v apply="$APPLY" \
  -f "$IMPORT_SQL"

if [[ "$APPLY" -eq 1 ]]; then
  echo "==> Applied catalog copy for tenant $TENANT_SLUG into development."
else
  echo "==> Dry-run only. Re-run with --apply to write into development."
fi

echo
echo "Not copied: customers, orders, bills, payments, inventory documents, purchases."
echo "If product images or the tenant logo should appear in dev, copy media files"
echo "whose paths are in Products.ImagePath and TenantSettings.LogoPath."
echo "Passwords: existing destination users keep their current password."
echo "New users are inserted with the production password hash."
