#!/usr/bin/env bash
# Update BLIS (main + every branch) to the latest version from GitHub.
# Data is kept (each one lives in its own Docker volume).
set -euo pipefail
cd "$(dirname "$0")"
echo "==> Backing up databases first"
./backup.sh
echo "==> Downloading latest code"
git -C .. pull --ff-only
echo "==> Rebuilding and restarting main BLIS"
docker compose up -d --build </dev/null
for f in branches/*.env; do
  [ -f "$f" ] || continue
  n="$(basename "$f" .env)"
  echo "==> Restarting branch '$n' on the new version"
  docker compose -p "blis-$n" -f branch.compose.yml --env-file "$f" up -d </dev/null
done
if ls sites/*.caddy >/dev/null 2>&1; then
  docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile </dev/null || true
fi
docker image prune -f >/dev/null
echo "==> Done. BLIS is updated."
