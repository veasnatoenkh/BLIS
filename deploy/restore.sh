#!/usr/bin/env bash
# Restore a backup made by backup.sh:  ./restore.sh /root/blis-backups/blis_YYYYMMDD_HHMMSS.tar.gz
set -euo pipefail
cd "$(dirname "$0")"
FILE="$(readlink -f "${1:?Usage: ./restore.sh <backup.tar.gz>}")"
[ -f "$FILE" ] || { echo "File not found: $FILE"; exit 1; }
read -r -p "This REPLACES all current BLIS data with $FILE. Type YES to continue: " OK < /dev/tty
[ "$OK" = "YES" ] || { echo "Cancelled."; exit 1; }
VOL="$(docker volume ls -q | grep -E '(^|_)blis-data$' | head -n1)"
docker compose stop blis
docker run --rm -v "$VOL":/data -v "$(dirname "$FILE")":/in:ro alpine sh -ec "
  rm -f /data/blis.db /data/blis.db-wal /data/blis.db-shm
  tar xzf /in/$(basename "$FILE") -C /data
  chown -R 1654:1654 /data
"
docker compose start blis
echo "Restored. BLIS restarted."
