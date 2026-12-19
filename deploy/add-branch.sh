#!/usr/bin/env bash
# Add another school branch: a separate BLIS with its OWN database, admin login, settings and URL.
# Branches cannot see each other's data. Run on the server after install.sh:
#   /opt/blis/deploy/add-branch.sh branch2
set -euo pipefail
cd "$(dirname "$0")"

say() { printf '\n\033[1;32m==> %s\033[0m\n' "$*"; }
die() { printf '\n\033[1;31mERROR: %s\033[0m\n' "$*" >&2; exit 1; }

[ "$(id -u)" -eq 0 ] || die "Run as root (or prefix with sudo)."
NAME="${1:-}"
[[ "$NAME" =~ ^[a-z][a-z0-9-]{1,19}$ ]] || die "Usage: $0 <name>   (lowercase letters/digits, e.g. branch2)"
[ "$NAME" != "main" ] || die "'main' is reserved."
[ -f .env ] || die "Main BLIS is not installed yet (run install.sh first)."
docker image inspect blis:latest >/dev/null 2>&1 || die "Image blis:latest not found. Run update.sh first."

ENV_FILE="branches/$NAME.env"
mkdir -p branches sites
if [ ! -f "$ENV_FILE" ]; then
  # shellcheck disable=SC1091
  MAIN_DOMAIN="$(. ./.env; echo "$DOMAIN")"
  DEFAULT_DOMAIN="$NAME.$MAIN_DOMAIN"
  echo
  echo "Address (domain) for branch '$NAME'."
  echo "Press Enter to use: $DEFAULT_DOMAIN"
  read -r -p "Domain: " DOMAIN < /dev/tty || DOMAIN=""
  DOMAIN="${DOMAIN:-$DEFAULT_DOMAIN}"
  DOMAIN="${DOMAIN#http://}"; DOMAIN="${DOMAIN#https://}"; DOMAIN="${DOMAIN%%/*}"
  ADMIN_PASSWORD="$(openssl rand -base64 18 | tr -dc 'A-Za-z0-9' | head -c 14)"
  ( umask 077; cat > "$ENV_FILE" <<ENV
BRANCH=$NAME
DOMAIN=$DOMAIN
ADMIN_USER=admin
ADMIN_PASSWORD=$ADMIN_PASSWORD
ENV
  )
  FIRST=1
fi
# shellcheck disable=SC1090
. "./$ENV_FILE"

say "Starting BLIS for branch '$NAME'"
docker compose -p "blis-$NAME" -f branch.compose.yml --env-file "$ENV_FILE" up -d </dev/null

cat > "sites/$NAME.caddy" <<SITE
$DOMAIN {
	encode gzip
	reverse_proxy blis-$NAME:8080
}
SITE
# Make sure Caddy has the sites/ folder mounted (older installs), then load the new address.
docker compose up -d caddy </dev/null
if ! docker compose exec -T caddy grep -q 'import sites' /etc/caddy/Caddyfile </dev/null; then
  docker compose up -d --force-recreate caddy </dev/null
  sleep 3
fi
docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile </dev/null

say "Waiting for branch '$NAME' to start"
for _ in $(seq 1 60); do
  if docker compose exec -T caddy wget -qO- "http://blis-$NAME:8080/account/login" </dev/null >/dev/null 2>&1; then break; fi
  sleep 5
done

cat <<MSG

==========================================================
  Branch '$NAME' is running (separate data)!
  Open:      https://$DOMAIN
  Username:  $ADMIN_USER
MSG
if [ "${FIRST:-0}" = 1 ]; then
  echo "  Password:  $ADMIN_PASSWORD"
  echo
  echo "  Write the password down, log in, then change it in Profile."
else
  echo "  (Already existed: password unchanged. It is in $PWD/$ENV_FILE)"
fi
echo "=========================================================="
