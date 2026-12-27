#!/usr/bin/env bash
#
# Build saranga.dev and ship it to the server, then restart the app.
#
#   ./deploy/deploy.sh <ssh-target>
#
# <ssh-target> is anything ssh accepts — an alias from ~/.ssh/config or
# user@host. Examples:
#
#   ./deploy/deploy.sh blog-server
#   ./deploy/deploy.sh bsaranga@1.2.3.4
#
# Runs from any directory, on a laptop or in CI (see .github/workflows/deploy.yml).
# Needs the .NET 10 SDK on the machine running it, and rsync on both ends.
#
set -euo pipefail

target="${1:-}"
[ -n "$target" ] || { echo "usage: $0 <ssh-target>" >&2; exit 2; }

# Find the project from this script's location so it works from anywhere.
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(dirname "$here")"

app_dir="${APP_DIR:-/var/www/saranga}"
service="${SERVICE:-saranga}"

out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT

info() { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m!!\033[0m %s\n' "$*" >&2; }

# Run a command, retrying with backoff. SSH to a public VPS is flaky by nature:
# brute-force scanners hold sshd's pre-auth slots and connections get dropped at
# random. The build is local and reliable, so only the network steps use this.
retry() {
  local attempts=5 delay=3 n=1
  while true; do
    if "$@"; then
      [ "$n" -gt 1 ] && info "succeeded on attempt $n"
      return 0
    fi
    if [ "$n" -ge "$attempts" ]; then
      warn "giving up after $attempts attempts: $*"
      return 1
    fi
    warn "attempt $n/$attempts failed; retrying in ${delay}s"
    sleep "$delay"
    n=$((n + 1))
    delay=$((delay * 2))
  done
}

# Over SSH, with retry. Output on stdout, retry chatter on stderr.
remote() {
  retry ssh -o ConnectTimeout=15 "$target" "$@"
}

info "building"
dotnet publish "$root/Saranga.csproj" -c Release -o "$out/publish" --nologo

info "shipping -> $target:$app_dir/current"
retry rsync -az --delete --timeout=60 "$out/publish/" "$target:$app_dir/current/"

info "restarting $service"
remote "sudo systemctl restart $service"

state="$(remote "systemctl is-active $service")" || { warn "could not read service state"; exit 1; }
info "$service is $state"
[ "$state" = "active" ] || exit 1

info "done"
