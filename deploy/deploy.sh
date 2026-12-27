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

info "building"
dotnet publish "$root/Saranga.csproj" -c Release -o "$out/publish" --nologo

info "shipping -> $target:$app_dir/current"
rsync -az --delete "$out/publish/" "$target:$app_dir/current/"

info "restarting $service"
ssh "$target" "sudo systemctl restart $service"

state="$(ssh "$target" "systemctl is-active $service")"
info "$service is $state"
[ "$state" = "active" ] || exit 1

info "done"
