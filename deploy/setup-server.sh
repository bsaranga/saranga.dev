#!/usr/bin/env bash
#
# One-time provisioning for the saranga.dev server. Run it ON the server:
#
#   sudo ./deploy/setup-server.sh
#
# Installs the ASP.NET Core runtime and Caddy, creates the app user, and drops
# in the systemd unit and Caddyfile. Idempotent — safe to run again.
#
# Does NOT deploy code; that is deploy/deploy.sh.
#
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

user="${DEPLOY_USER:-bsaranga}"
app_dir="${APP_DIR:-/var/www/saranga}"
service="saranga"

info() { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
die()  { printf '\033[1;31mxx\033[0m %s\n' "$*" >&2; exit 1; }

[ "$(id -u)" -eq 0 ] || die "run as root: sudo $0"
command -v apt-get  >/dev/null || die "this targets Debian/Ubuntu (no apt-get)"
command -v systemctl >/dev/null || die "systemd is required"

export DEBIAN_FRONTEND=noninteractive

# --- 1. ASP.NET Core runtime ------------------------------------------------
# The app is a Web SDK build, so it needs the ASP.NET runtime — not just the
# base .NET runtime. Only the runtime goes on the server; the SDK stays on the
# machine that builds.
if dpkg -s aspnetcore-runtime-10.0 >/dev/null 2>&1; then
  info "aspnetcore-runtime-10.0 already installed"
else
  info "installing the ASP.NET Core 10 runtime"
  apt-get update -qq
  apt-get install -y -qq curl ca-certificates gnupg

  curl -1sLf -o /tmp/packages-microsoft-prod.deb \
    https://packages.microsoft.com/config/ubuntu/24.04/packages-microsoft-prod.deb
  dpkg -i /tmp/packages-microsoft-prod.deb >/dev/null
  rm -f /tmp/packages-microsoft-prod.deb

  apt-get update -qq
  apt-get install -y -qq aspnetcore-runtime-10.0
fi

# --- 2. Caddy ---------------------------------------------------------------
# Caddy owns :80/:443 and handles certificate issuance and renewal.
if command -v caddy >/dev/null 2>&1; then
  info "caddy already installed ($(caddy version | head -n1))"
else
  info "installing caddy"
  apt-get install -y -qq debian-keyring debian-archive-keyring apt-transport-https

  install -d -m 0755 /usr/share/keyrings
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' \
    | gpg --dearmor --yes -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' \
    > /etc/apt/sources.list.d/caddy-stable.list

  apt-get update -qq
  apt-get install -y -qq caddy
fi

apt-get install -y -qq rsync

# --- 3. app user + directory ------------------------------------------------
info "user '$user' and $app_dir"
id -u "$user" >/dev/null 2>&1 || adduser --disabled-password --gecos "" "$user"
install -d -o "$user" -g "$user" "$app_dir/current"

# --- 4. systemd unit --------------------------------------------------------
info "installing $service.service"
install -m 0644 "$here/saranga.service" "/etc/systemd/system/$service.service"
systemctl daemon-reload

# Let the app user restart its own service without a password, so deploy.sh can
# ship code and bounce it over one SSH connection.
info "sudoers: $user may restart $service"
cat > "/etc/sudoers.d/$service" <<EOF
$user ALL=(root) NOPASSWD: /usr/bin/systemctl restart $service, /usr/bin/systemctl is-active $service, /usr/bin/systemctl status $service
EOF
chmod 0440 "/etc/sudoers.d/$service"
if ! visudo -cf "/etc/sudoers.d/$service" >/dev/null; then
  rm -f "/etc/sudoers.d/$service"
  die "sudoers file failed validation and was removed"
fi

# Enabled but not started: there is no code in $app_dir yet. The first
# deploy.sh run starts it with `systemctl restart`.
systemctl enable "$service"

# --- 5. Caddy ---------------------------------------------------------------
info "installing /etc/caddy/Caddyfile"
if [ -f /etc/caddy/Caddyfile ]; then
  cp -p /etc/caddy/Caddyfile "/etc/caddy/Caddyfile.bak.$(date +%Y%m%d%H%M%S)"
fi
install -m 0644 "$here/Caddyfile" /etc/caddy/Caddyfile
caddy validate --config /etc/caddy/Caddyfile >/dev/null
systemctl enable --now caddy

# --- 6. firewall ------------------------------------------------------------
# Everything public comes through Caddy on 80/443. SSH stays open or you lock
# yourself out.
info "firewall: allow ssh, 80, 443"
if command -v ufw >/dev/null 2>&1; then
  ufw allow OpenSSH        >/dev/null
  ufw allow 80/tcp         >/dev/null
  ufw allow 443/tcp        >/dev/null
  ufw --force enable
  ufw status | sed 's/^/    /'
fi

cat <<EOF

$(info "$service setup complete")

  app      : $service.service  (ASPNETCORE_URLS=http://127.0.0.1:8080)
  edge     : caddy.service    (/etc/caddy/Caddyfile)
  code     : $app_dir/current   <- deployed by deploy/deploy.sh
  user     : $user

Still to do once:
  - Point DNS A records for saranga.dev and www.saranga.dev at this machine.
    Caddy cannot get certificates until they resolve here.
  - Ship a first build:  ./deploy/deploy.sh $user@<this-server>
EOF
