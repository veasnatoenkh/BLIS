#!/usr/bin/env bash
# Restore a backup made by backup.sh:
#   main BLIS:     ./restore.sh /root/blis-backups/blis_YYYYMMDD_HHMMSS.tar.gz
#   a branch:      ./restore.sh /root/blis-backups/blis-branch2_YYYYMMDD_HHMMSS.tar.gz branch2
set -euo pipefail
cd "$(dirname "$0")"
FILE="$(readlink -f "${1:?Usage: ./restore.sh <backup.tar.gz> [branch]}")"
BRANCH="${2:-main}"
[ -f "$FILE" ] || { echo "File not found: $FILE"; exit 1; }
if [ "$BRANCH" = main ]; then
  if docker volume inspect blis_blis-data >/dev/null 2>&1; then VOL=blis_blis-data
  else VOL="$(docker volume ls -q | grep -E '(^|_)blis-data$' | head -n1)"; fi
  STOP() { docker compose stop blis; }; START() { docker compose start blis; }
else
  [ -f "branches/$BRANCH.env" ] || { echo "No branch named '$BRANCH'"; exit 1; }
  VOL="blis-${BRANCH}_data"
  STOP() { docker stop "blis-$BRANCH"; }; START() { docker start "blis-$BRANCH"; }
fi
read -r -p "This REPLACES all current data of '$BRANCH' with $FILE. Type YES to continue: " OK < /dev/tty
[ "$OK" = "YES" ] || { echo "Cancelled."; exit 1; }
STOP
docker run --rm -v "$VOL":/data -v "$(dirname "$FILE")":/in:ro alpine sh -ec "
  rm -f /data/blis.db /data/blis.db-wal /data/blis.db-shm
  tar xzf /in/$(basename "$FILE") -C /data
  chown -R 1654:1654 /data
"
START
echo "Restored. '$BRANCH' restarted."
