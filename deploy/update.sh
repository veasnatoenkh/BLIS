#!/usr/bin/env bash
# Update BLIS to the latest version from GitHub. Data is kept (it lives in a Docker volume).
set -euo pipefail
cd "$(dirname "$0")"
echo "==> Backing up database first"
./backup.sh
echo "==> Downloading latest code"
git -C .. pull --ff-only
echo "==> Rebuilding and restarting"
docker compose up -d --build </dev/null
docker image prune -f >/dev/null
echo "==> Done. BLIS is updated."
