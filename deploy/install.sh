#!/usr/bin/env bash
# BLIS one-command installer for a fresh Ubuntu 22.04/24.04 VPS.
# Usage (as root):  curl -fsSL https://raw.githubusercontent.com/veasnatoenkh/BLIS/main/deploy/install.sh | bash
set -euo pipefail

# Everything runs inside main() so the whole script is read before it starts:
# when piped (curl | bash), commands that read stdin cannot swallow the rest of it.
main() {

  REPO_URL="${REPO_URL:-https://github.com/veasnatoenkh/BLIS.git}"
  APP_DIR="${APP_DIR:-/opt/blis}"

  say() { printf '\n\033[1;32m==> %s\033[0m\n' "$*"; }
  die() { printf '\n\033[1;31mERROR: %s\033[0m\n' "$*" >&2; exit 1; }

  [ "$(id -u)" -eq 0 ] || die "Run as root (or prefix with sudo)."

  say "Updating system packages"
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -y
  apt-get install -y ca-certificates curl git ufw openssl

  # Small VPS (1 GB RAM) needs swap to compile the app.
  if ! swapon --show | grep -q .; then
    say "Adding 2 GB swap"
    fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile && swapon /swapfile
    grep -q '^/swapfile' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab
  fi

  timedatectl set-timezone Asia/Phnom_Penh || true

  if ! command -v docker >/dev/null 2>&1; then
    say "Installing Docker"
    curl -fsSL https://get.docker.com | sh
  fi
  systemctl enable --now docker

  say "Configuring firewall (SSH, HTTP, HTTPS)"
  ufw allow OpenSSH >/dev/null
  ufw allow 80/tcp >/dev/null
  ufw allow 443/tcp >/dev/null
  ufw allow 443/udp >/dev/null
  ufw --force enable >/dev/null

  say "Downloading BLIS"
  if [ -d "$APP_DIR/.git" ]; then
    git -C "$APP_DIR" pull --ff-only
  else
    git clone "$REPO_URL" "$APP_DIR"
  fi
  cd "$APP_DIR/deploy"

  if [ ! -f .env ]; then
    IP="$(curl -fsS4 https://api.ipify.org || hostname -I | awk '{print $1}')"
    DEFAULT_DOMAIN="${IP//./-}.sslip.io"
    echo
    echo "Enter your domain (e.g. school.example.com)."
    echo "No domain yet? Just press Enter to use: $DEFAULT_DOMAIN"
    read -r -p "Domain: " DOMAIN < /dev/tty || DOMAIN=""
    DOMAIN="${DOMAIN:-$DEFAULT_DOMAIN}"
    DOMAIN="${DOMAIN#http://}"; DOMAIN="${DOMAIN#https://}"; DOMAIN="${DOMAIN%%/*}"
    ADMIN_PASSWORD="$(openssl rand -base64 18 | tr -dc 'A-Za-z0-9' | head -c 14)"
    umask 077
    cat > .env <<ENV
DOMAIN=$DOMAIN
ADMIN_USER=admin
ADMIN_PASSWORD=$ADMIN_PASSWORD
ENV
    FIRST_INSTALL=1
  fi
  # shellcheck disable=SC1091
  . ./.env

  say "Building and starting BLIS (first time takes 5-10 minutes)"
  docker compose up -d --build </dev/null

  say "Scheduling a nightly full backup (02:00) to /root/blis-backups"
  echo "0 2 * * * root $APP_DIR/deploy/backup.sh >> /var/log/blis-backup.log 2>&1" > /etc/cron.d/blis-backup
  chmod 644 /etc/cron.d/blis-backup

  say "Waiting for BLIS to start"
  for _ in $(seq 1 60); do
    if docker compose exec -T caddy wget -qO- http://blis:8080/account/login </dev/null >/dev/null 2>&1; then break; fi
    sleep 5
  done

  cat <<MSG

==========================================================
  BLIS is running!
  Open:      https://$DOMAIN
  Username:  $ADMIN_USER
MSG
  if [ "${FIRST_INSTALL:-0}" = 1 ]; then
    echo "  Password:  $ADMIN_PASSWORD"
    echo
    echo "  Write the password down, log in, then change it in Profile."
  else
    echo "  (Existing install: password unchanged. It is in $APP_DIR/deploy/.env)"
  fi
  cat <<MSG
==========================================================
If the page does not open yet, wait 1-2 minutes for the
HTTPS certificate, and check your domain's DNS points here.
MSG
}

main "$@"

