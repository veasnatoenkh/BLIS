#!/usr/bin/env bash
# Save the database + uploaded photos to /root/blis-backups/blis_<date>.tar.gz
# (the app also makes its own daily DB backup; this one includes photos too).
# Download that folder to your computer from time to time (see the guide).
set -euo pipefail
cd "$(dirname "$0")"
DEST="${DEST:-/root/blis-backups}"
STAMP="$(date +%Y%m%d_%H%M%S)"
mkdir -p "$DEST"
VOL="$(docker volume ls -q | grep -E '(^|_)blis-data$' | head -n1)"
[ -n "$VOL" ] || { echo "BLIS data volume not found"; exit 1; }
docker run --rm -v "$VOL":/data -v "$DEST":/out alpine sh -ec "
  apk add --no-cache sqlite >/dev/null
  mkdir -p /tmp/b
  sqlite3 /data/blis.db \".backup /tmp/b/blis.db\"
  [ -d /data/uploads ] && cp -r /data/uploads /tmp/b/ || true
  [ -d /data/keys ] && cp -r /data/keys /tmp/b/ || true
  tar czf /out/blis_$STAMP.tar.gz -C /tmp/b .
"
# Keep the last 14 archives.
ls -1t "$DEST"/blis_*.tar.gz 2>/dev/null | tail -n +15 | xargs -r rm -f
echo "Backup saved: $DEST/blis_$STAMP.tar.gz"
