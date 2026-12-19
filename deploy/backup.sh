#!/usr/bin/env bash
# Save database + uploaded photos to /root/blis-backups/:
#   main BLIS      -> blis_<date>.tar.gz
#   branch <name>  -> blis-<name>_<date>.tar.gz
# Usage: ./backup.sh            (main + all branches)
#        ./backup.sh main       (main only)
#        ./backup.sh <name>     (one branch only)
# (the app also makes its own daily DB backup; this one includes photos too).
# Download that folder to your computer from time to time (see the guide).
set -euo pipefail
cd "$(dirname "$0")"
DEST="${DEST:-/root/blis-backups}"
STAMP="$(date +%Y%m%d_%H%M%S)"
mkdir -p "$DEST"

backup_one() { # <volume> <file prefix>
  local VOL="$1" PREFIX="$2"
  docker run --rm -v "$VOL":/data -v "$DEST":/out alpine sh -ec "
    apk add --no-cache sqlite >/dev/null
    mkdir -p /tmp/b
    sqlite3 /data/blis.db \".backup /tmp/b/blis.db\"
    [ -d /data/uploads ] && cp -r /data/uploads /tmp/b/ || true
    [ -d /data/keys ] && cp -r /data/keys /tmp/b/ || true
    tar czf /out/${PREFIX}_$STAMP.tar.gz -C /tmp/b .
  "
  # Keep the last 14 archives of this one.
  ls -1t "$DEST/${PREFIX}"_2*.tar.gz 2>/dev/null | tail -n +15 | xargs -r rm -f
  echo "Backup saved: $DEST/${PREFIX}_$STAMP.tar.gz"
}

main_volume() {
  if docker volume inspect blis_blis-data >/dev/null 2>&1; then echo blis_blis-data
  else docker volume ls -q | grep -E '(^|_)blis-data$' | head -n1; fi
}

WHICH="${1:-all}"
if [ "$WHICH" = all ] || [ "$WHICH" = main ]; then
  VOL="$(main_volume)"
  [ -n "$VOL" ] || { echo "BLIS data volume not found"; exit 1; }
  backup_one "$VOL" blis
fi
for f in branches/*.env; do
  [ -f "$f" ] || continue
  n="$(basename "$f" .env)"
  if [ "$WHICH" = all ] || [ "$WHICH" = "$n" ]; then
    backup_one "blis-${n}_data" "blis-$n"
  fi
done
